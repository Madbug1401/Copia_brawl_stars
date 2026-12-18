using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using FPSLAN;
using B = UnityEngine.HumanBodyBones;
using Obj = UnityEngine.Object;

public static class RiotArena
{
    static Camera cam;
    static Transform root;
    static Animator a;
    static string path;
    static Transform Bone(B b) => a.GetBoneTransform(b);
    static float Yaw(Vector3 v) => Mathf.Atan2(v.z,v.x)*Mathf.Rad2Deg;
    static float Angle(float v) => Mathf.DeltaAngle(0,v);
    [InitializeOnLoadMethod]
    static void Attach()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RiotArenaProbe",false)) return;
            SessionState.SetBool("RiotArenaProbe",false);
            try { RunScene(); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
        };
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Arena.unity",OpenSceneMode.Single);
        SessionState.SetBool("RiotArenaProbe",true);
        EditorApplication.EnterPlaymode();
    }
    static async void RunScene()
    {
        try
        {
            Time.captureFramerate=60;
            await Awaitable.NextFrameAsync();
            await Measure();
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
    }
    static async Awaitable Measure()
    {
        Debug.Log("PROBE PlayMode="+Application.isPlaying+" Scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string label = Environment.GetCommandLineArgs().Last();
        if (!label.All(char.IsLetterOrDigit)) throw new ArgumentException(label);
        path = "Provas/Sequencia/"+label;
        if(Directory.Exists(path)) throw new Exception("Pasta existente");
        Directory.CreateDirectory(path);
        cam = new GameObject("Review").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.16f,.21f,.28f);
        cam.orthographic = true;
        cam.orthographicSize = 1.16f;
        cam.targetTexture = new RenderTexture(768,432,24);
        cam.enabled=false;
        var b = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/shotgunner/shotgunner.asset");
        var actor=new GameObject("Riot | Teste de movimento").transform;
        var rig=CharacterRig.Build(b,actor,ShadowCastingMode.On,0);
        root=rig.Root;
        a=root.GetComponentInChildren<Animator>();
        socket=root.Find("WeaponR");
        a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        actor.position=new Vector3(-24f,0,-9f);
        using var log=new StreamWriter(path+"/estados.csv");
        using var coords=new StreamWriter(path+"/contactos.csv");
        log.WriteLine("frame,cue,speed,state,next,transition,clip,weight,air,visible,head,tilt,shoulder,propY,propZ,scale");
        coords.WriteLine("frame,bone,x,y,z,qx,qy,qz,qw");
        const float dt=1f/60f;
        string State(AnimatorStateInfo s)=>s.IsName("Jump")?"Jump":s.IsName("Dead")?"Dead":s.IsName("Locomotion")?"Locomotion":"-";
        for(int i=-60;i<720;i++){
            float speed=i<48?0:i<115?2.2f:i<172?6.7f:i<270?9.7f:i<292?2.2f:0;
            bool air=i>=214 && i<256;
            float phase=(i-214)/42f;
            float height=air?4*b.movement.jumpHeight*phase*(1-phase):0;
            actor.position=new Vector3(0,height,actor.position.z+speed*dt);
            if(i==318 || i==440){
                bool super=i==440;
                rig.OnAttack(super,super?b.animations.superDuration:b.animations.attackDuration);
                rig.OnShot(0);
            }
            if(i==507) rig.OnHurt();
            if(i==564) rig.SetDead(true,false);
            if(i==679) rig.SetDead(false,false);
            rig.Tick(dt,new RigFrame{grounded=!air,worldVelocity=Vector3.forward*speed,pitch=12f*Mathf.Sin(i*.019f)});
            int before=Time.frameCount;
            await Awaitable.NextFrameAsync();
            if(Time.frameCount!=before+1) throw new Exception("Frame lost "+before);
            if(i<0) continue;
            var state=a.GetCurrentAnimatorStateInfo(0);
            var next=a.GetNextAnimatorStateInfo(0);
            string cue=i<48?"Repouso":i<115?"Marcha":i<172?"Corrida":i<214?"Sprint":i<256?"Salto":i<292?"Aterragem":i<318?"Repouso":i<372?"Ataque":i<411?"Recarga":i<440?"Repouso":i<480?"Super":i<507?"Repouso":i<540?"Dano":i<564?"Repouso":i<679?"Morte":"Regresso";
            var clips=a.GetCurrentAnimatorClipInfo(0);
            var clip=clips.OrderByDescending(c=>c.weight).FirstOrDefault();
            string file=clip.clip!=null?Path.GetFileName(AssetDatabase.GetAssetPath(clip.clip)):"-";
            var r=Bone(B.RightUpperArm).position-Bone(B.LeftUpperArm).position;
            var head=Bone(B.Head).position;
            log.WriteLine($"{i},{cue},{a.GetFloat("Speed"):F3},{State(state)},{State(next)},{a.IsInTransition(0)},{file},{clip.weight:F4},{height:F3},{socket.gameObject.activeInHierarchy},{head.y:F4},{Angle(Bone(B.Chest).eulerAngles.x):F3},{Yaw(r):F3},{socket.position.y:F4},{socket.position.z-actor.position.z:F4},{root.lossyScale.x:F5}");
            if(socket.gameObject.activeInHierarchy)
            for(int n=0;n<(int)B.LastBone;n++){
                var t=Bone((B)n);
                if(t==null)continue;
                var p=Local(t.position);
                var q=Quaternion.Inverse(socket.rotation)*t.rotation;
                coords.WriteLine($"{i},{(B)n},{p.x:F6},{p.y:F6},{p.z:F6},{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6}");
            }
            if(i%5==0) Shot(i);
        }
        Obj.DestroyImmediate(actor.gameObject);
        Debug.Log("PROBE complete");
    }
    static Transform socket;
    static Vector3 Local(Vector3 p)=>Quaternion.Inverse(socket.rotation)*(p-socket.position);
    static void Shot(int f)
    {
        void Capture(string id,Vector3 center,Vector3 direction,float size) {
            cam.orthographicSize=size;
            cam.transform.position=center+direction.normalized*3;
            cam.transform.LookAt(center);
            cam.nearClipPlane=id=="under"?2.76f:0.15f;
            cam.Render();
            var tex=new Texture2D(768,432,TextureFormat.RGB24,false);
            RenderTexture.active=cam.targetTexture;
            tex.ReadPixels(new Rect(0,0,768,432),0,0);
            tex.Apply();
            RenderTexture.active=null;
            File.WriteAllBytes(path+"/"+id+f+".png",tex.EncodeToPNG());
            Obj.DestroyImmediate(tex);
        }
        float dead=Mathf.Clamp01((f-564)/55f)*(1f-Mathf.Clamp01((f-668)/11f));
        var c=root.position+new Vector3(0,.93f-.46f*dead-root.position.y*.32f,.02f);
        Capture("pose",c,new Vector3(-.54f,.32f,1),1.20f+root.position.y*.40f);
    }
}
