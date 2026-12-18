using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Só a Riot, só na 1.ª pessoa: os braços do próprio modelo (prefab shotgunner_fparms) seguram a caçadeira.
    /// As mãos estilizadas do <see cref="ViewModelRig"/> continuam a ser calculadas (balanço, sprint, bombear,
    /// recarga), mas ficam invisíveis e servem de alvo: a mão direita segue a arma, a esquerda segue a mão de apoio.
    /// Os pulsos usam a calibração de ModelWeaponHolder. RiotGloveMesh articula as luvas da vista do jogador.
    /// </summary>
    public class RiotFirstPersonArms : MonoBehaviour
    {
        // Calibração da 3.ª pessoa aprovada (ModelWeaponHolder.FollowRiotStride), no espaço da arma, escala 1.
        public static Vector3 RightPalm = new Vector3(0.11970f, -0.01332f, -0.11400f);
        public static Vector3 LeftPalm = new Vector3(-0.08400f, -0.08100f, -0.04200f);
        public static Quaternion RightRot = new Quaternion(-0.079692f, -0.324982f, -0.578868f, 0.743604f);
        public static Quaternion LeftRot = new Quaternion(0.542587f, 0.068123f, 0.837086f, -0.015671f);
        /// <summary>Cotovelos (espaço do balanço): para baixo e para fora, fora da mira.</summary>
        public static Vector3 ElbowR = new Vector3(.46f, -.48f, -.22f), ElbowL = new Vector3(-.16f, -.59f, -.12f);
        /// <summary>Rotação extra das mãos (afinação da 1.ª pessoa), aplicada depois da da 3.ª pessoa.</summary>
        public static Quaternion RightExtra = Quaternion.identity, LeftExtra = Quaternion.identity;
        /// <summary>Mão de apoio fora do guarda-mão (recarga): afasta-se da arma para os dedos não a atravessarem.</summary>
        public static Vector3 LeftAway = new Vector3(0f, .032f, .018f);
        /// <summary>Deslocamento fino de cada pulso, no espaço da arma (afinação da 1.ª pessoa).</summary>
        public static Vector3 RightNudge = Vector3.zero, LeftNudge = Vector3.zero;
        /// <summary>Super: a mão de apoio recua no guarda-mão enquanto a arma sobe, para não tapar a mira.</summary>
        public static Vector3 RaiseBack = new Vector3(0f, -.00055f, -.006f);
        /// <summary>Subida da arma no Super (0..1), definida pelo ViewModelRig.</summary>
        [System.NonSerialized] public float raise;

        Animator m_Anim;
        Transform m_Sway, m_Gun, m_HandL;
        RiotGloveMesh m_RightGlove, m_LeftGlove;
        float m_Release;
        Vector3 m_HandLRest;

        /// <summary>Distância (m) entre o pulso pedido e o alcançado no último fotograma (diagnóstico).</summary>
        [System.NonSerialized] public float rightError, leftError;
        [System.NonSerialized] public Vector3 rightGoal, leftGoal;

        public void Setup(Animator anim, Transform sway, Transform gun, Transform handL, Quaternion supportRot)
        {
            m_Anim = anim;
            m_Sway = sway;
            m_Gun = gun;
            m_HandL = handL;
            m_RightGlove = new RiotGloveMesh(anim.transform,false);
            m_LeftGlove = new RiotGloveMesh(anim.transform,true);
            m_HandLRest = handL != null ? handL.localPosition : Vector3.zero;
        }

        static readonly (HumanBodyBones bone, Quaternion pose)[] Fingers =
        {
            (HumanBodyBones.LeftMiddleProximal, new Quaternion(0.679201f, -0.297216f, 0.264771f, 0.616640f)),
            (HumanBodyBones.RightMiddleProximal, new Quaternion(-0.370763f, -0.273546f, -0.227177f, -0.857962f)),
            (HumanBodyBones.LeftThumbProximal, new Quaternion(0.447497f, -0.462308f, 0.165798f, 0.747348f)),
            (HumanBodyBones.RightThumbProximal, new Quaternion(0.067418f, -0.394264f, 0.202354f, -0.893904f)),
            (HumanBodyBones.LeftIndexProximal, new Quaternion(-0.187308f, 0.764779f, 0.397112f, 0.471519f)),
            (HumanBodyBones.LeftRingProximal, new Quaternion(-0.282517f, 0.761369f, 0.393411f, 0.430963f)),
            (HumanBodyBones.LeftLittleProximal, new Quaternion(-0.345196f, 0.776592f, 0.330664f, 0.410372f)),
            (HumanBodyBones.RightIndexProximal, new Quaternion(0.326756f, 0.770713f, 0.030735f, -0.546156f)),
            (HumanBodyBones.RightRingProximal, new Quaternion(0.462743f, 0.701787f, 0.182076f, -0.510110f)),
            (HumanBodyBones.RightLittleProximal, new Quaternion(0.550647f, 0.661218f, 0.205304f, -0.466294f)),
        };

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || m_Anim == null || m_Gun == null) return;
            var gr = m_Gun.rotation;
            // As posições referem-se à malha da vista do jogador, no espaço local do acessório.
            // Conservamos o percurso de recarga e a animação criados no ViewModelRig.
            rightGoal = m_Gun.TransformPoint(RightPalm / 1.30f + RightNudge);
            var rr = gr * RightRot * RightExtra;
            Vector3 delta = m_HandL ? m_HandL.localPosition - m_HandLRest : Vector3.zero;
            float drop = Mathf.Max(0f,-delta.y);
            float travel = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.025f,.095f,drop));
            m_Release = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.068f,.097f,drop));
            float slide = Mathf.Clamp(delta.z*.23f,-.016f,.004f);
            var seated = new Vector3(0f,delta.y,slide) + RaiseBack * raise;
            var free = delta + LeftAway;
            // Na recarga a palma acompanha a referência e os dedos fecham sobre o adereço.
            var lp = m_HandLRest + Vector3.Lerp(seated,free,travel);
            // Roda a luva inteira com o pulso para manter o centro da imagem livre no Super.
            var roll = Quaternion.AngleAxis(25f * raise, Vector3.forward);
            var lr = gr * roll * LeftRot * LeftExtra;
            leftGoal = m_Gun.TransformPoint(lp + roll * (LeftPalm/1.30f) + LeftNudge);
            m_Anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            m_Anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            m_Anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
            m_Anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
            m_Anim.SetIKPosition(AvatarIKGoal.RightHand, rightGoal);
            m_Anim.SetIKRotation(AvatarIKGoal.RightHand, rr);
            m_Anim.SetIKPosition(AvatarIKGoal.LeftHand, leftGoal);
            m_Anim.SetIKRotation(AvatarIKGoal.LeftHand, lr);
            m_Anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 1f);
            m_Anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 1f);
            m_Anim.SetIKHintPosition(AvatarIKHint.RightElbow, m_Sway.TransformPoint(ElbowR));
            m_Anim.SetIKHintPosition(AvatarIKHint.LeftElbow, m_Sway.TransformPoint(ElbowL + Vector3.right * (.285f * raise)));
            foreach (var f in Fingers)
                if (m_Anim.GetBoneTransform(f.bone) != null) m_Anim.SetBoneLocalRotation(f.bone, f.pose);
        }

        void OnDestroy()
        {
            m_LeftGlove?.Dispose();
            m_RightGlove?.Dispose();
        }

        void LateUpdate()
        {
            if (m_Anim == null) return;
            var r = m_Anim.GetBoneTransform(HumanBodyBones.RightHand);
            var l = m_Anim.GetBoneTransform(HumanBodyBones.LeftHand);
            // Orientação estável em relação à referência da vista do jogador. O IK continua
            // a conduzir cotovelos, mangas e pulsos durante toda a sequência.
            if (m_Gun && m_RightGlove != null && m_LeftGlove != null)
            {
                var k=m_Gun.lossyScale.x;
                var gr=m_Gun.rotation;
                m_RightGlove.SetPose(m_Gun.position,gr,k,0f);
                var leftRotation=gr*Quaternion.AngleAxis(25f*raise,Vector3.forward);
                m_LeftGlove.SetPose(leftGoal-leftRotation*(LeftPalm*(k/1.30f)),leftRotation,k,m_Release,raise);
            }
            if (r != null) rightError = Vector3.Distance(r.position, rightGoal);
            if (l != null) leftError = Vector3.Distance(l.position, leftGoal);
        }
    }
}
