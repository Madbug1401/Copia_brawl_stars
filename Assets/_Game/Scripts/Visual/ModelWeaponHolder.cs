using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Segura a arma (de primitivas) com as mãos de um modelo humanoide, por IK.
    /// A arma é posicionada à frente do peito, apontada para onde o jogador olha (pitch), com coice ao disparar;
    /// as mãos vão ter à arma (mão direita ao punho, esquerda ao cano nas armas de duas mãos).
    /// Assim as animações (paradas, a correr, a saltar) não precisam de saber que arma o personagem tem.
    /// Adicionado em runtime pelo <see cref="CharacterRig"/> ao objeto do Animator (o controller precisa de "IK Pass").
    /// </summary>
    public class ModelWeaponHolder : MonoBehaviour
    {
        enum Grip { TwoHanded, OneHandedRight, Dual, OneHandedLeft }

        Animator m_Anim;
        Transform m_Root, m_WeaponR, m_WeaponL;
        Grip m_Grip;
        float m_SupportZ;            // ponto do cano onde pousa a mão esquerda (espaço local da arma)
        Vector3 m_SupportLocal;      // ponto "Support" do modelo 3D da arma, se existir
        float m_KickR, m_KickL;
        float m_Weight;
        bool m_FromHands;            // animações já seguram a arma (ex.: Mixamo "Rifle"): a arma segue as mãos

        /// <summary>Parâmetro do Animator que indica animações com a arma nas mãos (criado pelo CharacterModelBuilder).</summary>
        public const string HoldsWeaponParam = "HoldsWeapon";
        /// <summary>Do pulso (alvo de IK da mão direita) ao punho da arma, no espaço da arma. Público para afinar em Play.</summary>
        public static Vector3 GripFromWrist = new Vector3(0f, -0.05f, 0.04f);
        /// <summary>Rotação das mãos em relação à arma (direita no punho, esquerda no apoio). Públicas para afinar.</summary>
        public static Vector3 RightHandEuler = new Vector3(30f, -45f, -90f), LeftHandEuler = new Vector3(20f, -60f, 180f);

        /// <summary>Inclinação da mira em graus (positivo = a olhar para baixo).</summary>
        [System.NonSerialized] public float pitch;
        /// <summary>false enquanto morto: larga a arma (IK desliga e a arma esconde-se).</summary>
        [System.NonSerialized] public bool holding = true;

        // Pontos de referência, em metros, no espaço do personagem (x = direita, y = cima, z = frente),
        // medidos a partir do centro do corpo do Animator (bodyPosition, à altura da anca).
        static readonly Vector3 ShoulderR = new Vector3(0.13f, 0.40f, 0.02f);
        static readonly Vector3 ShoulderL = new Vector3(-0.13f, 0.40f, 0.02f);

        public void Setup(Animator anim, Transform root, Transform weaponR, Transform weaponL, RigStyle style)
        {
            m_Anim = anim;
            m_Root = root;
            m_WeaponR = weaponR;
            m_WeaponL = weaponL;
            switch (style)
            {
                case RigStyle.DualSMG:
                case RigStyle.DualSprayCans:
                case RigStyle.DualRevolvers:
                case RigStyle.DualExplosives: m_Grip = Grip.Dual; break;
                case RigStyle.Bow: m_Grip = Grip.OneHandedLeft; break;
                case RigStyle.SprayCan: m_Grip = Grip.OneHandedRight; break;
                default: m_Grip = Grip.TwoHanded; break;
            }
            m_SupportZ = style == RigStyle.Sniper ? 0.2f : style == RigStyle.Shotgun ? 0.16f : 0.1f;
            m_SupportLocal = new Vector3(0f, -0.02f, m_SupportZ);
            if (weaponR != null)
                foreach (var t in weaponR.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Support") { m_SupportLocal = weaponR.InverseTransformPoint(t.position); break; }
            m_Weight = 1f;
            // Mr.S e Ekko: os objetos assentam na palma depois do IK (apenas apresentação).
            m_Seat = m_Grip == Grip.Dual && (style == RigStyle.DualSMG || style == RigStyle.DualSprayCans);
            m_Cans = style == RigStyle.DualSprayCans;
            foreach (var p in anim.parameters) if (p.name == HoldsWeaponParam) m_FromHands = m_Grip == Grip.TwoHanded;
        }

        /// <summary>
        /// Arma presa à mão direita da animação, mas sempre a apontar para a mira (aimFwd); a mão esquerda vai ao
        /// ponto de apoio da arma. Roda o conjunto à volta do peito para olhar para cima/baixo e aplica o coice.
        /// Devolve os alvos de IK das duas mãos. Partilhado com a vista em 1.ª pessoa.
        /// </summary>
        public static void HoldFromHands(Animator anim, Transform weapon, Vector3 supportLocal, Vector3 pivot, Quaternion pitchRot,
            Vector3 aimFwd, Vector3 upRef, float kick, out Vector3 rPos, out Quaternion rRot, out Vector3 lPos, out Quaternion lRot, Vector3 handOffset = default)
        {
            rPos = anim.GetIKPosition(AvatarIKGoal.RightHand);
            rPos = pivot + pitchRot * (rPos - pivot) + handOffset;

            var fwd = (pitchRot * aimFwd).normalized;
            var up = Vector3.ProjectOnPlane(upRef, fwd);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            var rot = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(-10f * kick, 0f, 0f);
            rRot = rot * Quaternion.Euler(RightHandEuler);
            lRot = rot * Quaternion.Euler(LeftHandEuler);
            rPos += -fwd * 0.06f * kick + up.normalized * 0.01f * kick;   // coice
            // O apoio foi medido no espaço local da arma, que pode estar escalada.
            var supportOffset = weapon != null ? Vector3.Scale(supportLocal, weapon.lossyScale) : supportLocal;
            var gripOffset = rot * GripFromWrist;
            var leftOffset = gripOffset + rot * supportOffset;
            // As poses de corrida podem afastar o pulso direito do alcance do braço esquerdo.
            // Ajusta o conjunto às duas cadeias, mantendo o cano alinhado com a mira.
            for (int i = 0; i < 4; i++)
            {
                rPos += ReachCorrection(anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                    HumanBodyBones.LeftHand, rPos + leftOffset);
                rPos += ReachCorrection(anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                    HumanBodyBones.RightHand, rPos);
            }
            var pos = rPos + gripOffset;
            if (weapon != null) weapon.SetPositionAndRotation(pos, rot);
            lPos = pos + rot * supportOffset;
        }

        static Vector3 ReachCorrection(Animator anim, HumanBodyBones upper, HumanBodyBones lower,
            HumanBodyBones hand, Vector3 target, float extension = .97f)
        {
            var shoulder = anim.GetBoneTransform(upper);
            var elbow = anim.GetBoneTransform(lower);
            var wrist = anim.GetBoneTransform(hand);
            if (shoulder == null || elbow == null || wrist == null) return Vector3.zero;
            float reach = (Vector3.Distance(shoulder.position, elbow.position) +
                Vector3.Distance(elbow.position, wrist.position)) * extension;
            var delta = target - shoulder.position;
            return shoulder.position + Vector3.ClampMagnitude(delta, reach) - target;
        }

        /// <summary>Coice de um disparo. hand: 0 direita, 1 esquerda, -1 ambas.</summary>
        public void Kick(float amount, int hand)
        {
            if (hand != 1) m_KickR = Mathf.Max(m_KickR, amount);
            if (hand != 0) m_KickL = Mathf.Max(m_KickL, amount);
        }

        // Apenas a Riot em terceira pessoa. A passada do próprio clip conduz a pose.
        static readonly int SpeedId = Animator.StringToHash("Speed");

        internal bool riotRun;

        void SwingShoulder(HumanBodyBones bone, Quaternion swing)
        {
            var clavicle = m_Anim.GetBoneTransform(bone);
            if (clavicle != null) m_Anim.SetBoneLocalRotation(bone, swing * clavicle.localRotation);
        }

        void PoseFinger(HumanBodyBones bone, Quaternion pose, float blend)
        {
            var joint = m_Anim.GetBoneTransform(bone);
            if (joint != null) m_Anim.SetBoneLocalRotation(bone, Quaternion.Slerp(joint.localRotation, pose, blend));
        }

        // Apenas apresentação. Os eventos chegam pela mesma rig que desenha o modelo.
        float m_RiotAction = 10f, m_RiotDuration = .45f, m_RiotHit = 10f;
        float m_RiotAir, m_RiotLand, m_RiotClock;
        float m_RiotRecharge, m_RiotRechargeLength, m_RiotReloadLength;
        bool m_RiotSuper, m_RiotGrounded = true;

        internal void ConfigureRiot(BrawlerDefinition b)
        {
            riotRun = true;
            m_RiotRechargeLength = Mathf.Max(.1f, b.primary.reloadTimePerCharge);
            m_RiotReloadLength = Mathf.Clamp(b.animations.reloadDuration,.1f,m_RiotRechargeLength);
        }

        internal void RiotAttack(bool super, float duration)
        {
            m_RiotAction = 0f;
            m_RiotDuration = Mathf.Max(.15f, duration);
            m_RiotSuper = super;
        }

        internal void RiotDamage() => m_RiotHit = 0f;

        internal void RiotPrimaryFlash()
        {
            // Os observadores só recebem o evento visual. Nunca altera nem consulta as cargas.
            if (!m_RiotSuper) m_RiotRecharge = m_RiotRechargeLength;
        }

        internal void RiotTick(float dt, bool grounded)
        {
            if (!holding)
            {
                m_RiotAction = m_RiotHit = 10f;
                m_RiotRecharge = m_RiotAir = m_RiotLand = 0f;
                m_RiotGrounded = true;
                return;
            }
            m_RiotClock = (m_RiotClock + dt) % 3f;
            m_RiotAction += dt;
            m_RiotHit += dt;
            m_RiotRecharge = Mathf.Max(0f, m_RiotRecharge - dt);
            m_RiotLand = Mathf.MoveTowards(m_RiotLand,0f,dt*4f);
            if (grounded && !m_RiotGrounded) m_RiotLand = 1f;
            m_RiotGrounded = grounded;
            m_RiotAir = Mathf.MoveTowards(m_RiotAir,grounded ? 0f : 1f,dt*7f);
        }

        static float Gesture(float t, float peak)
        {
            if (t <= 0f || t >= 1f) return 0f;
            return Mathf.SmoothStep(0f,1f,t < peak ? t/peak : (1f-t)/(1f-peak));
        }

        void FollowRiotStride(Quaternion yaw, Vector3 body)
        {
            if (!holding || m_Anim.GetCurrentAnimatorStateInfo(0).IsName("Dead")) return;
            float speed = m_Anim.GetFloat(SpeedId);
            float run = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2.2f,6.5f,speed));
            float walk = Mathf.Clamp01(speed/2.2f) * (1f-run);
            float air = Mathf.SmoothStep(0f,1f,m_RiotAir);
            float land = Mathf.Sin(m_RiotLand*Mathf.PI);
            float breathe = Mathf.Sin(m_RiotClock * (2f*Mathf.PI/3f)) * (1f-run) * (1f-air);
            float action = Gesture(m_RiotAction / m_RiotDuration, .21f);
            float power = m_RiotSuper ? action : 0f;
            float hit = Gesture(m_RiotHit/.35f,.24f);
            float reload = Gesture(1f - m_RiotRecharge/m_RiotReloadLength,.55f) * (1f-action) * (1f-hit);
            float settle = Gesture(1f - m_RiotRecharge/m_RiotReloadLength,.78f) * reload;
            float liftBack = Gesture(m_RiotAction/m_RiotDuration,.43f);
            Vector3 feet = m_Anim.GetIKPosition(AvatarIKGoal.RightFoot)-m_Anim.GetIKPosition(AvatarIKGoal.LeftFoot);
            float stride = Mathf.Clamp(Vector3.Dot(feet,yaw*Vector3.forward)/.72f,-1f,1f) * (run+.55f*walk) * (1f-air);
            float lift = (1f-stride*stride) * (run+.5f*walk) * (1f-air);

            // Movimento complementar sobre o clip Humanoid. Não altera a raiz de jogo.
            var swing = Quaternion.Euler(-6f*action-4f*power, -7f*stride + 4f*reload, 2.5f*stride + 5f*hit);
            SwingShoulder(HumanBodyBones.LeftShoulder,swing);
            SwingShoulder(HumanBodyBones.RightShoulder,swing);
            SwingShoulder(HumanBodyBones.Chest,Quaternion.Euler(
                1.3f*breathe + 4f*air + 5f*land - 4f*action - 5f*power + 8f*reload - 5f*settle - 6f*hit,
                7f*liftBack + 8f*power - 10f*reload + 8f*hit, -7f*hit - 3f*reload));
            SwingShoulder(HumanBodyBones.Head,Quaternion.Euler(7f*reload+4f*hit-3f*air, -4f*liftBack, 4f*hit));

            float tilt = 10f + 5f*walk + 12f*run + 3f*lift + 9f*air + 6f*land
                - 14f*action - 13f*power + 24f*reload - 14f*settle + 10f*hit + 1.2f*breathe;
            var orientation = yaw * Quaternion.Euler(0f,-50f+3f*stride + 8f*action - 6f*power - 10f*reload + 4f*settle,0f)
                * Quaternion.Euler(tilt + Mathf.Clamp(pitch,-55f,55f)*.52f,0f,-4f*stride + 22f*reload - 10f*hit + 8f*power);
            var point = body + yaw * new Vector3(.15f+.022f*stride - .033f*reload,
                .20f-.03f*run+.025f*lift+.008f*breathe + .04f*air-.035f*land+.04f*action+.038f*power-.04f*hit,
                .215f-.043f*stride+.03f*reload - .05f*settle);
            point -= orientation * Vector3.forward * (.038f*action-.012f*power);
            // A escala varia durante o reaparecimento. Mantém a referência das palmas.
            float scale = m_Root.lossyScale.x;
            point = body + (point-body)*scale;
            m_Anim.SetIKPositionWeight(AvatarIKGoal.RightHand,1f);
            m_Anim.SetIKPositionWeight(AvatarIKGoal.LeftHand,1f);
            const float weight = 1f;

            // Offsets visuais calibrados para as luvas da Riot. Referência no espaço do acessório.
            var rightPalm = new Vector3(0.11970f, -0.01332f, -0.11400f);
            var leftPalm = new Vector3(-0.08400f, -0.08100f, -0.04200f);
            rightPalm *= scale;
            leftPalm *= scale;
            point += yaw * Vector3.forward * (.090f * scale);
            var offset = orientation * (Vector3.Scale(m_SupportLocal, m_WeaponR.lossyScale) + leftPalm);
            for (int i = 0; i < 3; ++i)
            {
                point += ReachCorrection(m_Anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                    HumanBodyBones.LeftHand, point + offset);
                point += ReachCorrection(m_Anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                    HumanBodyBones.RightHand, point + orientation * rightPalm);
            }
            var rot = orientation;
            m_WeaponR.SetPositionAndRotation(point, rot);
            m_Anim.SetIKPosition(AvatarIKGoal.RightHand, m_WeaponR.position + rot * (weight * rightPalm));
            m_Anim.SetIKPosition(AvatarIKGoal.LeftHand, m_WeaponR.TransformPoint(m_SupportLocal) + rot * (weight * leftPalm));
            m_Anim.SetIKRotation(AvatarIKGoal.RightHand, rot * new Quaternion(-0.079692f, -0.324982f, -0.578868f, 0.743604f));
            m_Anim.SetIKRotation(AvatarIKGoal.LeftHand, rot * new Quaternion(0.542587f, 0.068123f, 0.837086f, -0.015671f));
            // Rotação local das falanges na hierarquia específica da Riot.
            PoseFinger(HumanBodyBones.LeftMiddleProximal, new Quaternion(0.679201f, -0.297216f, 0.264771f, 0.616640f), weight);
            PoseFinger(HumanBodyBones.RightMiddleProximal, new Quaternion(-0.370763f, -0.273546f, -0.227177f, -0.857962f), weight);
            PoseFinger(HumanBodyBones.LeftThumbProximal, new Quaternion(0.447497f, -0.462308f, 0.165798f, 0.747348f), weight);
            PoseFinger(HumanBodyBones.RightThumbProximal, new Quaternion(0.067418f, -0.394264f, 0.202354f, -0.893904f), weight);
            PoseFinger(HumanBodyBones.LeftIndexProximal, new Quaternion(-0.187308f, 0.764779f, 0.397112f, 0.471519f), weight);
            PoseFinger(HumanBodyBones.LeftRingProximal, new Quaternion(-0.282517f, 0.761369f, 0.393411f, 0.430963f), weight);
            PoseFinger(HumanBodyBones.LeftLittleProximal, new Quaternion(-0.345196f, 0.776592f, 0.330664f, 0.410372f), weight);
            PoseFinger(HumanBodyBones.RightIndexProximal, new Quaternion(0.326756f, 0.770713f, 0.030735f, -0.546156f), weight);
            PoseFinger(HumanBodyBones.RightRingProximal, new Quaternion(0.462743f, 0.701787f, 0.182076f, -0.510110f), weight);
            PoseFinger(HumanBodyBones.RightLittleProximal, new Quaternion(0.550647f, 0.661218f, 0.205304f, -0.466294f), weight);
            m_Anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            m_Anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
        }

        internal ElencoPose elenco;
        bool m_EvaluateElenco;
        void LateUpdate()
        {
            if (ekkoSkin) PoseEkko();
            else if (spraySkin) PoseSpray();
            else if (m_Seat) SeatObjects();
            if (!m_EvaluateElenco) return;
            m_EvaluateElenco = false;
            elenco?.Solve(pitch, m_KickR, m_KickL);
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || m_Anim == null || m_Root == null) return;
            float dt = Time.deltaTime;
            m_Weight = Mathf.MoveTowards(m_Weight, holding ? 1f : 0f, dt * 6f);
            m_KickR = Mathf.MoveTowards(m_KickR, 0f, dt * 7f);
            m_KickL = Mathf.MoveTowards(m_KickL, 0f, dt * 7f);
            SetActive(m_WeaponR, holding);
            SetActive(m_WeaponL, holding);
            if (elenco != null)
            {
                m_EvaluateElenco = true;
                return;
            }

            var body = m_Anim.bodyPosition;
            var yaw = m_Root.rotation;
            var aim = yaw * Quaternion.Euler(Mathf.Clamp(pitch, -55f, 55f) * 0.8f, 0f, 0f);

            if (m_FromHands)
            {
                var chest = m_Anim.GetBoneTransform(HumanBodyBones.Chest);
                var pivot = chest != null ? chest.position : body + Vector3.up * 0.4f;
                var pr = Quaternion.AngleAxis(Mathf.Clamp(pitch, -55f, 55f) * 0.85f, yaw * Vector3.right);
                HoldFromHands(m_Anim, m_WeaponR, m_SupportLocal, pivot, pr, yaw * Vector3.forward, yaw * Vector3.up, m_KickR, out var rp, out var rr, out var lp, out var lr);
                foreach (var g in new[] { AvatarIKGoal.RightHand, AvatarIKGoal.LeftHand })
                {
                    m_Anim.SetIKPositionWeight(g, m_Weight);
                    m_Anim.SetIKRotationWeight(g, m_Weight);
                }
                m_Anim.SetIKPosition(AvatarIKGoal.RightHand, rp); m_Anim.SetIKRotation(AvatarIKGoal.RightHand, rr);
                m_Anim.SetIKPosition(AvatarIKGoal.LeftHand, lp); m_Anim.SetIKRotation(AvatarIKGoal.LeftHand, lr);
                // a cabeça acompanha a mira
                var head = m_Anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    m_Anim.SetLookAtWeight(m_Weight, 0f, 0.7f, 0f, 0.5f);
                    m_Anim.SetLookAtPosition(head.position + aim * Vector3.forward * 10f);
                }
                return;
            }

            switch (m_Grip)
            {
                case Grip.TwoHanded:
                    // espingarda ao ombro direito, a apontar para a mira
                    PlaceWeapon(m_WeaponR, body + yaw * ShoulderR, aim, new Vector3(-0.05f, -0.12f, 0.25f), m_KickR);
                    HandTo(AvatarIKGoal.RightHand, m_WeaponR, Vector3.zero);
                    HandTo(AvatarIKGoal.LeftHand, m_WeaponR, m_SupportLocal);
                    Elbow(AvatarIKHint.RightElbow, body + yaw * new Vector3(0.38f, 0.12f, -0.12f));
                    Elbow(AvatarIKHint.LeftElbow, body + yaw * new Vector3(-0.28f, 0.1f, 0.1f));
                    if (riotRun && m_WeaponR != null) FollowRiotStride(yaw, body);
                    break;
                case Grip.OneHandedRight:
                    PlaceWeapon(m_WeaponR, body + yaw * ShoulderR, aim, new Vector3(0.1f, -0.16f, 0.36f), m_KickR);
                    HandTo(AvatarIKGoal.RightHand, m_WeaponR, Vector3.zero);
                    m_Anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                    Elbow(AvatarIKHint.RightElbow, body + yaw * new Vector3(0.4f, 0.1f, -0.05f));
                    break;
                case Grip.OneHandedLeft:
                    PlaceWeapon(m_WeaponL, body + yaw * ShoulderL, aim, new Vector3(-0.08f, -0.12f, 0.4f), m_KickL);
                    HandTo(AvatarIKGoal.LeftHand, m_WeaponL, Vector3.zero);
                    m_Anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                    Elbow(AvatarIKHint.LeftElbow, body + yaw * new Vector3(-0.4f, 0.1f, -0.05f));
                    break;
                case Grip.Dual when dualActor && holding:
                    PoseDual(body, yaw, aim);
                    break;
                case Grip.Dual when m_Seat && minigun != null:
                    // Minigun às duas mãos: a direita na pega traseira, a esquerda por baixo do cano.
                    PlaceWeapon(m_WeaponR, body + yaw * ShoulderR, aim, new Vector3(0.02f, -0.22f, 0.30f), m_KickR);
                    SeatTarget(AvatarIKGoal.RightHand, minigun, MinigunGrip, false, false);
                    SeatTarget(AvatarIKGoal.LeftHand, minigun, MinigunSupport, true, true);
                    Elbow(AvatarIKHint.RightElbow, body + yaw * new Vector3(0.38f, 0.05f, -0.1f));
                    Elbow(AvatarIKHint.LeftElbow, body + yaw * new Vector3(-0.35f, -0.05f, 0.05f));
                    break;
                case Grip.Dual:
                    PlaceWeapon(m_WeaponR, body + yaw * ShoulderR, aim, new Vector3(0.12f, -0.18f, 0.36f), m_KickR);
                    PlaceWeapon(m_WeaponL, body + yaw * ShoulderL, aim, new Vector3(-0.12f, -0.18f, 0.36f), m_KickL);
                    if (m_Seat)
                    {
                        SeatTarget(AvatarIKGoal.RightHand, m_WeaponR, Vector3.zero, false, false);
                        SeatTarget(AvatarIKGoal.LeftHand, m_WeaponL, Vector3.zero, true, false);
                    }
                    else
                    {
                        HandTo(AvatarIKGoal.RightHand, m_WeaponR, Vector3.zero);
                        HandTo(AvatarIKGoal.LeftHand, m_WeaponL, Vector3.zero);
                    }
                    Elbow(AvatarIKHint.RightElbow, body + yaw * new Vector3(0.4f, 0.1f, -0.05f));
                    Elbow(AvatarIKHint.LeftElbow, body + yaw * new Vector3(-0.4f, 0.1f, -0.05f));
                    break;
            }
        }

        // ---------------------------------------------------------- Mr.S e Ekko: objetos na palma
        // Só apresentação: a posição de jogo, os disparos e as colisões não dependem disto.
        // Mr.S e Ekko. Os pés animados marcam a passada, sem um segundo relógio de marcha.
        internal bool dualActor;
        float m_Air, m_Land, m_Breath, m_Stance, m_LiftR, m_LiftL, m_Reaction, m_Slide;
        float m_ActionTime, m_PowerTime, m_Exchange, m_Transfer;
        bool m_OnFloor = true;

        internal void DualAction(bool power, float duration)
        {
            m_ActionTime = Mathf.Max(.15f, duration);
            if (power) m_PowerTime = m_ActionTime;
        }

        internal void DualTick(float dt, bool grounded, float slide, bool special, float hurt)
        {
            if (!holding)
            {
                m_Air = m_Land = m_Stance = m_LiftR = m_LiftL = m_Reaction = 0f;
                m_ActionTime = m_PowerTime = m_Exchange = m_Transfer = m_KickL = m_KickR = 0f;
                m_OnFloor = true;
                return;
            }
            m_Slide = slide;
            m_Breath = (m_Breath + dt) % 3.2f;
            if (grounded && !m_OnFloor) m_Land = 1f;
            m_OnFloor = grounded;
            m_Land = Mathf.MoveTowards(m_Land, 0f, dt * 3.7f);
            m_Air = Mathf.MoveTowards(m_Air, grounded ? 0f : 1f, dt * 7f);
            m_ActionTime = Mathf.Max(0f, m_ActionTime - dt);
            m_PowerTime = Mathf.Max(0f, m_PowerTime - dt);
            m_Stance = Mathf.MoveTowards(m_Stance, m_ActionTime > .1f ? 1f : 0f, dt * 8f);
            m_Reaction = Mathf.Lerp(m_Reaction, hurt, 1f - Mathf.Exp(-24f * dt));
            float follow = 1f - Mathf.Exp(-28f * dt);
            m_LiftR = Mathf.Lerp(m_LiftR, m_KickR, follow);
            m_LiftL = Mathf.Lerp(m_LiftL, m_KickL, follow);
            m_Exchange = Mathf.MoveTowards(m_Exchange, special && minigun != null ? 1f : 0f, dt / .35f);
            m_Transfer = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.30f, .70f, m_Exchange));
        }

        internal bool ShowPair => m_Exchange <= .30f;
        internal bool ShowSpecial => m_Exchange >= .70f;

        // O eixo local de cada clavícula vem do avatar. A rotação pedida está no espaço do jogador.
        void TurnJoint(HumanBodyBones bone, float bow, float twist, float roll)
        {
            var joint = m_Anim.GetBoneTransform(bone);
            if (joint == null || joint.parent == null) return;
            var frame = Quaternion.Inverse(joint.parent.rotation) * m_Root.rotation;
            SwingShoulder(bone, frame * Quaternion.Euler(bow, twist, roll) * Quaternion.Inverse(frame));
        }

        void PoseDual(Vector3 body, Quaternion yaw, Quaternion aim)
        {
            float scale = Mathf.Max(.001f, m_Root.lossyScale.x);
            float speed = m_Anim.GetFloat(SpeedId);
            float motion = Mathf.Clamp01(speed / 6f) * (1f - m_Slide);
            float air = Mathf.SmoothStep(0f, 1f, m_Air);
            float land = Gesture(m_Land, .67f);
            float brace = Mathf.SmoothStep(0f, 1f, m_Stance);
            float power = Mathf.SmoothStep(0f, 1f, m_PowerTime / .14f) * brace;
            float breath = Mathf.Sin(m_Breath * (Mathf.PI / 1.6f)) * (1f - motion);
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.Min(m_Exchange, 1f - m_Exchange) / .30f);
            var feet = m_Anim.GetIKPosition(AvatarIKGoal.RightFoot) - m_Anim.GetIKPosition(AvatarIKGoal.LeftFoot);
            float stride = Mathf.Clamp(Vector3.Dot(feet, yaw * Vector3.forward) / (.65f * scale), -1f, 1f)
                         * motion * (1f - air) * (1f - .70f * brace) * (1f - .75f * m_Transfer);
            float load = m_Cans ? 0f : (.4f + .6f * m_Transfer);
            float flex = (3f + 2.5f * load) * motion + 5f * land + 2f * air + 4f * drop;
            TurnJoint(HumanBodyBones.Chest, flex + load * 3f + breath - 3f * brace - 4f * m_Reaction,
                5f * stride - 9f * m_Transfer + 4f * m_Reaction, -2.8f * stride + 3f * m_Transfer);
            TurnJoint(HumanBodyBones.Head, -flex * .45f, -2.5f * stride + 5f * m_Transfer, stride);
            float raise = brace * .053f + power * .021f + .008f * breath + .038f * air
                - .047f * land - .032f * motion - .11f * drop - .03f * m_Reaction;
            void Arm(bool left)
            {
                float side = left ? -1f : 1f;
                float phase = -side * stride;
                float lift = left ? m_LiftL : m_LiftR;
                float elbow = (m_Cans ? .42f : .39f) + .043f * air + .03f * brace + .025f * phase;
                TurnJoint(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder,
                    -3f * brace + 2f * lift, -side * (5f * phase + 3f * brace), side * (2.5f * phase + 2f * air - 2f * land));
                var hint = new Vector3(side * elbow, .09f + raise * .7f + .033f * phase, -.07f + .086f * phase);
                var support = left ? new Vector3(-.36f, -.04f, .12f) : new Vector3(.40f, .04f, -.11f);
                Elbow(left ? AvatarIKHint.LeftElbow : AvatarIKHint.RightElbow,
                    body + yaw * (Vector3.Lerp(hint, support + Vector3.up * raise, m_Transfer) * scale));
                var socket = left ? m_WeaponL : m_WeaponR;
                var shoulder = left ? ShoulderL : ShoulderR;
                float spread = (m_Cans ? .113f : .104f) + .022f * phase + .025f * air - .028f * brace;
                var offset = new Vector3(side * spread, -.18f + raise + .034f * phase + lift * .014f,
                    .35f + phase * (m_Cans ? .096f : .077f) + .04f * brace - .044f * lift - .085f * drop);
                var rotation = aim * Quaternion.Euler(10f * motion - 6f * brace + 21f * drop - lift * 6f,
                    -side * (4f * brace + 2f * phase), side * ((m_Cans ? 9f : 5f) * phase - 4f * air + 5f * power));
                socket.SetPositionAndRotation(body + (yaw * shoulder + aim * offset) * scale, rotation);
            }
            Arm(false);
            Arm(true);

            if(spraySkin){
                SetWrist(AvatarIKGoal.RightHand,m_WeaponR.TransformPoint(ElencoHands.Anchor("sprayer",false)));
                SetWrist(AvatarIKGoal.LeftHand,m_WeaponL.TransformPoint(ElencoHands.Anchor("sprayer",true)));
                return;
            }
            var right = Wrist(m_WeaponR, Vector3.zero, false, false);
            var left = Wrist(m_WeaponL, Vector3.zero, true, false);
            if (m_Transfer > 0f && minigun != null)
            {
                // Os dois apoios movem-se em conjunto até ficarem ao alcance dos dois braços.
                var position = body + yaw * (new Vector3(.236f, .035f + .35f * raise - .04f * drop,
                    .197f - .022f * m_LiftR) * scale);
                var rotation = aim * Quaternion.Euler(-5f + 12f * drop - 3f * m_LiftR, -42f, -4f);
                minigun.SetPositionAndRotation(position, rotation);
                var rear = Wrist(minigun, MinigunGrip, false, false);
                var front = Wrist(minigun, MinigunSupport, true, true);
                var correction = Vector3.zero;
                for (int i = 0; i < 3; ++i)
                {
                    correction += ReachCorrection(m_Anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                        HumanBodyBones.LeftHand, front + correction, ekkoSkin ? .79f : .97f);
                    correction += ReachCorrection(m_Anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                        HumanBodyBones.RightHand, rear + correction);
                }
                minigun.position += correction;
                right = Vector3.Lerp(right, rear + correction, m_Transfer);
                left = Vector3.Lerp(left, front + correction, m_Transfer);
            }
            SetWrist(AvatarIKGoal.RightHand, right);
            SetWrist(AvatarIKGoal.LeftHand, left);
        }

        Vector3 Wrist(Transform item, Vector3 local, bool left, bool under)
        {
            if (ekkoSkin)
            {
                if (item == minigun)
                    return item.TransformPoint(left ? StylizedHands.TopBar + ekkoSupport
                        : MinigunGrip + RearRotation * ekkoR);
                return item.TransformPoint(PairOffset + PairRotation * (left ? ekkoL : ekkoR));
            }
            SeatFrame(item, left, under, out var F, out var P);
            float a = m_HandLen[left ? 1 : 0];
            return item.TransformPoint(local) - F * (a * .62f) - P * (a * .16f + GripRadius(item, under));
        }

        void SetWrist(AvatarIKGoal goal, Vector3 wrist)
        {
            m_Anim.SetIKPositionWeight(goal, m_Weight);
            m_Anim.SetIKPosition(goal, wrist);
            m_Anim.SetIKRotationWeight(goal, 0f);
        }

        bool m_Seat, m_Cans;
        /// <summary>Raiz da Minigun do Ekko enquanto o especial está ativo (definida pela CharacterRig).</summary>
        [System.NonSerialized] public Transform minigun;
        static readonly Vector3 MinigunGrip = new Vector3(0f, -0.02f, -0.02f), MinigunSupport = new Vector3(0f, -0.147f, 0.45f);
        readonly float[] m_HandLen = { 0.08f, 0.08f };
        static readonly float[] BendUnder = { 30f, 55f, 40f }, BendCanIndex = { 20f, 35f, 30f }, BendTrigger = { 25f, 50f, 30f }, BendWrap = { 60f, 85f, 55f };
        static readonly HumanBodyBones[] FingersL = { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal };
        static readonly HumanBodyBones[] FingersR = { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal };

        // Referencial pedido para a mão: F do pulso para os nós dos dedos, P para fora da palma.
        void SeatFrame(Transform weapon, bool left, bool under, out Vector3 F, out Vector3 P)
        {
            var fwd = weapon.forward; var up = weapon.up; var right = weapon.right;
            if (under)
            {
                // Por baixo do cano: palma para cima, dedos a atravessar para o lado de fora.
                P = up;
                F = (right * 0.75f + fwd * 0.55f - up * 0.1f).normalized;
                return;
            }
            float s = left ? -1f : 1f;
            P = (-s * right).normalized;
            // Nós dos dedos para a frente e um pouco para baixo: o punho fecha à volta da pega.
            F = (fwd * 0.9f - up * (m_Cans ? 0.05f : 0.35f) + s * right * 0.05f).normalized;
        }

        float GripRadius(Transform weapon, bool under)
        {
            float k = weapon.lossyScale.x;
            if (under) return 0.06f * k;
            return (m_Cans ? 0.054f : 0.017f) * k;
        }

        void SeatTarget(AvatarIKGoal goal, Transform weapon, Vector3 local, bool left, bool under)
        {
            if (weapon == null || !weapon.gameObject.activeInHierarchy) { m_Anim.SetIKPositionWeight(goal, 0f); m_Anim.SetIKRotationWeight(goal, 0f); return; }
            SetWrist(goal, Wrist(weapon, local, left, under));
        }

        SkinnedMeshRenderer ekkoSkin;
        Mesh ekkoBody, ekkoSleeves;
        Transform ekkoRight, ekkoLeft, ekkoFront;
        Vector3 ekkoR, ekkoL, ekkoSupport;
        internal static readonly Vector3 PairOffset = new Vector3(0f,.009f,-.019f);
        internal static readonly Quaternion PairRotation = Quaternion.Euler(15f,0,0);
        static readonly Quaternion RearRotation = Quaternion.Euler(10f,0,0);
        static readonly Quaternion SupportRotation = Quaternion.identity;
        static Vector3 Anchor(Transform hand)
        {
            return Vector3.Scale(hand.localScale,hand.Find("Wrist").localPosition);
        }

        internal void SetupEkko(HandPalette palette)
        {
            var skin = m_Root.Find("Model")?.GetComponentInChildren<SkinnedMeshRenderer>();
            var jacket = ElencoHands.Load("gunslinger","Sleeves");
            if (!skin || !jacket || jacket.bindposeCount != skin.bones.Length) return;
            ekkoSkin = skin;
            ekkoBody = skin.sharedMesh;
            ekkoSleeves = jacket;
            ekkoRight = StylizedHands.BuildHand(m_Root,HandPose.Pistol,false,.028f,palette);
            ekkoLeft = StylizedHands.BuildHand(m_Root,HandPose.Pistol,true,.028f,palette);
            ekkoFront = StylizedHands.BuildBarHand(m_Root,palette);
            ekkoR = Anchor(ekkoRight);
            ekkoL = Anchor(ekkoLeft);
            ekkoSupport = Anchor(ekkoFront);
            ekkoFront.gameObject.SetActive(false);
        }

        void PoseEkko()
        {
            var mesh = holding ? ekkoSleeves : ekkoBody;
            if (ekkoSkin.sharedMesh != mesh) ekkoSkin.sharedMesh = mesh;
            float t = minigun ? m_Transfer : 0f;
            ekkoRight.gameObject.SetActive(holding);
            ekkoLeft.gameObject.SetActive(holding && t < .5f);
            ekkoFront.gameObject.SetActive(holding && t >= .5f);
            if (!holding) return;

            // Rodar o plano do braço no eixo ombro-pulso mantém a pega e os comprimentos.
            if (t > 0f)
            {
                var upper = m_Anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var lower = m_Anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                var palm = m_Anim.GetBoneTransform(HumanBodyBones.LeftHand);
                var axis = (palm.position - upper.position).normalized;
                var bend = Vector3.ProjectOnPlane(lower.position - upper.position, axis);
                var outward = Vector3.ProjectOnPlane(-m_Root.right - .92f * m_Root.up, axis);
                if (bend.sqrMagnitude > 1e-6f && outward.sqrMagnitude > .01f)
                {
                    var keep = palm.rotation;
                    float angle = Vector3.SignedAngle(bend, outward, axis);
                    upper.rotation = Quaternion.AngleAxis(angle * Mathf.SmoothStep(0f,1f,t), axis) * upper.rotation;
                    palm.rotation = keep;
                }
            }

            void Bind(Transform hand,Transform gun,bool left)
            {
                var rot = gun.rotation * PairRotation;
                float scale = gun.lossyScale.x / m_Root.lossyScale.x;
                if (t > 0f)
                {
                    rot = Quaternion.Slerp(rot,minigun.rotation * (left ? SupportRotation : RearRotation),t);
                    scale = Mathf.Lerp(scale,minigun.lossyScale.x / m_Root.lossyScale.x,t);
                }
                var wrist = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                hand.localScale = new Vector3(left && hand != ekkoFront ? -scale : scale,scale,scale);
                hand.rotation = rot;
                var anchor = left ? (t < .5f ? ekkoL : ekkoSupport) : ekkoR;
                hand.position = wrist.position - rot * (anchor * (scale * m_Root.lossyScale.x));
                if (t == 0f) gun.position = hand.position - gun.TransformVector(PairOffset);
            }
            Bind(ekkoRight,m_WeaponR,false);
            Bind(t < .5f ? ekkoLeft : ekkoFront,m_WeaponL,true);
        }

        SkinnedMeshRenderer spraySkin, sprayR, sprayL;
        Mesh sprayBody, sprayJacket;
        Transform sprayWristR, sprayWristL;
        internal void SetupSpray()
        {
            var r=ElencoHands.Load("sprayer","HandR");
            var l=ElencoHands.Load("sprayer","HandL");
            var jacket=ElencoHands.Load("sprayer","Sleeves");
            var skin=m_Root.Find("Model")?.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!r || !l || !jacket || !skin || jacket.bindposeCount!=skin.bones.Length)return;
            spraySkin=skin; sprayBody=skin.sharedMesh; sprayJacket=jacket;
            sprayWristR=m_Anim.GetBoneTransform(HumanBodyBones.RightHand);
            sprayWristL=m_Anim.GetBoneTransform(HumanBodyBones.LeftHand);
            ElencoHands.Spawn(m_WeaponR,"sprayer",false,r,out sprayR);
            ElencoHands.Spawn(m_WeaponL,"sprayer",true,l,out sprayL);
        }
        void PoseSpray()
        {
            // Em queda o modelo completo volta a conduzir as mãos.
            var mesh=holding?sprayJacket:sprayBody;
            if(spraySkin.sharedMesh!=mesh)spraySkin.sharedMesh=mesh;
            if(!holding)return;
            void Bind(Transform can,Transform wrist,bool left,SkinnedMeshRenderer fingers)
            {
                can.position=wrist.position-can.TransformVector(ElencoHands.Anchor("sprayer",left));
                ElencoHands.Open(fingers,Mathf.SmoothStep(0f,1f,m_Stance));
            }
            Bind(m_WeaponR,sprayWristR,false,sprayR);
            Bind(m_WeaponL,sprayWristL,true,sprayL);
        }
        void SeatObjects()
        {
            if (!holding || m_Weight < 0.5f) return;
            if (minigun != null && minigun.gameObject.activeInHierarchy)
            {
                SeatHand(false, minigun, MinigunGrip, false, dualActor);
                SeatHand(true, minigun, MinigunSupport, true, false);
                return;
            }
            SeatHand(false, m_WeaponR, Vector3.zero, false, true);
            SeatHand(true, m_WeaponL, Vector3.zero, false, true);
        }

        // Roda a mão para o referencial pedido, fecha os dedos à volta da pega e, se pedido,
        // traz o objeto para dentro da palma.
        void SeatHand(bool left, Transform weapon, Vector3 local, bool under, bool move)
        {
            if (weapon == null || !weapon.gameObject.activeInHierarchy) return;
            var hand = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var index = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var middle = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var little = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (little == null) little = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal);
            if (hand == null || index == null || middle == null || little == null) return;
            var fa = middle.position - hand.position;
            float a = fa.magnitude;
            if (a < 1e-4f) return;
            m_HandLen[left ? 1 : 0] = a;
            var across = index.position - little.position;
            var pa = left ? Vector3.Cross(across, fa) : Vector3.Cross(fa, across);
            if (pa.sqrMagnitude < 1e-8f) return;
            SeatFrame(weapon, left, under, out var F, out var P);
            // Na troca, roda os pulsos vazios antes de mostrar o equipamento.
            bool transfer = dualActor && minigun != null && m_Transfer > 0f && !ShowSpecial;
            if (transfer)
            {
                SeatFrame(minigun, left, left, out var nextF, out var nextP);
                F = Vector3.Slerp(F, nextF, m_Transfer);
                P = Vector3.Slerp(P, nextP, m_Transfer);
            }
            // 1. orientação da mão
            var now = Quaternion.LookRotation(fa.normalized, Vector3.ProjectOnPlane(pa, fa).normalized);
            var want = Quaternion.LookRotation(F, Vector3.ProjectOnPlane(P, F).normalized);
            hand.rotation = want * Quaternion.Inverse(now) * hand.rotation;
            // 2. dedos fechados à volta da pega (ângulos acumulados de cada falange)
            var axis = Vector3.Cross(F, P).normalized;
            var fingers = left ? FingersL : FingersR;
            for (int f = 0; f < 4; f++)
            {
                var bend = under ? BendUnder : m_Cans ? (f == 0 ? BendCanIndex : BendWrap) : (f == 0 ? BendTrigger : BendWrap);
                float cum = 0f;
                var bone = m_Anim.GetBoneTransform(fingers[f]);
                for (int j = 0; j < 3 && bone != null; j++)
                {
                    var next = j < 2 ? m_Anim.GetBoneTransform(fingers[f] + j + 1) : (bone.childCount > 0 ? bone.GetChild(0) : null);
                    cum += transfer && left ? Mathf.Lerp(bend[j], BendUnder[j], m_Transfer) : bend[j];
                    var dir = Quaternion.AngleAxis(cum, axis) * F;
                    Vector3 cur;
                    if (next != null) cur = next.position - bone.position;
                    else { var prev = bone.parent; cur = prev != null ? bone.position - prev.position : Vector3.zero; }
                    if (cur.sqrMagnitude > 1e-8f) bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
                    bone = j < 2 ? m_Anim.GetBoneTransform(fingers[f] + j + 1) : null;
                }
            }
            var thumb = m_Anim.GetBoneTransform(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            if (thumb != null) thumb.rotation = Quaternion.AngleAxis(18f, axis) * thumb.rotation;
            // 3. o objeto assenta no centro do punho
            if (move)
            {
                var palm = hand.position + F * (a * 0.62f) + P * (a * 0.16f + GripRadius(weapon, under));
                weapon.position += palm - weapon.TransformPoint(local);
            }
        }

        static void SetActive(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        /// <summary>Arma presa a um "ombro" e rodada com a mira; o coice empurra-a para trás e levanta o cano.</summary>
        void PlaceWeapon(Transform weapon, Vector3 shoulder, Quaternion aim, Vector3 offset, float kick)
        {
            if (weapon == null) return;
            var pos = shoulder + aim * (offset + new Vector3(0f, 0.01f, -0.07f) * kick);
            var rot = aim * Quaternion.Euler(-10f * kick, 0f, 0f);
            weapon.SetPositionAndRotation(pos, rot);
        }

        void HandTo(AvatarIKGoal goal, Transform weapon, Vector3 localPoint)
        {
            if (weapon == null) { m_Anim.SetIKPositionWeight(goal, 0f); return; }
            m_Anim.SetIKPositionWeight(goal, m_Weight);
            m_Anim.SetIKPosition(goal, weapon.TransformPoint(localPoint));
            m_Anim.SetIKRotationWeight(goal, 0f);
        }

        void Elbow(AvatarIKHint hint, Vector3 position)
        {
            m_Anim.SetIKHintPositionWeight(hint, m_Weight * 0.8f);
            m_Anim.SetIKHintPosition(hint, position);
        }
    }
}
