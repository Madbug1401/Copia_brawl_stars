using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using B = UnityEngine.HumanBodyBones;

public static class ElencoFit
{
    // Secções locais para ajustar exclusivamente as palmas e as mangas das personagens.
    public static void Measure()
    {
        if(!Application.isBatchMode || Application.isPlaying)throw new InvalidOperationException();
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var f = new StreamWriter("Provas/Elenco/Ajustes.txt");
        foreach(string id in new[]{"sniper","trapper","sprayer","artillery","gunslinger"}){
            var body=Resources.Load<GameObject>("Characters/"+id);
            var sk=body.GetComponentInChildren<SkinnedMeshRenderer>();
            var an=body.GetComponentInChildren<Animator>();
            var mesh=sk.sharedMesh;var b=mesh.bindposes;var bones=sk.bones;
            foreach(bool left in new[]{false,true}){
                var wrist=an.GetBoneTransform(left?B.LeftHand:B.RightHand);
                var elbow=an.GetBoneTransform(left?B.LeftLowerArm:B.RightLowerArm);
                var org=b[Array.IndexOf(bones,wrist)].inverse.MultiplyPoint3x4(Vector3.zero);
                var prev=b[Array.IndexOf(bones,elbow)].inverse.MultiplyPoint3x4(Vector3.zero);
                var dir=(org-prev).normalized;
                float s=sk.transform.TransformVector(dir).magnitude;
                f.Write(id+" "+(left?"L":"R")+" ");
                var ps=mesh.vertices.Select(p=>(p-org)*s).ToArray();
                foreach(float d in new[]{-.07f,-.04f,-.025f,-.013f,.00f,.04f,.08f}){
                    var rr=ps.Where(p=>Mathf.Abs(Vector3.Dot(p,dir)-d)<.015f).Select(p=>Vector3.ProjectOnPlane(p,dir).magnitude).Where(t=>t<.135f).OrderBy(t=>t).ToArray();
                    if(rr.Length!=0)f.Write($"{d:F3}({rr[rr.Length/2]:F3}/{rr[rr.Length*95/100]:F3}) ");
                }
                f.WriteLine();
            }
        }
        foreach(string style in new[]{"Sniper","Bow","DualSMG","Minigun","DualExplosives","DualSprayCans"}){
            var p=Resources.Load<GameObject>("Weapons/"+style);
            if(!p) continue;
            var points=new List<Vector3>();
            foreach(var flt in p.GetComponentsInChildren<MeshFilter>()){
                var m=p.transform.worldToLocalMatrix*flt.transform.localToWorldMatrix;
                points.AddRange(flt.sharedMesh.vertices.Select(v=>m.MultiplyPoint3x4(v)));
            }
            f.WriteLine(style);
            foreach(var t in p.GetComponentsInChildren<Transform>())if(t.name=="Support" || t.name=="Nock" || t.name=="Label")
                f.WriteLine(t.name+" "+p.transform.InverseTransformPoint(t.position).ToString("F4"));
            for(int j=-7;j<=7;j++){
                float d=.015f*j;
                var set=points.Where(v=>Mathf.Abs(v.y-d)<.008f&&Mathf.Abs(v.z)<.075f&&Mathf.Abs(v.x)<.09f).ToArray();
                if(set.Length>0)f.WriteLine($"y={d:F3}: {set.Min(v=>v.x):F3}/{set.Max(v=>v.x):F3} {set.Min(v=>v.z):F3}/{set.Max(v=>v.z):F3}");
            }
            if(style!="Sniper"&&style!="Minigun") continue;
            for(int j=7;j<23;j++){
                float d=.021f*j;
                var set=points.Where(v=>Mathf.Abs(v.z-d)<.011f&&v.y<.152f).ToArray();
                if(set.Length>0)f.WriteLine($"z={d:F3}: {set.Min(v=>v.x):F3}/{set.Max(v=>v.x):F3} {set.Min(v=>v.y):F3}/{set.Max(v=>v.y):F3}");
            }
        }
    }

    // Mapas de proximidade da palma no espaço da escultura, só no editor.
    public static void Thumb()
    {
        if(!Application.isBatchMode || Application.isPlaying)throw new InvalidOperationException();
        using var f=new StreamWriter("Provas/Elenco/Contacto-Lince.txt");
        var p=Resources.Load<GameObject>("Weapons/Sniper");
        int n=55;
        var distances=new float[n,n];
        foreach(var part in p.GetComponentsInChildren<MeshFilter>()){
            var mat=p.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
            var vs=part.sharedMesh.vertices.Select(v=>mat.MultiplyPoint3x4(v)*1000).ToArray();
            var tri=part.sharedMesh.triangles;
            for(int i=0;i<tri.Length;i+=3){
                var a=vs[tri[i]];var b=vs[tri[i+1]];var c=vs[tri[i+2]];
                float det=(b.y-a.y)*(c.z-a.z)-(b.z-a.z)*(c.y-a.y);
                if(Math.Abs(det)<.001f)continue;
                for(int j=0;j<n;j++){
                    float y=100-j*5;
                    if(y<Mathf.Min(a.y,b.y,c.y)||y>Mathf.Max(a.y,b.y,c.y))continue;
                    for(int k=0;k<n;k++){
                        float z=-150+k*5;
                        float u=((y-a.y)*(c.z-a.z)-(z-a.z)*(c.y-a.y))/det;
                        float v=((b.y-a.y)*(z-a.z)-(b.z-a.z)*(y-a.y))/det;
                        if(u<0||v<0||u+v>1)continue;
                        float x=a.x+u*(b.x-a.x)+v*(c.x-a.x);
                        distances[j,k]=Mathf.Max(distances[j,k],-x);
                    }
                }
            }
        }
        for(int j=0;j<n;j+=2){
            string s=(100-j*5).ToString().PadLeft(4)+" ";
            for(int k=0;k<n;k+=2)s+=distances[j,k]>0?Mathf.RoundToInt(distances[j,k]).ToString().PadLeft(3):"  .";
            f.WriteLine(s);
        }
    }
}

