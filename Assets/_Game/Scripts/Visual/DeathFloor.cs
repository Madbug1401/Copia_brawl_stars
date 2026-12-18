using UnityEngine;
using B = UnityEngine.HumanBodyBones;

namespace FPSLAN
{
    /// <summary>
    /// Contacto com o chão em terceira pessoa para os modelos sem ElencoFeet (Riot, Mr.S e Ekko).
    /// Na morte mantém a cabeça, o tronco, as mãos e os pés acima do chão. No Mr.S e no Ekko (soles=true)
    /// também impede que as solas entrem no chão em repouso e na locomoção. Só apresentação.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class DeathFloor : MonoBehaviour
    {
        Animator m_Anim;
        Transform m_Root;
        ModelWeaponHolder m_Holder;
        float m_W;
        /// <summary>Levanta o corpo quando a sola entraria no chão (Mr.S e Ekko).</summary>
        public bool soles;
        // Da articulação dos dedos e do tornozelo até à base da sola (medido em Play Mode, repouso).
        const float ToesToSole = 0.031f, AnkleToSole = 0.141f;

        // Amostra das solas, costas e braços (o mesmo sistema do Lince, Lupus e N.Cage).
        ElencoFeet m_Feet;
        SlidePose m_Slide;
        bool m_Riot;
        int m_GroundedId;
        float m_Air, m_Fallen;

        public void Setup(Animator anim, Transform root, ModelWeaponHolder holder)
        {
            m_Anim = anim; m_Root = root; m_Holder = holder;
        }

        /// <summary>Liga a amostra das solas (Characters/&lt;id&gt;_Soles). A Riot só a usa na morte e no deslize.</summary>
        public void UseSoles(string id, SkinnedMeshRenderer body, SlidePose slide)
        {
            if (body == null) return;
            m_Feet = ElencoFeet.Create(id, m_Root, m_Anim, body);
            m_Slide = slide;
            m_Riot = id == "shotgunner";
            foreach (var p in m_Anim.parameters)
                if (p.name == "Grounded" && p.type == AnimatorControllerParameterType.Bool) m_GroundedId = p.nameHash;
        }

        void LateUpdate()
        {
            if (m_Anim == null || m_Root == null || m_Holder == null) return;
            if (m_Feet != null)
            {
                bool dead = !m_Holder.holding;
                bool grounded = m_GroundedId == 0 || m_Anim.GetBool(m_GroundedId);
                m_Air = Mathf.MoveTowards(m_Air, grounded ? 0f : 1f, Time.deltaTime * 6.7f);
                m_Fallen = dead ? m_Fallen + Time.deltaTime : 0f;
                bool sliding = m_Slide != null && m_Slide.Weight > 0.001f;
                // A corrida aprovada da Riot fica intacta: só morte e deslize.
                if (!m_Riot || dead || sliding) m_Feet.Apply(grounded, dead, m_Air, m_Fallen, 0f);
                return;
            }
            m_W = Mathf.MoveTowards(m_W, m_Holder.holding ? 0f : 1f, Time.deltaTime * 6f);
            float s = m_Root.lossyScale.y;
            if (s < 0.05f) return;
            float ground = m_Root.position.y;
            var up = Vector3.up;
            var hips = m_Anim.GetBoneTransform(B.Hips);
            if (hips == null) return;
            if (soles && m_W < 1f)
            {
                // Base das solas estimada a partir dos dedos e do tornozelo.
                float sole = float.MaxValue;
                foreach (var (bone, depth) in new[] { (B.LeftToes, ToesToSole), (B.RightToes, ToesToSole), (B.LeftFoot, AnkleToSole), (B.RightFoot, AnkleToSole) })
                {
                    var t = m_Anim.GetBoneTransform(bone);
                    if (t != null) sole = Mathf.Min(sole, t.position.y - depth * s);
                }
                if (sole < ground) hips.position += up * ((ground - sole) * (1f - m_W));
            }
            if (m_W <= 0f) return;

            // 1. Tronco e cabeça: sobe o corpo inteiro o necessário.
            float lift = 0f;
            void Need(B bone, float radius)
            {
                var t = m_Anim.GetBoneTransform(bone);
                if (t != null) lift = Mathf.Max(lift, ground + radius * s - t.position.y);
            }
            Need(B.Hips, 0.10f); Need(B.Spine, 0.11f); Need(B.Chest, 0.12f); Need(B.Head, 0.13f);
            if (lift > 0f) hips.position += up * (lift * m_W);

            // 2. Braços: roda o braço no ombro até a mão ficar pousada no chão.
            Raise(B.LeftUpperArm, B.LeftHand, ground + 0.035f * s);
            Raise(B.RightUpperArm, B.RightHand, ground + 0.035f * s);
            // 3. Pernas: a bota não atravessa o chão durante a queda.
            Raise(B.LeftUpperLeg, B.LeftFoot, ground + 0.07f * s);
            Raise(B.RightUpperLeg, B.RightFoot, ground + 0.07f * s);
        }

        void Raise(B shoulderBone, B handBone, float floor)
        {
            var shoulder = m_Anim.GetBoneTransform(shoulderBone);
            var hand = m_Anim.GetBoneTransform(handBone);
            if (shoulder == null || hand == null || hand.position.y >= floor) return;
            var v = hand.position - shoulder.position;
            var axis = Vector3.Cross(v, Vector3.up);
            if (axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            float lo = 0f, hi = 120f;
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) * 0.5f;
                float y = shoulder.position.y + (Quaternion.AngleAxis(mid, axis) * v).y;
                if (y >= floor) hi = mid; else lo = mid;
            }
            shoulder.rotation = Quaternion.AngleAxis(hi * m_W, axis) * shoulder.rotation;
        }
    }
}
