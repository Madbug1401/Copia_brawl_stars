using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPSLAN
{
    /// <summary>
    /// Interruptores de funcionalidades. Desligado para a build de entrega (2026-12-18): pets, alimentação UPRA,
    /// spray SITA e logótipos dos patrocinadores nos mapas e nas latas. O código fica guardado; voltar a ligar = true.
    /// </summary>
    public static class GameFeatures
    {
        public static readonly bool PetsAndSponsors = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (PetsAndSponsors) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) RemoveSponsorBoards(SceneManager.GetSceneAt(i));
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RemoveSponsorBoards(scene);

        /// <summary>Tira as placas dos patrocinadores (só decoração, sem colisores) dos mapas carregados.</summary>
        public static int RemoveSponsorBoards(Scene scene)
        {
            if (PetsAndSponsors || !scene.isLoaded) return 0;
            int removed = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    string n = t.name;
                    if (n == "Patrocinadores" || n.StartsWith("SITA_") || n.StartsWith("UPRANIMAL_"))
                    {
                        Object.Destroy(t.gameObject);
                        removed++;
                    }
                }
            return removed;
        }
    }
}
