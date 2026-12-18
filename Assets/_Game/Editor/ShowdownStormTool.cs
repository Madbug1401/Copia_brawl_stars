using System.Text;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSLAN.EditorTools
{
    /// <summary>
    /// Showdown: põe a tempestade (areia) nos mapas de Showdown que ainda não a têm — Pelourinho (Cidade Velha),
    /// Buracona e NOS Zona. O Fogo já tem a sua (cinza, com entradas na cratera) e não é tocado.
    /// Cria um objeto "Tempestade" com NetworkObject + <see cref="StormManager"/> + <see cref="StormVisual"/>:
    /// centro no waypoint mais perto do meio do mapa, raio inicial a cobrir todos os spawns e waypoints.
    /// O ritmo e o dano vêm do <see cref="StormManager.brawlStarsSchedule"/> (iguais em todos os mapas).
    /// </summary>
    public static class ShowdownStormTool
    {
        static readonly string[] k_Scenes = { "CidadeVelha", "Buracona", "NosZona" };

        [MenuItem("FPS-LAN/Mapas/Showdown: tempestade de areia nos mapas", priority = 62)]
        static void Menu()
        {
            var log = new StringBuilder();
            foreach (var s in k_Scenes) log.AppendLine(AddStorm(s));
            Debug.Log(log.ToString());
            EditorUtility.DisplayDialog("Showdown", log.ToString(), "OK");
        }

        public static string AddStorm(string sceneName)
        {
            string path = "Assets/_Game/Scenes/" + sceneName + ".unity";
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return sceneName + ": cancelado.";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<StormManager>(true) != null) return sceneName + ": já tem tempestade.";

            var info = Object.FindAnyObjectByType<MapInfo>();
            if (info == null || info.waypoints == null || info.waypoints.Length == 0) return sceneName + ": sem MapInfo/waypoints.";

            // centro: waypoint mais perto da média dos waypoints (chão alcançável)
            var avg = Vector3.zero;
            foreach (var w in info.waypoints) avg += w;
            avg /= info.waypoints.Length;
            var center = info.waypoints[0];
            float best = float.MaxValue;
            foreach (var w in info.waypoints)
            {
                float d = new Vector2(w.x - avg.x, w.z - avg.z).sqrMagnitude;
                if (d < best) { best = d; center = w; }
            }

            // raio inicial: cobre todos os spawns e waypoints (+ margem), para ninguém começar na tempestade
            float radius = 0f;
            foreach (var w in info.waypoints) radius = Mathf.Max(radius, Flat(w - center));
            foreach (var sp in Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include)) radius = Mathf.Max(radius, Flat(sp.transform.position - center));
            radius += 6f;

            var go = new GameObject("Tempestade");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<NetworkObject>();
            var storm = go.AddComponent<StormManager>();
            storm.center = center;
            storm.startRadius = radius;
            storm.ceilingFromRadius = 0f;     // sem teto: em todo o mapa conta o chão e os telhados
            storm.onlyInShowdown = true;
            storm.brawlStarsSchedule = true;
            var visual = go.AddComponent<StormVisual>();
            visual.look = StormVisual.Look.Sand;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"{sceneName}: tempestade de areia, centro {center:F0}, raio inicial {radius:0} m.";
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
