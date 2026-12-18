using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using FPSLAN;

// Harness de Play Mode para os comandos reais consumidos pelo PlayerMotor.
// Host e cliente local usam exclusivamente 127.0.0.1. A entrada é reproduzível
// pela interface PlayerNetwork.ScriptedCommands já prevista para testes.
public static class ElencoLocalPlay
{
    const string Key = "FPSLAN.Elenco.LocalPlay";
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string[] Actors = { "sniper", "artillery", "sprayer", "trapper", "gunslinger", "shotgunner" };

    [InitializeOnLoadMethod]
    static void Attach() => EditorApplication.playModeStateChanged += OnPlayMode;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Executar em Unity batchmode.");
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Arena.unity", OpenSceneMode.Single);
        foreach (var discovery in UnityEngine.Object.FindObjectsByType<LanDiscovery>(FindObjectsSortMode.None))
            discovery.enabled = false;
        MatchManager.MenuSelectedMode = GameMode.Deathmatch;
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        Start();
    }

    static async void Start()
    {
        bool lince = Environment.GetCommandLineArgs().Contains("-linceFP");
        var root = lince ? "Provas/Elenco/Lince16/Local_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") : "Provas/Elenco/Estudo15/Local/Comandos02";
        var nm = NetworkManager.Singleton;
        var local = default(PlayerNetwork);
        int exit = 0;
        try
        {
            Time.captureFramerate = 60;
            Directory.CreateDirectory(root);
            if (File.Exists(root + "/resultado.csv")) throw new IOException("A prova já existe.");
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            var profile = GameExperience.Current;
            GameExperience.Override(new GameExperienceContext(profile.Config, profile.PetCatalog, profile.SkinCatalog,
                profile.QuestCatalog, new MemoryProfileStorage(), "elenco-local", new SystemClock()));

            if (nm == null) throw new InvalidOperationException("NetworkManager ausente na Arena.");
            var transport = nm.GetComponent<UnityTransport>();
            if (transport == null) throw new InvalidOperationException("UnityTransport ausente.");
            transport.SetConnectionData("127.0.0.1", 39173, "127.0.0.1");
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            if (!nm.StartHost()) throw new InvalidOperationException("Host local loopback não iniciou.");

            for (int i = 0; i < 360 && PlayerNetwork.Local == null; i++) await Awaitable.NextFrameAsync();
            local = PlayerNetwork.Local;
            if (local == null) throw new TimeoutException("O jogador local não apareceu.");
            if (local.Motor == null || local.Visuals == null) throw new InvalidOperationException("Motor ou vista local em falta.");

            using var csv = new StreamWriter(root + "/resultado.csv");
            csv.WriteLine("personagem,frame,x,y,z,velocidade,grounded,sprint,slide,pesoSlide,ataque,super");
            Debug.Log("ELENCOLOCAL host=127.0.0.1 porta=39173 perfil=memória jogadores=1");

            foreach (var id in lince ? new[] { "sniper" } : Actors)
            {
                var definition = BrawlerRegistry.All.First(x => x != null && x.brawlerId == id);
                local.ChangeHero(definition.runtimeIndex);
                for (int wait = 0; wait < 30 && local.Brawler?.brawlerId != id; wait++) await Awaitable.NextFrameAsync();
                if (local.Brawler?.brawlerId != id) throw new TimeoutException("Troca falhou: " + id);
                for (int warm = 0; warm < 12; warm++) await Awaitable.NextFrameAsync();

                var rigField = typeof(PlayerVisuals).GetField("m_Rig", PrivateInstance);
                var viewCameraField = typeof(PlayerVisuals).GetField("m_ViewCamera", PrivateInstance);
                var rig = rigField?.GetValue(local.Visuals) as CharacterRig;
                var camera = viewCameraField?.GetValue(local.Visuals) as Camera;
                if (camera == null) throw new InvalidOperationException("Câmara FP ausente: " + id);

                int frame = 0;
                int slideSamples = 0;
                local.ScriptedCommands = () => Commands(frame);
                var actorDir = root + "/" + id;
                Directory.CreateDirectory(actorDir);
                for (frame = 0; frame < 480; frame++)
                {
                    local.ScriptedCommands = () => Commands(frame);
                    await Awaitable.NextFrameAsync();
                    if (frame % 3 == 0)
                    {
                        var p = local.transform.position;
                        var v = local.Motor.Velocity;
                        bool sliding = local.Motor.IsSliding;
                        if (sliding) slideSamples++;
                        csv.WriteLine($"{id},{frame},{p.x:F4},{p.y:F4},{p.z:F4},{v.magnitude:F3},{local.Motor.IsGrounded},{local.Motor.IsSprinting},{sliding},{rig?.Slide?.Weight ?? 0f:F3},{frame == 390},{frame == 430}");
                    }
                    if ((lince && (frame == 100 || frame == 262 || frame == 290 || frame == 330)) || frame == 0 || frame == 145 || frame == 172 || frame == 205 || frame == 235 || frame == 391)
                        Capture(camera, lince ? typeof(PlayerVisuals).GetField("m_Camera", PrivateInstance)?.GetValue(local.Visuals) as Camera : null, actorDir + "/fp_" + frame.ToString("D3") + ".jpg");
                }
                local.ScriptedCommands = null;
                csv.Flush();
                Debug.Log($"ELENCOLOCAL {id} slide_samples={slideSamples} mesh={(rig != null)}");
            }

            csv.Flush();
            File.WriteAllText(root + "/ok.txt", "Play Mode local loopback; comandos PlayerNetwork -> PlayerMotor; sem segundo jogador.");
        }
        catch (Exception ex)
        {
            exit = 4;
            Debug.LogException(ex);
            Directory.CreateDirectory(root);
            File.WriteAllText(root + "/erro.txt", ex.ToString());
        }
        finally
        {
            if (local != null) local.ScriptedCommands = null;
            if (nm != null && nm.IsListening) nm.Shutdown();
            await Awaitable.NextFrameAsync();
            Time.captureFramerate = 0;
            if (Application.isBatchMode) EditorApplication.Exit(exit);
            else EditorApplication.ExitPlaymode();
        }
    }

    static PlayerCommands Commands(int frame)
    {
        bool sprint = (frame >= 42 && frame < 200) || (frame >= 245 && frame < 330);
        bool slide = frame >= 145 && frame < 202;
        return new PlayerCommands
        {
            move = frame < 365 ? Vector2.up : Vector2.zero,
            sprint = sprint,
            crouch = slide,
            crouchPressed = frame == 145,
            jumpPressed = frame == 235,
            fire = frame == 390,
            superPressed = frame == 430,
        };
    }

    static void Capture(Camera camera, Camera scene, string path)
    {
        var old = RenderTexture.active;
        var previous = camera.targetTexture;
        var target = new RenderTexture(640, 360, 24);
        var texture = new Texture2D(640, 360, TextureFormat.RGB24, false);
        if (scene != null)
        {
            var saved = scene.targetTexture;
            try { scene.targetTexture = target; scene.Render(); }
            finally { scene.targetTexture = saved; }
        }
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        texture.ReadPixels(new Rect(0, 0, 640, 360), 0, 0, false);
        texture.Apply(false);
        File.WriteAllBytes(path, texture.EncodeToJPG(94));
        camera.targetTexture = previous;
        RenderTexture.active = old;
        target.Release();
        UnityEngine.Object.Destroy(target);
        UnityEngine.Object.Destroy(texture);
    }
}
