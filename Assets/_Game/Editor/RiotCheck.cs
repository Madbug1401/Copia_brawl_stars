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

public static class RiotCheck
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
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RiotProbe",false)) return;
            SessionState.SetBool("RiotProbe",false);
            try { Measure(); EditorApplication.Exit(0); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
        };
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool("RiotProbe",true);
        EditorApplication.EnterPlaymode();
    }
    static void Measure()
    {
        Debug.Log("PROBE PlayMode="+Application.isPlaying);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string label = Environment.GetCommandLineArgs().Last();
        if (!label.All(char.IsLetterOrDigit)) throw new ArgumentException(label);
        path = "Provas/"+label;
        Directory.CreateDirectory(path);
        cam = new GameObject("Review").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.16f,.21f,.28f);
        cam.orthographic = true;
        cam.orthographicSize = 1.16f;
        cam.targetTexture = new RenderTexture(432,512,24);
        var sun = new GameObject("Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(35,150,0);
        sun.intensity = 1.15f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        var b = AssetDatabase.LoadAssetAtPath<BrawlerDefinition>("Assets/_Game/Data/Brawlers/shotgunner/shotgunner.asset");
        foreach (bool baseline in new[]{true,false})
        {
        path = baseline ? "Provas/Original" : "Provas/"+label;
        Directory.CreateDirectory(path);
        foreach (bool ik in new[]{false,true})
        {
            var rig = CharacterRig.Build(b,new GameObject("Parent").transform,ShadowCastingMode.Off,0);
            root=rig.Root;
            a=root.GetComponentInChildren<Animator>();
            if (baseline) typeof(ModelWeaponHolder).GetField("riotRun",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(a.GetComponent<ModelWeaponHolder>(),false);
            if(!ik) Obj.DestroyImmediate(a.GetComponent<ModelWeaponHolder>());
            var socket = root.Find("WeaponR");
            var support = socket.GetComponentsInChildren<Transform>().First(t=>t.name=="Support");
            a.Rebind();
            a.Update(0);
            Debug.Log($"PROBE {Application.unityVersion} {a.avatar.name} {a.runtimeAnimatorController.name} {a.layerCount} layers, IK={ik}, {rig.Style}, support={socket.InverseTransformPoint(support.position)} scale={socket.lossyScale}");
            using (var csv = new StreamWriter(path+(ik?"/ik.csv":"/raw.csv")))
            {
                csv.WriteLine("speed,pitch,phase,chestYaw,shoulderYaw,shoulderRoll,shoulderY,armSwing,thigh,handRmm,handLmm,weaponX,weaponY,weaponZ,spineAngle,chestAngle,clavicleAngle");
                foreach(float speed in new[]{0f,2.2f,6.7f,9.7f})
                foreach(float pitch in speed>6 && ik ? new[]{0f,-45f,45f} : new[]{0f})
                {
                    var frame = new RigFrame{grounded=true,worldVelocity=Vector3.forward*speed,pitch=pitch};
                    for(int j=0;j<70;j++){rig.Tick(.0166667f,frame);a.Update(.0166667f);}
                    a.SetFloat("Speed",speed);
                    var st=a.GetCurrentAnimatorStateInfo(0);
                    foreach(var c in a.GetCurrentAnimatorClipInfo(0))
                        Debug.Log($"PROBE speed={speed} pitch={pitch} locomotion={st.IsName("Locomotion")} {AssetDatabase.GetAssetPath(c.clip)} {c.clip.name} {c.clip.length:F4}s weight={c.weight:F4} duration={st.length:F4}");
                    var spine0=Bone(B.Spine).localRotation;
                    var chest0=Bone(B.Chest).localRotation;
                    var shoulder0=Bone(B.RightShoulder).localRotation;
                    for(int j=0;j<24;j++)
                    {
                        a.Play(st.fullPathHash,0,j/24f);
                        a.Update(0);
                        var r=Bone(B.RightUpperArm).position;
                        var l=Bone(B.LeftUpperArm).position;
                        var d=r-l;
                        var wrist=Bone(B.RightHand).position;
                        var w=socket.position;
                        float er=Vector3.Distance(wrist,w)*1000;
                        float el=Vector3.Distance(Bone(B.LeftHand).position,support.position)*1000;
                        var arm=Bone(B.RightLowerArm).position-r;
                        var thigh=Bone(B.RightLowerLeg).position-Bone(B.RightUpperLeg).position;
                        csv.WriteLine($"{speed},{pitch},{j},{Angle(Bone(B.Chest).eulerAngles.y):F3},{Yaw(d):F3},{Mathf.Asin(d.normalized.y)*Mathf.Rad2Deg:F3},{r.y:F4},{arm.z:F4},{thigh.z:F4},{er:F3},{el:F3},{w.x:F4},{w.y:F4},{w.z:F4},{Quaternion.Angle(spine0,Bone(B.Spine).localRotation):F3},{Quaternion.Angle(chest0,Bone(B.Chest).localRotation):F3},{Quaternion.Angle(shoulder0,Bone(B.RightShoulder).localRotation):F3}");
                        if(speed==6.7f && pitch==0 && (ik || j==4)) {
                            if(!ik)socket.gameObject.SetActive(false);
                            Shot((ik?"a":"raw")+j, new Vector3(3.5f,1.65f,3.1f));
                            if(ik)Shot("b"+j,new Vector3(-4f,1.6f,1.5f));
                        }
                        else if(ik && j==4) Shot($"test{speed}_{pitch}",new Vector3(-4f,1.6f,1.5f));
                    }
                }
            }
            if (ik)
            {
                using var live = new StreamWriter(path+"/passadas.csv");
                live.WriteLine("frame,speed,phase,shoulderYaw,handRmm,handLmm");
                for(int j=0;j<240;j++)
                {
                    float target=j<120 ? 6.7f : 9.7f;
                    rig.Tick(1f/60,new RigFrame{grounded=true,worldVelocity=Vector3.forward*target});
                    a.Update(1f/60);
                    var d = Bone(B.RightUpperArm).position-Bone(B.LeftUpperArm).position;
                    float er=Vector3.Distance(Bone(B.RightHand).position,socket.position)*1000;
                    float el=Vector3.Distance(Bone(B.LeftHand).position,support.position)*1000;
                    live.WriteLine($"{j},{a.GetFloat("Speed"):F3},{a.GetCurrentAnimatorStateInfo(0).normalizedTime:F4},{Yaw(d):F3},{er:F3},{el:F3}");
                }
            }
            Obj.DestroyImmediate(root.parent.gameObject);
        }
        if (File.ReadLines(path+"/ik.csv").Skip(1).All(line=>line.Split(',')[11]=="0.0000"))
            throw new Exception("IK callback inactive");
        }
        Debug.Log("PROBE complete");
    }
    static void Shot(string name,Vector3 pos)
    {
        cam.transform.position=pos;
        cam.transform.LookAt(new Vector3(0,.92f,.1f));
        var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
        var baked=new Mesh();
        skin.BakeMesh(baked,true);
        baked.RecalculateBounds();
        var proxy=new GameObject("Pose");
        proxy.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);
        proxy.AddComponent<MeshFilter>().sharedMesh=baked;
        var mesh=proxy.AddComponent<MeshRenderer>();
        mesh.sharedMaterials=skin.sharedMaterials;
        if (name=="raw4" || name=="a4") Debug.Log($"POSE {name} {skin.transform.lossyScale:F4} skin={skin.bounds} proxy={mesh.bounds} local={baked.bounds} vertices={baked.vertexCount}");
        if(mesh.bounds.size.y<.1f) proxy.transform.localScale=skin.transform.lossyScale;
        else if(mesh.bounds.size.y>10f) proxy.transform.localScale=Vector3.one/skin.transform.lossyScale.x;
        skin.enabled=false;
        cam.Render();
        skin.enabled=true;
        Obj.DestroyImmediate(proxy);
        Obj.DestroyImmediate(baked);
        var tex=new Texture2D(432,512,TextureFormat.RGB24,false);
        RenderTexture.active=cam.targetTexture;
        tex.ReadPixels(new Rect(0,0,432,512),0,0);
        tex.Apply();
        RenderTexture.active=null;
        File.WriteAllBytes(path+"/"+name+".png",tex.EncodeToPNG());
        Obj.DestroyImmediate(tex);
    }
}
