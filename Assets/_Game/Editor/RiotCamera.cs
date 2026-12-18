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

public static class RiotCamera
{
    static Camera cam;
    static string path;
    const System.Reflection.BindingFlags hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    static T Field<T>(object obj,string name)=>(T)obj.GetType().GetField(name,hidden).GetValue(obj);
    [InitializeOnLoadMethod]
    static void Attach()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RiotCameraProbe",false)) return;
            SessionState.SetBool("RiotCameraProbe",false);
            try { RunScene(); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
        };
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Arena.unity",OpenSceneMode.Single);
        SessionState.SetBool("RiotCameraProbe",true);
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
        var b = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/shotgunner/shotgunner.asset");
        var other = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/sniper/sniper.asset");
        var player=Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab"));
        var vis=player.GetComponent<PlayerVisuals>();
        typeof(PlayerVisuals).GetMethod("CreateCameras",hidden).Invoke(vis,null);
        cam=Field<Camera>(vis,"m_Camera");
        var overlay=Field<Camera>(vis,"m_ViewCamera");
        cam.enabled=overlay.enabled=false;
        var audio=cam.GetComponent<AudioListener>(); if(audio!=null) audio.enabled=false;
        foreach(var r in player.GetComponentsInChildren<Renderer>()) r.enabled=false;
        var rt=new RenderTexture(768,432,24);
        cam.targetTexture=overlay.targetTexture=rt;
        int layer=LayerMask.NameToLayer(PlayerVisuals.ViewModelLayerName);
        var v=ViewModelRig.Build(b,cam.transform,layer);
        var gun=Field<Transform>(v,"m_GunR");
        var left=Field<Transform>(v,"m_HandL");
        var right=Field<Transform>(v,"m_HandR");
        var support=Field<Transform>(v,"m_SupportT");
        Debug.Log($"PROBE {cam.name} + {overlay.name} {layer} {v.Style} arms={ViewModelRig.UseModelArms} left={left} right={right} support={support}");
        const float dt=1f/60f;
        player.transform.position=new Vector3(-24,0,-9);
        using var log=new StreamWriter(path+"/estados.csv");
        log.WriteLine("frame,cue,speed,air,fov,x,y,z,leftOffset,rightOffset,shake,angle");
        var prev=gun.rotation;
        for(int i=-45;i<565;i++){
            float speed=i<48?0:i<115?2.2f:i<172?6.7f:i<214?9.7f:i<270?6.7f:i<292?2.2f:0;
            bool air=i>=214 && i<256, sprint=i>=172 && i<214;
            float phase=(i-214)/42f;
            float height=air?4*b.movement.jumpHeight*phase*(1-phase):0;
            player.transform.position=new Vector3(-24,height,player.transform.position.z+speed*dt);
            if(i==318||i==455){v.OnAttack(i==455);v.OnShot(0);CameraShake.Add(i==455?.35f:.2f);}
            if(i==408)v.OnChargeReloaded();
            if(i==507)CameraShake.Add(.3f);
            v.Tick(dt,new ViewFrame{speed=speed,grounded=!air,sprinting=sprint,superReady=i>=445&&i<455});
            var shake=CameraShake.Sample(dt);
            cam.transform.localRotation=Quaternion.Euler(shake);
            cam.fieldOfView=overlay.fieldOfView=Mathf.Lerp(cam.fieldOfView,sprint?90f:85f,1f-Mathf.Exp(-8f*dt));
            await Awaitable.NextFrameAsync();
            if(i<0){prev=gun.rotation; continue;}
            string cue=i<48?"Repouso":i<115?"Marcha":i<172?"Corrida":i<214?"Sprint":i<256?"Salto":i<292?"Aterragem":i<318?"Repouso":i<369?"Ataque":i<408?"Repouso":i<455?"Recarga":i<495?"Super":i<507?"Repouso":i<540?"Dano":"Repouso";
            var p=cam.WorldToViewportPoint(support.position);
            log.WriteLine($"{i},{cue},{speed:F2},{air},{cam.fieldOfView:F2},{p.x:F4},{p.y:F4},{p.z:F4},{(left.position-support.position).magnitude:F5},{(right.position-gun.position).magnitude:F5},{shake.magnitude:F4},{Quaternion.Angle(gun.rotation,prev):F3}");
            prev=gun.rotation;
            if(i%5==0||i==318||i==408||i==455||i==507){cam.Render();overlay.Render();Save("pose"+i,rt);}
        }
        v.SetVisible(false);
        if(v.Root.gameObject.activeInHierarchy)throw new Exception("visible");
        var s=ViewModelRig.Build(other,cam.transform,layer);
        s.Tick(dt,new ViewFrame{speed=2.2f,grounded=true});
        cam.Render();overlay.Render();Save("lince",rt);
        Debug.Log("PROBE second="+s.Style);
        s.SetVisible(false);
        var eye=new GameObject("Review").AddComponent<Camera>();
        eye.enabled=false;
        eye.targetTexture=rt;
        eye.orthographic=true;
        eye.orthographicSize=1.2f;
        var actor=new GameObject("Regresso").transform;
        actor.position=new Vector3(-24,0,1);
        var rig=CharacterRig.Build(b,actor,ShadowCastingMode.On,0);
        var h=rig.Root.Find("WeaponR");
        var anim=rig.Root.GetComponentInChildren<Animator>();
        anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        using var back=new StreamWriter(path+"/regresso.csv");
        back.WriteLine("frame,scale,visible,clip,leftX,leftY,leftZ,rightX,rightY,rightZ");
        for(int i=-90;i<=90;i++){
            if(i==-78)rig.SetDead(true,false);
            if(i==-32)rig.SetVisible(false);
            if(i==0){actor.position=new Vector3(-24,0,-4);rig.SetDead(false,false);rig.SetVisible(true);}
            float speed=i<4?0:i<55?2.2f:6.7f;
            actor.position+=Vector3.forward*speed*dt;
            rig.Tick(dt,new RigFrame{grounded=true,worldVelocity=Vector3.forward*speed});
            await Awaitable.NextFrameAsync();
            if(i<0)continue;
            Vector3 Local(B bone)=>Quaternion.Inverse(h.rotation)*(anim.GetBoneTransform(bone).position-h.position)/rig.Root.lossyScale.x;
            var l=Local(B.LeftHand); var r=Local(B.RightHand);
            var info=anim.GetCurrentAnimatorClipInfo(0).OrderByDescending(x=>x.weight).FirstOrDefault();
            back.WriteLine($"{i},{rig.Root.lossyScale.x:F5},{h.gameObject.activeInHierarchy},{info.clip?.name},{l.x:F5},{l.y:F5},{l.z:F5},{r.x:F5},{r.y:F5},{r.z:F5}");
            if(i%5==0){Frame(eye,rig.Root.position,"regresso"+i,rt);}
        }
        rig.SetVisible(false);
        var lince=CharacterRig.Build(other,actor,ShadowCastingMode.On,0);
        var a=lince.Root.GetComponentInChildren<Animator>();
        a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        for(int i=0;i<60;i++){
            lince.Tick(dt,new RigFrame{grounded=true,worldVelocity=Vector3.forward*6.7f});
            await Awaitable.NextFrameAsync();
        }
        Frame(eye,lince.Root.position,"lince3",rt);
        Debug.Log("PROBE second3="+a.GetCurrentAnimatorClipInfo(0)[0].clip.name+" riot="+Field<bool>(lince.Root.GetComponentInChildren<ModelWeaponHolder>(),"riotRun"));
        Debug.Log("PROBE complete");
    }
    static void Frame(Camera eye,Vector3 p,string name, RenderTexture rt){
        var c=p+Vector3.up*.92f;
        eye.transform.position=c+new Vector3(.5f,.8f,3);
        eye.transform.LookAt(c);eye.Render();Save(name,rt);
    }
    static void Save(string name,RenderTexture rt){
        var tex=new Texture2D(768,432,TextureFormat.RGB24,false);
        RenderTexture.active=rt;
        tex.ReadPixels(new Rect(0,0,768,432),0,0);
        tex.Apply();
        RenderTexture.active=null;
        File.WriteAllBytes(path+"/"+name+".png",tex.EncodeToPNG());
        Obj.DestroyImmediate(tex);
    }
}
