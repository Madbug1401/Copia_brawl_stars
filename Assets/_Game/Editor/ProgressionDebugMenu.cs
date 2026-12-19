using UnityEditor;
using UnityEngine;

namespace FPSLAN.EditorTools
{
    /// <summary>Atalhos de depuração para os ecrãs de progressão (só no editor, em Play).</summary>
    public static class ProgressionDebugMenu
    {
        [MenuItem("FPS-LAN/Debug: abrir ecrã das personagens (evolução)", priority = 900)]
        static void OpenCharacters()
        {
            if (!Application.isPlaying) { Debug.Log("[Debug] Entra em Play primeiro."); return; }
            ProgressionUI.Open(ProgressionScreen.Characters);
        }

        [MenuItem("FPS-LAN/Debug: abrir ecrã das personagens (evolução)", true)]
        static bool OpenCharactersValid() => Application.isPlaying;
    }
}
