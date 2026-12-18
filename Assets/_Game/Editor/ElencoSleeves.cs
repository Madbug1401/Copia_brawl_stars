using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using FPSLAN;
using Bone=UnityEngine.HumanBodyBones;

// Recorta só o fim das mangas na pose de referência. Os FBX, materiais, prefabs
// e esqueletos originais continuam disponíveis. O recorte é preparado em edição,
// pelo que a malha do jogo não precisa de ter Read/Write ligado.
public static class ElencoSleeves
{
    struct Vertex
    {
        public Vector3 point, normal;
        public Vector4 tangent;
        public Vector2 uv;
        public BoneWeight weights;
        public float distance;
    }
    sealed class Plane
    {
        readonly Vector3 origin, direction;
        readonly bool[] region;
        readonly float cut;
        public Plane(Animator animator, SkinnedMeshRenderer smr, bool left, float back)
        {
            var bones=smr.bones;
            var bind=smr.sharedMesh.bindposes;
            var forearm=animator.GetBoneTransform(left?Bone.LeftLowerArm:Bone.RightLowerArm);
            var wrist=animator.GetBoneTransform(left?Bone.LeftHand:Bone.RightHand);
            int upper=Array.IndexOf(bones,forearm), hand=Array.IndexOf(bones,wrist);
            if (upper<0 || hand<0) throw new Exception("Missing wrist "+left);
            region=bones.Select(t=>t!=null && (t==forearm || t.IsChildOf(forearm))).ToArray();
            origin=bind[hand].inverse.MultiplyPoint3x4(Vector3.zero);
            var a=bind[upper].inverse.MultiplyPoint3x4(Vector3.zero);
            direction=(origin-a).normalized;
            float scale=smr.transform.TransformVector(direction).magnitude;
            cut=-back/scale;
            Debug.Log($"ELENCO wrist L={left} length={(origin-a).magnitude*scale:F4} origin={origin:F3} scale={scale:F4}");
        }
        public float S(Vector3 point,BoneWeight bw)
        {
            float w=(region[bw.boneIndex0]?bw.weight0:0)+(region[bw.boneIndex1]?bw.weight1:0)
                +(region[bw.boneIndex2]?bw.weight2:0)+(region[bw.boneIndex3]?bw.weight3:0);
            return w>=.22f ? Vector3.Dot(point-origin,direction)-cut : -1;
        }
    }
    static BoneWeight Blend(BoneWeight a,BoneWeight b,float k)
    {
        var map=new Dictionary<int,float>();
        void Add(int i,float w){if(w>0)map[i]=map.TryGetValue(i,out float v)?v+w:w;}
        void Group(BoneWeight x,float w)
        {
            Add(x.boneIndex0,x.weight0*w);Add(x.boneIndex1,x.weight1*w);
            Add(x.boneIndex2,x.weight2*w);Add(x.boneIndex3,x.weight3*w);
        }
        Group(a,1-k);Group(b,k);
        var list=map.OrderByDescending(e=>e.Value).Take(4).ToArray();
        float sum=list.Sum(e=>e.Value);
        int Id(int j)=>j<list.Length?list[j].Key:0;
        float W(int j)=>j<list.Length?list[j].Value/sum:0;
        return new BoneWeight{boneIndex0=Id(0),boneIndex1=Id(1),boneIndex2=Id(2),boneIndex3=Id(3),weight0=W(0),weight1=W(1),weight2=W(2),weight3=W(3)};
    }
    static Mesh Trim(Animator a,SkinnedMeshRenderer smr,string id,float back)
    {
        var mesh=smr.sharedMesh;
        if(mesh.blendShapeCount!=0 || mesh.subMeshCount!=1 || mesh.colors32.Length!=0)throw new Exception("Verificar atributos de "+id);
        var left=new Plane(a,smr,true,back);var right=new Plane(a,smr,false,back);
        var points=mesh.vertices;var normal=mesh.normals;var uv=mesh.uv;var tangent=mesh.tangents;var weights=mesh.boneWeights;
        var tri=mesh.triangles;var items=new List<Vertex>();
        for(int i=0;i<points.Length;i++)
        {
            var d=Mathf.Max(left.S(points[i],weights[i]),right.S(points[i],weights[i]));
            items.Add(new Vertex{point=points[i],normal=normal[i],uv=uv[i],weights=weights[i],
                tangent=tangent.Length>0?tangent[i]:default,distance=d});
        }
        var cuts=new Dictionary<(int,int),int>();
        int Border(int i,int j)
        {
            var key=(Mathf.Min(i,j),Mathf.Max(i,j));
            if(cuts.TryGetValue(key,out int idx))return idx;
            var u=items[i];var v=items[j];float k=u.distance/(u.distance-v.distance);
            cuts.Add(key,items.Count);
            items.Add(new Vertex{point=Vector3.Lerp(u.point,v.point,k),normal=Vector3.Lerp(u.normal,v.normal,k).normalized,
                uv=Vector2.Lerp(u.uv,v.uv,k),tangent=Vector4.Lerp(u.tangent,v.tangent,k),weights=Blend(u.weights,v.weights,k)});
            return items.Count-1;
        }
        var res=new List<int>();
        var poly=new int[5];
        for(int i=0;i<tri.Length;i+=3)
        {
            int n=0;
            for(int k=0;k<3;k++)
            {
                int x=tri[i+k],y=tri[i+(k+1)%3];
                bool inside=items[x].distance<=0;
                if(inside)poly[n++]=x;
                if(inside!=(items[y].distance<=0))poly[n++]=Border(x,y);
            }
            for(int j=2;j<n;j++){res.Add(poly[0]);res.Add(poly[j-1]);res.Add(poly[j]);}
        }
        if(cuts.Count<8 || res.Count>=tri.Length || res.Count<tri.Length*.72f)throw new Exception("Corte fora da manga "+id);
        var used=res.Distinct().OrderBy(i=>i).ToArray();
        var table=new int[items.Count];
        for(int i=0;i<used.Length;i++)table[used[i]]=i;
        var verts=used.Select(i=>items[i]).ToArray();
        var output=new Mesh{name=id+"_Sleeves",indexFormat=mesh.indexFormat};
        output.vertices=verts.Select(v=>v.point).ToArray();output.normals=verts.Select(v=>v.normal).ToArray();
        output.uv=verts.Select(v=>v.uv).ToArray();
        if(tangent.Length>0)output.tangents=verts.Select(v=>v.tangent).ToArray();
        output.bindposes=mesh.bindposes;output.boneWeights=verts.Select(v=>v.weights).ToArray();
        output.triangles=res.Select(i=>table[i]).ToArray();output.bounds=mesh.bounds;
        Debug.Log($"ELENCO {id} vertices {points.Length} -> {verts.Length}, anel={cuts.Count}, tris {tri.Length/3} -> {res.Count/3}");
        return output;
    }
    public static void Prepare(string id)
    {
        if(Application.isPlaying || !Application.isBatchMode || id=="shotgunner")throw new InvalidOperationException();
        var prefab=Resources.Load<GameObject>("Characters/"+id);
        string src=AssetDatabase.GetAssetPath(prefab);
        if(!src.StartsWith("Assets/_Game/Characters/")||!src.EndsWith("/"+id+".prefab"))throw new Exception(src);
        string dest=src.Substring(0,src.Length-7)+"_Sleeves.asset";
        if(AssetDatabase.LoadMainAssetAtPath(dest))return;
        var instance=UnityEngine.Object.Instantiate(prefab);
        try
        {
            var anim=instance.GetComponentInChildren<Animator>();
            var skin=instance.GetComponentInChildren<SkinnedMeshRenderer>();
            var model=Trim(anim,skin,id,.013f);
            AssetDatabase.CreateAsset(model,dest);
            AssetDatabase.SaveAssets();
            if(!AssetDatabase.LoadAssetAtPath<Mesh>(dest))throw new Exception(dest);
        }
        finally{UnityEngine.Object.DestroyImmediate(instance);}
    }
}

