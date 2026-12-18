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

public static class RiotHandsCheck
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
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RiotHandsProbe",false)) return;
            SessionState.SetBool("RiotHandsProbe",false);
            try { Measure(); EditorApplication.Exit(0); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
        };
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool("RiotHandsProbe",true);
        EditorApplication.EnterPlaymode();
    }
    static void Measure()
    {
        Debug.Log("PROBE PlayMode="+Application.isPlaying);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string label = Environment.GetCommandLineArgs().Last();
        if (!label.All(char.IsLetterOrDigit)) throw new ArgumentException(label);
        path = "Provas/Pega/"+label;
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
        var rig = CharacterRig.Build(b,new GameObject("Parent").transform,ShadowCastingMode.Off,0);
        root=rig.Root;
        a=root.GetComponentInChildren<Animator>();
        socket=root.Find("WeaponR");
        a.Rebind(); a.Update(0);
        using var csv = new StreamWriter(path+"/pose.csv");
        csv.WriteLine("frame,bone,x,y,z,qx,qy,qz,qw");
        foreach (float speed in new[]{6.7f,9.7f})
        {
            var input = new RigFrame{grounded=true,worldVelocity=Vector3.forward*speed};
            for(int i=0;i<80;i++){rig.Tick(1f/60,input);a.Update(1f/60);}
            a.SetFloat("Speed",speed);
            var st=a.GetCurrentAnimatorStateInfo(0);
            foreach(var c in a.GetCurrentAnimatorClipInfo(0)) Debug.Log($"PROBE {speed} {AssetDatabase.GetAssetPath(c.clip)} {c.weight}");
            for(int j=0;j<24;j++){
                a.Play(st.fullPathHash,0,j/24f);
                a.Update(0);
                int f=j+(speed>8?24:0);
                for(int n=0;n<(int)B.LastBone;n++){
                    var t=Bone((B)n);
                    if(t==null)continue;
                    var p=Local(t.position);
                    var q=Quaternion.Inverse(socket.rotation)*t.rotation;
                    csv.WriteLine($"{f},{(B)n},{p.x:F6},{p.y:F6},{p.z:F6},{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6}");
                }
                if(f==0) {
                    var m=socket.GetComponentInChildren<MeshFilter>();
                    using var md=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(m.sharedMesh);
                    var vertices=new Unity.Collections.NativeArray<Vector3>(md[0].vertexCount,Unity.Collections.Allocator.Temp);
                    md[0].GetVertices(vertices);
                    using var geo=new StreamWriter(path+"/prop.csv");
                    foreach(var v in vertices){var p=Local(m.transform.TransformPoint(v));geo.WriteLine($"{p.x:F6},{p.y:F6},{p.z:F6}");}
                    using var triangles=new StreamWriter(path+"/tri.csv");
                    for(int k=0;k<md[0].subMeshCount;k++){
                        var indices=new Unity.Collections.NativeArray<int>(md[0].GetSubMesh(k).indexCount,Unity.Collections.Allocator.Temp);
                        md[0].GetIndices(indices,k);
                        for(int i=0;i<indices.Length;i+=3) triangles.WriteLine($"{indices[i]},{indices[i+1]},{indices[i+2]}");
                        indices.Dispose();
                    }
                    vertices.Dispose();
                }
                if(f>=24 && f%8!=0)continue;
                Shot(f);
            }
        }
        Obj.DestroyImmediate(root.parent.gameObject);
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
        if(f%4==0){
            using var geo=new StreamWriter(path+"/skin"+f+".csv");
            foreach(var v in baked.vertices){
                var p=Local(proxy.transform.TransformPoint(v));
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
        var target=socket.position+socket.forward*.21f;
        Capture("front",target,new Vector3(.05f,-.21f,1),.245f);
        Capture("side",target,new Vector3(1,-.17f,.18f),.245f);
        if(f%4==0) {
            Capture("left",socket.position+socket.forward*.4f,socket.rotation*new Vector3(-1,-.35f,.2f),.14f);
            Capture("right",socket.position,socket.rotation*new Vector3(1,-.35f,.12f),.14f);
            Capture("under",target,socket.rotation*new Vector3(.15f,-1,.05f),.235f);
        }
        if(f==0) {
            socket.gameObject.SetActive(false);
            Capture("hands",target,socket.rotation*new Vector3(1,-.15f,.12f),.235f);
            Capture("inside",target,socket.rotation*new Vector3(-1,.25f,.12f),.235f);
            socket.gameObject.SetActive(true);
        }
        skin.enabled=true;
        Obj.DestroyImmediate(proxy);
        Obj.DestroyImmediate(baked);
    }
}
