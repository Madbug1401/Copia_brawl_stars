using UnityEngine;
using UnityEngine.Rendering;

namespace FPSLAN
{
    // As malhas continuam independentes dos FBX e dos prefabs de origem.
    // O esqueleto original é usado inteiro durante a animação de morte.
    public static class ElencoHands
    {
        internal const float CageArrowDelay = .35f;
        // A pose acompanha a abertura da mão e regressa durante a puxada seguinte.
        // Um novo disparo parte da posição que o arco já alcançou.
        internal struct CageAim
        {
            float start;
            public void Begin(float age) => start = Weight(age);
            public float Weight(float age)
            {
                if (age < .14f) return Mathf.SmoothStep(start, 1f, age / .14f);
                return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, .47f, age));
            }
        }
        public static Quaternion SprayAngle(bool left)=>Quaternion.Euler(0,left?26f:-26f,0);
        public static Vector3 SprayWrist(bool left)=>new Vector3(left?-.045f:.045f,-.011f,-.078f);
        public static Vector3 Anchor(string id,bool left)
        {
            switch(id)
            {
                case "artillery":return new Vector3(left?-.079f:.079f,-.023f,-.086f);
                case "trapper":return left?new Vector3(-.062f,-.012f,-.081f):new Vector3(.098f,-.018f,-.071f);
                case "sprayer":return SprayAngle(left)*SprayWrist(left);
                case "sniper":return left?new Vector3(-.076f,-.014f,.292f):new Vector3(.076f,-.045f,-.083f);
                default:return Vector3.zero;
            }
        }
        internal static bool Enabled(BrawlerDefinition b,RigStyle style)
        {
            if(!b)return false;
            switch(b.brawlerId)
            {
                case "artillery":return style==RigStyle.DualExplosives;
                case "trapper":return style==RigStyle.Bow;
                case "sniper":return style==RigStyle.Sniper;
                default:return false;
            }
        }
        internal static Mesh Load(string id,string part)=>Resources.Load<Mesh>("Characters/"+id+"_"+part);
        internal static Transform Spawn(Transform parent,string id,bool left,Mesh mesh,out SkinnedMeshRenderer morph)
        {
            var t=new GameObject(left?"HandL":"HandR").transform;
            t.SetParent(parent,false);
            var wrist=new GameObject("Wrist").transform;
            wrist.SetParent(t,false);
            wrist.localPosition=Anchor(id,left);
            Renderer render;
            morph=null;
            if(mesh.blendShapeCount>0)
            {
                var skin=t.gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=mesh;
                skin.localBounds=mesh.bounds;
                skin.updateWhenOffscreen=true;
                render=morph=skin;
            }else{
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                render=t.gameObject.AddComponent<MeshRenderer>();
            }
            render.sharedMaterial=Art.ToonOutlineVC;
            render.shadowCastingMode=ShadowCastingMode.Off;
            render.receiveShadows=false;
            Art.SetFloat(render,Art.OutlineWidthId,.0016f);
            return t;
        }
        internal static void Open(SkinnedMeshRenderer skin,float value,int n=0)
        {
            if(skin&&skin.sharedMesh.blendShapeCount>n)skin.SetBlendShapeWeight(n,Mathf.Clamp01(value)*100);
        }
        internal static float Curve(float t,float peak=.5f)
        {
            if(t<=0 || t>=1)return 0;
            return t<peak?Mathf.SmoothStep(0,1,t/peak):1-Mathf.SmoothStep(0,1,(t-peak)/(1-peak));
        }
        // O segundo lançamento pode começar enquanto a outra mão regressa.
        // Cada palma conserva o seu tempo e o tipo do seu próprio gesto.
        internal sealed class TossMotion
        {
            float right=10,left=10;
            bool specialR,specialL;
            public void Reset()=>right=left=10;
            public void Begin(int side,bool special)
            {
                if(side==0){right=0;specialR=special;}
                else{left=0;specialL=special;}
            }
            public void Advance(float dt){right+=dt;left+=dt;}
            public float Age(bool l)=>l?left:right;
            public float Power(bool l)=>(l?specialL:specialR)?1.19f:1;
            public bool Visible(bool l)
            {
                float t=Age(l);
                return t<.25f||t>=.55f;
            }
            public float Open(bool l)
            {
                float t=Age(l);
                float release=Mathf.SmoothStep(0,1,(t-.208f)/.093f);
                float close=Mathf.SmoothStep(0,1,(t-.39f)/.16f);
                return release*(1-close);
            }
        }
        // Lê apenas a altura da raiz visual. O apoio e o salto são do jogo.
        internal struct CageFlight
        {
            float lastY,fall;
            bool tracking,descending;
            public float Step(float dt,bool grounded,float y,float air)
            {
                if(grounded)descending=false;
                else if(tracking&&dt>0&&lastY-y>.16f*dt)descending=true;
                tracking=true;
                lastY=y;
                if(!grounded)fall=Mathf.MoveTowards(fall,descending?1:0,dt*6.5f);
                else if(air<=0)fall=0;
                return air*Mathf.SmoothStep(0,1,fall);
            }
        }
        // A esquerda mantém o apoio. A direita solta primeiro os dedos,
        // acompanha o gesto com o pulso e só fecha ao regressar ao contacto.
        internal static void CageHand(Transform hand,SkinnedMeshRenderer morph,float age,bool local)
        {
            float spread=Curve(age/.344f,.28f);
            float relax=Mathf.SmoothStep(0,1,age/.078f)*(1-Mathf.SmoothStep(0,1,(age-.154f)/.172f));
            float lag=1-Mathf.SmoothStep(0,1,(age-.057f)/.197f);
            float tug=Mathf.SmoothStep(0,1,(age*2.2f-.15f)/.85f);
            hand.localPosition+=new Vector3((local?.082f:.071f)*spread,(local?.024f:.032f)*spread,
                                            -.22f*lag*(1-tug)+(local?-.026f:.014f)*spread);
            hand.localRotation=Quaternion.Euler(-13*spread,12*spread,6*spread+3*relax);
            Open(morph,relax);
        }
        // Nas duas vistas a referência está no espaço local do mesmo adereço.
        // Limite suave medido entre o antebraço e o eixo da palma esculpida.
        // Ao rodar pelo pulso, mão e adereço conservam o contacto entre si.
        internal static void Align(Transform holder,Vector3 wrist,Vector3 forearm,Vector3 axis,float freedom)
        {
            if(forearm.sqrMagnitude<.000001f)return;
            Vector3 palm=holder.TransformDirection(axis);
            float amount=Vector3.Angle(palm,forearm)-20;
            if(amount<=0)return;
            float angle=amount*amount/(amount+freedom);
            var q=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(palm,forearm),angle);
            holder.SetPositionAndRotation(wrist+q*(holder.position-wrist),q*holder.rotation);
        }
        internal static void LinceSupport(Transform left,SkinnedMeshRenderer morph,float recharge)
        {
            float move=Curve(recharge,.54f),lift=Curve((recharge-.29f)*2.1f,.46f);
            left.localPosition=new Vector3(-.017f*move,-.139f*move+.049f*lift,-.137f*move);
            left.localRotation=Quaternion.Euler(-2f*move,3f*move,-7f*move);
            Open(morph,Mathf.Clamp01(move*2.35f)*(1-.48f*lift));
        }
    }
}
