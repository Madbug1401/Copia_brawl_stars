using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSLAN
{
    public static class CutsceneTestMenu
    {
        [MenuItem("FPS-LAN/Cutscenes/Testar C1 - Chegada (Cidade Velha)", priority = 200)]
        static void TestC1()
        {
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/CidadeVelha.unity");
            Prefs.SetInt(CutsceneTestBootstrap.Flag, 1);
            EditorApplication.isPlaying = true;
        }
    }
}
