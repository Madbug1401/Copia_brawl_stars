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

        public const string TeamGroupName = "TeamDM_Spawns";

        [MenuItem("FPS-LAN/Mapas/Team Deathmatch 5v5: completar spawns de equipa", priority = 61)]
        static void MenuTeams()
        {
            var log = new StringBuilder();
            foreach (var scene in new[] { "CidadeVelha", "Fogo" }) log.AppendLine(CompleteTeamSpawns(scene, 5));
            Debug.Log(log.ToString());
            EditorUtility.DisplayDialog("Team Deathmatch 5v5", log.ToString(), "OK");
        }

        /// <summary>
        /// TEAM DEATHMATCH 5v5: garante <paramref name="perTeam"/> spawns por equipa (azul 0 / vermelha 1). Os pontos novos
        /// ficam no lado da própria equipa, perto dos spawns que ela já tem, em chão firme, livres e fora da lava
        /// (tirados dos waypoints dos bots). Grupo "TeamDM_Spawns", regenerado se já existir.
        /// </summary>
        public static string CompleteTeamSpawns(string sceneName, int perTeam)
        {
            string path = "Assets/_Game/Scenes/" + sceneName + ".unity";
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return sceneName + ": cancelado.";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Physics.SyncTransforms();
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == TeamGroupName) Object.DestroyImmediate(root);

            var all = new List<Vector3>();
            var teamPos = new[] { new List<Vector3>(), new List<Vector3>() };
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var sp in Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include))
            {
                var p = sp.transform.position;
                all.Add(p);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                if (!sp.deathmatchOnly && !sp.showdownOnly && (sp.team == 0 || sp.team == 1)) teamPos[sp.team].Add(p);
            }
            if (teamPos[0].Count == 0 || teamPos[1].Count == 0)
            {
                EditorSceneManager.SaveScene(scene);
                return sceneName + ": sem spawns de equipa para tomar como base.";
            }
            var home = new Vector3[2];
            for (int t = 0; t < 2; t++) { foreach (var p in teamPos[t]) home[t] += p; home[t] /= teamPos[t].Count; }

            var info = Object.FindAnyObjectByType<MapInfo>();
            var lava = Object.FindAnyObjectByType<LavaArea>();
            if (lava != null) typeof(LavaArea).GetMethod("Decode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(lava, null);
            var candidates = new List<Vector3>();
            if (info != null)
                foreach (var w in info.waypoints)
                    if (TryGround(w, minY, maxY, lava, out var g)) candidates.Add(g);

            // meio entre as bases e "raio" mínimo dos spawns de cada equipa: os novos não ficam mais perto do meio
            // (no Fogo o meio é a cratera de lava)
            var mid = (home[0] + home[1]) * 0.5f;
            var minRadius = new float[2];
            for (int t = 0; t < 2; t++)
            {
                minRadius[t] = float.MaxValue;
                foreach (var p in teamPos[t]) minRadius[t] = Mathf.Min(minRadius[t], Flat(p - mid));
            }

            GameObject group = null;
            var summary = new StringBuilder(sceneName + ":");
            for (int t = 0; t < 2; t++)
            {
                // candidatos também no "arco" onde estão os spawns desta equipa (mapas simétricos como o Fogo)
                float maxRadius = 0f;
                foreach (var p in teamPos[t]) maxRadius = Mathf.Max(maxRadius, Flat(p - mid));
                for (float r = minRadius[t]; r <= maxRadius + 4f; r += 2f)
                    for (int a = 0; a < 72; a++)
                    {
                        var q = mid + Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward * r;
                        q.y = home[t].y;
                        if (TryGround(q, minY, maxY, lava, out var g)) candidates.Add(g);
                    }
                int added = 0;
                while (teamPos[t].Count < perTeam)
                {
                    int best = -1; float bestGap = -1f;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var c = candidates[i];
                        float dOwn = Vector3.Distance(c, home[t]), dOther = Vector3.Distance(c, home[1 - t]);
                        if (dOwn >= dOther || dOwn > 25f) continue;               // no lado da própria equipa, perto da base
                        if (MinDistance(c, all, new List<Vector3>()) < 4f) continue;   // não em cima de outro spawn
                        if (Flat(c - mid) < minRadius[t] * 0.85f) continue;             // não mais perto do meio que os outros
                        if (LavaNear(lava, c, 3f)) continue;                            // 3 m livres de lava à volta
                        // preenche o maior espaço entre os spawns da própria equipa
                        float gap = MinDistance(c, teamPos[t], new List<Vector3>());
                        if (gap > bestGap) { bestGap = gap; best = i; }
                    }
                    if (best < 0) break;
                    var pos = candidates[best];
                    candidates.RemoveAt(best);
                    if (group == null) { group = new GameObject(TeamGroupName); SceneManager_MoveToScene(group, scene); }
                    var go = new GameObject("SPAWN_" + (t == 0 ? "Blue" : "Red") + "_TDM_" + (added + 1));
                    go.transform.SetParent(group.transform, false);
                    go.transform.position = pos;
                    var toCenter = (home[1 - t] - pos); toCenter.y = 0f;   // virado para a equipa adversária
                    if (toCenter.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
                    var sp = go.AddComponent<SpawnPoint>();
                    sp.team = t;
                    teamPos[t].Add(pos); all.Add(pos); added++;
                }
                summary.Append(t == 0 ? " azul " : " · vermelha ").Append(teamPos[t].Count).Append(" (+").Append(added).Append(")");
                if (teamPos[t].Count < perTeam) summary.Append(" ATENÇÃO: faltam pontos");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return summary.ToString();
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        static bool LavaNear(LavaArea lava, Vector3 p, float radius)
        {
            if (lava == null) return false;
            if (lava.IsLava(p, out _)) return true;
            for (int a = 0; a < 16; a++)
                for (float r = 1f; r <= radius; r += 1.5f)
                    if (lava.IsLava(p + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r, out _)) return true;
            return false;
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
