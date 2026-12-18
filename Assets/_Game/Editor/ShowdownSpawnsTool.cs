using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSLAN.EditorTools
{
    /// <summary>
    /// Showdown Online: pontos de spawn extra (só Showdown Online) para que cada mapa tenha pelo menos tantos pontos
    /// quantos os jogadores da sua lotação (20 em NOS Zona, 10 no Pelourinho, Buracona e Fogo).
    /// Não mexe nos spawns existentes nem na geometria: acrescenta um grupo "Showdown_Spawns" na cena, com pontos
    /// tirados dos waypoints dos bots (posições alcançáveis), em chão firme, livres, fora da lava e o mais longe
    /// possível dos spawns existentes. Volta a gerar o grupo se já existir (idempotente).
    /// Nota: os construtores de mapas (NosZonaBuilder/FogoBuilder) recriam a cena; depois de os correr, usar este menu outra vez.
    /// </summary>
    public static class ShowdownSpawnsTool
    {
        public const string GroupName = "Showdown_Spawns";

        [MenuItem("FPS-LAN/Mapas/Showdown Online: completar pontos de spawn", priority = 60)]
        static void Menu()
        {
            var log = new StringBuilder();
            foreach (var scene in new[] { "NosZona", "CidadeVelha", "Buracona", "Fogo" }) log.AppendLine(Complete(scene));
            Debug.Log(log.ToString());
            EditorUtility.DisplayDialog("Showdown Online", log.ToString(), "OK");
        }

        /// <summary>Completa os spawns da cena até à lotação do Showdown Online. Devolve um resumo.</summary>
        public static string Complete(string sceneName)
        {
            string path = "Assets/_Game/Scenes/" + sceneName + ".unity";
            int target = ShowdownRules.Capacity(ShowdownRules.MapKeyForScene(sceneName));
            if (target <= 0) return sceneName + ": sem Showdown Online.";
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return sceneName + ": cancelado.";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Physics.SyncTransforms();

            foreach (var root in scene.GetRootGameObjects())
                if (root.name == GroupName) Object.DestroyImmediate(root);

            var existing = new List<Vector3>();
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var sp in Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include))
            {
                var p = sp.transform.position;
                existing.Add(p);
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y);
            }
            int have = existing.Count;
            if (have >= target)
            {
                EditorSceneManager.SaveScene(scene);
                return $"{sceneName}: {have} pontos (lotação {target}) · nada a acrescentar.";
            }

            var info = Object.FindAnyObjectByType<MapInfo>();
            var lava = Object.FindAnyObjectByType<LavaArea>();
            // a máscara da lava só é descodificada em jogo; no editor faz-se aqui (como no FogoValidation)
            if (lava != null) typeof(LavaArea).GetMethod("Decode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(lava, null);
            var candidates = new List<Vector3>();
            if (info != null)
                foreach (var w in info.waypoints)
                    if (TryGround(w, minY, maxY, lava, out var g)) candidates.Add(g);

            var chosen = new List<Vector3>();
            while (have + chosen.Count < target && candidates.Count > 0)
            {
                int best = -1; float bestD = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float d = MinDistance(candidates[i], existing, chosen);
                    if (d > bestD) { bestD = d; best = i; }
                }
                if (best < 0 || bestD < 4f) break;   // não amontoar pontos
                chosen.Add(candidates[best]);
                candidates.RemoveAt(best);
            }

            var group = new GameObject(GroupName);
            SceneManager_MoveToScene(group, scene);
            for (int i = 0; i < chosen.Count; i++)
            {
                var go = new GameObject("SPAWN_Showdown_" + (i + 1).ToString("00"));
                go.transform.SetParent(group.transform, false);
                go.transform.position = chosen[i];
                // virado para o centro do mapa
                var toCenter = -chosen[i]; toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
                var sp = go.AddComponent<SpawnPoint>();
                sp.team = -1;
                sp.showdownOnly = true;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            int total = have + chosen.Count;
            return $"{sceneName}: {have} existentes + {chosen.Count} novos = {total} (lotação {target})" +
                (total < target ? " · ATENÇÃO: faltam pontos (poucos waypoints válidos)." : ".");
        }

        static void SceneManager_MoveToScene(GameObject go, UnityEngine.SceneManagement.Scene scene) =>
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);

        static float MinDistance(Vector3 p, List<Vector3> a, List<Vector3> b)
        {
            float d = float.MaxValue;
            foreach (var q in a) d = Mathf.Min(d, Vector3.Distance(p, q));
            foreach (var q in b) d = Mathf.Min(d, Vector3.Distance(p, q));
            return d;
        }

        /// <summary>Chão firme por baixo do waypoint, com espaço para um jogador, à altura dos spawns e fora da lava.</summary>
        static bool TryGround(Vector3 w, float minY, float maxY, LavaArea lava, out Vector3 ground)
        {
            ground = default;
            if (!Physics.Raycast(w + Vector3.up * 2.5f, Vector3.down, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.8f) return false;
            var p = hit.point + Vector3.up * 0.05f;
            if (p.y < minY - 2.5f || p.y > maxY + 2.5f) return false;              // nada de telhados nem buracos
            if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (lava != null && lava.IsLava(p, out _)) return false;
            ground = p;
            return true;
        }
    }
}
