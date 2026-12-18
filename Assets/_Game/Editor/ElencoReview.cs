using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using FPSLAN;
using B = UnityEngine.HumanBodyBones;
using Obj = UnityEngine.Object;

// Ensaio visual local. Nunca executado no jogo ou nos projetos de origem.
// -executeMethod ElencoReview.Run -label Nome -actors shotgunner,sniper -pass audit|full|brief
public static class ElencoReview
{
    const int StageLayer=29;
    static int W=960, H=540;
    const string Key="FPSLAN.Elenco.Probe";
    const float Dt=1f/60f;
    const int Attack=340, Mode=550, Super=580, Hurt=785, Defeat=850, Return=970;
    static readonly int[] Sample={0,30,85,110,145,165,195,220,245,260,285,330,340,345,355,365,385,410,430,455,480,560,580,590,610,630,680,745,760,790,805,855,895,940,970,980,1005,1055};
    static readonly int[] MaoFrames={20,150,205,345,352,362,600,640,700,760,990,1040};
    static readonly int[] Detail={0,100,155,205,260,340,345,350,355,360,385,480,585,590,610,795,980,1055};
    const System.Reflection.BindingFlags NP=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    static T Field<T>(object o, string n)=>(T)o.GetType().GetField(n,NP).GetValue(o);
    const string ArgKey="FPSLAN.Elenco.Arg.";
    static bool HasArg(string name)=>Array.IndexOf(Environment.GetCommandLineArgs(),"-"+name)>=0||SessionState.GetString(ArgKey+name,"")!="";
    static string Arg(string name){
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-"+name);
        if(index>=0 && index<args.Length-1)return args[index+1];
        string stored=SessionState.GetString(ArgKey+name,"");
        if(stored!="")return stored;
        throw new ArgumentException(name);
    }
    // Mesmo ensaio, a partir do Editor aberto. Lê Provas/Elenco/bin/pedido.txt (linhas nome=valor: label, actors, pass, prepare, soles).
    [MenuItem("FPS-LAN/Elenco: ensaio a partir de pedido.txt")]
    static void RunFromEditor(){
        if(EditorApplication.isPlaying)return;
        foreach(var n in new[]{"label","actors","pass","prepare","soles"})SessionState.EraseString(ArgKey+n);
        foreach(var line in File.ReadAllLines("Provas/Elenco/bin/pedido.txt")){
            int k=line.IndexOf('=');if(k<=0)continue;
            SessionState.SetString(ArgKey+line.Substring(0,k).Trim(),line.Substring(k+1).Trim());
        }
        File.WriteAllText("Provas/Elenco/bin/pedido.estado","a correr "+Arg("label"));
        Begin();
    }
    static void Finish(int code,string text){
        File.WriteAllText("Provas/Elenco/bin/pedido.estado",(code==0?"ok ":"erro ")+text);
        if(Application.isBatchMode)EditorApplication.Exit(code);
        else EditorApplication.ExitPlaymode();
    }
    public static void Run(){
        if(!Application.isBatchMode) throw new InvalidOperationException();
        Begin();
    }
    static void Begin(){
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Arena.unity",OpenSceneMode.Single);
        if(HasArg("prepare"))
            foreach(string id in Arg("prepare").Split(',')){ ElencoSleeves.Prepare(id); ElencoForms.Bake(id); }
        if(HasArg("soles"))
            foreach(string id in Arg("soles").Split(','))ElencoForms.Bake(id,true);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Attach(){
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Key,false))return;
            SessionState.SetBool(Key,false);
            Start();
        };
    }
    static async void Start(){
        try{
            Time.captureFramerate=60;
            await Awaitable.NextFrameAsync();
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            string label=Arg("label"),pass=Arg("pass");
            if(!System.Text.RegularExpressions.Regex.IsMatch(label,"^[a-zA-Z0-9_]+$"))throw new ArgumentException(label);
            bool metrics = pass == "medir";
            bool paired = pass == "paired30" || metrics;
            if (paired || pass=="mao") { W = 640; H = 360; }
            // Afinação dos braços da 1.ª pessoa sem recompilar (ensaios): Provas/Elenco/bin/afinar.txt
            if (File.Exists("Provas/Elenco/bin/afinar.txt")) FpHands.Apply(File.ReadAllText("Provas/Elenco/bin/afinar.txt"));
            string path="Provas/Elenco/"+label;
            string slides = "Provas/Elenco/" + label.Replace("30", "Slide30");
            if (paired && (slides == path || Directory.Exists(slides))) throw new IOException("Revisão de deslize já existente");
            if(Directory.Exists(path))throw new IOException("Pasta existente. Guardar como outra revisão.");
            Directory.CreateDirectory(path);
            var roster=BrawlerRegistry.All;
            var ids=new[]{"gunslinger","artillery","trapper","sprayer","shotgunner","sniper"};
            if(!roster.Select(b=>b.brawlerId).SequenceEqual(ids))throw new Exception("Registo alterado");
            Debug.Log($"ELENCO PlayMode={Application.isPlaying} Scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} {pass} {label} {SystemInfo.graphicsDeviceName}");
            File.WriteAllLines(path+"/elenco.txt",roster.Select((b,i)=>$"{i} {b.brawlerId} {b.displayName} {b.thirdPerson.rig} {b.firstPerson.rig}"));
            foreach(string id in Arg("actors").Split(',')){
                var b=BrawlerRegistry.FindById(id);
                if(!b)throw new Exception(id);
                Debug.Log("ELENCO start "+id);
                await Record(b,path+"/"+id,pass);
                await Awaitable.NextFrameAsync();
                if (paired)
                {
                    await Record(b, slides + "/" + id, metrics?"medirSlide":"deslize");
                    await Awaitable.NextFrameAsync();
                    if (id=="artillery") await Record(b,path+"/duplo","rapid");
                    await Awaitable.NextFrameAsync();
                }
                Debug.Log("ELENCO done "+id);
            }
            File.WriteAllText(path+"/ok.txt","Arena Play Mode "+pass+" "+Arg("actors"));
            Finish(0,label);
        }catch(Exception e){Debug.LogException(e);Finish(3,e.Message);}
    }
    static string V(Vector3 p)=>p.x.ToString("F5")+","+p.y.ToString("F5")+","+p.z.ToString("F5");
    static string Q(Quaternion p)=>p.x.ToString("F6")+","+p.y.ToString("F6")+","+p.z.ToString("F6")+","+p.w.ToString("F6");
    static void Inventory(string path,Transform root,Transform view,Animator anim){
        using var f=new StreamWriter(path+"/modelo.txt");
        f.WriteLine("Avatar " + AssetDatabase.GetAssetPath(anim.avatar) + " | controlador " + AssetDatabase.GetAssetPath(anim.runtimeAnimatorController));
        f.WriteLine($"{anim.avatar.name} humano={anim.isHuman} válido={anim.avatar.isValid} escala={V(anim.transform.lossyScale)}");
        for(int i=0;i<anim.layerCount;i++)f.WriteLine($"camada {i} {anim.GetLayerName(i)} w={anim.GetLayerWeight(i)}");
        foreach(var c in anim.runtimeAnimatorController.animationClips.Distinct())f.WriteLine($"clip {c.name} {c.length:F3}s {AssetDatabase.GetAssetPath(c)}");
        foreach(var t in new[]{root,view}){
            f.WriteLine(t.name);
            foreach(var rr in t.GetComponentsInChildren<Renderer>(true)){
                var mesh=rr is SkinnedMeshRenderer sm?sm.sharedMesh:rr.GetComponent<MeshFilter>()?.sharedMesh;
                if(!mesh) continue;
                f.WriteLine($"{rr.name}/{mesh.name} {(rr.enabled&&rr.gameObject.activeInHierarchy?"visível":"oculto")} {mesh.vertexCount}v centro={V(t.InverseTransformPoint(rr.bounds.center))} tamanho={V(rr.bounds.size)} material={rr.sharedMaterial?.name}");
            }
        }
    }
    static Transform Floor(Transform stage){
        Transform Patch(string name,PrimitiveType type,Vector3 where,Vector3 size,Color color){
            var go=GameObject.CreatePrimitive(type);
            go.name=name;go.layer=StageLayer;
            go.transform.SetParent(stage,false);
            go.transform.localPosition=where;
            go.transform.localScale=size;
            Obj.DestroyImmediate(go.GetComponent<Collider>());
            var mr=go.GetComponent<Renderer>();
            var mat=new Material(Shader.Find("Unlit/Color")){color=color};
            mr.sharedMaterial=mat;
            mr.shadowCastingMode=ShadowCastingMode.Off;
            return go.transform;
        }
        Patch("Chão",PrimitiveType.Cube,new Vector3(0,-.017f,10),new Vector3(50,.03f,70),new Color(.215f,.265f,.325f));
        for(int i=-7;i<24;i++) Patch("Marca",PrimitiveType.Cube,new Vector3(0,-.003f,i*2),new Vector3(35,.004f,.017f),new Color(.26f,.32f,.38f));
        for(int i=-2;i<3;i++)if(i!=0)Patch("Eixo",PrimitiveType.Cube,new Vector3(i*1.6f,-.002f,10),new Vector3(.012f,.004f,70),new Color(.26f,.32f,.38f));
        return Patch("Contacto",PrimitiveType.Cylinder,new Vector3(0,.002f,0),new Vector3(.88f,.001f,.64f),new Color(.13f,.17f,.23f));
    }
    static async Awaitable Record(BrawlerDefinition b,string path,string pass){
        Directory.CreateDirectory(path);
        var stage=new GameObject("Elenco | fundo de prova").transform;
        stage.position=new Vector3(0,-17,0);
        var actor=new GameObject("Modelo "+b.displayName).transform;
        actor.SetParent(stage,false);
        var rig=CharacterRig.Build(b,actor,ShadowCastingMode.Off,StageLayer);
        var root=rig.Root;
        var anim=root.GetComponentInChildren<Animator>();
        if(!anim||!anim.isHuman||!anim.avatar.isValid)throw new Exception("Modelo inválido "+b.brawlerId);
        Transform Bone(B n)=>anim.GetBoneTransform(n);
        anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var socketL=root.Find("WeaponL");var socketR=root.Find("WeaponR");
        var contact=Floor(stage);
        var player=Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab"));
        var vis=player.GetComponent<PlayerVisuals>();
        typeof(PlayerVisuals).GetMethod("CreateCameras",NP).Invoke(vis,null);
        var cam=Field<Camera>(vis,"m_Camera");
        var overlay=Field<Camera>(vis,"m_ViewCamera");
        cam.enabled=overlay.enabled=false;
        cam.cullingMask&=~(1<<StageLayer);
        var al=cam.GetComponent<AudioListener>();if(al)al.enabled=false;
        foreach(var r in player.GetComponentsInChildren<Renderer>())r.enabled=false;
        var rt=new RenderTexture(W,H,24);
        var target=new RenderTexture(W,H,24){antiAliasing=2};
        var tex=new Texture2D(W,H,TextureFormat.RGB24,false);
        cam.targetTexture=overlay.targetTexture=rt;
        int layer=LayerMask.NameToLayer(PlayerVisuals.ViewModelLayerName);
        var view=ViewModelRig.Build(b,cam.transform,layer);
        var armR=Field<Transform>(view,"m_ArmR");var armL=Field<Transform>(view,"m_ArmL");
        var left=Field<Transform>(view,"m_HandL");var right=Field<Transform>(view,"m_HandR");
        var fpL=Field<Transform>(view,"m_GunL");var fpR=Field<Transform>(view,"m_GunR");
        var check=new GameObject("Câmara de prova").AddComponent<Camera>();
        check.enabled=false;check.orthographic=true;check.nearClipPlane=.04f;check.farClipPlane=15f;
        check.targetTexture=target;check.clearFlags=CameraClearFlags.SolidColor;
        check.backgroundColor=new Color(.145f,.19f,.25f);
        void Save(string key,int i,RenderTexture source){
            var old=RenderTexture.active;RenderTexture.active=source;
            tex.ReadPixels(new Rect(0,0,W,H),0,0,false);
            tex.Apply(false);
            RenderTexture.active=old;
            File.WriteAllBytes($"{path}/{key}{i}.jpg",tex.EncodeToJPG(96));
        }
        void Shot(string key,int i,Vector3 center,Vector3 dir,float size,bool fp=false){
            check.cullingMask=fp?overlay.cullingMask:1<<StageLayer;
            check.orthographicSize=size;
            check.transform.position=center+dir.normalized*3.5f;
            check.transform.LookAt(center);
            bool fog=RenderSettings.fog; RenderSettings.fog=false;
            try{check.Render();}finally{RenderSettings.fog=fog;}
            Save(key,i,target);
        }
        var visibleSkin=root.Find("Model").GetComponentInChildren<SkinnedMeshRenderer>();
        var baked=new Mesh();
        var points=new List<Vector3>();
        using var localHeights=new StreamWriter(path+"/apoios.csv");
        localHeights.WriteLine("frame,peE,peD,maoE,maoD");
        using var heights=new StreamWriter(path+"/chao.csv");
        heights.WriteLine("frame,min,max,osso,x,z");
        var bodyBones=visibleSkin.bones; 
        Mesh heightsMesh=null; BoneWeight[] weights=null;
        var heldL=Field<WeaponModel>(rig,"m_WeaponL");var heldR=Field<WeaponModel>(rig,"m_WeaponR");
        var fpObjL=Field<WeaponModel>(view,"m_WeaponL");var fpObjR=Field<WeaponModel>(view,"m_WeaponR");
        var thirdR=root.Find("PoseVisual/HandR");var thirdL=root.Find("PoseVisual/HandL");
        if(b.brawlerId=="sprayer"){
            thirdR=socketR.Find("HandR");thirdL=socketL.Find("HandL");
        }
        using var grips=new StreamWriter(path+"/dedos.csv");
        grips.WriteLine("frame,pesoD,pesoE,objD,objE,vistaD,vistaE,fpObjD,fpObjE");
        using var log=new StreamWriter(path+"/movimento.csv");
        using var joints=new StreamWriter(path+"/pose.csv");
        log.WriteLine("frame,estado,velocidade,clip,peso,transicao,camada2,altura,escala,peE,peD,maoE,maoD,ombro,cabeca,aderecoE,aderecoD,retorno,fp");
        joints.WriteLine("frame,name,x,y,z,qx,qy,qz,qw,s");
        void Joint(int i,string name,Transform t,Transform reference){
            if(t)joints.WriteLine($"{i},{name},{V(reference.InverseTransformPoint(t.position))},{Q(Quaternion.Inverse(reference.rotation)*t.rotation)},{t.lossyScale.x:F6}");
        }
        var files=anim.runtimeAnimatorController.animationClips.Distinct().ToDictionary(c=>c,c=>Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(c)));
        string Clip(int layerIndex,out float w){
            var clip=anim.GetCurrentAnimatorClipInfo(layerIndex).OrderByDescending(c=>c.weight).FirstOrDefault();
            w=clip.weight;
            return clip.clip?files[clip.clip]:"-";
        }
        int reload=Attack+Mathf.RoundToInt(b.primary.reloadTimePerCharge*60);
        File.WriteAllText(path+"/tempos.txt",$"reposição={reload} frames; gesto={b.animations.reloadDuration:F2}s; modo={b.super.IsMode}; fps=60");
        float z=0;
        bool hidden=false;
        bool ekko=b.brawlerId=="gunslinger",lince=b.brawlerId=="sniper",lupus=b.brawlerId=="artillery";
        player.transform.position=new Vector3(-24,0,-9);
        void ShotEvent(int index){rig.OnShot(index);view.OnShot(index);}
        void Trigger(bool special){
            rig.OnAttack(special,special?b.animations.superDuration:b.animations.attackDuration);
            view.OnAttack(special);
            ShotEvent(0);
            if(special&&!b.super.IsMode)CameraShake.Add(.3f);
            if(b.brawlerId=="shotgunner")CameraShake.Add(special ? .35f : .2f);
        }
        if(pass=="deslize" || pass=="medirSlide"){
            // Deslize: corrida em sprint, entrada, deslize (0,85 s como no PlayerMotor), saída e corrida.
            var slide=rig.Slide;
            if(slide==null)throw new Exception("Sem pose de deslize "+b.brawlerId);
            const int SlideIn=60,SlideLen=51;
            int end=SlideIn+SlideLen;
            float camDrop=0,roll=0;
            using var slideLog=new StreamWriter(path+"/deslize.csv");
            slideLog.WriteLine("frame,estado,peso,velocidade,ancaY,peE,peD,minimo,osso");
            for(int i=-30;i<200;i++){
                bool on=i>=SlideIn&&i<end;
                float speed=i<SlideIn?b.movement.sprintSpeed:on?Mathf.Lerp(b.movement.sprintSpeed*1.45f,b.movement.walkSpeed*.55f,Mathf.Pow((i-SlideIn)/(float)SlideLen,1.6f)):i<160?b.movement.walkSpeed:0;
                z+=speed*Dt;
                actor.localPosition=new Vector3(0,0,z);
                contact.localPosition=new Vector3(0,.002f,z);
                slide.sliding=on;
                camDrop=Mathf.MoveTowards(camDrop,on?1:0,Dt*(on?9f:5f));
                roll=Mathf.MoveTowards(roll,on?1:0,Dt*6f);
                player.transform.position=new Vector3(-24,-.8f*Mathf.SmoothStep(0,1,camDrop),z-9);
                rig.Tick(Dt,new RigFrame{grounded=true,worldVelocity=Vector3.forward*speed,pitch=0});
                view.Tick(Dt,new ViewFrame{speed=speed,grounded=true,sprinting=i<SlideIn,sliding=on});
                cam.transform.localRotation=Quaternion.Euler(0,0,-4f*roll);
                cam.fieldOfView=Mathf.Lerp(cam.fieldOfView,on?98f:i<SlideIn?90f:85f,1-Mathf.Exp(-8*Dt));overlay.fieldOfView=PlayerVisuals.ViewModelFov(cam.fieldOfView);
                int before=Time.frameCount;
                await Awaitable.NextFrameAsync();
                if(Time.frameCount!=before+1)throw new Exception("Passo perdido "+i);
                if(i<0)continue;
                visibleSkin.BakeMesh(baked,true);baked.GetVertices(points);
                if(visibleSkin.sharedMesh!=heightsMesh){heightsMesh=visibleSkin.sharedMesh;weights=heightsMesh.isReadable?heightsMesh.boneWeights:null;}
                float lo=99;int low=0;
                for(int j=0;j<points.Count;j++){
                    var wp=visibleSkin.transform.TransformPoint(points[j]);
                    if(wp.y<lo){lo=wp.y;low=j;}
                }
                if(i==0 && points.Count<100)throw new InvalidOperationException("Malha incompleta "+b.brawlerId);
                var joint=weights!=null&&low<weights.Length?bodyBones[weights[low].boneIndex0].name:"?";
                string st=i<SlideIn?"Sprint":on?(i<SlideIn+8?"Entrada":"Deslize"):i<end+15?"Saida":i<160?"Corrida":"Repouso";
                float Yb(B bone)=>Bone(bone).position.y-actor.position.y;
                slideLog.WriteLine($"{i},{st},{slide.Weight:F3},{speed:F2},{Yb(B.Hips):F4},{Yb(B.LeftFoot):F4},{Yb(B.RightFoot):F4},{lo-root.position.y:F4},{joint}");
                for(int n=0;n<(int)B.LastBone;n++) Joint(i,((B)n).ToString(),Bone((B)n),root);
                if(pass=="medirSlide" || i%2!=0)continue;
                Shot("lado",i,root.position+new Vector3(0,.70f,.1f),new Vector3(1,.07f,.02f),1.14f);
                Shot("body",i,root.position+new Vector3(0,.72f,.07f),new Vector3(.69f,.18f,1f),1.18f);
                cam.Render();overlay.Render();Save("eye",i,rt);
            }
            slide.sliding=false;
            log.Flush();joints.Flush();heights.Flush();Obj.Destroy(baked);
            check.targetTexture=null;cam.targetTexture=null;overlay.targetTexture=null;
            rig.Destroy();view.Destroy();
            Obj.Destroy(check.gameObject);Obj.Destroy(stage.gameObject);Obj.Destroy(player);
            rt.Release();target.Release();Obj.Destroy(rt);Obj.Destroy(target);Obj.Destroy(tex);
            return;
        }
        for(int i=-45;i<(pass=="rapid"?443:1080);i++){
            bool air=i>=240&&i<282,sprint=i>=180&&i<240,dead=i>=Defeat&&i<Return;
            float speed=i<60?0:i<120?2.2f:i<180?b.movement.walkSpeed:i<240?b.movement.sprintSpeed:i<282?b.movement.walkSpeed:i<306?2.2f:i<985?0:i<1030?2.2f:b.movement.walkSpeed;
            float u=(i-240)/42f;
            float height=air?4*b.movement.jumpHeight*u*(1-u):0;
            z+=speed*Dt;
            actor.localPosition=new Vector3(0,height,z);
            contact.localPosition=new Vector3(0,.002f,z);
            contact.localScale=new Vector3(.88f,.001f,.64f)*(1-height*.31f);
            player.transform.position=new Vector3(-24,height,z-9);
            float pitch=i>110&&i<310?7f*Mathf.Sin((i-110)*Mathf.PI*.01f):0f;
            if(i==Attack || (pass=="rapid" && lupus && i==373))Trigger(false);
            if(ekko&&i>Attack&&(i==344||i==347||i==351||i==354))ShotEvent(i==344||i==351?1:0);
            if(i==reload)view.OnChargeReloaded();
            if(lupus&&i==475)Trigger(false);
            if(lupus&&i==475+reload-Attack)view.OnChargeReloaded();
            if(i==Mode&&b.super.IsMode){rig.SetSuperMode(true);view.SetSuperMode(true);}
            if(i==Super)Trigger(true);
            if(b.brawlerId=="sprayer"&&i==Super+7)ShotEvent(1);
            if(ekko&&i>Super&&i<730){
                int k=(i-Super)%18;
                if(k==0)Trigger(true);else if(k==4||k==8||k==13)ShotEvent(k==8?2:k==4?1:3);
            }
            if((ekko&&i==742)||(lince&&i==582)){rig.SetSuperMode(false);view.SetSuperMode(false);}
            if(i==Hurt){rig.OnHurt();CameraShake.Add(.30f);}
            if(i==Defeat){rig.SetDead(true,false);view.SetVisible(false);}
            if(dead&&!hidden&&rig.IsDeadAnimDone){rig.SetVisible(false);hidden=true;}
            if(i==Return){rig.SetDead(false,false);rig.SetVisible(true);view.SetVisible(true);hidden=false;}
            rig.Tick(Dt,new RigFrame{grounded=!air,worldVelocity=Vector3.forward*speed,pitch=pitch,superReady=i>=520&&i<Mode});
            view.Tick(Dt,new ViewFrame{speed=speed,grounded=!air,sprinting=sprint,superReady=i>=520&&i<Mode});
            cam.transform.localRotation=Quaternion.Euler(CameraShake.Sample(Dt));
            cam.fieldOfView=Mathf.Lerp(cam.fieldOfView,sprint?90f:85f,1-Mathf.Exp(-8*Dt));overlay.fieldOfView=PlayerVisuals.ViewModelFov(cam.fieldOfView);
            int before=Time.frameCount;
            await Awaitable.NextFrameAsync();
            if(Time.frameCount!=before+1)throw new Exception("Passo perdido "+i);
            if(i<0)continue;
            if(i==0)Inventory(path,root,view.Root,anim);
            if(i%180==0)Debug.Log($"ELENCO {b.brawlerId} {i}");
            string cue=i<60?"Idle":i<120?"Walk":i<180?"Run":i<240?"Sprint":i<282?"Jump":i<310?"Land":i<Attack?"Idle":i<reload-Mathf.RoundToInt(b.animations.reloadDuration*60)?"Attack":i<reload+40?"Reload":i<Mode?"Idle":i<770?"Super":i<Hurt?"Idle":i<830?"Hurt":i<Defeat?"Idle":i<Return?"Dead":"Respawn";
            var c=Clip(0,out var weight);
            string layer2=anim.layerCount>1?Clip(1,out _):"-";
            float Y(B bone)=>Bone(bone).position.y-actor.position.y;
            var shoulders=Bone(B.RightUpperArm).position-Bone(B.LeftUpperArm).position;
            log.WriteLine($"{i},{cue},{speed:F3},{c},{weight:F3},{anim.IsInTransition(0)},{layer2},{height:F3},{root.localScale.x:F4},{Y(B.LeftFoot):F4},{Y(B.RightFoot):F4},{Y(B.LeftHand):F4},{Y(B.RightHand):F4},{Mathf.Atan2(shoulders.z,shoulders.x)*Mathf.Rad2Deg:F2},{Y(B.Head):F4},{socketL&&socketL.gameObject.activeInHierarchy},{socketR&&socketR.gameObject.activeInHierarchy},{!hidden},{view.Root.gameObject.activeSelf}");
            bool detail=Detail.Contains(i)||(lupus&&(i==352||i==356||i==364||i==372||i==380||i==384||i==490||i==500));
            float Morph(Transform t)
            {
                if(!t||!t.gameObject.activeInHierarchy)return -1;
                var sk=t.GetComponent<SkinnedMeshRenderer>();
                return sk&&sk.sharedMesh&&sk.sharedMesh.blendShapeCount>0?sk.GetBlendShapeWeight(0):0;
            }
            bool Has(WeaponModel w)=>(w?.arrows?w.arrows:w?.root)?.gameObject.activeInHierarchy==true;
            grips.WriteLine($"{i},{Morph(thirdR):F1},{Morph(thirdL):F1},{Has(heldR)},{Has(heldL)},{Morph(right):F1},{Morph(left):F1},{Has(fpObjR)},{Has(fpObjL)}");
            bool take=(pass=="full"&&i%4==0)||Sample.Contains(i)||detail||i==reload||i==reload+15||i==475||i==490||i==990;
            if((pass=="fall"||pass=="full")&&i>=850&&i<955)take=true;
            if(pass=="perfil"&&i>=820&&i<960)take=true;
            if(pass=="rapid") take=i>=322 && i<442 && i%2==0;
            if(pass=="paired30") take=i%2==0 || dead;
            if(pass=="medir")take=true;
            if(pass=="mao")take=Array.IndexOf(MaoFrames,i)>=0||i==reload-20||i==reload+8;
            if(!take)continue;
            if(pass=="mao"){
                // Só a 1.ª pessoa: câmara do jogador, de lado e do lado oposto.
                if(dead||!view.Root.gameObject.activeInHierarchy)continue;
                cam.Render();overlay.Render();Save("eye",i,rt);
                var m=left&&right?(left.position+right.position)*.5f:cam.transform.TransformPoint(new Vector3(0,-.16f,.36f));
                float hf=left&&right?Mathf.Max(.26f,Vector3.Distance(left.position,right.position)*.4f+.16f):.37f;
                Shot("side",i,m+cam.transform.forward*.03f,cam.transform.TransformDirection(new Vector3(.89f,.16f,.91f)),hf,true);
                Shot("rev",i,m,cam.transform.TransformDirection(new Vector3(-1,.2f,.38f)),hf,true);
                continue;
            }
            if(dead && !hidden)
            {
                // Na pista de controlo o marcador de apoio acompanha o corpo em queda.
                var hips=stage.InverseTransformPoint(Bone(B.Hips).position);
                var back=stage.InverseTransformPoint(Bone(B.Chest).position);
                float down=1-Mathf.SmoothStep(0,1,(hips.y-.15f)/.56f);
                contact.localPosition=new Vector3(hips.x,.002f,Mathf.Lerp(z,(hips.z+back.z)*.5f,down));
                contact.localScale=new Vector3(.88f+.03f*down,.001f,.64f+.61f*down);
            }
            contact.gameObject.SetActive(!hidden);
            if(!hidden){
                // TransformPoint incorpora a escala de 106x usada pelos FBX no rig.
                visibleSkin.BakeMesh(baked,true);
                baked.GetVertices(points);
                var fromSkin=Matrix4x4.TRS(root.position,actor.rotation,root.lossyScale).inverse*Matrix4x4.TRS(visibleSkin.transform.position,visibleSkin.transform.rotation,Vector3.one);
                if(visibleSkin.sharedMesh!=heightsMesh){heightsMesh=visibleSkin.sharedMesh;weights=heightsMesh.isReadable?heightsMesh.boneWeights:null;}
                float lo=99,hi=-99,worldLo=99,worldHi=-99;int low=0;Vector3 q=default,worldQ=default;
                for(int j=0;j<points.Count;j++){
                    var pt=fromSkin.MultiplyPoint3x4(points[j]);
                    if(pt.y<lo){lo=pt.y;low=j;q=pt;}
                    hi=Mathf.Max(pt.y,hi);
                    var wp=visibleSkin.transform.TransformPoint(points[j]);
                    if(wp.y<worldLo){worldLo=wp.y;worldQ=wp;}
                    worldHi=Mathf.Max(wp.y,worldHi);
                }
                if(i==0 && points.Count<100)throw new InvalidOperationException("Malha incompleta "+b.brawlerId);
                var joint=weights!=null&&low<weights.Length?bodyBones[weights[low].boneIndex0].name:"?";
                if(i==0)Debug.Log($"ELENCO escala {b.brawlerId} root={V(root.lossyScale)} skin={V(visibleSkin.transform.lossyScale)} boundsY={visibleSkin.bounds.size.y:F4} local={lo:F4}..{hi:F4} world={worldLo-root.position.y:F4}..{worldHi-root.position.y:F4}");
                heights.WriteLine($"{i},{worldLo-root.position.y:F4},{worldHi-root.position.y:F4},{joint},{worldQ.x-root.position.x:F4},{worldQ.z-root.position.z:F4}");
                // Prévia de perfil da queda: corpo inteiro, de lado, a cada 2 passos.
                if((pass=="perfil" || (pass=="paired30" && lince))&&i>=820&&i<960&&i%2==0)
                    Shot("perfil",i,new Vector3(root.position.x,root.position.y+.70f,root.position.z+.15f),new Vector3(1,.06f,.02f),1.14f);
                if(dead){
                    float LocalMinimum(B bone,float radius){
                        Vector3 pos=Bone(bone).position;
                        var bodyMat=Matrix4x4.TRS(visibleSkin.transform.position,visibleSkin.transform.rotation,Vector3.one);
                        float min=10,scale=root.lossyScale.y;
                        float radius2=radius*radius*scale*scale;
                        for(int t=0;t<points.Count;t++){
                            var vert=bodyMat.MultiplyPoint3x4(points[t]);
                            if((vert-pos).sqrMagnitude<=radius2)min=Mathf.Min(min,(vert.y-root.position.y)/scale);
                        }
                        return min;
                    }
                    localHeights.WriteLine($"{i},{LocalMinimum(B.LeftFoot,.268f):F4},{LocalMinimum(B.RightFoot,.268f):F4},{LocalMinimum(B.LeftHand,.192f):F4},{LocalMinimum(B.RightHand,.192f):F4}");
                    if(pass!="medir" && (i%4==0||i==850||i==855||i==895||i==953))
                        Shot("piso",i,root.position+new Vector3(0,.39f,-.33f),new Vector3(1,.047f,.048f),.74f);
                }
            }
            for(int n=0;n<(int)B.LastBone;n++) Joint(i,((B)n).ToString(),Bone((B)n),root);
            Joint(i,"skinL",root.Find("PoseVisual/HandL/Wrist"),root);Joint(i,"skinR",root.Find("PoseVisual/HandR/Wrist"),root);
            Joint(i,"socketL",socketL,root);Joint(i,"socketR",socketR,root);
            Joint(i,"fpL",fpL,cam.transform);Joint(i,"fpR",fpR,cam.transform);
            Joint(i,"foreL",armL,cam.transform);Joint(i,"foreR",armR,cam.transform);
            Joint(i,"handL",left,cam.transform);Joint(i,"handR",right,cam.transform);
            float fall=Mathf.SmoothStep(0,1,Mathf.Clamp01((i-Defeat)/55f))*Mathf.Clamp01((Return-i)/12f);
            var center=root.position+new Vector3(0,.94f-.5f*fall-.35f*height,.07f);
            float frameSize=1.18f+height*.41f;
            if(pass=="medir" || (pass=="paired30" && i%2!=0))continue;
            Shot("body",i,center,b.brawlerId=="trapper"?new Vector3(1.04f,.15f,1f):new Vector3(.69f,.18f,1f),frameSize);
            if(!dead){
                cam.Render();overlay.Render();Save("eye",i,rt);
                var lc=Bone(B.LeftHand).position;var rc=Bone(B.RightHand).position;
                var handCenter=(lc+rc)*.5f+root.forward*.055f;
                float size=Mathf.Max(.326f,Mathf.Abs(lc.y-rc.y)*.60f+.17f,Vector3.Distance(lc,rc)*.345f+.115f);
                var ang=b.brawlerId=="trapper"?new Vector3(.94f,.16f,.83f):new Vector3(.9f,-.1f,.98f);
                Shot("hands",i,handCenter,ang,size);
                Transform refL=left?left.Find("Wrist"):null,refR=right?right.Find("Wrist"):null;
                var mid=left&&right?(left.position+right.position)*.5f:cam.transform.TransformPoint(new Vector3(0,-.16f,.36f));
                if(refL && refR && b.brawlerId!="shotgunner")mid=(refL.position+refR.position)*.5f+cam.transform.forward*.085f;
                var dir=new Vector3(.89f,.16f,.91f);
                float half=left&&right?Mathf.Max(.26f,Vector3.Distance(left.position,right.position)*.4f+.16f):.37f;
                if(refL&&refR)half=Mathf.Max(half,.35f);
                Shot("side",i,mid+cam.transform.forward*.03f,cam.transform.TransformDirection(dir),half,true);
                if(detail){
                    Shot("profile",i,handCenter,new Vector3(1f,.15f,.045f),size);
                    Shot("above",i,handCenter,new Vector3(.1f,1f,.1f),size);
                    Shot("opp",i,handCenter,new Vector3(-1f,.10f,.5f),size);
                    Shot("rev",i,mid,cam.transform.TransformDirection(new Vector3(-1,.2f,.38f)),half,true);
                    Shot("alt",i,center,new Vector3(-.94f,.12f,-.68f),frameSize);
                }
            }
        }
        log.Flush();joints.Flush();heights.Flush();Obj.Destroy(baked);
        check.targetTexture=null;cam.targetTexture=null;overlay.targetTexture=null;
        rig.Destroy();view.Destroy();
        foreach(var r in stage.GetComponentsInChildren<Renderer>())if(r&&r.sharedMaterial&&!AssetDatabase.Contains(r.sharedMaterial)&&r.sharedMaterial.shader.name=="Unlit/Color")Obj.Destroy(r.sharedMaterial);
        Obj.Destroy(check.gameObject);Obj.Destroy(stage.gameObject);Obj.Destroy(player);
        rt.Release();target.Release();Obj.Destroy(rt);Obj.Destroy(target);Obj.Destroy(tex);
    }
}
