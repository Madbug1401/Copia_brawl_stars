using UnityEngine;
using B=UnityEngine.HumanBodyBones;

namespace FPSLAN
{
    // Pequena amostra ponderada das solas de cada modelo. Não há Physics,
    // raycasts, mudança do motor ou alteração da velocidade dos clips.
    // Os vértices e os quatro pesos são lidos uma vez, ao criar o ator.
    internal sealed class ElencoFeet
    {
        readonly Transform root, hips;
        readonly Transform[] bones;
        readonly Vector4[] rows;
        readonly Matrix4x4[] matrices;
        readonly bool settleArms;
        readonly float padding;
        readonly int[] used;
        readonly Leg right,left,back;
        readonly Arm armR,armL;
        float smoothShift;bool smoothReady;
        struct Point
        {
            internal int a,b,c,d;
            internal Vector4 p,q,r,s;
            internal float Height(Vector4[] m)=>Vector4.Dot(m[a],p)+Vector4.Dot(m[b],q)+Vector4.Dot(m[c],r)+Vector4.Dot(m[d],s);
        }
        // Durante a queda o braço pousa no chão independentemente das costas.
        // As amostras são da malha original completa, incluindo os dedos.
        sealed class Arm
        {
            internal Transform upper;
            internal Transform elbow,wrist;
            // No Lince o fim do clip ainda deixa os antebraços suspensos.
            // Acompanha o tronco até ao impacto e relaxa cada cotovelo.
            internal void Release(Vector3 side,Vector3 along,float weight)
            {
                if(weight<=0)return;
                var down=Vector3.down;
                var c=Quaternion.FromToRotation(elbow.position-upper.position,side+along*.46f+down*.25f);
                upper.rotation=Quaternion.Slerp(Quaternion.identity,c,weight)*upper.rotation;
                var a=Quaternion.FromToRotation(wrist.position-elbow.position,side*.84f+along*.73f+down*.26f);
                elbow.rotation=Quaternion.Slerp(Quaternion.identity,a,weight)*elbow.rotation;
            }
            internal Point[] points;
            internal void Rest(Vector4[] rows,Transform[] bones,float floor,float shift,float scale)
            {
                float lowest=floor-shift;
                int contact=-1;
                for(int i=0;i<points.Length;i++)
                {
                    float h=points[i].Height(rows);
                    if(h<lowest){lowest=h;contact=i;}
                }
                if(contact<0)return;
                Point sample=points[contact];
                Vector4 point=bones[sample.a].localToWorldMatrix*sample.p;
                if(sample.q.w>0)point+=bones[sample.b].localToWorldMatrix*sample.q;
                if(sample.r.w>0)point+=bones[sample.c].localToWorldMatrix*sample.r;
                if(sample.s.w>0)point+=bones[sample.d].localToWorldMatrix*sample.s;
                var from=(Vector3)point-upper.position;
                if(from.sqrMagnitude<.0036f*scale*scale)return;
                var flat=Vector3.ProjectOnPlane(from,Vector3.up).normalized;
                if(flat.sqrMagnitude<.1f)return;
                float y=Mathf.Clamp(floor-upper.position.y,-from.magnitude,from.magnitude);
                var target=flat*Mathf.Sqrt(Mathf.Max(0,from.sqrMagnitude-y*y))+Vector3.up*y;
                var correction=Quaternion.FromToRotation(from,target);
                upper.rotation=Quaternion.RotateTowards(Quaternion.identity,correction,34f)*upper.rotation;
            }
        }
        sealed class Leg
        {
            internal Transform hip,knee,ankle;
            internal Point[] points;
            internal float Lowest(Vector4[] matrix)
            {
                float h=10;
                for(int i=0;i<points.Length;i++)h=Mathf.Min(h,points[i].Height(matrix));
                return h;
            }
            // Após o ressalto, encontra o primeiro ponto da bota a tocar
            // no plano. Roda a perna inteira e mantém a flexão do joelho.
            internal void Settle(Matrix4x4[] matrices,float floor,float blend)
            {
                if(blend<=0)return;
                var axis=Vector3.ProjectOnPlane(ankle.position-hip.position,Vector3.up).normalized;
                if(axis.sqrMagnitude<.2f)return;
                Vector3 origin=hip.position;
                float y=floor-origin.y;
                float limit=.56f;
                for(int i=0;i<points.Length;i++)
                {
                    var p=points[i];
                    var d=(Vector3)(matrices[p.a]*p.p+matrices[p.b]*p.q+matrices[p.c]*p.r+matrices[p.d]*p.s)-origin;
                    float along=Vector3.Dot(d,axis);
                    if(along<.01f)continue;
                    float radius=Mathf.Sqrt(d.y*d.y+along*along);
                    if(y<=-radius)continue;
                    float angle=Mathf.Atan2(d.y,along)-Mathf.Asin(Mathf.Clamp(y/radius,-1,1));
                    limit=Mathf.Min(limit,angle);
                }
                if(limit>.0001f)hip.rotation=Quaternion.AngleAxis(limit*blend*Mathf.Rad2Deg,Vector3.Cross(axis,Vector3.down))*hip.rotation;
            }
            internal void Lift(float y,Vector3 forward)
            {
                if(y<.00005f)return;
                var a=knee.position-hip.position;
                var b=ankle.position-knee.position;
                var p=ankle.position+Vector3.up*y;
                var ac=p-hip.position;
                var axis=ac.normalized;
                float ar=a.magnitude,br=b.magnitude;
                float length=Mathf.Clamp(ac.magnitude,Mathf.Abs(ar-br)+.00001f,ar+br-.00001f);
                var plane=Vector3.ProjectOnPlane(a,(a+b).normalized);
                if(plane.sqrMagnitude<ar*ar*.0025f)plane=forward;
                var bend=Vector3.ProjectOnPlane(plane,axis).normalized;
                float x=(length*length+ar*ar-br*br)/(2*length);
                var joint=axis*x+bend*Mathf.Sqrt(Mathf.Max(0,ar*ar-x*x));
                var saved=ankle.rotation;
                hip.rotation=Quaternion.FromToRotation(a,joint)*hip.rotation;
                knee.rotation=Quaternion.FromToRotation(ankle.position-knee.position,hip.position+axis*length-knee.position)*knee.rotation;
                ankle.rotation=saved;
            }
        }
        internal static ElencoFeet Create(string id,Transform reference,Animator anim,SkinnedMeshRenderer body)
        {
            var mesh=ElencoHands.Load(id,"Soles");
            if(!mesh || mesh.bindposeCount!=body.sharedMesh.bindposeCount)return null;
            return new ElencoFeet(reference,anim,body,mesh,id);
        }
        ElencoFeet(Transform reference,Animator anim,SkinnedMeshRenderer body,Mesh mesh,string id)
        {
            padding=id=="sniper"?.0038f:id=="trapper"?.0039f:.0018f;
            root=reference; hips=anim.GetBoneTransform(B.Hips);
            var v=mesh.vertices;var uv=mesh.uv;var w=mesh.boneWeights;
            var bind=mesh.bindposes;
            bones=body.bones;
            var set=new System.Collections.Generic.HashSet<int>();
            var ls=new System.Collections.Generic.List<Point>();
            var rs=new System.Collections.Generic.List<Point>();
            var bs=new System.Collections.Generic.List<Point>();
            var la=new System.Collections.Generic.List<Point>();
            var ra=new System.Collections.Generic.List<Point>();
            Vector4 Coord(int i,Vector3 pos,float weight)
            {
                set.Add(i);
                var pt=bind[i].MultiplyPoint3x4(pos);
                return new Vector4(pt.x*weight,pt.y*weight,pt.z*weight,weight);
            }
            for(int i=0;i<v.Length;i++){
                var bw=w[i];
                var o=new Point{a=bw.boneIndex0,b=bw.boneIndex1,c=bw.boneIndex2,d=bw.boneIndex3};
                o.p=Coord(o.a,v[i],bw.weight0);
                o.q=Coord(o.b,v[i],bw.weight1);
                o.r=Coord(o.c,v[i],bw.weight2);
                o.s=Coord(o.d,v[i],bw.weight3);
                if(uv[i].y>1.5f)(uv[i].x>.5f?la:ra).Add(o);
                else (uv[i].y>.5f?bs:uv[i].x>.5f?ls:rs).Add(o);
            }
            used=new int[set.Count];set.CopyTo(used);
            rows=new Vector4[bones.Length];matrices=new Matrix4x4[bones.Length];settleArms=id=="sniper";
            armL=new Arm{upper=anim.GetBoneTransform(B.LeftUpperArm),elbow=anim.GetBoneTransform(B.LeftLowerArm),wrist=anim.GetBoneTransform(B.LeftHand),points=la.ToArray()};
            armR=new Arm{upper=anim.GetBoneTransform(B.RightUpperArm),elbow=anim.GetBoneTransform(B.RightLowerArm),wrist=anim.GetBoneTransform(B.RightHand),points=ra.ToArray()};
            back=new Leg{points=bs.ToArray()};
            left=new Leg{hip=anim.GetBoneTransform(B.LeftUpperLeg),knee=anim.GetBoneTransform(B.LeftLowerLeg),ankle=anim.GetBoneTransform(B.LeftFoot),points=ls.ToArray()};
            right=new Leg{hip=anim.GetBoneTransform(B.RightUpperLeg),knee=anim.GetBoneTransform(B.RightLowerLeg),ankle=anim.GetBoneTransform(B.RightFoot),points=rs.ToArray()};
        }
        internal void Apply(bool ground,bool dead,float flight,float fallen,float bracing)
        {
            if(!dead && !ground && flight>=.99f)return;
            float scale=root.lossyScale.y;
            if(scale<.01f)return;
            if(dead&&settleArms){
                float relax=Mathf.SmoothStep(0,1,(fallen-.40f)/.66f);
                armL.Release(-root.right,root.forward,relax);
                armR.Release(root.right,root.forward,relax);
            }
            for(int i=0;i<used.Length;i++){
                int idx=used[i];if(!bones[idx])continue;
                rows[idx]=bones[idx].localToWorldMatrix.GetRow(1);
            }
            float floor=root.position.y+(dead&&settleArms?.0034f:.001f)*scale;
            float a=Mathf.Max(0,floor-left.Lowest(rows));
            float b=Mathf.Max(0,floor-right.Lowest(rows));
            float factor=dead||ground?1:1-Mathf.SmoothStep(0,1,flight);
            float shift=Mathf.Min(Mathf.Min(a,b),scale*(dead?.15f:.052f))*factor;
            if(dead)
            {
                // Na queda, as costas passam a apoiar a personagem. O recorte
                // das mangas é desligado. O clip original continua a conduzir a pose.
                float contact=root.position.y+padding*scale-back.Lowest(rows);
                shift=Mathf.Min(Mathf.Max(contact,Mathf.Max(a,b)),scale*.245f);
            }
            // Em vida, a subida da anca é suavizada: os picos de um único quadro
            // (troca do pé de apoio) passam para o joelho em vez de abanar o corpo.
            if(!dead){
                float k=1-Mathf.Exp(-Time.deltaTime/.2f);
                smoothShift=smoothReady?Mathf.Lerp(smoothShift,shift,k):shift;
                smoothReady=true;
                shift=smoothShift;
            }else smoothReady=false;
            hips.position+=Vector3.up*shift;
            if(dead){
                float handsFloor=root.position.y+(settleArms?.002f:.001f)*scale;
                armL.Rest(rows,bones,handsFloor,shift,scale);
                armR.Rest(rows,bones,handsFloor,shift,scale);
                if(fallen>.76f){
                    for(int i=0;i<used.Length;i++){
                        int k=used[i];if(bones[k])matrices[k]=bones[k].localToWorldMatrix;
                    }
                    left.Settle(matrices,root.position.y+.001f*scale,Mathf.SmoothStep(0,1,(fallen-.76f)/.34f));
                    right.Settle(matrices,root.position.y+.001f*scale,Mathf.SmoothStep(0,1,(fallen-.79f)/.39f));
                }
            }
            left.Lift(a*factor-shift,root.forward);
            right.Lift(b*factor-shift,root.forward);
            // Lince parado em UpperBody. O limite de extensão do joelho
            // pode deixar parte do apoio por corrigir. Medir depois do IK.
            if(settleArms && bracing>.001f && ground && !dead)
            {
                for(int i=0;i<used.Length;i++)
                {
                    int k=used[i];
                    if(bones[k])rows[k]=bones[k].localToWorldMatrix.GetRow(1);
                }
                float residual=floor-Mathf.Min(left.Lowest(rows),right.Lowest(rows));
                hips.position+=Vector3.up*Mathf.Clamp(residual,0,.009f*scale);
                hips.position+=Vector3.up*(.006f*scale*bracing);
            }
        }
    }
}
