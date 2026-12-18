using UnityEditor;
using UnityEngine;
using System;
using System.Linq;
using System.Collections.Generic;
using B = UnityEngine.HumanBodyBones;

public static class LinceArmAsset
{
    const string Folder = "Assets/_Game/Characters/Lince/Resources/Characters/";
    // Só geometria do fato em terceira pessoa. Mantém a pele, UV, normais e material.
    [MenuItem("FPS-LAN/Elenco/Extrair mangas do Lince")]
    public static void Bake()
    {
        var src = AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"sniper_Sleeves.asset");
        var body = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"sniper.prefab"));
        try
        {
            var a=body.GetComponentInChildren<Animator>();
            var skin=body.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones=skin.bones;
            if(src.bindposeCount!=bones.Length)throw new Exception("Esqueleto incompatível");
            var arms=new[]{B.LeftUpperArm,B.RightUpperArm}.Select(a.GetBoneTransform).ToArray();
            var bw=src.boneWeights;
            var keep=bones.Select(b=>b && arms.Any(t=>b==t||b.IsChildOf(t))).ToArray();
            var tri=src.triangles;
            var ids=new List<int>();
            for(int i=0;i<tri.Length;i+=3)
            {
                if(!keep[bw[tri[i]].boneIndex0] || !keep[bw[tri[i+1]].boneIndex0] || !keep[bw[tri[i+2]].boneIndex0])continue;
                ids.Add(tri[i]);ids.Add(tri[i+1]);ids.Add(tri[i+2]);
            }
            var use=ids.Distinct().ToArray();
            var map=new int[src.vertexCount];
            for(int i=0;i<use.Length;i++)map[use[i]]=i;
            var pos=src.vertices;var norm=src.normals;var uv=src.uv;var tang=src.tangents;
            if(use.Length<100 || use.Length>=src.vertexCount)throw new Exception("Recorte inválido");
            var mesh=new Mesh{name="sniper_FPSuit"};
            // Prolonga apenas a zona proximal da manga para além da margem
            // da câmara. O punho e as dobras junto à mão ficam intactos.
            var bind=src.bindposes;
            Vector3 Joint(B joint)=>bind[Array.IndexOf(bones,a.GetBoneTransform(joint))].inverse.MultiplyPoint3x4(Vector3.zero);
            var wrists=new[]{Joint(B.LeftHand),Joint(B.RightHand)};
            var axes=new[]{Joint(B.LeftLowerArm)-wrists[0],Joint(B.RightLowerArm)-wrists[1]};
            mesh.vertices=use.Select(i=>{
                var bone=bones[bw[i].boneIndex0];
                int side=bone==arms[0]||bone.IsChildOf(arms[0])?0:1;
                var axis=axes[side];
                float u=Vector3.Dot(pos[i]-wrists[side],axis)/axis.sqrMagnitude;
                return pos[i]+axis*(.82f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.36f,1.22f,u)));
            }).ToArray();
            mesh.normals=use.Select(i=>norm[i]).ToArray();
            mesh.uv=use.Select(i=>uv[i]).ToArray();
            if(tang.Length==pos.Length)mesh.tangents=use.Select(i=>tang[i]).ToArray();
            mesh.bindposes=src.bindposes;
            mesh.boneWeights=use.Select(i=>{
                var b=bw[i];
                // No corte do ombro nenhum peso pode puxar vértices para o peito.
                if(!keep[b.boneIndex1])b.boneIndex1=b.boneIndex0;
                if(!keep[b.boneIndex2])b.boneIndex2=b.boneIndex0;
                if(!keep[b.boneIndex3])b.boneIndex3=b.boneIndex0;
                return b;
            }).ToArray();
            mesh.triangles=ids.Select(i=>map[i]).ToArray();
            var path=Folder+mesh.name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);}
            else AssetDatabase.CreateAsset(mesh,path);
            AssetDatabase.SaveAssets();
            Debug.Log($"LINCE mangas {use.Length} vertices, {ids.Count/3} triangulos de {src.name}");
        }
        finally {UnityEngine.Object.DestroyImmediate(body);}
    }
    public static void Review(){Bake();ElencoReview.Run();}
}