using UnityEngine;
using B=UnityEngine.HumanBodyBones;

namespace FPSLAN
{
    // Só representação visual. O Animator gera pernas, ancas, coluna e transições.
    // Na saída da última camada mantemos as poses de contacto no mesmo espaço
    // do modelo e resolvemos os dois braços sem deslocar a raiz do jogador.
    internal sealed class ElencoPose
    {
        readonly BrawlerDefinition hero;
        public bool LinceRig => hero.brawlerId=="sniper";
        readonly Animator animator;
        readonly Transform root,group,r,l,wr,wl,cuffR,cuffL,sr,sl;
        readonly ElencoFeet feet;
        readonly Transform shoulderR,shoulderL,elbowR,elbowL,palmR,palmL,footR,footL,chest,head;
        readonly WeaponModel objR,objL;
        readonly SkinnedMeshRenderer skin,morphR,morphL;
        readonly Mesh complete,sleeves;
        float fallen,age=20,clock,air,land,pace,mode,hurt,gesture=.36f,reloadTime,charge;
        bool special,grounded=true,alive=true;
        int side;
        readonly ElencoHands.TossMotion toss;
        ElencoHands.CageFlight cageFlight;
        ElencoHands.CageAim cageAim;
        float descent;
        WeaponModel alternate;
        Vector3 Local(Transform t)=>root.InverseTransformPoint(t.position);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static float Curve(float t,float peak=.5f)=>ElencoHands.Curve(t,peak);
        static float Smooth(float t)=>Mathf.SmoothStep(0,1,t);
        public static ElencoPose Create(BrawlerDefinition b,Animator a,Transform root,Transform sr,Transform sl,WeaponModel right,WeaponModel left)
        {
            if(!ElencoHands.Enabled(b,b.thirdPerson.rig))return null;
            if((right!=null&&!right.fromModel)||(left!=null&&!left.fromModel))return null;
            var id=b.brawlerId;
            var body=root.Find("Model").GetComponentInChildren<SkinnedMeshRenderer>();
            var sleeves=ElencoHands.Load(id,"Sleeves");var mr=ElencoHands.Load(id,"HandR");
            var ml=ElencoHands.Load(id,"HandL");var cr=ElencoHands.Load(id,"CuffR");var cl=ElencoHands.Load(id,"CuffL");
            if(!body || !sleeves || !mr || !ml || !cr || !cl || sleeves.bindposeCount!=body.sharedMesh.bindposeCount)return null;
            return new ElencoPose(b,a,root,sr,sl,right,left,body,sleeves,mr,ml,cr,cl);
        }
        ElencoPose(BrawlerDefinition b,Animator a,Transform t,Transform rs,Transform ls,WeaponModel right,WeaponModel left,
                   SkinnedMeshRenderer body,Mesh cropped,Mesh mr,Mesh ml,Mesh cr,Mesh cl)
        {
            hero=b;animator=a;root=t;sr=rs;sl=ls;objR=right;objL=left;
            skin=body;complete=body.sharedMesh;sleeves=cropped;
            shoulderR=a.GetBoneTransform(B.RightUpperArm);shoulderL=a.GetBoneTransform(B.LeftUpperArm);
            elbowR=a.GetBoneTransform(B.RightLowerArm);elbowL=a.GetBoneTransform(B.LeftLowerArm);
            palmR=a.GetBoneTransform(B.RightHand);palmL=a.GetBoneTransform(B.LeftHand);
            feet=ElencoFeet.Create(b.brawlerId,root,a,skin);
            footR=a.GetBoneTransform(B.RightFoot);footL=a.GetBoneTransform(B.LeftFoot);
            chest=a.GetBoneTransform(B.Chest)??a.GetBoneTransform(B.Spine);
            head=a.GetBoneTransform(B.Head);
            skin.sharedMesh=cropped;
            if(b.brawlerId=="sniper")
            {
                var motion=Resources.Load<AnimatorOverrideController>("Characters/sniper_Locomotion");
                if(motion && motion.runtimeAnimatorController==a.runtimeAnimatorController)a.runtimeAnimatorController=motion;
                sr.localScale=Vector3.one*1.085f;
            }
            if(b.brawlerId=="artillery")
            {
                toss=new ElencoHands.TossMotion();
                sl.localScale=sr.localScale=Vector3.one*1.074f;
            }
            if(b.brawlerId=="trapper")sl.localScale=Vector3.one*1.085f;
            group=new GameObject("PoseVisual").transform;
            group.SetParent(root,false);
            r=ElencoHands.Spawn(group,b.brawlerId,false,mr,out morphR);
            l=ElencoHands.Spawn(group,b.brawlerId,true,ml,out morphL);
            wr=r.Find("Wrist");wl=l.Find("Wrist");
            cuffR=OrganicMesh.AttachShared(root,"CuffR",cr,false);
            cuffL=OrganicMesh.AttachShared(root,"CuffL",cl,false);
            reloadTime=Mathf.Max(.22f,b.animations.reloadDuration);
            charge=Mathf.Max(reloadTime,b.primary.reloadTimePerCharge);
        }
        public void Death(bool dead)
        {
            alive=!dead;fallen=0;
            if(skin)skin.sharedMesh=dead?complete:sleeves;
            group.gameObject.SetActive(alive);cuffR.gameObject.SetActive(alive);cuffL.gameObject.SetActive(alive);
            age=20;air=land=pace=mode=hurt=0;grounded=true;
            toss?.Reset();cageFlight=default;descent=0;
        }
        public void Attack(bool isSuper,float duration,int hand)
        {
            if(hero.brawlerId=="trapper")cageAim.Begin(age);
            age=0;special=isSuper;gesture=Mathf.Max(.22f,duration);side=hand;
            toss?.Begin(hand,isSuper);
        }
        public void Hurt()=>hurt=1;
        public void Tick(float dt,bool ground,bool power,WeaponModel extra)
        {
            if(!alive){fallen+=dt;return;}
            age+=dt;clock+=dt;alternate=extra;
            toss?.Advance(dt);
            if(!grounded && ground)land=1;
            grounded=ground;
            float target=Mathf.InverseLerp(0,hero.movement.sprintSpeed,animator.GetFloat("Speed"));
            pace=Mathf.Lerp(pace,target,1-Mathf.Exp(-dt*12));
            land=Mathf.MoveTowards(land,0,dt*3.8f);
            air=Mathf.MoveTowards(air,ground?0:1,dt*6.7f);
            if(hero.brawlerId=="trapper")descent=cageFlight.Step(dt,ground,root.position.y,Smooth(air));
            hurt=Mathf.MoveTowards(hurt,0,dt*3.35f);
            mode=Mathf.MoveTowards(mode,power?1:0,dt*5.8f);
        }
        // O ritmo vem dos pés do clip corrente, também durante a mistura.
        public void Solve(float pitch,float kickR,float kickL)
        {
            float brace=pace<.015f ? 1f-Smooth((age-.68f)/.26f) : 0f;
            feet?.Apply(grounded,!alive,air,fallen,brace);
            if(!alive || !group.gameObject.activeInHierarchy)return;
            float move=Smooth(pace)*(1-Smooth(air));
            float stride=Mathf.Clamp((Local(footL).z-Local(footR).z)*2.15f,-1f,1f)*move;
            float hop=Smooth(air);
            float pulse=Curve(1-land,.21f);
            float recoil=Curve(age/gesture,.18f);
            float flinch=Curve(1-hurt,.21f);
            float breath=Mathf.Sin(clock*2.12f)*(1-move);
            float load=special?0:Mathf.Clamp01((age-charge+reloadTime)/reloadTime);
            var aim=Mathf.Clamp(pitch,-55,55)*.76f;
            switch(hero.brawlerId)
            {
                case "artillery":Lupus(aim,move,stride,hop,pulse,flinch,breath,load);break;
                case "trapper":Cage(pitch,aim,kickL,move,stride,hop,pulse,recoil,flinch,breath,load);break;
                case "sniper":Lince(aim,kickR,move,stride,hop,pulse,recoil,flinch,breath,load);break;
            }
        }
        void Torso(float turn,float tilt,float roll,float gaze)
        {
            var old=head.rotation;
            var rot=Quaternion.Euler(tilt,turn,roll);
            chest.rotation=root.rotation*rot*Quaternion.Inverse(root.rotation)*chest.rotation;
            head.rotation=LinceRig ? old : Quaternion.Slerp(head.rotation,old,.83f);
            head.rotation=Quaternion.AngleAxis(gaze,root.right)*head.rotation;
        }
        Vector3 Centre=>(Local(shoulderR)+Local(shoulderL))*.5f;
        // A correção é aplicada à mão e ao respetivo adereço em conjunto.
        void PlaceSide(bool left,Vector3 position,Quaternion rotation)
        {
            var socket=left?sl:sr;
            var hand=left?l:r;
            var wrist=left?wl:wr;
            hand.localScale=socket.localScale;
            hand.localPosition=position;hand.localRotation=rotation;
            hand.position+=left?Correct(shoulderL,elbowL,palmL,wrist.position):Correct(shoulderR,elbowR,palmR,wrist.position);
            socket.SetPositionAndRotation(hand.position,hand.rotation);
        }
        void RelaxPair(Vector3 direction,float slack)
        {
            void Ease(bool left,Transform hand,Transform wrist,Transform lower,Transform socket)
            {
                var axis=direction;
                if(left)axis.x=-axis.x;
                ElencoHands.Align(hand,wrist.position,wrist.position-lower.position,axis,slack);
                socket.SetPositionAndRotation(hand.position,hand.rotation);
            }
            Ease(false,r,wr,elbowR,sr);Ease(true,l,wl,elbowL,sl);
        }
        public bool TossVisible(bool left)=>toss.Visible(left);
        void Lupus(float aim,float motion,float step,float jump,float impact,float flinch,float breath,float load)
        {
            float archR=Curve(toss.Age(false)/.342f,.378f),archL=Curve(toss.Age(true)/.342f,.378f);
            float carryR=Curve(toss.Age(false)/.59f,.38f),carryL=Curve(toss.Age(true)/.59f,.38f);
            float backR=Curve((toss.Age(false)-.28f)/.56f,.55f),backL=Curve((toss.Age(true)-.28f)/.56f,.55f);
            float arch=archR+archL,carry=carryR+carryL,back=backR+backL;
            float turnR=(8*archR-17*carryR+8*backR)*toss.Power(false);
            float turnL=(8*archL-17*carryL+8*backL)*toss.Power(true);
            float restock=Curve(load,.56f);
            Torso(-4+step*9+turnR-turnL,
                aim*.18f+impact*8+carry*10-arch*10+back*8+restock*6,
                flinch*7-step*3-6*(archR*toss.Power(false)-archL*toss.Power(true)),aim*.48f-arch*8+restock*12+back*6);
            var center=Centre;
            void One(bool left)
            {
                float s=left?-1:1;
                float power=toss.Power(left);
                float stretch=left?carryL:carryR;
                float reach=left?archL:archR;
                float lower=left?backL:backR;
                float follow=left?carryR:carryL;
                float check=left==(side==1)?restock:0;
                float sway=-s*step;
                // O arco abre para fora da face antes de avançar.
                var local=V(s*(.217f+.019f*motion+.036f*jump+.119f*reach-.049f*stretch+.069f*lower+.052f*follow-.037f*check),
                    -.143f+s*.032f+.012f*breath-.067f*motion+.080f*sway+.065f*jump-.035f*impact+
                      (.216f*reach+.094f*stretch)*power-.168f*lower-.053f*follow-.089f*check-.032f*flinch,
                    .416f-.041f*motion+.071f*sway-.022f*jump-.137f*reach+.176f*stretch-.134f*lower-.047f*follow-.055f*check);
                var rot=Quaternion.Euler(3+aim*.38f+motion*12-11*sway+9*jump-60*reach+55*stretch+19*lower+18*check+13*flinch,
                    s*(-18+16*reach-17*stretch+16*follow-11*check-5*sway),s*(-9-10*motion-12*jump-18*flinch+9*stretch+22*lower-26*check));
                PlaceSide(left,center+Quaternion.Euler(aim*.60f,0,0)*local,rot);
                ElencoHands.Open(left?morphL:morphR,toss.Open(left));
            }
            One(true);One(false);
            var hint=V(.72f,-.97f,.05f);
            var wind=V(.44f,.87f,-.56f);
            Finish(hint+wind*archR,V(-hint.x,hint.y,hint.z)+V(-wind.x,wind.y,wind.z)*archL);
            RelaxPair(V(-20,14,98),18+30*carry);
        }
        void Cage(float pitch,float aim,float kick,float motion,float step,float jump,float impact,float attack,float flinch,float breath,float load)
        {
            float release=Curve(age/.45f,.23f);
            // O regresso retoma gradualmente a passada sem inverter os ombros.
            float recover=Curve((age-.17f)/.385f,.42f);
            float brace=jump-descent;
            step*=1-.58f*release-.30f*recover;
            kick*=Smooth(age/.048f);
            float show=Curve(age/.67f,.22f)*(special?1:0);
            float prep=Curve(load,.53f);
            float tug=Smooth((age*2.2f-.15f)/.85f);
            var shoulders=Local(shoulderR)-Local(shoulderL);
            float turn=Mathf.Atan2(-shoulders.z,shoulders.x)*Mathf.Rad2Deg;
            Torso(25-turn*.82f+step*4+3*show-3*release-7*prep,aim*.19f+impact*7-attack*5+prep*5-3*brace+3*descent+2*recover,
                flinch*9-step*3.5f+show*5-2*brace+2*descent,aim*.52f+prep*8+2*impact);
            var c=Centre;
            var pos=V(-.111f+.022f*step-.012f*show,
                -.098f-motion*.059f-.029f*brace+.012f*descent+breath*.009f-.043f*prep-.036f*impact+.045f*show-.013f*recover,
                .685f-motion*.028f-.028f*prep-.016f*brace+.008f*release-.014f*recover-.010f*impact);
            var rot=Quaternion.Euler(aim+motion*12+step*3-kick*1.5f-7*show+7*brace-3*descent+5*impact+9*prep+10*flinch+3*recover,
                -22-7*motion+step*3+2*attack-4*prep,-12-22*motion+step*8-9*show+flinch*13-12*brace-6*descent-5*impact-20*prep-4*recover);
            float hold=cageAim.Weight(age);
            if(hold>0f)
            {
                rot=Quaternion.Slerp(rot,Quaternion.Euler(Mathf.Clamp(pitch,-55f,55f),0,0),hold);
                pos.x=Mathf.Lerp(pos.x,-.052f,hold);
                pos.z-=.024f*kick*hold;
            }
            group.localScale=sl.localScale;
            group.localRotation=rot;
            group.localPosition=c+Quaternion.Euler(aim*.65f,0,0)*pos;
            WeaponModels.PoseBow(objL,tug,kick*.35f);
            r.localPosition=objL.nock.localPosition;
            ElencoHands.CageHand(r,morphR,age,false);
            ConstrainPair();
            sl.localPosition=group.localPosition;sl.localRotation=rot;
            Finish(V(1,.04f-.68f*motion+.36f*show+.15f*release-.12f*recover+.11f*descent-.15f*impact,-.55f),V(-.81f,-.7f,.12f));
        }
        void Lince(float aim,float kick,float motion,float step,float jump,float impact,float attack,float flinch,float breath,float load)
        {
            float check=Curve(load,.5f),focus=Smooth(mode);
            var shoulderLine=Local(shoulderR)-Local(shoulderL);
            float yaw=Mathf.Atan2(-shoulderLine.z,shoulderLine.x)*Mathf.Rad2Deg;
            // O clip UpperBody já levanta os ombros. Distribuir a reação
            // entre peito e cotovelo, com um regresso mais lento que a mão.
            float brace=Curve(age/.36f,.26f)*(special?1.24f:1f);
            float settle=Curve((age-.095f)/.36f,.39f)*(special?1.18f:1f);
            float turn=Mathf.Clamp(35-yaw,-26,48)*.92f+step*3-check*5+focus*3+4.8f*brace-1.9f*settle;
            Torso(turn,aim*.20f+impact*6-3.1f*brace+1.6f*settle+check*1.2f+focus*3.8f,
                  flinch*8-step*2.4f+check*3-2.5f*brace+1.6f*settle,aim*.47f+impact*5);
            var pivot=Centre;
            float pulse=.62f*attack+.38f*brace-.24f*settle;
            // No primeiro quadro o impulso do acessório é instantâneo.
            // Amortecer só na apresentação e manter as duas pegas solidárias.
            kick*=Smooth(age/.065f);
            var offset=V(.178f+.015f*step+.019f*check+.014f*brace+.011f*focus,
                -.117f-.046f*motion-.036f*jump+.008f*breath-.044f*impact+.038f*focus+.017f*pulse-.027f*check,
                .276f-.018f*motion-.019f*kick-.009f*pulse+.023f*focus+.008f*settle);
            var tilt=Quaternion.Euler(aim*.71f,0,0);
            var facing=Quaternion.Euler(aim+5+11*motion+10*jump+impact*6-6*kick-7*pulse-5*focus+12*flinch,
                -24-6*motion-9*check+step*3+focus*7,-6+step*6+flinch*12-18*check-7*jump+focus*4);
            sr.localRotation=facing;
            sr.localPosition=pivot+tilt*offset;
            group.localPosition=sr.localPosition;group.localRotation=facing;group.localScale=sr.localScale;
            ElencoHands.LinceSupport(l,morphL,load);
            ConstrainPair();
            sr.localPosition=group.localPosition;
            Finish(V(1.05f+.24f*brace+.15f*focus,-.66f+.17f*brace,.18f+.27f*brace+.19f*focus),
                   V(-.57f-.18f*focus,-.91f,.06f+.14f*brace));
        }
        static Vector3 Correct(Transform a,Transform b,Transform c,Vector3 target)
        {
            float reach=(Vector3.Distance(a.position,b.position)+Vector3.Distance(b.position,c.position))*.968f;
            Vector3 v=target-a.position;
            return Vector3.ClampMagnitude(v,reach)-v;
        }
        void ConstrainPair()
        {
            for(int i=0;i<5;i++){
                group.position+=Correct(shoulderL,elbowL,palmL,wl.position);
                group.position+=Correct(shoulderR,elbowR,palmR,wr.position);
            }
        }
        void Finish(Vector3 hintR,Vector3 hintL)
        {
            Fit(shoulderR,elbowR,palmR,wr,cuffR,root.rotation*hintR,false);
            Fit(shoulderL,elbowL,palmL,wl,cuffL,root.rotation*hintL,true);
        }
        // O cotovelo está na interseção de duas esferas. Os comprimentos vêm
        // do esqueleto já animado, inclusive no crescimento do reaparecimento.
        void Fit(Transform a,Transform b,Transform c,Transform target,Transform cuff,Vector3 pole,bool left)
        {
            Vector3 ab=b.position-a.position,bc=c.position-b.position,offset=target.position-a.position;
            float upper=ab.magnitude,lower=bc.magnitude;
            float length=Mathf.Clamp(offset.magnitude,Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
            Vector3 direction=offset.normalized;
            Vector3 bend=Vector3.ProjectOnPlane(pole,direction).normalized;
            if(bend.sqrMagnitude<.1f)bend=Vector3.ProjectOnPlane(root.right,direction).normalized;
            float x=(length*length+upper*upper-lower*lower)/(2*length);
            float y=Mathf.Sqrt(Mathf.Max(0,upper*upper-x*x));
            Vector3 end=direction*x+bend*y;
            a.rotation=Quaternion.FromToRotation(ab,end)*a.rotation;
            b.rotation=Quaternion.FromToRotation(c.position-b.position,target.position-b.position)*b.rotation;
            var fore=(c.position-b.position).normalized;
            cuff.SetPositionAndRotation(c.position,Quaternion.LookRotation(fore,Vector3.ProjectOnPlane(root.up,fore).normalized));
        }
    }
}
