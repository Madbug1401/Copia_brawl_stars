using UnityEngine;
using UnityEngine.Rendering;
using B=UnityEngine.HumanBodyBones;
namespace FPSLAN
{
    // O casaco é a malha recortada do próprio Lince. O cotovelo segue o
    // pulso no espaço da câmara, sem esticar o tecido ou dobrar os dedos.
    [DefaultExecutionOrder(30000)]
    public sealed class LinceFirstPerson : MonoBehaviour
    {
        sealed class Arm
        {
            public Transform upper,lower,hand,wrist,cuff;
            public Quaternion restUpper,restLower,restHand;
            public Vector3 hint;
            public void Pose(Transform frame, Transform alternate=null)
            {
                upper.localRotation=restUpper;
                lower.localRotation=restLower;
                hand.localRotation=restHand;
                var target=alternate && alternate.gameObject.activeInHierarchy ? alternate : wrist;
                var dir=(target.position-frame.TransformPoint(hint)).normalized;
                var up=Vector3.ProjectOnPlane(frame.up,dir).normalized;
                upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,dir+frame.up*.08f)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,dir)*lower.rotation;
                upper.position+=target.position-hand.position;
                cuff.SetPositionAndRotation(target.position,Quaternion.LookRotation(dir,up));
            }
        }
        Arm right,left;
        Transform frame;
        public static bool Build(Transform sway,Transform r,Transform l,int layer)
        {
            var mesh=ElencoHands.Load("sniper","FPSuit");
            var source=Resources.Load<GameObject>("Characters/sniper");
            if(!mesh || !source || !r || !l)return false;
            var go=Instantiate(source,sway,false);
            go.name="Lince_FP_Model";
            var a=go.GetComponentInChildren<Animator>();
            var skin=go.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!a || !skin || mesh.bindposeCount!=skin.bones.Length){Destroy(go);return false;}
            a.Rebind();a.Update(0f);a.enabled=false;
            go.transform.localScale*=.85f/1.085f;
            skin.sharedMesh=mesh;
            skin.updateWhenOffscreen=true;
            skin.shadowCastingMode=ShadowCastingMode.Off;
            skin.receiveShadows=false;
            var rig=go.AddComponent<LinceFirstPerson>();
            rig.frame=sway;
            Arm Bind(bool isLeft, Transform t)
            {
                var upper=a.GetBoneTransform(isLeft?B.LeftUpperArm:B.RightUpperArm);
                var lower=a.GetBoneTransform(isLeft?B.LeftLowerArm:B.RightLowerArm);
                var hand=a.GetBoneTransform(isLeft?B.LeftHand:B.RightHand);
                var name=isLeft?"CuffL":"CuffR";
                var cuff=OrganicMesh.AttachShared(go.transform,name,ElencoHands.Load("sniper",name),false);
                return new Arm{upper=upper,lower=lower,hand=hand,wrist=t.Find("Wrist"),cuff=cuff,
                    restUpper=upper.localRotation,restLower=lower.localRotation,restHand=hand.localRotation,
                    hint=isLeft?new Vector3(-.43f,-.66f,.08f):new Vector3(.52f,-.46f,-.03f)};
            }
            rig.left=Bind(true,l);rig.right=Bind(false,r);
            foreach(var child in go.GetComponentsInChildren<Transform>(true))child.gameObject.layer=layer;
            rig.LateUpdate();
            return true;
        }
        Transform alternateWrist;
        public void BindAlternate(Transform alternateHand)
        {
            alternateWrist=alternateHand.Find("Wrist");
        }
        void LateUpdate()
        {
            left.Pose(frame);
            right.Pose(frame,alternateWrist);
        }
    }
}