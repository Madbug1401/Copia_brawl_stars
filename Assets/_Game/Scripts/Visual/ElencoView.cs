using UnityEngine;

namespace FPSLAN
{
    // Só para a apresentação da primeira pessoa. O balançar do jogador, a
    // câmara, os eventos e a duração das ações continuam a vir do jogo.
    internal sealed class ElencoView
    {
        readonly string id;
        readonly float duration, charge;
        readonly Transform left,right,gl,gr,wr,wl;
        readonly SkinnedMeshRenderer mr,ml;
        float elapsed=10,age=10,sprint,air,mode,raise;
        bool special;
        internal readonly ElencoHands.TossMotion toss;
        ElencoHands.CageFlight cageFlight;
        ElencoHands.CageAim cageAim;
        public static ElencoView Create(BrawlerDefinition b,RigStyle style,Transform rightParent,Transform leftParent,
                                        out Transform r,out Transform l)
        {
            r=null;l=null;
            if(!ElencoHands.Enabled(b,style))return null;
            var rm=ElencoHands.Load(b.brawlerId,"HandR");var lm=ElencoHands.Load(b.brawlerId,"HandL");
            // Variante FP com o mesmo pulso. A terceira pessoa continua a usar HandR.
            if(b.brawlerId=="sniper")
            {
                var palm=ElencoHands.Load("sniper","FPHandR");
                if(palm)rm=palm;
            }
            if(!rm||!lm)return null;
            var result=new ElencoView(b,rightParent,leftParent,rm,lm);
            r=result.right;l=result.left;
            return result;
        }
        ElencoView(BrawlerDefinition b,Transform rightParent,Transform leftParent,Mesh rm,Mesh lm)
        {
            id=b.brawlerId;
            if(id=="artillery")toss=new ElencoHands.TossMotion();
            duration=Mathf.Max(.22f,b.animations.reloadDuration);
            charge=Mathf.Max(duration,b.primary.reloadTimePerCharge);
            gl=leftParent;gr=rightParent;
            right=ElencoHands.Spawn(gr,id,false,rm,out mr);
            left=ElencoHands.Spawn(gl,id,true,lm,out ml);
            wr=right.Find("Wrist");wl=left.Find("Wrist");
        }
        // O punho continua ligado ao braço quando a palma abre.
        public void Adorn(Transform armR,Transform armL)
        {
            if(id!="trapper"&&id!="artillery")return;
            void Bind(Transform arm,bool leftSide)
            {
                if(!arm)return;
                var part=ElencoHands.Load(id,leftSide?"CuffL":"CuffR");
                if(!part)return;
                var band=OrganicMesh.AttachShared(arm,"Faixa",part,false);
                band.localPosition=new Vector3(0,.002f,0);
                band.localRotation=Quaternion.Euler(90,0,0);
                band.localScale=id=="artillery"?new Vector3(.702f,.563f,.797f):new Vector3(.608f,.497f,.862f);
            }
            Bind(armR,false);Bind(armL,true);
        }
        public void Attack(bool super,int nextSide)
        {
            if(id=="trapper")cageAim.Begin(age);
            elapsed=10;special=super;age=0;
            toss?.Begin(nextSide,super);
        }
        public void Charge()=>elapsed=0;
        public void Hide()
        {
            elapsed=age=10;mode=air=sprint=0;raise=1;
            toss?.Reset();cageFlight=default;
        }
        public float Sprint(float dt,bool active)
        {
            sprint=Mathf.MoveTowards(sprint,active?1:0,dt*(id=="sniper"?4.15f:6.1f));
            return Mathf.SmoothStep(0,1,sprint);
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        public void Apply(float dt,ViewFrame frame,bool superMode,Transform sway,int throwSide,Vector3 elbowR,Vector3 elbowL,float bob)
        {
            elapsed+=dt;age+=dt;
            air=Mathf.MoveTowards(air,frame.grounded?0:1,dt*(id=="sniper"?4.7f:6f));
            mode=Mathf.MoveTowards(mode,superMode?1:0,dt*5);
            raise=Mathf.MoveTowards(raise,0,dt*4.4f);
            float j=Mathf.SmoothStep(0,1,air),focus=Mathf.SmoothStep(0,1,mode);
            float recharge=Mathf.Clamp01(elapsed/duration);
            // Tal como ElencoPose.Solve, terminar o gesto quando a carga regressa.
            if(id=="sniper")recharge=special?0f:Mathf.Clamp01((age-charge+duration)/duration);
            float ease=ElencoHands.Curve(recharge);
            float pulse=special?ElencoHands.Curve(age/.43f,.14f):0;
            if(id=="sniper")j*=.62f;
            sway.localPosition+=V(.015f*j,.036f*j-.09f*raise,-.017f*j-.024f*raise);
            sway.localRotation*=Quaternion.Euler(-4*j+9*raise,-4*j,-5*j);
            float gait=Mathf.SmoothStep(0,1,sprint);
            if(id=="artillery"){
                sway.localPosition+=V(0,.019f*gait,.026f*gait);
                sway.localRotation*=Quaternion.Euler(-8*gait,14*gait,-6*gait);
            }
            void Align(bool l,Vector3 axe,float max)
            {
                if(l)axe.x=-axe.x;
                Vector3 pt=(l?wl:wr).position;
                ElencoHands.Align(l?gl:gr,pt,pt-sway.TransformPoint(l?elbowL:elbowR),axe,max);
            }
            switch(id)
            {
                case "artillery":
                {
                    void Arc(bool l)
                    {
                        float s=l?-1:1;
                        Transform t=l?gl:gr;
                        float time=toss.Age(l);
                        float draw=ElencoHands.Curve(time/.25f,.47f);
                        float cast=ElencoHands.Curve((time-.10f)/.32f,.46f);
                        float low=ElencoHands.Curve((time-.248f)/.557f,.51f);
                        float prep=(throwSide==1)==l?ease:0;
                        float other=ElencoHands.Curve((toss.Age(!l)-.10f)/.32f,.46f);
                        float step=s*gait*Mathf.Sin(bob)*.019f;
                        t.localPosition=V(s*(.202f+.042f*draw-.066f*cast+.036f*low+.032f*other-.024f*prep),
                            -.161f+s*.009f+.058f*draw+.049f*cast-.119f*low-.029f*other-.047f*prep+.019f*pulse+step,
                            .442f-.039f*draw+.158f*cast-.047f*low-.015f*prep+.02f*other+step);
                        t.localRotation=Quaternion.Euler(4-34*draw+46*cast+23*low+7*prep,
                             s*(-12f+13*draw-12*cast+13*other-18*prep),s*(-7-12*draw+12*cast+9*low-16*prep+14*pulse));
                        ElencoHands.Open(l?ml:mr,toss.Open(l));
                        Align(l,V(-20,14,98),18+32*cast);
                    }
                    Arc(false);Arc(true);
                    break;
                }
                case "trapper":
                {
                    pulse=special?ElencoHands.Curve(age/.43f,.32f):0f;
                    float fall=cageFlight.Step(dt,frame.grounded,sway.parent.position.y,j);
                    float recover=ElencoHands.Curve((age-.17f)/.385f,.42f);
                    gl.localPosition+=V(-.027f*ease-.006f*fall,-.045f*ease+.048f*pulse-.021f*fall-.012f*recover,
                                        .021f*pulse-.016f*ease+.014f*fall-.009f*recover);
                    gl.localRotation*=Quaternion.Euler(8*ease+5*fall+3*recover,-7*ease+2*fall,-14*ease-3*pulse+5*fall-3*recover);
                    // Arco e mãos partilham a mesma referência. Preservar o recuo em Z.
                    float hold=cageAim.Weight(age);
                    if(hold>0f)
                    {
                        var ready=Quaternion.Inverse(sway.localRotation);
                        gl.localRotation=Quaternion.Slerp(gl.localRotation,ready,hold);
                        var pos=gl.localPosition;
                        pos.x=-.052f;
                        gl.localPosition=Vector3.Lerp(gl.localPosition,ready*(pos-sway.localPosition),hold);
                    }
                    ElencoHands.CageHand(right,mr,age,true);
                    break;
                }
                case "sniper":
                    // Mesmo tempo de acomodação do peito. Sem deslocar a câmara.
                    float brace=ElencoHands.Curve(age/.36f,.26f)*(special?1.24f:1f);
                    float settle=ElencoHands.Curve((age-.095f)/.36f,.39f)*(special?1.18f:1f);
                    ElencoHands.LinceSupport(left,ml,recharge);
                    gr.localPosition+=V(-.012f-.044f*focus-.022f*ease+.009f*brace,
                        .012f+.025f*focus+.022f*ease+.009f*pulse-.012f*settle,
                        .048f-.021f*pulse+.018f*ease-.012f*brace+.008f*settle);
                    gr.localRotation*=Quaternion.Euler(-4*focus-3*pulse+4*ease-2*brace+2.4f*settle,
                        4*focus-5*ease+1.7f*brace,-24*ease+4*focus-3.3f*brace+1.4f*settle);
                    break;
            }
        }
    }
}
