using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSLAN
{
    /// <summary>Estado lido pelo viewmodel em cada frame.</summary>
    public struct ViewFrame
    {
        public float speed;
        public bool grounded;
        public bool sprinting;
        public Vector2 look;
        public bool superReady;
        public float cooldown01;
        /// <summary>A deslizar (só apresentação).</summary>
        public bool sliding;
    }

    /// <summary>
    /// Primeira pessoa: mãos + arma do estilo do Brawler, presas à câmara. Animação procedural de bob, sway,
    /// recuo por cano, recarga (revólver a girar, nova dinamite, puxar a corda, bombear a caçadeira), sprint e Super.
    /// As mãos e antebraços são estilizados (StylizedHands), com as cores dos braços de cada personagem.
    /// </summary>
    public class ViewModelRig
    {
        public Transform Root { get; private set; }
        /// <summary>Mira (AimPoseLayer): Minigun ativa, mão que lança a seguir (Lupus) e gestos que cancelam a pose.</summary>
        public bool SuperModeActive => m_SuperMode;
        public int NextThrowSide => m_NextThrowSide;
        public bool AimBlocked => m_Melee >= 0f || (Style == RigStyle.DualExplosives && m_Throw < 0.8f);
        float m_SlideFP;
        public RigStyle Style { get; private set; }

        /// <summary>
        /// true = usa os braços do modelo 3D do personagem (IK). Desligado: os modelos gerados a partir de imagens têm
        /// dedos fundidos e não seguram a arma de forma convincente; as mãos estilizadas encaixam sempre.
        /// </summary>
        public static bool UseModelArms = false;

        /// <summary>Só a Riot (shotgunner): braços do próprio modelo na 1.ª pessoa (ver <see cref="RiotFirstPersonArms"/>).</summary>
        public static bool RiotModelArms = true;
        /// <summary>Riot: meio dos ombros do modelo no espaço do balanço. Público para afinar.</summary>
        public static Vector3 RiotShoulders = new Vector3(0f, -0.401f, 0.26f);
        /// <summary>Riot: escala extra dos braços do modelo (1 = proporção da 3.ª pessoa).</summary>
        public static float RiotArmsScale = 1f;
        RiotFirstPersonArms m_RiotArms;
        Transform m_RiotArmsRoot;
        Vector3 m_RiotArmsBase;
        /// <summary>Riot: quanto os ombros acompanham a arma quando ela sobe/recua (Super, recuo), para o braço não mostrar o corte.</summary>
        public static float RiotArmsFollow = 0.40f;
        /// <summary>
        /// Riot a deslizar: o balanço inclina (rolamento de 13°) e levantava o ombro esquerdo até ao canto do ecrã,
        /// mostrando a ponta cortada do braço. Os ombros descem e recuam durante o deslize (espaço do balanço).
        /// </summary>
        public static Vector3 RiotSlideShoulders = new Vector3(0f, -0.06f, -0.05f);

        Transform m_Sway, m_HandR, m_HandL, m_ArmR, m_ArmL, m_GunR, m_GunL;
        Transform m_Knife, m_KnifeHand, m_KnifeArm, m_UpperArmR;
        /// <summary>Arco: comprimento do antebraço que puxa a corda e ombro direito (espaço do balanço).</summary>
        const float BowForearmLength = 0.29f;
        /// <summary>Arco: mão que puxa a corda (raio da "pega" = corda, escala, rotação em relação ao arco e quanto o
        /// pulso se vira para o cotovelo). Públicas para afinar.</summary>
        public static float BowHandRadius = 0.012f, BowHandScale = 1f, BowHandAim = 0f;
        public static Vector3 BowHandEuler = new Vector3(0f, 160f, 0f);   // dedos enganchados na corda, à vista
        public static HandPose BowHandPose = HandPose.Fist;
        static readonly Vector3 BowShoulder = new Vector3(-0.36f, -0.26f, -0.3f);
        Vector3 m_KnifeRest;
        /// <summary>Cotovelo do braço da faca, no espaço do balanço.</summary>
        static readonly Vector3 KnifeElbow = new Vector3(0.42f, -0.72f, 0.05f);
        FirstPersonArms m_ModelArms;
        HandPalette m_Palette;
        // mão de apoio (caçadeira/sniper): ponto da arma e rotação da mão em relação à arma
        Transform m_SupportT;
        Quaternion m_SupportRot = Quaternion.identity;
        Quaternion m_HandRRestRot = Quaternion.identity, m_HandLRestRot = Quaternion.identity;
        Vector3 m_HandRRestPos, m_HandLRestPos;
        /// <summary>Quanto cada mão roda à volta do objeto para o pulso apontar ao cotovelo (0..1).</summary>
        float m_AimR = 0.5f, m_AimL = 0.5f;

        /// <summary>Sufixo do prefab dos braços em 1.ª pessoa (Resources/Characters/&lt;brawlerId&gt;_fparms).</summary>
        public const string FirstPersonArmsSuffix = "_fparms";
        /// <summary>Onde ficam os ombros do modelo, no espaço da câmara (abaixo e ligeiramente atrás).</summary>
        static readonly Vector3 ModelShoulders = new Vector3(0f, -0.36f, 0.3f);
        /// <summary>Braços da 1.ª pessoa um pouco maiores, para a mão esquerda chegar à frente da arma.</summary>
        const float ModelArmsScale = 1.12f;
        /// <summary>Animações com a arma nas mãos: onde fica a cabeça do modelo em relação à câmara. Público para afinar.</summary>
        public static Vector3 ModelHeadOffset = new Vector3(0.06f, -0.08f, -0.06f);
        WeaponModel m_WeaponR, m_WeaponL;
        Vector3 m_GunRRest, m_GunLRest;
        Quaternion m_GunRRot = Quaternion.identity, m_GunLRot = Quaternion.identity;
        readonly List<Renderer> m_WeaponRenderers = new List<Renderer>();
        Color m_Accent;

        float m_CageArrowReady;
        float m_Bob, m_KickR, m_KickL, m_Throw = 10f, m_Twirl = -1f, m_TwirlSide, m_Pump = 1f, m_Draw = 1f, m_Spray;
        float m_Land, m_SuperPulse, m_Raise, m_Melee = -1f, m_MeleeDuration = 0.3f, m_MeleeSwing;
        /// <summary>Dinamite: mão que lança a seguir (0 = direita) e a que está a lançar agora — alternam.</summary>
        int m_NextThrowSide, m_ThrowSide;
        Vector2 m_SwayV;
        bool m_WasGrounded = true;
        bool m_SuperGlowApplied;
        /// <summary>Cotovelos (fora do ecrã), no espaço do balanço. Públicos para afinar.</summary>
        public static Vector3 ElbowR = new Vector3(0.34f, -0.62f, -0.05f), ElbowL = new Vector3(-0.34f, -0.62f, -0.05f);
        Vector3 m_ElbowR = ElbowR, m_ElbowL = ElbowL;
        int m_Layer;

        // Especial em modo (Minigun do Ekko / tiro fatal armado da Lince)
        bool m_SuperMode;
        float m_Transform;          // 0 = armas normais, 1 = Minigun em posição
        WeaponModel m_Minigun;
        Transform m_MinigunHolder;
        Vector3 m_MinigunRest = new Vector3(.155f, -.327f, .34f);
        /// <summary>Onde as mãos agarram a Minigun (espaço do suporte): pega traseira e na alça superior.</summary>
        Vector3 m_MinigunGripR = new Vector3(0f, -0.13f, -0.06f), m_MinigunGripL = new Vector3(-0.02f, -0.06f, 0.3f);
        float m_MinigunSpin;

        // Recarga da caçadeira: mete um cartucho e bombeia
        float m_ShellReload = -1f;
        ElencoView m_Elenco;
        bool m_RiotView;
        bool m_LinceView;
        float m_LinceMove, m_LinceKick;
        float m_RiotSprint;
        bool m_DualActor;
        float m_DualSprint, m_DualAir, m_SprayBlend, m_BurstR, m_BurstL;
        Transform m_PairHand, m_SupportHand, m_BarForearm, m_BarUpper, m_BarWrist;
        const float BarForearm = .29f, BarUpper = .335f;
        Transform m_Shell;

        static bool s_Prewarmed;

        /// <summary>
        /// Pré-aquece (no menu, um personagem por frame) o que custa na 1.ª vez: carregar os modelos 3D das armas e
        /// gerar as malhas das mãos/braços (ficam em cache), e os visuais dos projéteis com modelo. Assim o spawn
        /// numa partida não engasga (a 1.ª vez com o Ekko chegava a ~1 s).
        /// </summary>
        public static System.Collections.IEnumerator PrewarmRoutine()
        {
            if (s_Prewarmed) yield break;
            s_Prewarmed = true;
            for (int i = 0; i < 10; i++) yield return null;   // deixa o menu/intro arrancar primeiro
            var host = new GameObject("[ViewModelPrewarm]");
            host.transform.position = new Vector3(0f, -500f, 0f);
            foreach (var b in BrawlerRegistry.All)
            {
                if (b == null) continue;
                ViewModelRig rig = null;
                try { rig = Build(b, host.transform, 0); }
                catch (System.Exception e) { Debug.LogException(e); }
                if (rig != null) { rig.Root.gameObject.SetActive(false); rig.Destroy(); }
                yield return null;
            }
            foreach (var style in new[] { ProjectileStyle.Arrow, ProjectileStyle.Tnt, ProjectileStyle.Dynamite })
            {
                try { ProjectileVisuals.Release(ProjectileVisuals.Take(style, Color.white, 1f, host.transform.position, Vector3.forward)); }
                catch (System.Exception e) { Debug.LogException(e); }
                yield return null;
            }
            Object.Destroy(host);
        }

        public static ViewModelRig Build(BrawlerDefinition b, Transform camera, int layer, SkinDefinition skin = null)
        {
            var vm = new ViewModelRig();
            vm.Create(b, camera, layer, skin);
            return vm;
        }

        void Create(BrawlerDefinition b, Transform camera, int layer, SkinDefinition skin)
        {
            Style = b != null ? b.firstPerson.rig : RigStyle.Generic;
            m_Layer = layer;
            m_RiotView = b != null && b.brawlerId == "shotgunner" && Style == RigStyle.Shotgun;
            m_DualActor = b != null && ((b.brawlerId == "sprayer" && Style == RigStyle.DualSprayCans)
                || (b.brawlerId == "gunslinger" && Style == RigStyle.DualSMG));
            m_Accent = skin != null && skin.overrideWeaponColor ? skin.weaponAccent : (b != null ? b.firstPerson.accentColor : Color.white);
            var baseLook = b != null && b.thirdPerson.look != null ? b.thirdPerson.look : new CharacterLook();
            var look = skin != null ? skin.ApplyTo(baseLook) : baseLook;
            m_Palette = StylizedHands.For(b, look);

            Root = new GameObject("ViewModel_" + Style).transform;
            Root.SetParent(camera, false);
            m_Sway = new GameObject("Sway").transform;
            m_Sway.SetParent(Root, false);

            var s = ShadowCastingMode.Off;

            switch (Style)
            {
                case RigStyle.DualRevolvers:
                    m_GunRRest = new Vector3(0.2f, -0.2f, 0.4f);
                    m_GunLRest = new Vector3(-0.2f, -0.2f, 0.4f);
                    m_GunR = Holder("GunR", m_GunRRest);
                    m_GunL = Holder("GunL", m_GunLRest);
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_WeaponL = WeaponModels.Build(Style, m_GunL, m_Accent, 1, s);
                    m_HandR = Hand(m_GunR, Grip(m_WeaponR, new Vector3(0f, -0.065f, -0.05f)), HandPose.Pistol, false, 0.022f, new Vector3(18f, 0f, 0f));
                    m_HandL = Hand(m_GunL, Grip(m_WeaponL, new Vector3(0f, -0.065f, -0.05f)), HandPose.Pistol, true, 0.022f, new Vector3(18f, 0f, 0f));
                    break;

                case RigStyle.DualSMG:
                    m_GunRRest = new Vector3(0.19f, -0.19f, 0.38f);
                    m_GunLRest = new Vector3(-0.19f, -0.19f, 0.38f);
                    m_GunR = Holder("SmgR", m_GunRRest);
                    m_GunL = Holder("SmgL", m_GunLRest);
                    m_GunR.localScale = m_GunL.localScale = Vector3.one * 0.85f;
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_WeaponL = WeaponModels.Build(Style, m_GunL, m_Accent, 1, s);
                    // modelo 3D: mão alta no punho (a membrana do polegar encosta à culatra, o indicador chega ao
                    // gatilho) e centrada no punho, que fica ~1.5 cm atrás da origem (medido na malha)
                    var smgGrip = m_DualActor ? ModelWeaponHolder.PairOffset : new Vector3(0f, 0.014f, -0.016f);
                    m_HandR = Hand(m_GunR, Grip(m_WeaponR, new Vector3(0f, -0.075f, -0.035f)) + (m_WeaponR.fromModel ? smgGrip : new Vector3(0f, -0.012f, 0f)), HandPose.Pistol, false, 0.028f, new Vector3(22f, 0f, 0f));
                    m_HandL = Hand(m_GunL, Grip(m_WeaponL, new Vector3(0f, -0.075f, -0.035f)) + (m_WeaponL.fromModel ? smgGrip : new Vector3(0f, -0.012f, 0f)), HandPose.Pistol, true, 0.028f, new Vector3(22f, 0f, 0f));
                    if (m_DualActor)
                    {
                        m_HandR.localRotation = m_HandL.localRotation = ModelWeaponHolder.PairRotation;
                        m_AimR = m_AimL = .12f;
                        m_ElbowR = new Vector3(.425f,-.565f,-.045f);
                        m_ElbowL = new Vector3(-.425f,-.565f,-.045f);
                    }
                    break;

                case RigStyle.DualSprayCans:
                    m_GunRRest = new Vector3(0.21f, -0.185f, 0.4f);
                    m_GunLRest = new Vector3(-0.21f, -0.185f, 0.4f);
                    m_GunR = Holder("CanR", m_GunRRest);
                    m_GunL = Holder("CanL", m_GunLRest);
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_WeaponL = WeaponModels.Build(Style, m_GunL, m_Accent, 1, s);
                    var rs=m_DualActor?ElencoHands.Load("sprayer","ViewR"):null;
                    var ls=m_DualActor?ElencoHands.Load("sprayer","ViewL"):null;
                    sprayView=rs && ls;
                    if(m_DualActor && !sprayView){
                        rs=ElencoHands.Load("sprayer","HandR");
                        ls=ElencoHands.Load("sprayer","HandL");
                    }
                    if(rs && ls){
                        m_GunRRest=new Vector3(.188f,-.177f,.388f);
                        m_GunLRest=new Vector3(-.188f,-.177f,.388f);
                        sprayDuration=b.animations.attackDuration;
                        spraySuperDuration=b.animations.superDuration;
                        m_HandR=ElencoHands.Spawn(m_GunR,"sprayer",false,rs,out sprayR);
                        m_HandL=ElencoHands.Spawn(m_GunL,"sprayer",true,ls,out sprayL);
                        if(sprayView){
                            m_HandR.Find("Wrist").localPosition=SprayViewWrist(false);
                            m_HandL.Find("Wrist").localPosition=SprayViewWrist(true);
                            m_GunRRest=new Vector3(.166f,-.158f,.385f);
                            m_GunLRest=new Vector3(-.166f,-.158f,.385f);
                        }
                    }else{
                        m_HandR = CanHand(m_GunR, m_WeaponR, false);
                        m_HandL = CanHand(m_GunL, m_WeaponL, true);
                    }
                    break;

                case RigStyle.DualExplosives:
                    m_GunRRest = new Vector3(0.22f, -0.2f, 0.4f);
                    m_GunLRest = new Vector3(-0.22f, -0.2f, 0.4f);
                    m_GunR = Holder("StickR", m_GunRRest);
                    m_GunL = Holder("StickL", m_GunLRest);
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_WeaponL = WeaponModels.Build(Style, m_GunL, m_Accent, 1, s);
                    if (m_WeaponR != null && m_WeaponR.fromModel && m_WeaponL != null && m_WeaponL.fromModel)
                        m_Elenco = ElencoView.Create(b, Style, m_GunR, m_GunL, out m_HandR, out m_HandL);
                    if (m_Elenco != null)
                    {
                        m_Palette.skin = new Color32(150, 82, 59, 255);
                        break;
                    }
                    m_HandR = ExplosiveHand(m_GunR, m_WeaponR, false);
                    m_HandL = ExplosiveHand(m_GunL, m_WeaponL, true);
                    break;

                case RigStyle.Bow:
                    m_GunLRest = new Vector3(-0.2f, -0.12f, 0.6f);
                    m_GunL = Holder("Bow", m_GunLRest);
                    m_GunL.localScale = Vector3.one * 0.85f;
                    m_GunLRot = Quaternion.Euler(0f, 6f, 16f);
                    m_GunL.localRotation = m_GunLRot;
                    m_WeaponL = WeaponModels.Build(Style, m_GunL, m_Accent, 1, s);
                    if (m_WeaponL != null && m_WeaponL.fromModel && m_WeaponL.nock != null)
                        m_Elenco = ElencoView.Create(b, Style, m_GunL, m_GunL, out m_HandR, out m_HandL);
                    if (m_Elenco != null)
                    {
                        m_GunL.localPosition = m_GunLRest = new Vector3(-.142f, -.153f, .68f);
                        m_GunL.localRotation = m_GunLRot = Quaternion.Euler(-2f, -25f, -13f);
                        m_GunL.localScale = Vector3.one * .96f;
                        m_Palette.skin = new Color32(120, 62, 48, 255);
                        m_ElbowR = new Vector3(.53f, -.21f, .052f);
                        break;
                    }
                    // mão esquerda no punho do arco; a direita fecha-se na corda (segue o nock)
                    m_HandL = Hand(m_GunL, Vector3.zero, HandPose.Fist, true, m_WeaponL.fromModel ? 0.02f : 0.024f, Vector3.zero);
                    m_HandR = Hand(m_Sway, Vector3.zero, BowHandPose, false, BowHandRadius, Vector3.zero);
                    m_HandR.localScale = Vector3.one * BowHandScale;
                    // braço que puxa a corda: cotovelo para fora, à altura da mão (o antebraço sai pela borda do
                    // ecrã; com o cotovelo para trás, o antebraço passava junto à câmara e tapava meio ecrã)
                    m_ElbowR = new Vector3(-0.6f, -0.12f, 0f);
                    break;

                case RigStyle.SprayCan:
                    m_GunRRest = new Vector3(0.21f, -0.2f, 0.4f);
                    m_GunR = Holder("Can", m_GunRRest);
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_HandR = CanHand(m_GunR, m_WeaponR, false);
                    break;

                case RigStyle.Shotgun:
                    m_GunRRest = new Vector3(0.2f, -0.215f, 0.32f);
                    m_GunRRot = Quaternion.Euler(3f, -12f, -8f);
                    m_GunR = Holder("Shotgun", m_GunRRest);
                    m_GunR.localScale = Vector3.one * 1.12f;
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_HandR = Hand(m_GunR, Grip(m_WeaponR, new Vector3(0f, -0.06f, -0.08f)), HandPose.Pistol, false, 0.027f, new Vector3(20f, 0f, 0f));
                    SupportHand(0.03f);
                    break;

                case RigStyle.Sniper:
                    m_GunRRest = new Vector3(0.2f, -0.21f, 0.28f);
                    m_GunRRot = Quaternion.Euler(4f, -14f, -10f);
                    m_GunR = Holder("Sniper", m_GunRRest);
                    m_GunR.localScale = Vector3.one * 0.85f;
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    if (m_WeaponR != null && m_WeaponR.fromModel)
                        m_Elenco = ElencoView.Create(b, Style, m_GunR, m_GunR, out m_HandR, out m_HandL);
                    if (m_Elenco != null)
                    {
                        // As mãos esculpidas já têm a pose da pega. Evitar uma segunda
                        // deformação dos dedos pelo esqueleto do corpo inteiro.
                        m_LinceView = true;
                        m_GunRRest = new Vector3(.212f, -.193f, .316f);
                        m_GunRRot = Quaternion.Euler(3f, -21f, -7f);
                        m_ElbowL = new Vector3(-.395f, -.546f, .025f);
                        m_ElbowR = new Vector3(.49f, -.515f, -.015f);
                        break;
                    }
                    m_HandR = Hand(m_GunR, m_WeaponR != null && m_WeaponR.fromModel ? new Vector3(0f, -0.03f, 0f) : new Vector3(0f, -0.07f, -0.1f), HandPose.Pistol, false, m_WeaponR != null && m_WeaponR.fromModel ? 0.05f : 0.022f, new Vector3(20f, 0f, 0f));
                    SupportHand(0.026f);
                    break;

                default:
                    m_GunRRest = new Vector3(0.18f, -0.2f, 0.36f);
                    m_GunR = Holder("Gun", m_GunRRest);
                    m_WeaponR = WeaponModels.Build(Style, m_GunR, m_Accent, 0, s);
                    m_HandR = Hand(m_GunR, Grip(m_WeaponR, new Vector3(0f, -0.07f, -0.03f)), HandPose.Pistol, false, 0.022f, new Vector3(12f, 0f, 0f));
                    break;
            }
            switch (Style)
            {
                case RigStyle.Shotgun: case RigStyle.Sniper: m_AimR = 0.5f; m_AimL = 1f; break;
                case RigStyle.SprayCan: case RigStyle.DualSprayCans: m_AimR = m_AimL = 0f; break;   // pose fixa: o indicador fica a tapar o furo do bocal
                case RigStyle.DualExplosives: m_AimR = m_AimL = 0.8f; break;
                case RigStyle.Bow: m_AimR = BowHandAim; m_AimL = 0.8f; break;
            }
            if (m_Elenco != null) m_AimR = m_AimL = 0f;
            if (m_HandR != null) { m_HandRRestRot = m_HandR.localRotation; m_HandRRestPos = m_HandR.localPosition; }
            if (m_HandL != null) { m_HandLRestRot = m_HandL.localRotation; m_HandLRestPos = m_HandL.localPosition; }

            // Braços do próprio modelo (opcional) ou mãos estilizadas com antebraços com as cores do personagem.
            bool riotArms = m_RiotView && RiotModelArms && TryRiotArms(b);
            // Restantes personagens: antebraços e mangas da própria malha, como na Riot.
            // Keep the sculpted hands and their matching forearms together.
            bool sculptedArms = (m_DualActor && Style == RigStyle.DualSMG)
                || (Style == RigStyle.DualExplosives && m_Elenco != null && b != null && b.brawlerId == "artillery");
            bool modelForearms = sprayView || (sprayR && BuildDenim()) ? true : m_LinceView ? LinceFirstPerson.Build(m_Sway, m_HandR, m_HandL, m_Layer) : !sculptedArms && !riotArms && ModelForearms && TryModelForearms(b);
            if (!riotArms && !modelForearms && (sculptedArms || m_LinceView || !UseModelArms || !TryModelArms(b)))
            {
                if (m_HandR != null && Style == RigStyle.Bow)
                {
                    // braço que puxa a corda: antebraço com o comprimento real, cotovelo e braço até ao ombro
                    m_ArmR = StylizedHands.BuildForearm(m_Sway, m_Palette, BowForearmLength);
                    m_UpperArmR = StylizedHands.BuildUpperArm(m_Sway, m_Palette);
                }
                else if (m_HandR != null) m_ArmR = StylizedHands.BuildForearm(m_Sway, m_Palette);
                if (m_HandL != null) m_ArmL = StylizedHands.BuildForearm(m_Sway, m_Palette);
            }

            if (m_DualActor && Style == RigStyle.DualSMG && m_HandL != null)
            {
                // Ekko apoia o peso com a mão fechada na alça superior. Pré-gerar para a troca nunca construir uma mão a meio do gesto.
                m_PairHand = m_HandL;
                m_SupportHand = StylizedHands.BuildBarHand(m_GunL,m_Palette);
                m_SupportHand.name = "SupportHandL";
                m_SupportHand.gameObject.SetActive(false);
                m_BarWrist = m_SupportHand.Find("Wrist");
                m_BarForearm = StylizedHands.BuildForearm(m_Sway, m_Palette, BarForearm);
                m_BarForearm.name = "BarForearmL";
                m_BarUpper = StylizedHands.BuildUpperArm(m_Sway, m_Palette, BarUpper);
                m_BarUpper.name = "BarUpperL";
                m_BarForearm.gameObject.SetActive(false);
                m_BarUpper.gameObject.SetActive(false);
            }
            m_Elenco?.Adorn(m_ArmR, m_ArmL);
            m_Knife = new GameObject("MeleeKnife").transform;
            m_Knife.SetParent(m_Sway, false);
            m_KnifeRest = new Vector3(0.42f, -0.46f, 0.38f);
            var glove = Art.Darken(look.gear, 0.85f);
            WeaponModels.BuildKnife(m_Knife, Art.Darken(glove, 0.45f), m_Accent);
            m_Knife.localPosition = m_KnifeRest;
            if (m_ModelArms != null) m_ModelArms.knife = m_Knife;
            else
            {
                // mão fechada no cabo da faca (eixo do cabo = +Z da faca); o pulso vira-se para o cotovelo no Tick
                m_KnifeHand = Hand(m_Knife, new Vector3(0f, 0f, -0.062f), HandPose.Fist, false, 0.019f, new Vector3(90f, 0f, 0f));
                if (m_LinceView && modelForearms)
                    m_Sway.GetComponentInChildren<LinceFirstPerson>(true).BindAlternate(m_KnifeHand);
                else m_KnifeArm = StylizedHands.BuildForearm(m_Sway, m_Palette);
            }
            m_Knife.gameObject.SetActive(false);
            BindModelArms();

            foreach (var w in new[] { m_WeaponR, m_WeaponL })
                if (w != null) m_WeaponRenderers.AddRange(w.root.GetComponentsInChildren<Renderer>(true));

            foreach (var t in Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                Art.SetFloat(r, Art.OutlineWidthId, 0.0028f);
            }
            Tick(0f, default);
        }

        /// <summary>Ponto do punho: a origem do modelo 3D (já é o punho) ou o ponto dado para a arma de primitivas.</summary>
        static Vector3 Grip(WeaponModel w, Vector3 primitiveGrip) => w != null && w.fromModel ? Vector3.zero : primitiveGrip;

        Transform Hand(Transform parent, Vector3 local, HandPose pose, bool left, float radius, Vector3 euler, float canTop = StylizedHands.DefaultCanTop)
        {
            var h = StylizedHands.BuildHand(parent, pose, left, radius, m_Palette, canTop);
            h.localPosition = local;
            h.localRotation = Quaternion.Euler(euler);
            return h;
        }

        /// <summary>Lata (modelo 3D): rotação da mão à volta da lata e altura a que a agarra. Públicas para afinar.</summary>
        // Mão do modelo (Mr.S): por fora da lata, pulso para trás e para fora (o antebraço não aponta à câmara).
        public static float CanHandYaw = -25f, CanHandLift = 0.02f;
        /// <summary>Lata: quanto o polegar desce (espaço da mão) para ficar no corpo da lata e não no ombro.</summary>
        public static float CanThumbDrop = 0.02f;

        /// <summary>Mão à volta da lata, com o indicador na válvula.</summary>
        Transform CanHand(Transform gun, WeaponModel w, bool left)
        {
            if (w != null && w.fromModel)
            {
                // raio do corpo da lata = escala do rótulo (raio 0.058)
                float radius = 0.056f;
                foreach (var t in w.root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Label") { radius = 0.058f * t.localScale.x * 0.97f; break; }
                float top = 0.09f, valveTop = 0.114f;
                foreach (var t in w.root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Muzzle") { valveTop = w.root.InverseTransformPoint(t.position).y; top = valveTop - 0.025f; break; }
                // O furo do bocal do modelo está virado para trás (para o jogador): a mão agarra a lata por trás e
                // o indicador passa por cima do bocal e tapa o furo. Ponta do dedo no espaço da lata → espaço da mão.
                float yaw = left ? -CanHandYaw : CanHandYaw;
                var pos = new Vector3(0f, CanHandLift, 0f);
                var tip = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * (new Vector3(0f, valveTop - 0.008f, -0.024f) - pos);
                if (left) tip.x = -tip.x;   // a mão esquerda é espelhada
                var h = StylizedHands.BuildHand(gun, HandPose.Can, left, radius, m_Palette, top - CanHandLift, tip, valveTop - CanHandLift, CanThumbDrop);
                h.localPosition = pos;
                h.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return h;
            }
            return Hand(gun, new Vector3(0f, 0.03f, 0.05f), HandPose.Can, left, 0.056f, new Vector3(0f, left ? 40f : -40f, 0f), 0.13f);
        }

        /// <summary>Mão fechada à volta da dinamite (molho de TNT ou pau de primitivas).</summary>
        Transform ExplosiveHand(Transform gun, WeaponModel w, bool left)
        {
            if (w != null && w.fromModel)
            {
                var mf = w.root.GetComponentInChildren<MeshFilter>();
                float radius = mf != null && mf.sharedMesh != null ? Mathf.Min(mf.sharedMesh.bounds.extents.x, mf.sharedMesh.bounds.extents.z) * 0.92f : 0.04f;
                return Hand(gun, Vector3.zero, HandPose.Fist, left, radius, new Vector3(0f, left ? 20f : -20f, 0f));
            }
            // pau de primitivas: inclinado (-20°) e com centro em (0, 0.05, 0.02)
            return Hand(gun, new Vector3(0f, 0.03f, 0.02f), HandPose.Fist, left, 0.04f, new Vector3(-20f, 0f, 0f));
        }

        /// <summary>Mão esquerda por baixo do cano (pump da caçadeira / guarda-mão da sniper).</summary>
        void SupportHand(float radius)
        {
            if (m_WeaponR == null) return;
            m_SupportT = SupportPoint(m_WeaponR);
            if (Style == RigStyle.Sniper && m_WeaponR.fromModel)
            {
                // sniper 3D: mão esquerda à frente do corpo, no cano (fica visível no ecrã)
                m_SupportT = new GameObject("FrontGrip").transform;
                m_SupportT.SetParent(m_WeaponR.root, false);
                m_SupportT.localPosition = new Vector3(0f, 0.092f, 0.43f);
                radius = 0.021f;
            }
            // eixo do cilindro = cano (+Z da arma); dedos sobem pelo lado direito; antebraço vem de baixo/esquerda
            m_SupportRot = Quaternion.LookRotation(new Vector3(-0.75f, 0.66f, 0f), Vector3.forward);
            m_HandL = Hand(m_GunR, m_GunR.InverseTransformPoint(m_SupportT.position), HandPose.Support, true, radius, Vector3.zero);
            m_HandL.localRotation = m_SupportRot;
        }

        /// <summary>
        /// Usa os braços do modelo do personagem (prefab gerado pelo CharacterModelBuilder): as mãos seguram a arma
        /// por IK (direita no punho, esquerda no apoio / 2.ª arma / arco). Devolve false se o personagem não tiver modelo.
        /// Só com <see cref="UseModelArms"/> ligado.
        /// </summary>
        bool TryModelArms(BrawlerDefinition b)
        {
            if (b == null) return false;
            var prefab = Resources.Load<GameObject>(CharacterRig.ModelResourceFolder + b.brawlerId + FirstPersonArmsSuffix);
            if (prefab == null) return false;
            var go = Object.Instantiate(prefab, Root, false);
            go.name = "ModelArms";
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) { Object.Destroy(go); return false; }
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;

            // Animações que já seguram a arma (Mixamo "Rifle"): a pose vem da animação e a arma segue as mãos.
            bool animatedHold = m_WeaponR != null && m_GunR != null &&
                (Style == RigStyle.Sniper || Style == RigStyle.Shotgun || Style == RigStyle.Generic);
            if (animatedHold)
            {
                animatedHold = false;
                foreach (var p in anim.parameters) if (p.name == ModelWeaponHolder.HoldsWeaponParam) animatedHold = true;
            }
            if (animatedHold)
            {
                go.transform.SetParent(m_Sway, false);   // balanço e sway da câmara também nos braços
                anim.Rebind();
                anim.Update(0f);
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) go.transform.localPosition += ModelHeadOffset - m_Sway.InverseTransformPoint(head.position);
                DestroyStylizedHands();
                m_ModelArms = anim.gameObject.AddComponent<FirstPersonArms>();
                m_ModelArms.Setup(anim, Root);
                m_GunR.localScale = Vector3.one * 0.8f;
                m_ModelArms.drivenWeapon = m_GunR;
                m_ModelArms.swayRef = m_Sway;
                foreach (var t in m_GunR.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Support") { m_ModelArms.supportLocal = m_GunR.InverseTransformPoint(t.position); break; }
                return true;
            }

            // ombros do modelo no sítio certo em relação à câmara
            go.transform.localScale *= ModelArmsScale;
            anim.Rebind();
            anim.Update(0f);
            var ua = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var ub = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (ua != null && ub != null)
            {
                var mid = Root.InverseTransformPoint((ua.position + ub.position) * 0.5f);
                go.transform.localPosition += ModelShoulders - mid;
            }

            // alvos das mãos
            Transform right = null, left = null;
            switch (Style)
            {
                case RigStyle.DualRevolvers:
                case RigStyle.DualExplosives:
                case RigStyle.DualSMG:
                case RigStyle.DualSprayCans:
                    right = m_WeaponR?.root; left = m_WeaponL?.root; break;
                case RigStyle.Bow:
                    left = m_WeaponL?.root; right = m_WeaponL?.nock; break;
                case RigStyle.SprayCan:
                    right = m_WeaponR?.root; break;
                default:
                    right = m_WeaponR?.root;
                    left = m_WeaponR != null ? SupportPoint(m_WeaponR) : null;
                    break;
            }

            DestroyStylizedHands();
            m_ModelArms = anim.gameObject.AddComponent<FirstPersonArms>();
            m_ModelArms.Setup(anim, Root);
            m_ModelArms.rightTarget = right;
            m_ModelArms.leftTarget = left;
            return true;
        }

        /// <summary>
        /// Riot: instancia o prefab shotgunner_fparms (só braços e mãos do modelo) no balanço da câmara. As mãos
        /// estilizadas continuam a ser animadas como alvos invisíveis; os braços seguem-nas por IK.
        /// </summary>
        bool TryRiotArms(BrawlerDefinition b)
        {
            if (b == null || m_GunR == null || m_HandL == null) return false;
            var prefab = Resources.Load<GameObject>(CharacterRig.ModelResourceFolder + b.brawlerId + FirstPersonArmsSuffix);
            if (prefab == null) return false;
            var go = Object.Instantiate(prefab, m_Sway, false);
            go.name = "RiotArms";
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) { Object.Destroy(go); return false; }
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.sharedMesh = RiotForearms(smr, anim);
            }
            // mãos e arma na mesma proporção da 3.ª pessoa
            go.transform.localScale *= m_GunR.localScale.x * RiotArmsScale;
            anim.Rebind();
            anim.Update(0f);
            var ua = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var ub = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (ua != null && ub != null)
                go.transform.localPosition += RiotShoulders - m_Sway.InverseTransformPoint((ua.position + ub.position) * 0.5f);
            foreach (var h in new[] { m_HandR, m_HandL })
                foreach (var r in h.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            m_RiotArmsRoot = go.transform;
            m_RiotArmsBase = go.transform.localPosition;
            m_RiotArms = anim.gameObject.AddComponent<RiotFirstPersonArms>();
            m_RiotArms.Setup(anim, m_Sway, m_GunR, m_HandL, m_SupportRot);
            return true;
        }

        /// <summary>Braços (e mãos, se o modelo tiver dedos) da malha do personagem na 1.ª pessoa, como na Riot.</summary>
        public static bool ModelForearms = true;
        /// <summary>Mãos do próprio modelo a segurar as armas (personagens com ossos dos dedos; ver FpHands).</summary>
        public static bool ModelHands = true;
        /// <summary>Ombros dos antebraços da malha, no espaço do balanço (abaixo do ecrã). Valor por omissão.</summary>
        public static Vector3 ForearmShoulders = new Vector3(0f, -0.40f, 0.16f);
        /// <summary>Lince: raio da pega da sniper e do guarda-mão (espaço da arma), como nas mãos estilizadas.</summary>
        public static float LinceGrip = 0.05f, LinceSupportGrip = 0.021f;
        bool sprayView;
        public static Vector3 SprayViewWrist(bool left)=>new Vector3(left?-.068f:.068f,-.034f,-.088f);
        float sprayDuration,spraySuperDuration;
        SkinnedMeshRenderer sprayR,sprayL;
        Transform denimR,denimL,canWristR,canWristL;
        bool BuildDenim()
        {
            var mesh=ElencoHands.Load("sprayer","Denim");
            if(!mesh||!sprayR||!sprayL)return false;
            canWristR=m_HandR.Find("Wrist");canWristL=m_HandL.Find("Wrist");
            denimR=OrganicMesh.AttachShared(m_Sway,"DenimR",mesh,false);
            denimL=OrganicMesh.AttachShared(m_Sway,"DenimL",mesh,false);
            return true;
        }
        void FitDenim(Transform sleeve,Transform wrist,float side)
        {
            var elbow=m_Sway.TransformPoint(new Vector3(side*.47f,-.54f,.06f));
            var dir=(elbow-wrist.position).normalized;
            var up=Vector3.ProjectOnPlane(m_Sway.up+side*.45f*m_Sway.right,dir);
            sleeve.SetPositionAndRotation(wrist.position+dir*.004f,Quaternion.LookRotation(dir,up));
        }
        ModelFirstPersonArms m_Forearms;

        bool TryModelForearms(BrawlerDefinition b)
        {
            if (b == null || (m_HandR == null && m_HandL == null)) return false;
            var prefab = Resources.Load<GameObject>(CharacterRig.ModelResourceFolder + b.brawlerId + FirstPersonArmsSuffix);
            if (prefab == null) return false;
            var go = Object.Instantiate(prefab, m_Sway, false);
            go.name = "ModelArms";
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) { Object.Destroy(go); return false; }
            var tune = FpHands.For(b.brawlerId);
            // A malha FP original do N.Cage não permite recortar os dedos em Play Mode.
            // O mesmo esqueleto de 67 ossos anima a malha já cortada no pulso.
            bool cage = b.brawlerId == "trapper" && m_Elenco != null;
            var cageArms = cage ? ElencoHands.Load("trapper", "Sleeves") : null;
            bool hands = !cage && !sprayR && ModelHands && tune.hands && anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal) != null;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
                // Mr.S: a malha FP antiga não permite ler índices em Play Mode.
                // O casaco preparado no Editor já termina nos pulsos.
                if(sprayR){
                    var jacket=ElencoHands.Load("sprayer","Sleeves");
                    if(jacket && jacket.bindposeCount==smr.bones.Length)smr.sharedMesh=jacket;
                }
                if (cage)
                {
                    if (!cageArms || !cageArms.isReadable || cageArms.bindposeCount != smr.bones.Length)
                    {
                        go.SetActive(false);
                        Object.Destroy(go);
                        return false;
                    }
                    smr.sharedMesh = cageArms;
                }
                smr.sharedMesh = RiotForearms(smr, anim, hands, tune.clean && !cage);
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = m_Layer;
            go.transform.localScale *= tune.scale;
            anim.Rebind();
            anim.Update(0f);
            var ua = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var ub = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (ua != null && ub != null)
                go.transform.localPosition += tune.shoulders - m_Sway.InverseTransformPoint((ua.position + ub.position) * 0.5f);
            if (tune.hasElbows) { m_ElbowR = tune.elbowR; m_ElbowL = tune.elbowL; }
            m_Forearms = anim.gameObject.AddComponent<ModelFirstPersonArms>();
            if (cage)
            {
                // A faixa acompanha o antebraço até ao corte no pulso, sem seguir os dedos.
                void Band(HumanBodyBones lower, HumanBodyBones hand, string part)
                {
                    var arm = anim.GetBoneTransform(lower);
                    var wrist = anim.GetBoneTransform(hand);
                    var mesh = ElencoHands.Load("trapper", part);
                    if (!arm || !wrist || !mesh) return;
                    var dir = (wrist.position - arm.position).normalized;
                    var band = OrganicMesh.AttachShared(m_Sway, part, mesh, false);
                    band.gameObject.layer = m_Layer;
                    band.localScale = new Vector3(.91f, .91f, 1f) * tune.scale;
                    band.SetPositionAndRotation(wrist.position + dir * (.009f * m_Sway.lossyScale.x),
                        Quaternion.LookRotation(dir, m_Sway.up));
                    band.SetParent(arm, true);
                }
                Band(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, "CuffR");
                Band(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, "CuffL");
            }
            m_Forearms.Setup(anim, m_Sway, hands);
            return true;
        }

        /// <summary>
        /// Alvos dos braços do modelo: as mãos da vista (ficam invisíveis, continuam animadas) ou, nas mãos
        /// esculpidas do Lince e do N.Cage, pegas sem malha presas a elas (seguem a mesma animação).
        /// </summary>
        void BindModelArms()
        {
            if (m_Forearms == null) return;
            if (!m_Forearms.ModelHands)
            {
                m_Forearms.AddTarget(false, m_HandR);
                m_Forearms.AddTarget(true, m_HandL);
                return;
            }
            Transform right = m_HandR, left = m_HandL;
            if (m_Elenco != null && Style == RigStyle.Sniper && m_GunR != null && m_HandR != null && m_HandL != null)
            {
                // mesma pega das mãos estilizadas da sniper 3D: punho e guarda-mão à frente
                right = GripTarget(m_HandR, new Vector3(0f, -0.03f, 0f), Quaternion.Euler(20f, 0f, 0f), false, LinceGrip, HandPose.Pistol);
                var front = m_WeaponR != null ? m_GunR.InverseTransformPoint(m_WeaponR.root.TransformPoint(new Vector3(0f, 0.092f, 0.43f))) : new Vector3(0f, 0.06f, 0.36f);
                left = GripTarget(m_HandL, front, Quaternion.LookRotation(new Vector3(-0.75f, 0.66f, 0f), Vector3.forward), true, LinceSupportGrip, HandPose.Support);
                m_Forearms.Hide(m_HandR);
                m_Forearms.Hide(m_HandL);
            }
            else if (m_Elenco != null && Style == RigStyle.Bow && m_GunL != null && m_HandR != null && m_HandL != null)
            {
                // esquerda fechada no punho do arco; direita fechada na corda, no nock
                left = GripTarget(m_HandL, Vector3.zero, Quaternion.identity, true, 0.02f, HandPose.Fist);
                // a mão direita esculpida já é posta no nock em cada fotograma (Tick do arco)
                right = GripTarget(m_HandR, Vector3.zero, Quaternion.Euler(BowHandEuler), false, BowHandRadius, HandPose.Fist);
                m_Forearms.Hide(m_HandR);
                m_Forearms.Hide(m_HandL);
            }
            if (m_KnifeHand != null) m_Forearms.AddTarget(false, m_KnifeHand);
            m_Forearms.AddTarget(false, right);
            if (m_SupportHand != null) m_Forearms.AddTarget(true, m_SupportHand);
            if (m_PairHand != null) m_Forearms.AddTarget(true, m_PairHand);
            m_Forearms.AddTarget(true, left);
            if (m_KnifeArm != null) m_Forearms.Hide(m_KnifeArm);
        }

        /// <summary>Pega sem malha presa a uma mão esculpida (no repouso a mão está na origem da arma).</summary>
        static Transform GripTarget(Transform hand, Vector3 local, Quaternion rot, bool left, float radius, HandPose pose)
        {
            var t = new GameObject(left ? "GripL" : "GripR").transform;
            t.SetParent(hand, false);
            t.localPosition = local;
            t.localRotation = rot;
            if (left) t.localScale = new Vector3(-1f, 1f, 1f);
            var g = GripInfo.Add(t, radius, pose);
            g.morph = hand.GetComponent<SkinnedMeshRenderer>();
            return t;
        }

        static readonly Dictionary<string, Mesh> s_RiotForearms = new Dictionary<string, Mesh>();

        /// <summary>
        /// Riot: só antebraços, mãos e dedos (triângulos com ≥ RiotForearmWeight nesses ossos). Os braços e os ombros
        /// ficam de fora: na 1.ª pessoa apareciam junto à câmara. Malha guardada em cache.
        /// </summary>
        static Mesh RiotForearms(SkinnedMeshRenderer smr, Animator anim, bool keepHands = false, bool clean = false)
        {
            var src = smr.sharedMesh;
            if (src == null) return null;
            var key = src.name + "/sleeve/" + src.vertexCount + "/" + RiotUpperArms + "/" + RiotForearmWeight + "/" + keepHands + "/" + clean;
            if (s_RiotForearms.TryGetValue(key, out var cached) && cached != null) return cached;
            var keepBones = new HashSet<Transform>();
            foreach (var hb in RiotUpperArms ? new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder }
                                             : new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
            {
                var t = anim.GetBoneTransform(hb);
                // No casaco do Mr.S, as clavículas também movem a gola.
                if (src.name=="sprayer_Sleeves" || src.name=="trapper_Sleeves")
                {
                    if (hb==HumanBodyBones.LeftShoulder) t=anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    if (hb==HumanBodyBones.RightShoulder) t=anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                }
                // Esqueletos sem clavícula: parte do braço.
                if (t == null && hb == HumanBodyBones.LeftShoulder) t = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                if (t == null && hb == HumanBodyBones.RightShoulder) t = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (t != null) foreach (var c in t.GetComponentsInChildren<Transform>(true)) keepBones.Add(c);
            }
            // Apenas a malha da Riot em primeira pessoa. As luvas de perto fecham
            // sobre o punho da manga e têm dedos individuais.
            foreach (var h in keepHands ? new HumanBodyBones[0] : new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
            {
                var wrist=anim.GetBoneTransform(h);
                if(wrist) foreach(var child in wrist.GetComponentsInChildren<Transform>(true)) keepBones.Remove(child);
            }
            var bones = smr.bones;
            var keep = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) keep[i] = bones[i] != null && keepBones.Contains(bones[i]);
            // Corte limpo: com os pesos da mão refeitos, a mão do modelo sai toda (sem pedaços por baixo da mão esculpida).
            Mesh baseMesh = src;
            if (clean && !keepHands) { baseMesh = Object.Instantiate(src); ReweightHands(baseMesh, smr, anim); }
            var bw = baseMesh.boneWeights;
            var w = new float[bw.Length];
            for (int v = 0; v < bw.Length; v++)
            {
                var x = bw[v];
                w[v] = (keep[x.boneIndex0] ? x.weight0 : 0f) + (keep[x.boneIndex1] ? x.weight1 : 0f) +
                       (keep[x.boneIndex2] ? x.weight2 : 0f) + (keep[x.boneIndex3] ? x.weight3 : 0f);
            }
            var mesh = baseMesh != src ? baseMesh : Object.Instantiate(src);
            mesh.name = src.name + "_RiotForearms";
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                var tris = src.GetTriangles(sm);
                var list = new List<int>(tris.Length / 2);
                for (int t = 0; t < tris.Length; t += 3)
                    if (w[tris[t]] >= RiotForearmWeight && w[tris[t + 1]] >= RiotForearmWeight && w[tris[t + 2]] >= RiotForearmWeight)
                    { list.Add(tris[t]); list.Add(tris[t + 1]); list.Add(tris[t + 2]); }
                mesh.SetTriangles(list, sm);
            }
            if (keepHands) ReweightHands(mesh, smr, anim);
            s_RiotForearms[key] = mesh;
            return mesh;
        }

        /// <summary>Mãos do modelo: vértices com pelo menos este peso na mão/dedos ganham pesos novos; expoente da distância.</summary>
        public static float HandReweightMin = 0.3f, HandReweightPower = 4f;

        /// <summary>
        /// Mãos do modelo na 1.ª pessoa: os pesos dos dedos do auto-rig estão espalhados por todos os ossos (e cortados
        /// a 4 por vértice no import), por isso os dedos dobrados amarrotavam. Refaz os pesos da mão por proximidade aos
        /// ossos na pose de ligação: palma (pulso até cada nó), cada falange e o polegar; o antebraço mistura no pulso.
        /// Só na cópia da malha da vista do jogador.
        /// </summary>
        static void ReweightHands(Mesh mesh, SkinnedMeshRenderer smr, Animator anim)
        {
            var bones = smr.bones;
            var bind = mesh.bindposes;
            if (bones == null || bind == null || bones.Length == 0 || bones.Length != bind.Length) return;
            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            if (weights == null || weights.Length != verts.Length) return;
            int Idx(Transform t) => t == null ? -1 : System.Array.IndexOf(bones, t);
            Vector3 Head(int i) => bind[i].inverse.MultiplyPoint3x4(Vector3.zero);
            var segs = new List<(int bone, Vector3 a, Vector3 b)>();
            var region = new HashSet<int>();
            var acc = new Dictionary<int, float>();
            var order = new List<KeyValuePair<int, float>>();
            foreach (bool left in new[] { false, true })
            {
                segs.Clear();
                region.Clear();
                int h = Idx(anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand));
                int lo = Idx(anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm));
                if (h < 0 || lo < 0) continue;
                var wrist = Head(h);
                segs.Add((lo, Head(lo), wrist));
                region.Add(h);
                float scale = 0f;
                void Chain(HumanBodyBones first, bool palm)
                {
                    int p = Idx(anim.GetBoneTransform(first)), m = Idx(anim.GetBoneTransform(first + 1)), d = Idx(anim.GetBoneTransform(first + 2));
                    if (p < 0 || m < 0 || d < 0) return;
                    int e = bones[d].childCount > 0 ? Idx(bones[d].GetChild(0)) : -1;
                    Vector3 P = Head(p), M = Head(m), D = Head(d), E = e >= 0 ? Head(e) : D + (D - M) * 0.8f;
                    if (palm) { segs.Add((h, wrist, P)); scale = Mathf.Max(scale, (P - wrist).magnitude); }
                    segs.Add((p, P, M));
                    segs.Add((m, M, D));
                    segs.Add((d, D, E));
                    region.Add(p); region.Add(m); region.Add(d);
                    if (e >= 0) region.Add(e);
                }
                Chain(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal, false);
                var index = left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal;
                for (int f = 0; f < 4; f++) Chain(index + f * 3, true);
                if (segs.Count < 8 || scale <= 0f) continue;
                float eps = scale * 0.01f;
                for (int v = 0; v < verts.Length; v++)
                {
                    var w = weights[v];
                    float hw = (region.Contains(w.boneIndex0) ? w.weight0 : 0f) + (region.Contains(w.boneIndex1) ? w.weight1 : 0f)
                             + (region.Contains(w.boneIndex2) ? w.weight2 : 0f) + (region.Contains(w.boneIndex3) ? w.weight3 : 0f);
                    if (hw < HandReweightMin) continue;
                    acc.Clear();
                    var x = verts[v];
                    foreach (var sg in segs)
                    {
                        var ab = sg.b - sg.a;
                        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(x - sg.a, ab) / ab.sqrMagnitude) : 0f;
                        float d = (x - (sg.a + ab * t)).magnitude + eps;
                        float k = 1f / Mathf.Pow(d, HandReweightPower);
                        acc[sg.bone] = acc.TryGetValue(sg.bone, out var o) ? Mathf.Max(o, k) : k;
                    }
                    order.Clear();
                    order.AddRange(acc);
                    order.Sort((a, b) => b.Value.CompareTo(a.Value));
                    float sum = 0f;
                    int n = Mathf.Min(4, order.Count);
                    for (int i = 0; i < n; i++) sum += order[i].Value;
                    if (sum <= 0f) continue;
                    var nb = new BoneWeight();
                    for (int i = 0; i < n; i++)
                    {
                        float wi = order[i].Value / sum;
                        switch (i)
                        {
                            case 0: nb.boneIndex0 = order[i].Key; nb.weight0 = wi; break;
                            case 1: nb.boneIndex1 = order[i].Key; nb.weight1 = wi; break;
                            case 2: nb.boneIndex2 = order[i].Key; nb.weight2 = wi; break;
                            default: nb.boneIndex3 = order[i].Key; nb.weight3 = wi; break;
                        }
                    }
                    weights[v] = nb;
                }
            }
            mesh.boneWeights = weights;
        }

        /// <summary>Riot: peso mínimo nos ossos do antebraço/mão para um triângulo ficar na malha da 1.ª pessoa.</summary>
        public static float RiotForearmWeight = 0.3f;
        /// <summary>Riot: inclui o braço (até ao ombro, abaixo do ecrã) para o membro sair do enquadramento sem corte.</summary>
        public static bool RiotUpperArms = true;

        void DestroyStylizedHands()
        {
            if (m_HandR != null) { Object.Destroy(m_HandR.gameObject); m_HandR = null; }
            if (m_HandL != null) { Object.Destroy(m_HandL.gameObject); m_HandL = null; }
        }

        /// <summary>Ponto de apoio da mão esquerda: "Support" do modelo 3D da arma, o pump, ou um ponto no cano.</summary>
        static Transform SupportPoint(WeaponModel w)
        {
            foreach (var t in w.root.GetComponentsInChildren<Transform>(true))
                if (t.name == "Support") return t;
            if (w.pump != null) return w.pump;
            var s = new GameObject("Support").transform;
            s.SetParent(w.root, false);
            s.localPosition = new Vector3(0f, -0.03f, 0.3f);
            return s;
        }

        Transform Holder(string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(m_Sway, false);
            t.localPosition = pos;
            return t;
        }

        // ================================================================== eventos

        public Vector3 GetMuzzle(int shotIndex)
        {
            if (m_Minigun != null && (m_DualActor ? m_MinigunHolder.gameObject.activeSelf : m_SuperMode))
                return m_Minigun.Muzzle(0);
            bool dual = m_WeaponL != null && m_WeaponR != null;
            WeaponModel w;
            // dinamite: o 1.º disparo sai antes de OnAttack, por isso usa a mão "seguinte"
            if (dual && Style == RigStyle.DualExplosives) shotIndex += m_NextThrowSide;
            if (dual) w = (Mathf.Abs(shotIndex) % 2 == 0) ? m_WeaponR : m_WeaponL;
            else w = m_WeaponR ?? m_WeaponL;
            return w != null ? w.Muzzle(0) : Root.position + Root.forward * 0.5f;
        }

        public void OnAttack(bool super)
        {
            m_Elenco?.Attack(super, m_NextThrowSide);
            switch (Style)
            {
                case RigStyle.DualExplosives: m_Throw = 0f; m_ThrowSide = m_NextThrowSide; m_NextThrowSide ^= 1; break;
                case RigStyle.Bow:
                    m_Draw = 0f;
                    m_KickL = 1f;
                    m_CageArrowReady = Time.time + ElencoHands.CageArrowDelay;
                    break;
                case RigStyle.SprayCan:
                case RigStyle.DualSprayCans:
                    m_Spray = sprayR ? Mathf.Max(.15f,super?spraySuperDuration:sprayDuration) : (super ? 1.2f : .65f);
                    break;
                case RigStyle.Shotgun: m_Pump = 0f; break;
            }
            // O arco já tem uma subida progressiva em ElencoView.
            // Especiais armados com X (Riot, Lupus, Mr.S, N.Cage) também fazem o lançamento; Minigun e tiro fatal não
            bool modeWeapon = m_SuperMode && (Style == RigStyle.DualSMG || Style == RigStyle.Sniper);
            if (super && !modeWeapon && !(Style == RigStyle.Bow && m_Elenco != null)) m_Raise = 1f;
        }

        /// <summary>Especial em modo: transformação das armas (Ekko) ou mira armada (Lince).</summary>
        public void SetSuperMode(bool on)
        {
            if (on == m_SuperMode || Root == null) return;
            m_SuperMode = on;
            if (Style == RigStyle.DualSMG && on && m_Minigun == null)
            {
                m_MinigunHolder = Holder("Minigun", m_MinigunRest + new Vector3(0f, -0.45f, 0f));
                if (m_DualActor) m_MinigunHolder.gameObject.SetActive(false);
                m_Minigun = WeaponModels.BuildMinigun(m_MinigunHolder, m_Accent, ShadowCastingMode.Off);
                m_MinigunHolder.localScale = Vector3.one * 0.85f;
                if (m_Minigun.fromModel)
                {
                    // modelo 3D: a origem já é a pega traseira; a mão esquerda vai ao marcador "Support"
                    m_MinigunGripR = new Vector3(0f, -.02f, -.02f);
                    m_MinigunGripL = StylizedHands.TopBar;
                }
                foreach (var t in m_MinigunHolder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = m_Layer;
                foreach (var r in m_MinigunHolder.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    Art.SetFloat(r, Art.OutlineWidthId, 0.0028f);
                    m_WeaponRenderers.Add(r);
                }
            }
        }

        /// <summary>Um disparo da Minigun: os canos aceleram e a arma treme.</summary>
        void OnMinigunShot()
        {
            m_MinigunSpin = 1f;
            m_KickR = 0.5f;
        }

        public void OnMelee(float duration)
        {
            if (m_Knife == null) return;
            m_Knife.gameObject.SetActive(true);
            m_MeleeDuration = Mathf.Max(0.1f, duration);
            m_Melee = 0f;
        }

        public void OnShot(int shotIndex)
        {
            if (m_SuperMode && m_Minigun != null)
            {
                OnMinigunShot();
                return;
            }
            bool dual = m_WeaponL != null && m_WeaponR != null;
            if (dual && Mathf.Abs(shotIndex) % 2 == 1) m_KickL = 1f;
            else m_KickR = 1f;
        }

        /// <summary>Uma carga recarregou: pequena animação (revólver a girar, cartucho na caçadeira, etc.).</summary>
        public void OnChargeReloaded()
        {
            m_Elenco?.Charge();
            if (Style == RigStyle.DualRevolvers && m_Twirl < 0f)
            {
                m_Twirl = 0f;
                m_TwirlSide = m_TwirlSide > 0.5f ? 0f : 1f;
            }
            if (Style == RigStyle.Shotgun && m_ShellReload < 0f && m_WeaponR != null)
            {
                m_ShellReload = 0f;
                if (m_Shell == null)
                {
                    m_Shell = new GameObject("Shell").transform;
                    m_Shell.SetParent(m_GunR, false);
                    Art.Part(PrimitiveType.Capsule, m_Shell, Vector3.zero, new Vector3(0.035f, 0.045f, 0.035f), new Color(0.95f, 0.25f, 0.2f), true,
                        new Vector3(90f, 0f, 0f), ShadowCastingMode.Off);
                    Art.Part(PrimitiveType.Cylinder, m_Shell, new Vector3(0f, 0f, -0.04f), new Vector3(0.038f, 0.012f, 0.038f), new Color(1f, 0.8f, 0.3f), false,
                        new Vector3(90f, 0f, 0f), ShadowCastingMode.Off);
                    foreach (var t in m_Shell.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = m_Layer;
                }
                m_Shell.gameObject.SetActive(true);
            }
        }

        public void SetVisible(bool visible)
        {
            if (!visible) m_Elenco?.Hide();
            if (Root != null && Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
        }

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
            Root = null;
        }

        void DestroyMinigun()
        {
            if (m_MinigunHolder == null) return;
            foreach (var r in m_MinigunHolder.GetComponentsInChildren<Renderer>(true)) m_WeaponRenderers.Remove(r);
            Object.Destroy(m_MinigunHolder.gameObject);
            m_MinigunHolder = null;
            m_Minigun = null;
        }

        // ================================================================== animação

        public void Tick(float dt, ViewFrame f)
        {
            if (Root == null) return;
            float time = Time.time;
            // mãos presas à arma voltam à rotação de descanso (a orientação do pulso é recalculada no fim)
            if (m_HandR != null && m_HandR.parent != m_Sway) m_HandR.localRotation = m_HandRRestRot;
            if (m_HandL != null && m_HandL.parent != m_Sway) m_HandL.localRotation = m_HandLRestRot;

            // ---------------- bob, sway e aterragem
            float move01 = Mathf.Clamp01(f.speed / 7f);
            if (f.grounded) m_Bob += dt * (5f + f.speed * 1.1f);
            if (f.grounded && !m_WasGrounded) m_Land = 1f;
            m_WasGrounded = f.grounded;
            m_Land = Mathf.MoveTowards(m_Land, 0f, dt * 4f);
            float landing = Style == RigStyle.Bow && m_Elenco != null ? ElencoHands.Curve(1f - m_Land, .23f) : m_Land;

            var targetSway = new Vector2(Mathf.Clamp(-f.look.x * 0.004f, -0.05f, 0.05f), Mathf.Clamp(-f.look.y * 0.004f, -0.04f, 0.04f));
            m_SwayV = Vector2.Lerp(m_SwayV, targetSway, 1f - Mathf.Exp(-10f * dt));

            float bobX = Mathf.Sin(m_Bob) * 0.014f * move01;
            float bobY = -Mathf.Abs(Mathf.Cos(m_Bob)) * 0.012f * move01;
            float idle = Mathf.Sin(time * 1.6f) * 0.004f;
            if (m_LinceView)
            {
                // Desacelerar a passada antes da suspensão. A curva vertical tem
                // derivada contínua nos dois apoios, sem a ponta de Abs(cos).
                m_LinceMove = Mathf.Lerp(m_LinceMove, f.grounded ? move01 : 0f, 1f - Mathf.Exp(-15f * dt));
                bobX = Mathf.Sin(m_Bob) * .008f * m_LinceMove;
                bobY = (-.0035f * (1f + Mathf.Cos(2f * m_Bob))) * m_LinceMove;
                idle *= .55f;
                landing = ElencoHands.Curve(1f - m_Land, .4f) * .6f;
            }
            float sprint = f.sprinting ? 1f : 0f;
            if (m_DualActor)
            {
                m_DualSprint = Mathf.MoveTowards(m_DualSprint, sprint, dt * 6f);
                m_DualAir = Mathf.MoveTowards(m_DualAir, f.grounded ? 0f : 1f, dt * 7f);
                sprint = Mathf.SmoothStep(0f, .58f, m_DualSprint);
            }
            if (m_Elenco != null) sprint = m_Elenco.Sprint(dt, f.sprinting);
            if (m_RiotView)
            {
                // Apenas a transição do modelo visual, sem mover a câmara do jogador.
                m_RiotSprint = Mathf.MoveTowards(m_RiotSprint, sprint, dt * 6.5f);
                sprint = Mathf.SmoothStep(0f, 1f, m_RiotSprint);
            }
            m_Raise = Mathf.MoveTowards(m_Raise, 0f, dt * 2.5f);
            if (m_Melee >= 0f)
            {
                m_Melee += dt;
                float t = Mathf.Clamp01(m_Melee / m_MeleeDuration);
                float swing = Mathf.Sin(t * Mathf.PI);
                m_MeleeSwing = swing;
                m_Knife.localPosition = m_KnifeRest + new Vector3(-0.35f * swing, 0.2f * swing, 0.2f * swing);
                m_Knife.localRotation = Quaternion.Euler(-35f * swing, 0f, -75f * swing);
                if (t >= 1f)
                {
                    m_Melee = -1f;
                    m_MeleeSwing = 0f;
                    m_Knife.localPosition = m_KnifeRest;
                    m_Knife.localRotation = Quaternion.identity;
                    m_Knife.gameObject.SetActive(false);
                }
            }

            // Deslize: entrada rápida, a arma inclina e desce um pouco; saída mais lenta.
            m_SlideFP = Mathf.MoveTowards(m_SlideFP, f.sliding ? 1f : 0f, dt / (f.sliding ? 0.11f : 0.22f));
            float slide = Mathf.SmoothStep(0f, 1f, m_SlideFP);
            float slideBuzz = Mathf.Sin(time * 38f) * 0.0025f * slide;
            if (m_LinceView)
            {
                slideBuzz *= .18f;
                sprint *= .72f;
            }
            if (sprayView)
            {
                // Conservar a passada alternada sem empurrar a mão esquerda para a margem.
                sprint *= .48f;
                slideBuzz *= .3f;
            }
            float land = m_DualActor ? Mathf.Sin(m_Land * Mathf.PI) : landing;
            float raise = m_DualActor ? Mathf.Sin(m_Raise * Mathf.PI) : m_Raise;
            m_Sway.localPosition = new Vector3(bobX + m_SwayV.x + 0.022f * slide, bobY + idle + m_SwayV.y - land * 0.03f - sprint * 0.04f + raise * 0.05f - 0.042f * slide + slideBuzz, -sprint * 0.03f - 0.02f * slide);
            m_Sway.localRotation = Quaternion.Euler(sprint * 12f - raise * 12f - 5f * slide, -sprint * 18f + 7f * slide, sprint * 10f + m_SwayV.x * 60f - 13f * slide);

            // ---------------- recuo
            m_KickR = Mathf.MoveTowards(m_KickR, 0f, dt * 7f);
            m_KickL = Mathf.MoveTowards(m_KickL, 0f, dt * 7f);

            float stride = 0f;
            if (m_DualActor)
            {
                stride = Mathf.Sin(m_Bob) * move01 * (1f - m_DualAir) * (1f - slide);
                m_Sway.localPosition += new Vector3(0f, .018f + .025f * m_DualAir, .018f);
                m_ElbowR = ElbowR + new Vector3(.046f, .095f + .025f * stride, -.024f);
                m_ElbowL = ElbowL + new Vector3(-.046f, .095f - .025f * stride, -.024f);
                float response = 1f - Mathf.Exp(-32f * dt);
                m_BurstR = Mathf.Lerp(m_BurstR, m_KickR, response);
                m_BurstL = Mathf.Lerp(m_BurstL, m_KickL, response);
            }
            switch (Style)
            {
                case RigStyle.DualRevolvers:
                {
                    PoseGun(m_GunR, m_GunRRest, m_KickR, 0.06f, 16f, TwirlAngle(0f));
                    PoseGun(m_GunL, m_GunLRest, m_KickL, 0.06f, 16f, TwirlAngle(1f));
                    if (m_Twirl >= 0f)
                    {
                        m_Twirl += dt / 0.4f;
                        if (m_Twirl >= 1f) m_Twirl = -1f;
                    }
                    if (m_WeaponR != null && m_WeaponR.drum != null) m_WeaponR.drum.localRotation *= Quaternion.Euler(0f, 0f, 900f * m_KickR * dt);
                    if (m_WeaponL != null && m_WeaponL.drum != null) m_WeaponL.drum.localRotation *= Quaternion.Euler(0f, 0f, -900f * m_KickL * dt);
                    break;
                }

                case RigStyle.DualSMG:
                {
                    // Transformação: as metralhadoras descem e a Minigun sobe (e o contrário no fim)
                    float target = m_SuperMode ? 1f : 0f;
                    m_Transform = Mathf.MoveTowards(m_Transform, target, dt / 0.35f);
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_Transform * 2f));
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_Transform * 2f - 1f));
                    var drop = new Vector3(0f, (m_DualActor ? -.27f : -.4f) * down, -.08f * down);
                    var step = new Vector3(0f, .012f, .026f) * (stride * (1f - down));
                    float recoilR = m_DualActor ? m_BurstR : m_KickR;
                    float recoilL = m_DualActor ? m_BurstL : m_KickL;
                    PoseGun(m_GunR, m_GunRRest + drop + step, recoilR * (1f - down), 0.045f, 9f, 0f);
                    PoseGun(m_GunL, m_GunLRest + drop - step, recoilL * (1f - down), 0.045f, 9f, 0f);
                    if (m_GunR != null) m_GunR.localRotation *= Quaternion.Euler(down * 40f, 0f, -down * 25f);
                    if (m_GunL != null) m_GunL.localRotation *= Quaternion.Euler(down * 40f, 0f, down * 25f);

                    if (m_MinigunHolder != null)
                    {
                        m_MinigunSpin = Mathf.MoveTowards(m_MinigunSpin, 0f, dt * 1.8f);
                        var shake = new Vector3(Mathf.Sin(time * 77f), Mathf.Cos(time * 69f), 0f) * 0.008f * m_MinigunSpin;
                        // Fora do ecrã enquanto as metralhadoras descem ou sobem: só aparece a subir, já com as mãos.
                        bool shown = up > 0.001f;
                        if (m_DualActor)
                        {
                            // Mascarar apenas os objetos. Os suportes SmgR/L são também pais das mãos.
                            if (m_WeaponR.root.gameObject.activeSelf == shown) m_WeaponR.root.gameObject.SetActive(!shown);
                            if (m_WeaponL.root.gameObject.activeSelf == shown) m_WeaponL.root.gameObject.SetActive(!shown);
                            if (m_SupportHand != null && m_SupportHand.gameObject.activeSelf != shown)
                            {
                                m_PairHand.gameObject.SetActive(!shown);
                                m_SupportHand.gameObject.SetActive(shown);
                                m_HandL = shown ? m_SupportHand : m_PairHand;
                            }
                        }
                        float depth = m_DualActor ? .41f : .75f;
                        m_MinigunHolder.localPosition = m_MinigunRest + new Vector3(0f, -depth * (1f - up), -0.03f * recoilR) + shake;
                        // Enquanto está em baixo, os canos apontam para o chão para não espreitarem no ecrã sem as mãos.
                        m_MinigunHolder.localRotation = Quaternion.Euler(40f * (1f - up) - 6f * up - 3f * recoilR, -14f, -4f);   // ligeiramente de lado: os canos ficam à vista
                        if (m_Minigun.drum != null) m_Minigun.drum.localRotation *= Quaternion.Euler(0f, 0f, (240f + 2200f * m_MinigunSpin) * dt * up);
                        // As mãos passam para a Minigun (pega de trás e na alça superior)
                        if (shown && m_HandR != null && m_HandL != null)
                        {
                            m_HandR.SetPositionAndRotation(m_MinigunHolder.TransformPoint(m_MinigunGripR), m_MinigunHolder.rotation * Quaternion.Euler(10f, 0f, 0f));
                            m_HandL.SetPositionAndRotation(m_MinigunHolder.TransformPoint(m_MinigunGripL), m_MinigunHolder.rotation * Quaternion.Euler(-16f, 0f, 0f));
                        }
                        else
                        {
                            RestHand(m_HandR, m_HandRRestPos, m_HandRRestRot);
                            RestHand(m_HandL, m_HandLRestPos, m_HandLRestRot);
                        }
                        if (m_MinigunHolder.gameObject.activeSelf != shown) m_MinigunHolder.gameObject.SetActive(shown);
                        // Fim do modo: quando as metralhadoras voltaram, a Minigun desaparece
                        if (!m_SuperMode && m_Transform <= 0f) DestroyMinigun();
                    }
                    break;
                }

                case RigStyle.DualSprayCans:
                {
                    m_Spray = Mathf.MoveTowards(m_Spray, 0f, dt);
                    float shake = m_Spray > 0f ? 1f : 0f;
                    if (m_DualActor)
                    {
                        m_SprayBlend = Mathf.MoveTowards(m_SprayBlend, m_Spray > (sprayR ? .10f : .15f) ? 1f : 0f, dt * (sprayR?8f:7f));
                        shake = Mathf.SmoothStep(0f, 1f, m_SprayBlend);
                        ElencoHands.Open(sprayR,shake);
                        ElencoHands.Open(sprayL,shake);
                    }
                    var jitterR = new Vector3(Mathf.Sin(time * 70f), Mathf.Cos(time * 63f), 0f) * 0.006f * shake;
                    var jitterL = new Vector3(Mathf.Cos(time * 66f), Mathf.Sin(time * 71f), 0f) * 0.006f * shake;
                    // As latas acompanham o gesto sem vibração rápida junto à câmara.
                    if(sprayR){
                        jitterR=Vector3.zero;
                        jitterL=Vector3.zero;
                    }
                    m_GunR.localPosition = m_GunRRest + jitterR + new Vector3(-0.03f, 0.03f, 0.06f) * shake;
                    m_GunL.localPosition = m_GunLRest + jitterL + new Vector3(0.03f, 0.03f, 0.06f) * shake;
                    m_GunR.localRotation = Quaternion.Euler(-6f * shake, -8f * shake, (sprayR ? 2f : Mathf.Sin(time * 50f) * 6f) * shake);
                    m_GunL.localRotation = Quaternion.Euler(-6f * shake, 8f * shake, -(sprayL ? 2f : Mathf.Sin(time * 47f) * 6f) * shake);
                    if (m_DualActor)
                    {
                        float swing = stride * (1f - shake);
                        var arc = new Vector3(.003f, .016f, .034f) * swing;
                        m_GunR.localPosition += arc;
                        m_GunL.localPosition -= arc;
                        m_GunR.localRotation *= Quaternion.Euler(-4f * swing, 0f, 6f * swing);
                        m_GunL.localRotation *= Quaternion.Euler(4f * swing, 0f, 6f * swing);
                    }
                    break;
                }

                case RigStyle.DualExplosives:
                {
                    m_Throw += dt;
                    float t = m_Throw;
                    Vector3 off = Vector3.zero;
                    float rot = 0f;
                    bool hidden = false;
                    if (t < 0.12f) { off = new Vector3(0f, 0.06f, -0.05f) * (t / 0.12f); rot = -30f * (t / 0.12f); }
                    else if (t < 0.25f) { float k = (t - 0.12f) / 0.13f; off = Vector3.Lerp(new Vector3(0f, 0.06f, -0.05f), new Vector3(0f, 0.05f, 0.18f), k); rot = Mathf.Lerp(-30f, 50f, k); }
                    else if (t < 0.55f) { hidden = true; off = new Vector3(0f, -0.25f, 0f); }
                    else if (t < 0.8f) { float k = (t - 0.55f) / 0.25f; off = new Vector3(0f, -0.25f * (1f - k * k), 0f); }
                    // lança uma mão de cada vez (alternam a cada ataque); a outra só acompanha um pouco o balanço
                    bool rightThrows = m_ThrowSide == 0;
                    var gThrow = rightThrows ? m_GunR : m_GunL;
                    var gOther = rightThrows ? m_GunL : m_GunR;
                    gThrow.localPosition = (rightThrows ? m_GunRRest : m_GunLRest) + off;
                    gThrow.localRotation = Quaternion.Euler(rot, 0f, 0f);
                    gOther.localPosition = (rightThrows ? m_GunLRest : m_GunRRest) + (hidden ? new Vector3(0f, 0.012f, 0.01f) : Vector3.zero);
                    gOther.localRotation = Quaternion.identity;
                    var toss = m_Elenco?.toss;
                    toss?.Advance(dt);
                    SetHeld(m_WeaponR, toss?.Visible(false) ?? (!rightThrows || !hidden));
                    SetHeld(m_WeaponL, toss?.Visible(true) ?? (rightThrows || !hidden));
                    // Faíscas do rastilho
                    if (dt > 0f && Random.value < dt * 30f)
                    {
                        var w = Random.value < 0.5f ? m_WeaponR : m_WeaponL;
                        if (w != null && w.fuseTip != null && w.arrows != null && w.arrows.gameObject.activeInHierarchy)
                            Fx.Glow(w.fuseTip.position, Random.insideUnitSphere * 0.15f + Vector3.up * 0.2f, new Color(1f, 0.7f, 0.25f), 0.025f, 0.18f);
                    }
                    break;
                }

                case RigStyle.Bow:
                {
                    // Solta → volta a puxar a corda ao longo do cooldown
                    m_Draw = Mathf.MoveTowards(m_Draw, 1f, dt * 2.2f);
                    float pull = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((m_Draw - 0.15f) / 0.85f));
                    float kick = m_Elenco != null ? m_KickL * Mathf.SmoothStep(0f, 1f, m_Draw / .1056f) : m_KickL;
                    WeaponModels.PoseBow(m_WeaponL, pull, kick);
                    m_GunL.localPosition = m_GunLRest + new Vector3(0f, 0f, -0.04f * kick);
                    m_GunL.localRotation = m_GunLRot * Quaternion.Euler((m_Elenco != null ? -1.5f : -8f) * kick, 0f, 0f);
                    if (m_WeaponL != null && m_WeaponL.arrows != null) m_WeaponL.arrows.gameObject.SetActive(m_Elenco != null ? Time.time >= m_CageArrowReady : m_Draw > 0.35f);
                    // Mão direita fechada na corda, no nock
                    if (m_WeaponL != null && m_WeaponL.nock != null && m_HandR != null)
                        m_HandR.SetPositionAndRotation(m_WeaponL.nock.position, m_GunL.rotation * Quaternion.Euler(BowHandEuler));
                    break;
                }

                case RigStyle.SprayCan:
                {
                    m_Spray = Mathf.MoveTowards(m_Spray, 0f, dt);
                    float shake = m_Spray > 0f ? 1f : 0f;
                    var jitter = new Vector3(Mathf.Sin(time * 70f), Mathf.Cos(time * 63f), 0f) * 0.006f * shake;
                    m_GunR.localPosition = m_GunRRest + jitter + new Vector3(-0.03f, 0.03f, 0.06f) * shake;
                    m_GunR.localRotation = Quaternion.Euler(-6f * shake, -8f * shake, Mathf.Sin(time * 50f) * 6f * shake);
                    break;
                }

                case RigStyle.Shotgun:
                case RigStyle.Sniper:
                {
                    float kickBack = Style == RigStyle.Sniper ? 0.11f : 0.15f;
                    float kickRot = Style == RigStyle.Sniper ? 18f : 24f;
                    if (m_ModelArms != null && m_ModelArms.drivenWeapon != null) m_ModelArms.kick = m_KickR;   // a arma segue as mãos animadas
                    else
                    {
                        float response = m_KickR;
                        if (m_LinceView)
                        {
                            m_LinceKick = Mathf.Lerp(m_LinceKick, m_KickR, 1f - Mathf.Exp(-25f * dt));
                            response = m_LinceKick;
                        }
                        PoseGun(m_GunR, m_GunRRest, response, kickBack, kickRot, 0f);
                        m_GunR.localRotation = m_GunRRot * m_GunR.localRotation;
                    }
                    // O modelo importado não tem a peça móvel das primitivas.
                    if (m_RiotView && m_WeaponR != null && m_WeaponR.pump == null)
                        m_Pump = Mathf.MoveTowards(m_Pump, 1f, dt * 2.2f);
                    if (m_WeaponR != null && m_WeaponR.pump != null)
                    {
                        m_Pump = Mathf.MoveTowards(m_Pump, 1f, dt * 2.2f);
                        float pz = m_Pump > 0.2f && m_Pump < 0.8f ? Mathf.Sin((m_Pump - 0.2f) / 0.6f * Mathf.PI) * -0.09f : 0f;
                        m_WeaponR.pump.localPosition = new Vector3(0f, -0.015f, 0.27f + pz);
                    }
                    // Mão esquerda por baixo do cano (pump / guarda-mão); no modelo 3D, recua um pouco ao bombear
                    if (m_HandL != null && m_SupportT != null)
                    {
                        float pumpBack = m_WeaponR != null && m_WeaponR.pump == null && Style == RigStyle.Shotgun && m_Pump > 0.2f && m_Pump < 0.8f
                            ? Mathf.Sin((m_Pump - 0.2f) / 0.6f * Mathf.PI) * 0.06f : 0f;
                        m_HandL.SetPositionAndRotation(m_SupportT.position - m_GunR.forward * pumpBack * m_GunR.lossyScale.z, m_GunR.rotation * m_SupportRot);
                    }
                    // Recarga da caçadeira: a mão esquerda mete um cartucho por baixo e depois bombeia
                    if (Style == RigStyle.Shotgun && m_ShellReload >= 0f)
                    {
                        m_ShellReload += dt / 0.6f;
                        float t = m_ShellReload;
                        if (m_RiotView && m_HandL != null && m_SupportT != null)
                        {
                            // A mão parte da posição atual e regressa ao apoio em movimento.
                            float roll = t < .5f ? Mathf.Sin(Mathf.SmoothStep(0f,1f,t*2f)*Mathf.PI*.5f) : Mathf.Clamp01((1f-t)*2f);
                            m_GunR.localRotation *= Quaternion.Euler(0f,0f,-18f*roll);
                            var rest = m_HandL.localPosition;
                            var low = new Vector3(-.05f,-.15f,.18f);
                            var high = new Vector3(0f,-.08f,.12f);
                            if (t < .23f) m_HandL.localPosition = Vector3.Lerp(rest, low, Mathf.SmoothStep(0f,1f,t/.23f));
                            else if (t < .5f) m_HandL.localPosition = Vector3.Lerp(low, high, Mathf.SmoothStep(0f,1f,(t-.23f)/.27f));
                            else
                            {
                                float u = Mathf.SmoothStep(0f,1f,(t-.5f)/.36f);
                                m_HandL.localPosition = Vector3.Lerp(high, rest, u) + new Vector3(-.025f,-.055f,0f)*Mathf.Sin(u*Mathf.PI);
                            }
                            if (m_Shell != null)
                            {
                                m_Shell.gameObject.SetActive(t>=.19f && t<.5f);
                                m_Shell.localPosition=m_HandL.localPosition + new Vector3(0f,.038f,.018f);
                            }
                            if (t >= .5f && t - dt/.6f < .5f) m_Pump = 0f;
                        }
                        else if (t < 0.5f)
                        {
                            float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
                            var from = m_GunR.TransformPoint(new Vector3(0.02f, -0.22f, 0.05f));
                            var to = m_GunR.TransformPoint(new Vector3(0f, -0.08f, 0.12f));
                            if (m_HandL != null) m_HandL.position = Vector3.Lerp(from, to, k);
                            if (m_Shell != null) m_Shell.position = (m_HandL != null ? m_HandL.position : to) + m_GunR.TransformDirection(new Vector3(0f, 0.05f, 0.02f));
                            m_GunR.localRotation *= Quaternion.Euler(0f, 0f, -18f * Mathf.Sin(k * Mathf.PI * 0.5f));
                        }
                        else
                        {
                            if (m_Shell != null && m_Shell.gameObject.activeSelf)
                            {
                                m_Shell.gameObject.SetActive(false);
                                m_Pump = 0f; // bombeia depois de meter o cartucho
                                // PlayerCombat já toca a recarga desta carga.
                                // A animação não deve repetir o clip completo.
                            }
                            m_GunR.localRotation *= Quaternion.Euler(0f, 0f, -18f * Mathf.Clamp01((1f - t) * 2f));
                        }
                        if (t >= 1f) m_ShellReload = -1f;
                    }
                    if (m_WeaponR != null && m_WeaponR.scope != null && Style == RigStyle.Sniper)
                    {
                        // Tiro fatal armado: a lente brilha a vermelho
                        var glow = m_SuperMode
                            ? new Color(1f, 0.12f, 0.08f) * (0.7f + 0.3f * Mathf.Sin(time * 9f))
                            : m_Accent * (0.4f + 0.3f * Mathf.Sin(time * 3f));
                        foreach (var g in m_WeaponR.glowRenderers) Art.SetEmission(g, glow);
                    }
                    break;
                }

                default:
                    PoseGun(m_GunR, m_GunRRest, m_KickR, 0.06f, 12f, 0f);
                    break;
            }

            m_Elenco?.Apply(dt, f, m_SuperMode, m_Sway, m_ThrowSide, m_ElbowR, m_ElbowL, m_Bob);
            // ---------------- faca: a arma da direita baixa enquanto a mão direita dá o golpe
            if (m_KnifeHand != null)
            {
                if (m_MeleeSwing > 0f && m_GunR != null && Style != RigStyle.Bow)
                    m_GunR.localPosition += new Vector3(0.04f, -0.32f, -0.06f) * Mathf.Clamp01(m_MeleeSwing * 1.6f);
                // arco: a mão direita (da corda) é a que pega na faca
                bool knifeOut = m_Knife.gameObject.activeSelf;
                if (Style == RigStyle.Bow && m_HandR != null && m_HandR.gameObject.activeSelf == knifeOut) m_HandR.gameObject.SetActive(!knifeOut);
                var ke = m_Sway.TransformPoint(KnifeElbow);
                AimWrist(m_KnifeHand, ke, 1f);
                if (m_KnifeArm != null) StylizedHands.PoseForearm(m_KnifeArm, m_KnifeHand, ke);
            }

            // ---------------- pulsos virados para os cotovelos, depois os antebraços (fora do ecrã)
            AimWrist(m_HandR, m_Sway.TransformPoint(m_ElbowR), m_AimR);
            if (m_HandL != m_SupportHand) AimWrist(m_HandL, m_Sway.TransformPoint(m_ElbowL), m_AimL);
            if (m_UpperArmR != null && m_HandR != null)
            {
                // arco: o cotovelo fica a um antebraço do pulso, na direção do ponto de referência — recua quando
                // a corda é puxada; o braço vai do cotovelo ao ombro
                var wrist = m_HandR.Find("Wrist");
                var wp = wrist != null ? wrist.position : m_HandR.position;
                var dir = (m_Sway.TransformPoint(m_ElbowR) - wp).normalized;
                var elbow = wp + dir * (BowForearmLength * m_Sway.lossyScale.x);
                StylizedHands.PoseForearm(m_ArmR, m_HandR, elbow);
                StylizedHands.PoseLimb(m_UpperArmR, elbow, m_Sway.TransformPoint(m_Elenco != null ? new Vector3(.36f, -.26f, -.3f) : BowShoulder), m_Sway.up);
                if (m_UpperArmR.gameObject.activeSelf != m_HandR.gameObject.activeInHierarchy) m_UpperArmR.gameObject.SetActive(m_HandR.gameObject.activeInHierarchy);
            }
            else StylizedHands.PoseForearm(m_ArmR, m_HandR, m_Sway.TransformPoint(m_ElbowR));
            var leftElbow = m_Sway.TransformPoint(m_ElbowL);
            bool carrying = m_BarWrist && m_HandL == m_SupportHand && m_SupportHand.gameObject.activeInHierarchy;
            if (m_BarUpper && m_BarUpper.gameObject.activeSelf != carrying)
            {
                m_BarUpper.gameObject.SetActive(carrying);
                m_BarForearm.gameObject.SetActive(carrying);
            }
            if (carrying)
            {
                if (m_ArmL.gameObject.activeSelf) m_ArmL.gameObject.SetActive(false);
                // Mesmo plano da terceira pessoa. O pulso segue a barra e o cotovelo abre para fora.
                var wrist = m_Sway.InverseTransformPoint(m_BarWrist.position);
                var axis = new Vector3(-.435f, -.322f, .245f) - wrist;
                float span = Mathf.Clamp(axis.magnitude, .12f, BarUpper + BarForearm - .012f);
                axis.Normalize();
                float along = (span * span + BarForearm * BarForearm - BarUpper * BarUpper) / (2f * span);
                var pole = Vector3.ProjectOnPlane(new Vector3(-1f, -.62f, 0f), axis).normalized;
                var elbow = wrist + axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, BarForearm * BarForearm - along * along));
                leftElbow = m_Sway.TransformPoint(elbow);
                StylizedHands.PoseLimb(m_BarForearm, m_BarWrist.position, leftElbow, m_SupportHand.up);
                StylizedHands.PoseLimb(m_BarUpper, leftElbow, m_Sway.TransformPoint(wrist + axis * span), m_Sway.up);
            }
            else StylizedHands.PoseForearm(m_ArmL, m_HandL, leftElbow);
            if(denimR){
                FitDenim(denimR,canWristR,1f);
                FitDenim(denimL,canWristL,-1f);
            }
            if (m_Forearms != null)
            {
                m_Forearms.elbowR = m_Sway.TransformPoint(m_ElbowR);
                m_Forearms.elbowL = leftElbow;
            }

            // Riot: os ombros acompanham parte do movimento da arma (antes da animação deste fotograma)
            if (m_RiotArmsRoot != null && m_GunR != null)
                m_RiotArmsRoot.localPosition = m_RiotArmsBase + (m_GunR.localPosition - m_GunRRest) * RiotArmsFollow
                    // Na subida do Super, o ombro visual compensa a inclinação do balanço.
                    + new Vector3(.226f, -.116f, .039f) * Mathf.SmoothStep(0f, 1f, m_Raise)
                    + RiotSlideShoulders * slide;
            if (m_RiotArms != null) m_RiotArms.raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_Raise));

            // ---------------- Super pronto: arma brilha a pulsar
            if (f.superReady)
            {
                m_SuperPulse += dt;
                float p = 0.25f + 0.25f * Mathf.Sin(m_SuperPulse * 6f);
                var c = Color.Lerp(m_Accent, new Color(1f, 0.85f, 0.3f), 0.5f) * p;
                foreach (var r in m_WeaponRenderers) Art.SetEmission(r, c);
                m_SuperGlowApplied = true;
            }
            else if (m_SuperGlowApplied)
            {
                foreach (var r in m_WeaponRenderers) Art.SetEmission(r, Color.black);
                m_SuperGlowApplied = false;
            }
        }

        /// <summary>Mão esquerda na Minigun: na alça superior, palma para cima.</summary>

        static readonly Vector3 HandBack = new Vector3(Mathf.Sin(18f * Mathf.Deg2Rad), 0f, -Mathf.Cos(18f * Mathf.Deg2Rad));

        /// <summary>
        /// Roda a mão à volta do eixo do objeto agarrado (mantém a pega) para o pulso apontar para o cotovelo,
        /// para o antebraço sair da mão sem a atravessar.
        /// </summary>
        static void AimWrist(Transform hand, Vector3 elbowWorld, float weight)
        {
            if (hand == null || weight <= 0f) return;
            bool left = hand.localScale.x < 0f;
            var axis = hand.up;
            var e = elbowWorld - hand.position;
            e -= axis * Vector3.Dot(e, axis);
            if (e.sqrMagnitude < 1e-6f) return;
            var back = new Vector3(left ? -HandBack.x : HandBack.x, 0f, HandBack.z);
            var target = Quaternion.LookRotation(e.normalized, axis) * Quaternion.Inverse(Quaternion.LookRotation(back, Vector3.up));
            hand.rotation = Quaternion.Slerp(hand.rotation, target, weight);
        }

        /// <summary>Volta a pôr a mão no punho da arma (depois de ter ido à Minigun).</summary>
        static void RestHand(Transform hand, Vector3 localPos, Quaternion localRot)
        {
            if (hand == null) return;
            hand.localPosition = localPos;
            hand.localRotation = localRot;
        }

        float TwirlAngle(float side)
        {
            if (m_Twirl < 0f || Mathf.Abs(m_TwirlSide - side) > 0.1f) return 0f;
            return Mathf.SmoothStep(0f, 1f, m_Twirl) * 360f;
        }

        static void PoseGun(Transform gun, Vector3 rest, float kick, float back, float rot, float twirl)
        {
            if (gun == null) return;
            gun.localPosition = rest + new Vector3(0f, 0.015f * kick, -back * kick);
            gun.localRotation = Quaternion.Euler(-rot * kick - twirl, 0f, 0f);
        }

        static void SetHeld(WeaponModel w, bool visible)
        {
            if (w == null || w.arrows == null) return;
            if (w.arrows.gameObject.activeSelf != visible) w.arrows.gameObject.SetActive(visible);
        }
    }
}
