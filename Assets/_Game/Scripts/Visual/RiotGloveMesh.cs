using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace FPSLAN
{
    // Geometria exclusiva da vista de perto da Riot. As duas luvas seguem o IK
    // do prefab humanoide. Os perfis são medidas da malha do jogo em milímetros.
    internal sealed class RiotGloveMesh
    {
        readonly Transform glove;
        readonly Mesh mesh;
        readonly Vector3[] rest, carry, live;
        float lastBlend = -1f, lastLift;

        public RiotGloveMesh(Transform root, bool left)
        {
            glove = new GameObject(left ? "Riot_Glove_L" : "Riot_Glove_R").transform;
            glove.SetParent(root,false);
            glove.gameObject.layer = root.gameObject.layer;
            var builder = new Shape();
            if(left) builder.Left(); else builder.Right();
            mesh = builder.Bake();
            glove.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = glove.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Art.ToonVC;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if(left)
            {
                rest = mesh.vertices;
                live = new Vector3[rest.Length];
                carry = builder.Relaxed();
            }
        }

        public void SetPose(Vector3 origin, Quaternion rotation, float scale, float blend, float lift=0f)
        {
            glove.SetPositionAndRotation(origin, rotation);
            glove.localScale = Vector3.one * (scale/glove.parent.lossyScale.x);
            if(rest==null || (Mathf.Approximately(lastBlend,blend) && Mathf.Approximately(lastLift,lift))) return;
            lastLift=lift;
            lastBlend=blend;
            // As pontas acompanham o contorno da superfície durante a rotação do pulso.
            for(int i=0;i<rest.Length;i++)
            {
                var p=Vector3.Lerp(rest[i],carry[i],blend);
                if(p.x>0f && lift>0f)
                    p.x+=.0042f*lift*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.006f,.017f,p.y));
                live[i]=p;
            }
            mesh.vertices=live;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
        }

        public void Dispose() { if(mesh) Object.Destroy(mesh); }

        sealed class Shape
        {
            static readonly Color32 dark=new Color32(37,34,48,255), fabric=new Color32(59,55,72,255),
                leather=new Color32(81,76,94,255), guard=new Color32(101,99,116,255),
                edge=new Color32(152,148,159,255), skin=new Color32(168,91,75,255),
                light=new Color32(199,122,98,255), nail=new Color32(218,148,120,255);
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<int> indices=new List<int>();
            const int N=14;
            static Vector3 X=>Vector3.right;
            static Vector3 Y=>Vector3.up;
            static Vector3 Z=>Vector3.forward;
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            struct Ring
            {
                public Vector3 point;
                public float a,b;
                public Color32 color;
            }
            static Ring R(float x,float y,float z,float a,float b,Color32 c)
                =>new Ring{point=V(x,y,z),a=a,b=b,color=c};
            void Sweep(Vector3 span,params Ring[] path)
            {
                int first=vertices.Count;
                for(int k=0;k<path.Length;k++)
                {
                    var s=path[k];
                    var tangent=(path[Mathf.Min(k+1,path.Length-1)].point-path[Mathf.Max(k-1,0)].point).normalized;
                    var binormal=Vector3.Cross(tangent,span).normalized;
                    var axis=Vector3.Cross(binormal,tangent);
                    int start=vertices.Count;
                    for(int j=0;j<N;j++)
                    {
                        float a=j*(Mathf.PI*2/N);
                        vertices.Add((s.point+axis*(s.a*Mathf.Cos(a))+binormal*(s.b*Mathf.Sin(a)))*.001f);
                        colors.Add(s.color);
                        int p=start+j,q=start+(j+1)%N;
                        if(k>0){Tri(p-N,q-N,p);Tri(q-N,q,p);}
                    }
                }
                int end=vertices.Count-N;
                for(int j=1;j<N-1;j++){Tri(first,first+j+1,first+j);Tri(end,end+j,end+j+1);}
            }
            void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            public Mesh Bake()
            {
                var m=new Mesh{name="Riot_Glove"};
                m.SetVertices(vertices);m.SetColors(colors);m.SetTriangles(indices,0);
                m.RecalculateBounds();m.RecalculateNormals();
                return m;
            }
            public Vector3[] Relaxed()
            {
                var result=vertices.ToArray();
                for(int i=0;i<result.Length;i++)
                {
                    var p=result[i]*1000;
                    float curl=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-32,15,p.y));
                    p.x*=1-.32f*curl;
                    p.y-=curl*6;
                    result[i]=p*.001f;
                }
                return result;
            }
            public void Left()
            {
                Sweep(Z,R(-83,-79,-55,28,29,dark),R(-76,-71,-44,35,34,leather),
                    R(-72,-66,-41,35,34,guard),R(-66,-61,-35,35,34,fabric),R(-61,-57,-30,30,28,dark));
                // Palma curvada, costura e proteção do dorso.
                Sweep(Z,R(-68,-68,-35,24,22,dark),R(-57,-56,-25,34,27,fabric),
                    R(-39,-46,-13,43,22,leather),R(-18,-41,-4,48,19,fabric),
                    R(2,-40,0,48,16,leather),R(20,-37,0,45,14,dark),R(29,-34,0,38,8,dark));
                Sweep(Z,R(-49,-65,-14,19,3,dark),R(-37,-65,-8,33,6,guard),
                    R(-7,-59,-2,34,6,leather),R(9,-54,0,29,4,dark));
                Sweep(Z,R(-55,-50,-21,22,18,fabric),R(-43,-35,-11,27,16,leather),
                    R(-40,-18,-3,21,14,fabric),R(-44,-2,3,16,13,dark),
                    R(-44,4,7,15,12,leather),R(-43,6,9,14,12,dark),
                    R(-42,7,10,12,10,skin),R(-41,16,16,11,10,light),
                    R(-39,22,20,10,9,skin),R(-37,27,24,8,7,light),R(-36,30,26,4,4,light));
                Sweep(Z,R(-54,8,11,4,1,dark),R(-53,12,14,9,3,guard),
                    R(-51,19,19,8,2,leather),R(-50,20,20,5,1,dark));
                for(int j=0;j<4;j++)
                {
                    float z=34-j*22;
                    float w= j==3?9.6f:11;
                    float h=new[]{24f,29f,25f,15f}[j];
                    float shift=j==3?-1:0;
                    Sweep(Z,R(12,-41,z,w,12,fabric),R(27,-36,z,w,12,dark),
                        R(35,-27,z,w,11,leather),R(39,-15,z,w,10,guard),
                        R(40,-8,z,w,11,dark),R(40,-5,z,w,11,leather),
                        R(40,-3,z,w*.9f,10,skin),R(40,h*.35f,z,w*.92f,10,light),
                        R(39+shift,h*.68f,z,w*.85f,9,skin),R(36+shift,h,z,w*.8f,8,light),
                        R(34+shift,h+4,z,w*.45f,5,skin));
                    Sweep(Z,R(34,-40,z,w*.6f,2,dark),R(42,-32,z,w*.86f,4,guard),
                        R(47,-21,z,w*.8f,3,leather),R(48,-18,z,w*.6f,1,dark));
                    Sweep(Z,R(48,h*.54f,z,4,1,skin),R(47,h*.72f,z,6,1.5f,nail),
                        R(44,h*.94f,z,5,1,nail));
                }
            }
            public void Right()
            {
                Sweep(Y,R(97,-13,-91,28,26,dark),R(78,-10,-74,36,26,fabric),
                    R(57,-10,-53,45,24,leather),R(46,-12,-32,47,20,fabric),
                    R(44,-15,-12,46,17,leather),R(40,-15,0,41,12,dark));
                Sweep(Y,R(83,-10,-58,18,3,dark),R(78,-9,-54,31,7,guard),
                    R(65,-10,-26,34,8,leather),R(60,-9,-15,27,4,dark));
                Sweep(Y,R(72,-22,-51,3,2,edge),R(68,-22,-42,3,2,guard),R(63,-22,-30,3,2,dark));
                Sweep(Z,R(66,5,-62,23,20,dark),R(45,20,-53,22,17,leather),
                    R(29,34,-45,18,16,fabric),R(12,44,-39,15,13,guard),
                    R(1,44,-35,14,12,dark),R(-3,43,-34,14,12,leather),
                    R(-5,42,-33,12,10,skin),R(-17,37,-30,12,11,light),
                    R(-24,29,-23,12,10,skin),R(-28,23,-15,11,10,light),R(-31,20,-7,10,9,skin),R(-32,19,-3,7,7,light),R(-32,18,-1,3,3,skin));
                Sweep(Y,R(-33,28,-24,4,1,skin),R(-38,25,-18,7,2,nail),R(-40,21,-10,6,1,nail));
                Sweep(Z,R(26,47,-44,7,2,dark),R(19,54,-41,11,3,guard),
                    R(8,55,-38,10,2,leather),R(6,55,-37,5,1,dark));
                Sweep(Y,R(46,14,-22,14,15,fabric),R(41,15,-3,13,14,leather),
                    R(41,16,13,12,12,guard),R(40,16,25,12,12,dark),
                    R(42,16,29,12,12,leather),R(41,16,31,10,10,skin),
                    R(37,16,44,10,10,light),R(36,15,58,9,10,skin),
                    R(34,13,70,9,9,light),R(33,12,75,6,6,skin));
                for(int j=0;j<3;j++)
                {
                    float y=-10-j*21, w=j==2?9:10.5f;
                    float z=j==0?13:j==1?0:-9;
                    Sweep(Y,R(45,y,-23,w,13,fabric),R(39,y,-7,w,12,guard),
                        R(30,y,z-5,w,11,fabric),R(18,y,z,w,10,dark),
                        R(14,y,z+1.5f,w,11,leather),R(12,y,z+1,w*.91f,9,skin),
                        R(0,y,z+1,w*.9f,9,light),R(-12,y,z-3,w*.82f,9,skin),
                        R(-20,y,z-12,w*.82f,8,light),R(-22,y,z-19,w*.5f,5,skin));
                }
            }
        }
    }
}
