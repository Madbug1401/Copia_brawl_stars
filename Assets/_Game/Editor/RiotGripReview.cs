using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FPSLAN;
using Obj = UnityEngine.Object;
using B = UnityEngine.HumanBodyBones;

/// <summary>
/// Ensaio da 1.ª pessoa da Riot pela câmara real do jogador (PlayerVisuals.CreateCameras), em Play Mode na Arena.
/// Executar em batch com -executeMethod RiotGripReview.Start -revision NomeUnico.
/// Regista as câmaras, os pulsos e os vértices da malha em Provas/FP02/NomeUnico.
/// As antigas falanges do humanoide ficam ocultas. Avaliar as luvas pelos CSV de geometria.
/// </summary>
public static class RiotGripReview
{
    const System.Reflection.BindingFlags NP = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    static T Field<T>(object o, string n) => (T)o.GetType().GetField(n, NP).GetValue(o);
    const string Key = "RiotGripReview";
    const int W = 768, H = 432;

    static bool s_Quick;

    public static void Start()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Arena.unity",OpenSceneMode.Single);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Attach()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if(s!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false)) return;
            SessionState.SetBool(Key,false);
            Run();
        };
    }

    static async void Run()
    {
        try
        {
            Time.captureFramerate=60;
            await Awaitable.NextFrameAsync();
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var args=Environment.GetCommandLineArgs();
            string label=args[Array.IndexOf(args,"-revision")+1];
            if(!System.Text.RegularExpressions.Regex.IsMatch(label,"^[a-zA-Z0-9]+$"))throw new ArgumentException();
            string root="Provas/FP02/"+label;
            if(Directory.Exists(root)) throw new Exception("Exists");
            Debug.Log($"REVIEW Arena PlayMode={Application.isPlaying}, {label}");
            string result=await Sequence(root,true);
            result+="\n"+await Control(root);
            File.WriteAllText(root+"/result.txt",result);
            Debug.Log("REVIEW finished "+result);
            EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
    }

    static void Inspect(string path,int i, Transform gun,Animator anim,Camera side)
    {
        var skin=anim.GetComponentInChildren<SkinnedMeshRenderer>();
        if(i==0){
            var prop=gun.GetComponentInChildren<MeshFilter>();
            Debug.Log($"REVIEW skin={skin.sharedMesh.name} human={anim.isHuman}, asset={prop.name} prop={prop.sharedMesh.name} readable={prop.sharedMesh.isReadable} vertices={skin.sharedMesh.vertexCount}");
            using var g=new StreamWriter(path+"/object.csv");
            foreach(var v in prop.sharedMesh.vertices){var u=gun.InverseTransformPoint(prop.transform.TransformPoint(v));g.WriteLine($"{u.x:F6},{u.y:F6},{u.z:F6}");}
            using var t=new StreamWriter(path+"/faces.csv");
            var tri=prop.sharedMesh.triangles;
            for(int k=0;k<tri.Length;k+=3)t.WriteLine($"{tri[k]},{tri[k+1]},{tri[k+2]}");
        }
        if(i==0||i==80||i==150||i==190||i==215||i==318||i==325||i==330||i==335||i==340||i==408||i==410||i==415||i==420||i==425||i==430||i==435||i==445||i==455||i==460||i==465||i==470||i==475){
            var baked=new Mesh();
            skin.BakeMesh(baked,false);
            var w=skin.sharedMesh.boneWeights;
            var bones=skin.bones;var vert=baked.vertices;
            using var geo=new StreamWriter(path+"/glove"+i+".csv");
            foreach(int j in new HashSet<int>(skin.sharedMesh.triangles)){
                var bn=bones[w[j].boneIndex0].name;
                if(!bn.Contains("Hand")&&!bn.Contains("ForeArm")) continue;
                var p=gun.InverseTransformPoint(skin.transform.TransformPoint(vert[j]));
                geo.WriteLine($"{p.x:F6},{p.y:F6},{p.z:F6},{bn.Replace("smartrig:","")}");
            }
            foreach(var part in anim.GetComponentsInChildren<MeshFilter>()){
                if(!part.name.StartsWith("Riot_Glove_")) continue;
                int n=0;
                foreach(var vertex in part.sharedMesh.vertices){
                    var p=gun.InverseTransformPoint(part.transform.TransformPoint(vertex));
                    var name=part.name.EndsWith("_L")?"Left":"Right";
                    geo.WriteLine($"{p.x:F6},{p.y:F6},{p.z:F6},{name}{n++/14}");
                }
            }
            Obj.DestroyImmediate(baked);
            using var log=new StreamWriter(path+"/joints"+i+".csv");
            for(int n=0;n<(int)B.LastBone;n++){
                var b=anim.GetBoneTransform((B)n); if(!b) continue;
                var p=gun.InverseTransformPoint(b.position);
                var q=Quaternion.Inverse(gun.rotation)*b.rotation;
                log.WriteLine($"{(B)n},{p.x:F6},{p.y:F6},{p.z:F6},{q.x:F5},{q.y:F5},{q.z:F5},{q.w:F5}");
            }
        }
        void View(string tag,Vector3 center,Vector3 dir,float height){
            side.transform.position=gun.TransformPoint(center+dir.normalized*.76f);
            side.transform.rotation=Quaternion.LookRotation(-gun.TransformDirection(dir),gun.up);
            side.orthographicSize=height*gun.lossyScale.x;
            side.Render();
            Save(path+"/"+tag+i+".png",side.targetTexture);
        }
        View("side",new Vector3(0,-.03f,.146f),new Vector3(1,-.13f,.2f),.188f);
        if(i==0||i==80||i==150||i==190||i==318||i==330||i==335||i==415||i==420||i==430||i==455||i==465){
            View("other",new Vector3(0,-.03f,.146f),new Vector3(-1,-.18f,-.2f),.188f);
            View("bottom",new Vector3(0,-.03f,.146f),new Vector3(.12f,-1,.2f),.188f);
        }
    }

    static async Awaitable<string> Sequence(string path, bool model)
    {
        Directory.CreateDirectory(path);
        var b = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/shotgunner/shotgunner.asset");
        var player = Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab"));
        var vis = player.GetComponent<PlayerVisuals>();
        typeof(PlayerVisuals).GetMethod("CreateCameras", NP).Invoke(vis, null);
        var cam = Field<Camera>(vis, "m_Camera");
        var overlay = Field<Camera>(vis, "m_ViewCamera");
        cam.enabled = overlay.enabled = false;
        var al = cam.GetComponent<AudioListener>(); if (al != null) al.enabled = false;
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var rt = new RenderTexture(W, H, 24);
        var mask = new RenderTexture(W, H, 24);
        var side = new GameObject("Side").AddComponent<Camera>();
        side.enabled=false;
        side.targetTexture=new RenderTexture(W,H,24);
        side.orthographic=true;side.cullingMask=overlay.cullingMask;
        side.nearClipPlane=.01f;side.farClipPlane=4f;
        side.clearFlags=CameraClearFlags.SolidColor;
        side.backgroundColor=new Color(.18f,.235f,.29f);
        cam.targetTexture = overlay.targetTexture = rt;
        int layer = LayerMask.NameToLayer(PlayerVisuals.ViewModelLayerName);
        var v = ViewModelRig.Build(b, cam.transform, layer);
        var gun = Field<Transform>(v, "m_GunR");
        var support = Field<Transform>(v, "m_SupportT");
        var arms = Field<RiotFirstPersonArms>(v, "m_RiotArms");
        if (model && arms == null) throw new Exception("Os braços da Riot não foram criados.");
        Animator anim = arms != null ? arms.GetComponent<Animator>() : null;
        // renderers dos braços/mãos (para medir só o que os braços tapam na mira)
        var armR = new HashSet<Renderer>();
        if (arms != null) foreach (var r in arms.GetComponentsInChildren<Renderer>(true)) armR.Add(r);
        else foreach (var n in new[] { "m_HandR", "m_HandL", "m_ArmR", "m_ArmL" })
        { var t = Field<Transform>(v, n); if (t != null) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) armR.Add(r); }
        var allR = v.Root.GetComponentsInChildren<Renderer>(true);
        foreach (var rr in v.Root.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mm = rr is SkinnedMeshRenderer sk ? sk.sharedMesh : rr.GetComponent<MeshFilter>()?.sharedMesh;
            Debug.Log($"[RiotFP] renderer {GetPath(rr.transform, v.Root)} enabled={rr.enabled} active={rr.gameObject.activeInHierarchy} malha={mm?.name} tris={(mm != null ? mm.triangles.Length / 3 : -1)} layer={rr.gameObject.layer}");
        }
        if (arms != null)
            foreach (var smr in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Debug.Log($"[RiotFP] malha {smr.sharedMesh?.name} triângulos {(smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0)} escala {arms.transform.lossyScale.x:F3}");

        // dedos: contacto com a malha da arma (raios a partir da ponta de cada falange distal)
        var weaponMesh = gun.GetComponentInChildren<MeshFilter>();
        MeshCollider col = null;
        if (weaponMesh != null) { col = weaponMesh.gameObject.AddComponent<MeshCollider>(); col.sharedMesh = weaponMesh.sharedMesh; }
        var tips = new List<Transform>();
        if (anim != null)
            foreach (var bn in new[] { B.LeftIndexDistal, B.LeftMiddleDistal, B.LeftRingDistal, B.LeftLittleDistal, B.LeftThumbDistal,
                                       B.RightIndexDistal, B.RightMiddleDistal, B.RightRingDistal, B.RightLittleDistal, B.RightThumbDistal })
            { var t = anim.GetBoneTransform(bn); if (t != null) tips.Add(t.childCount > 0 ? t.GetChild(0) : t); }

        const float dt = 1f / 60f;
        player.transform.position = new Vector3(-24, 0, -9);
        using var log = new StreamWriter(path + "/medicoes.csv");
        log.WriteLine("frame,acao,erroDireita_mm,erroEsquerda_mm,apoio_mm,esqueletoAntigoDentro,esqueletoAntigo_mm,bracosNaMira_pct,pontas");
        float maxR = 0, maxL = 0, maxSupport = 0, maxDepth = 0, maxCross = 0, sumCross = 0; int inside = 0, frames = 0, insideFrames = 0;
        string worstCross = "";
        for (int i = -45; i < 565; i++)
        {
            float speed = i < 48 ? 0 : i < 115 ? 2.2f : i < 172 ? 6.7f : i < 214 ? 9.7f : i < 270 ? 6.7f : i < 292 ? 2.2f : 0;
            bool air = i >= 214 && i < 256, sprint = i >= 172 && i < 214;
            float phase = (i - 214) / 42f;
            float height = air ? 4 * b.movement.jumpHeight * phase * (1 - phase) : 0;
            player.transform.position = new Vector3(-24, height, player.transform.position.z + speed * dt);
            if (i == 318 || i == 455) { v.OnAttack(i == 455); v.OnShot(0); CameraShake.Add(i == 455 ? .35f : .2f); }
            if (i == 408) v.OnChargeReloaded();
            if (i == 507) CameraShake.Add(.3f);
            v.Tick(dt, new ViewFrame { speed = speed, grounded = !air, sprinting = sprint, superReady = i >= 445 && i < 455 });
            var shake = CameraShake.Sample(dt);
            cam.transform.localRotation = Quaternion.Euler(shake);
            cam.fieldOfView = overlay.fieldOfView = Mathf.Lerp(cam.fieldOfView, sprint ? 90f : 85f, 1f - Mathf.Exp(-8f * dt));
            await Awaitable.NextFrameAsync();
            if (i < 0) continue;
            string cue = i < 48 ? "Repouso" : i < 115 ? "Marcha" : i < 172 ? "Corrida" : i < 214 ? "Sprint" : i < 256 ? "Salto" : i < 292 ? "Aterragem" : i < 318 ? "Repouso" : i < 369 ? "Ataque" : i < 408 ? "Repouso" : i < 455 ? "Recarga" : i < 495 ? "Super" : i < 507 ? "Repouso" : i < 540 ? "Dano" : "Repouso";
            frames++;

            float er = arms != null ? arms.rightError * 1000f : 0f, el = arms != null ? arms.leftError * 1000f : 0f;
            // mão de apoio: distância do pulso real ao pulso pedido sobre o apoio (em recarga solta-se de propósito)
            float sup = el;
            int fin = 0; float depth = 0f; string which = "";
            if (col != null)
                foreach (var t in tips)
                {
                    var p = t.position;
                    var far = p + (p - gun.position).normalized * 2f;
                    int hits = 0; var o = far; var d = (p - far).normalized; float rem = Vector3.Distance(far, p);
                    while (rem > 0f && col.Raycast(new Ray(o, d), out var hit, rem)) { hits++; o = hit.point + d * 1e-4f; rem -= hit.distance + 1e-4f; }
                    if (hits % 2 == 1)
                    {
                        fin++; which += t.name.Replace(" ", "") + ";";
                        float dd = float.MaxValue;
                        foreach (var dir in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                            if (col.Raycast(new Ray(p + dir * 0.05f, -dir), out var h2, 0.05f)) dd = Mathf.Min(dd, 0.05f - h2.distance);
                        if (dd == float.MaxValue) dd = 0f;
                        depth = Mathf.Max(depth, dd);
                    }
                }

            // mira: percentagem da zona central (6% da largura) tapada pelo viewmodel
            float cross = 0f;
            bool shot = s_Quick ? (i == 20 || i == 90 || i == 190 || i == 200 || i == 323 || i == 335 || i == 411 || i == 420 || i == 440 || i == 456 || i == 460 || i == 475 || i == 520)
                                : (i % 5 == 0 || i == 318 || i == 323 || i == 408 || i == 430 || i == 455 || i == 460 || i == 507);
            if (shot || i % 2 == 0)
            {
                var cf = overlay.clearFlags; var bg = overlay.backgroundColor;
                overlay.targetTexture = mask; overlay.clearFlags = CameraClearFlags.SolidColor; overlay.backgroundColor = Color.black;
                var was = new bool[allR.Length];
                for (int k = 0; k < allR.Length; k++) { was[k] = allR[k].enabled; if (!armR.Contains(allR[k])) allR[k].enabled = false; }
                overlay.Render();
                for (int k = 0; k < allR.Length; k++) allR[k].enabled = was[k];
                overlay.clearFlags = cf; overlay.backgroundColor = bg; overlay.targetTexture = rt;
                cross = Coverage(mask);
            }
            maxR = Mathf.Max(maxR, er); if (cue != "Recarga") maxL = Mathf.Max(maxL, el);
            maxSupport = Mathf.Max(maxSupport, cue == "Recarga" ? 0f : sup);
            if (fin > 0) { insideFrames++; inside += fin; maxDepth = Mathf.Max(maxDepth, depth * 1000f); }
            if (cross > maxCross) { maxCross = cross; worstCross = cue + " " + i; }
            sumCross += cross;
            log.WriteLine($"{i},{cue},{er:F1},{el:F1},{sup:F1},{fin},{depth * 1000f:F1},{cross:F2},{which}");
            if (shot) { cam.Render(); overlay.Render(); Save(path + "/eye" + i + ".png", rt); Inspect(path,i,gun,anim,side); }
        }
        if (col != null) Obj.Destroy(col); side.targetTexture.Release(); Obj.Destroy(side.gameObject);
        v.Destroy();
        Obj.Destroy(player);
        rt.Release(); mask.Release();
        return $"{(model ? "DEPOIS (braços da Riot)" : "ANTES (mãos estilizadas)")}: {frames} fotogramas · erro máx. pulso direito {maxR:F1} mm · " +
               $"esquerdo (fora da recarga) {maxL:F1} mm · pontas do esqueleto antigo dentro da malha (exclui as novas luvas) em {insideFrames} fotogramas ({inside} pontas, até {maxDepth:F1} mm) · " +
               $"braços na mira no máx. {maxCross:F1}% ({worstCross})";
    }

    static string GetPath(Transform t, Transform root)
    {
        var p = t.name;
        while (t.parent != null && t != root) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    /// <summary>Controlo: a Lince (outra personagem) na mesma câmara, para confirmar que não mudou.</summary>
    static async Awaitable<string> Control(string root)
    {
        var b = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/sniper/sniper.asset");
        var player = Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab"));
        var vis = player.GetComponent<PlayerVisuals>();
        typeof(PlayerVisuals).GetMethod("CreateCameras", NP).Invoke(vis, null);
        var cam = Field<Camera>(vis, "m_Camera"); var overlay = Field<Camera>(vis, "m_ViewCamera");
        cam.enabled = overlay.enabled = false;
        var al = cam.GetComponent<AudioListener>(); if (al != null) al.enabled = false;
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var rt = new RenderTexture(W, H, 24); cam.targetTexture = overlay.targetTexture = rt;
        player.transform.position = new Vector3(-24, 0, -9);
        var v = ViewModelRig.Build(b, cam.transform, LayerMask.NameToLayer(PlayerVisuals.ViewModelLayerName));
        bool riot = Field<RiotFirstPersonArms>(v, "m_RiotArms") != null;
        for (int i = 0; i < 30; i++) { v.Tick(1f / 60f, new ViewFrame { speed = 0f, grounded = true }); await Awaitable.NextFrameAsync(); }
        cam.Render(); overlay.Render(); Save(root + "/controlo_lince.png", rt);
        v.Destroy(); Obj.Destroy(player); rt.Release();
        return "CONTROLO Lince: braços da Riot ativos = " + riot + " (esperado: False)";
    }

    static float Coverage(RenderTexture rt)
    {
        int s = Mathf.RoundToInt(W * 0.06f);
        var tex = new Texture2D(s, s, TextureFormat.RGB24, false);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(W / 2 - s / 2, H / 2 - s / 2, s, s), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        int n = 0; var px = tex.GetPixels32();
        foreach (var p in px) if (p.r + p.g + p.b > 6) n++;
        Obj.DestroyImmediate(tex);
        return 100f * n / px.Length;
    }

    static void Save(string file, RenderTexture rt)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Obj.DestroyImmediate(tex);
    }
}

