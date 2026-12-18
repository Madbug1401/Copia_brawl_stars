using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FPSLAN.EditorTools
{
    /// <summary>
    /// Build Android (APK). Os controlos táteis estão em Scripts/Core/TouchControls.cs e ligam-se sozinhos no telemóvel.
    /// Antes de cada build Android acerta as definições que o jogo precisa: horizontal, IL2CPP + ARM64 (obrigatório nos
    /// telemóveis atuais), permissão de Internet (LAN e online) e o identificador da app.
    /// Linha de comando: Unity -batchmode -quit -projectPath . -buildTarget Android
    ///                   -executeMethod FPSLAN.EditorTools.MobileBuildSupport.BuildAndroidPlayer
    /// </summary>
    public class MobileBuildSupport : IPreprocessBuildWithReport
    {
        public const string DefaultAppId = "com.chiefsgems.fpslan";

        public int callbackOrder => 0;

        [MenuItem("FPS-LAN/Build Android APK (pasta 'build android')", priority = 22)]
        public static void BuildAndroidPlayer()
        {
            if (!SwitchToAndroid()) return;
            EditorUserBuildSettings.buildAppBundle = false;
            var outputPath = System.Environment.GetEnvironmentVariable("FPSLAN_ANDROID_OUTPUT");
            if (string.IsNullOrWhiteSpace(outputPath))
                outputPath = Path.Combine(Directory.GetCurrentDirectory(), "build android", "CHIEFS-GEMS.apk");
            BuildPlayer(outputPath, BuildOptions.None);
        }

        [MenuItem("FPS-LAN/Build & Run Android (telemóvel por USB)", priority = 23)]
        static void BuildAndRunAndroidPlayer()
        {
            if (!SwitchToAndroid()) return;
            EditorUserBuildSettings.buildAppBundle = false;
            var outputPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "FPSLAN", "CHIEFS-GEMS-dev.apk");
            BuildPlayer(outputPath, BuildOptions.Development | BuildOptions.AutoRunPlayer);
        }

        static bool SwitchToAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) return true;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                const string msg = "O módulo Android não está instalado. Unity Hub ▸ Installs ▸ (versão do projeto) ▸ Add modules ▸ " +
                                   "Android Build Support (com OpenJDK e Android SDK & NDK Tools).";
                if (Application.isBatchMode) throw new BuildFailedException(msg);
                EditorUtility.DisplayDialog("Android", msg, "OK");
                return false;
            }
            // A troca de plataforma reimporta as texturas (pode demorar na primeira vez)
            return EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        static void BuildPlayer(string outputPath, BuildOptions options)
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new BuildFailedException("Não há cenas ativadas em Build Settings.");

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = options,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("A build Android terminou com estado " + report.summary.result + ".");
            Debug.Log("[FPS-LAN] APK pronto: " + outputPath);
            if (!Application.isBatchMode && (options & BuildOptions.AutoRunPlayer) == 0) EditorUtility.RevealInFinder(outputPath);
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            ApplyAndroidSettings();
        }

        [MenuItem("FPS-LAN/Aplicar definições Android (sem build)", priority = 24)]
        public static void ApplyAndroidSettings()
        {
            var android = NamedBuildTarget.Android;

            // Sempre na horizontal (as duas orientações)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Telemóveis atuais (e a Play Store) precisam de 64 bits: IL2CPP + ARM64
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if ((int)PlayerSettings.Android.minSdkVersion < (int)AndroidSdkVersions.AndroidApiLevel26)
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

            // LAN e online: a permissão de Internet não é pedida sozinha quando só se usam sockets
            PlayerSettings.Android.forceInternetPermission = true;

            var id = PlayerSettings.GetApplicationIdentifier(android);
            if (string.IsNullOrEmpty(id) || id.StartsWith("com.DefaultCompany") || id.StartsWith("com.Company") || id == "com.unity.template")
                PlayerSettings.SetApplicationIdentifier(android, DefaultAppId);
        }
    }
}
