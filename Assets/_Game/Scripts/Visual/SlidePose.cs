using UnityEngine;
using B = UnityEngine.HumanBodyBones;

namespace FPSLAN
{
    /// <summary>
    /// Deslize em terceira pessoa: entrada, deslize e saída por cima do Animator Humanoid.
    /// Só apresentação. A mecânica (PlayerMotor.Crouch) decide quando há deslize; este componente
    /// apenas lê <see cref="sliding"/>. Não toca na cápsula, na velocidade, nas hitboxes nem na rede.
    /// As direções são dadas no espaço do personagem, por isso a mesma pose serve os seis esqueletos.
    /// Corre antes do ModelWeaponHolder, que depois encaixa as mãos nos objetos sobre o corpo já deitado.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class SlidePose : MonoBehaviour
    {
        /// <summary>Pedido de deslize (definido pela CrouchPose no jogo, ou pelo ensaio local).</summary>
        [System.NonSerialized] public bool sliding;
        /// <summary>Peso atual da pose (0 de pé, 1 deitado no deslize).</summary>
        public float Weight => m_W;

        Animator m_Anim;
        Transform m_Root, m_SocketR, m_SocketL;
        float m_W, m_T, m_Exit;
        bool m_Was;

        public const float EnterTime = 0.12f, ExitTime = 0.24f;

        public void Setup(Animator anim, Transform root)
        {
            m_Anim = anim;
            m_Root = root;
            m_SocketR = root.Find("WeaponR");
            m_SocketL = root.Find("WeaponL");
        }

        void LateUpdate()
        {
            if (m_Anim == null || m_Root == null) return;
            float dt = Time.deltaTime;
            if (sliding && !m_Was) { m_T = 0f; m_Exit = 0f; }
            if (!sliding && m_Was) m_Exit = 0f;
            m_Was = sliding;
            if (sliding) { m_T += dt; m_W = Mathf.MoveTowards(m_W, 1f, dt / EnterTime); }
            else { m_Exit += dt; m_W = Mathf.MoveTowards(m_W, 0f, dt / ExitTime); }
            if (m_W <= 0.0001f) return;
            Apply(Mathf.SmoothStep(0f, 1f, m_W));
        }

        void Aim(B bone, B child, Vector3 dir, float w)
        {
            var a = m_Anim.GetBoneTransform(bone);
            var b = m_Anim.GetBoneTransform(child);
            if (a == null || b == null) return;
            var cur = b.position - a.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            var want = Vector3.Slerp(cur.normalized, dir.normalized, w);
            a.rotation = Quaternion.FromToRotation(cur, want) * a.rotation;
        }

        void AimFoot(B foot, B toes, Vector3 dir, float w)
        {
            var a = m_Anim.GetBoneTransform(foot);
            if (a == null) return;
            var t = m_Anim.GetBoneTransform(toes);
            Vector3 cur = t != null ? t.position - a.position : a.rotation * Vector3.forward;
            if (cur.sqrMagnitude < 1e-8f) return;
            var want = Vector3.Slerp(cur.normalized, dir.normalized, w);
            a.rotation = Quaternion.FromToRotation(cur, want) * a.rotation;
        }

        void Apply(float w)
        {
            var hips = m_Anim.GetBoneTransform(B.Hips);
            if (hips == null) return;
            var right = m_Root.right; var up = m_Root.up; var fwd = m_Root.forward;

            // Antes de mexer: referência dos objetos em relação ao peito (a Riot segura-os por IK neste passo).
            var chest = m_Anim.GetBoneTransform(B.UpperChest) ?? m_Anim.GetBoneTransform(B.Chest) ?? m_Anim.GetBoneTransform(B.Spine);
            Matrix4x4 before = chest != null ? chest.localToWorldMatrix : Matrix4x4.identity;
            Pose sr = m_SocketR != null ? new Pose(m_SocketR.position, m_SocketR.rotation) : default;
            Pose sl = m_SocketL != null ? new Pose(m_SocketL.position, m_SocketL.rotation) : default;

            // Pequena vibração no deslize e um "assentar" no fim da entrada.
            float buzz = Mathf.Sin(m_T * 41f) * 0.6f * w;
            float settle = Mathf.Sin(Mathf.Clamp01(m_T / 0.25f) * Mathf.PI) * 4f;

            // 1. Tronco reclinado para trás.
            float lean = 44f * w + settle * w + buzz;
            hips.rotation = Quaternion.AngleAxis(-lean, right) * hips.rotation;

            // 2. Pernas: a direita estendida à frente, a esquerda dobrada por baixo.
            Aim(B.RightUpperLeg, B.RightLowerLeg, fwd * 0.93f - up * 0.30f + right * 0.06f, w);
            Aim(B.RightLowerLeg, B.RightFoot, fwd * 0.98f - up * 0.10f + right * 0.03f, w);
            AimFoot(B.RightFoot, B.RightToes, fwd * 0.55f + up * 0.83f, w);
            Aim(B.LeftUpperLeg, B.LeftLowerLeg, fwd * 0.80f - up * 0.42f - right * 0.36f, w);
            Aim(B.LeftLowerLeg, B.LeftFoot, -fwd * 0.82f - up * 0.22f - right * 0.40f, w);
            AimFoot(B.LeftFoot, B.LeftToes, -fwd * 0.30f + up * 0.05f - right * 0.95f, w);

            // 3. O peito volta a olhar em frente; a cabeça acompanha a mira.
            if (chest != null) chest.rotation = Quaternion.AngleAxis(20f * w, right) * chest.rotation;
            var head = m_Anim.GetBoneTransform(B.Head);
            if (head != null) head.rotation = Quaternion.AngleAxis(16f * w, right) * head.rotation;

            // 4. Baixa a anca até o calcanhar da frente e a perna dobrada tocarem no chão.
            float ground = m_Root.position.y;
            float lowest = float.MaxValue;
            foreach (var b in new[] { B.RightFoot, B.RightToes, B.LeftLowerLeg, B.LeftFoot, B.LeftToes })
            {
                var t = m_Anim.GetBoneTransform(b);
                if (t != null) lowest = Mathf.Min(lowest, t.position.y);
            }
            // Esqueletos sem osso dos dedos: estima a ponta da bota a partir do tornozelo.
            foreach (var (foot, toes, dir) in new[] { (B.LeftFoot, B.LeftToes, -fwd * 0.30f + up * 0.05f - right * 0.95f), (B.RightFoot, B.RightToes, fwd * 0.55f + up * 0.83f) })
            {
                var f = m_Anim.GetBoneTransform(foot);
                if (f != null && m_Anim.GetBoneTransform(toes) == null)
                    lowest = Mathf.Min(lowest, f.position.y + (dir.normalized * (0.13f * m_Root.lossyScale.y)).y - 0.02f * m_Root.lossyScale.y);
            }
            if (lowest < float.MaxValue)
            {
                // A malha do sapato e da canela fica alguns centímetros abaixo das articulações.
                float margin = 0.045f * m_Root.lossyScale.y;
                float drop = (lowest - margin - ground) * w;
                hips.position -= up * drop;
            }

            // 5. Os objetos seguem o peito (as mãos são filhas do peito).
            if (chest != null)
            {
                var delta = chest.localToWorldMatrix * before.inverse;
                var rot = delta.rotation;
                if (m_SocketR != null) m_SocketR.SetPositionAndRotation(delta.MultiplyPoint3x4(sr.position), rot * sr.rotation);
                if (m_SocketL != null) m_SocketL.SetPositionAndRotation(delta.MultiplyPoint3x4(sl.position), rot * sl.rotation);
            }
        }
    }
}
