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

public static class RiotSequence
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
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RiotSequenceProbe",false)) return;
            SessionState.SetBool("RiotSequenceProbe",false);
            try { Measure(); EditorApplication.Exit(0); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
        };
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool("RiotSequenceProbe",true);
        EditorApplication.EnterPlaymode();
    }
    static void Measure()
    {
        Debug.Log("PROBE PlayMode="+Application.isPlaying);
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
        var sun = new GameObject("Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(35,150,0);
        sun.intensity = 1.15f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        var b = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/shotgunner/shotgunner.asset");
        var actor=new GameObject("Riot | Teste de movimento").transform;
        var rig=CharacterRig.Build(b,actor,ShadowCastingMode.Off,0);
        root=rig.Root;
        a=root.GetComponentInChildren<Animator>();
        socket=root.Find("WeaponR");
        a.Rebind();a.Update(0);
        var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale=new Vector3(12,1,12);
        ground.GetComponent<Renderer>().material.color=new Color(.20f,.265f,.32f);
        foreach(int i in Enumerable.Range(-3,26)){
            var mark=GameObject.CreatePrimitive(PrimitiveType.Cube);
            mark.transform.position=new Vector3(0,-.014f,i*2);
            mark.transform.localScale=new Vector3(7,.03f,.025f);
            mark.GetComponent<Renderer>().material.color=new Color(.31f,.39f,.45f);
        }
        var contact=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        contact.transform.localScale=new Vector3(.88f,.001f,.61f);
        contact.GetComponent<Renderer>().material.color=new Color(.12f,.16f,.2f);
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
            contact.transform.position=new Vector3(0,.003f,actor.position.z);
            if(i==318 || i==440){
                bool super=i==440;
                rig.OnAttack(super,super?b.animations.superDuration:b.animations.attackDuration);
                rig.OnShot(0);
            }
            if(i==507) rig.OnHurt();
            if(i==564) rig.SetDead(true,false);
            if(i==679) rig.SetDead(false,false);
            rig.Tick(dt,new RigFrame{grounded=!air,worldVelocity=Vector3.forward*speed,pitch=0});
            a.Update(dt);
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
        var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
        var baked=new Mesh();
        skin.BakeMesh(baked,true);
        baked.RecalculateBounds();
        var proxy=new GameObject("Pose");
        proxy.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);
        proxy.AddComponent<MeshFilter>().sharedMesh=baked;
        var mesh=proxy.AddComponent<MeshRenderer>();
        mesh.sharedMaterials=skin.sharedMaterials;
        if(mesh.bounds.size.y<.1f) proxy.transform.localScale=skin.transform.lossyScale;
        else if(mesh.bounds.size.y>10f) proxy.transform.localScale=Vector3.one/skin.transform.lossyScale.x;
        skin.enabled=false;
        if(f%10==0 && socket.gameObject.activeInHierarchy){
            using var geo=new StreamWriter(path+"/skin"+f+".csv");
            foreach(var v in baked.vertices){
                var p=Local(proxy.transform.TransformPoint(v))/root.lossyScale.x;
                if (Mathf.Abs(p.x)<.19f && Mathf.Abs(p.y)<.19f && p.z>-.23f && p.z<.59f)
                    geo.WriteLine($"{p.x:F6},{p.y:F6},{p.z:F6}");
            }
        }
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
        Capture("pose",c,new Vector3(.71f,.2f,1),1.18f+root.position.y*.40f);
        if(socket.gameObject.activeInHierarchy){
            var target=socket.position+socket.forward*(.21f*root.lossyScale.x);
            Capture("front",target,new Vector3(.05f,-.21f,1),.275f*root.lossyScale.x);
            Capture("side",target,new Vector3(1,-.17f,.18f),.275f*root.lossyScale.x);
        }
        skin.enabled=true;
        Obj.DestroyImmediate(proxy);
        Obj.DestroyImmediate(baked);
    }
}
