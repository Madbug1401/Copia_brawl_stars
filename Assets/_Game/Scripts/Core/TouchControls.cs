using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>Controlos no ecrã tátil (Android). Cada um tem posição, tamanho e visibilidade guardados à parte.</summary>
    public enum TouchButton
    {
        Move,        // joystick virtual (esquerda)
        FireRight,   // disparar (direita; arrastar o dedo também mira)
        FireLeft,    // disparar (esquerda)
        Aim,         // mirar (ADS / luneta)
        Jump,
        Crouch,      // tocar: agachar / levantar; a correr: slide
        Sprint,      // tocar: correr até parar
        Melee,       // facada
        Super,
        Interact,    // reanimar (cooperativo)
        FeedPet,
        Emote,       // roda de sprays (manter e arrastar)
        LeanLeft,
        LeanRight,
        Thermal,     // luneta térmica (Lince)
        Scoreboard,
        Pause,
    }

    /// <summary>
    /// Controlos táteis para a build mobile, com a disposição habitual dos FPS de telemóvel: joystick à esquerda,
    /// arrastar no lado direito para olhar, botão de disparo dos dois lados (o da direita também mira ao arrastar),
    /// botões de saltar, agachar, correr, facada, Super e mirar à volta do polegar direito, e disparo automático opcional
    /// (dispara sozinho quando a mira está num inimigo ao alcance).
    ///
    /// Não substitui o teclado/comando: GameInputSettings junta estas ações às teclas (como faz com o comando), por isso
    /// tudo o que já lê GameAction funciona sem mudanças. O olhar entra em InputReader.Look.
    ///
    /// A disposição muda-se em SETTINGS ▸ TOUCH ▸ EDIT LAYOUT (arrastar, tamanho, mostrar/esconder); fica em Prefs
    /// "fpslan.touch.*". No PC, com "Touch controls: ON", o rato faz de dedo (para testar no Editor; o Device Simulator
    /// do Unity também envia toques).
    /// </summary>
    [DefaultExecutionOrder(-100)]   // antes do PlayerNetwork e do GameUI: as ações "carregadas neste frame" já estão prontas
    public class TouchControls : MonoBehaviour
    {
        // ------------------------------------------------------------------ preferências

        const string Prefix = "fpslan.touch.";
        const string KeyMode = Prefix + "mode";            // 0 auto (só em telemóvel), 1 ligado, 2 desligado
        const string KeyLookSens = Prefix + "lookSens";
        const string KeyInvertY = Prefix + "invertY";
        const string KeyAutoFire = Prefix + "autoFire";
        const string KeyFloating = Prefix + "floatingStick";
        const string KeyScale = Prefix + "scale";
        const string KeyOpacity = Prefix + "opacity";
        const string KeyFirstRun = Prefix + "initialized";

        public enum Mode { Auto = 0, On = 1, Off = 2 }

        public static Mode ControlMode
        {
            get => (Mode)Mathf.Clamp(Prefs.GetInt(KeyMode, 0), 0, 2);
            set { Prefs.SetInt(KeyMode, (int)value); Prefs.Save(); ResetState(); }
        }

        /// <summary>Graus rodados ao arrastar a altura do ecrã inteira, com a sensibilidade a 1.</summary>
        public const float DegreesPerScreenHeight = 150f;

        public static float LookSensitivity
        {
            get => Mathf.Clamp(Prefs.GetFloat(KeyLookSens, 1f), 0.2f, 4f);
            set => Prefs.SetFloat(KeyLookSens, Mathf.Clamp(value, 0.2f, 4f));
        }

        public static bool InvertY
        {
            get => Prefs.GetInt(KeyInvertY, 0) == 1;
            set { Prefs.SetInt(KeyInvertY, value ? 1 : 0); Prefs.Save(); }
        }

        /// <summary>Dispara sozinho quando a mira passa por um inimigo ao alcance da arma.</summary>
        public static bool AutoFire
        {
            get => Prefs.GetInt(KeyAutoFire, 0) == 1;
            set { Prefs.SetInt(KeyAutoFire, value ? 1 : 0); Prefs.Save(); }
        }

        /// <summary>Joystick flutuante: aparece onde o polegar toca, na metade esquerda do ecrã.</summary>
        public static bool FloatingStick
        {
            get => Prefs.GetInt(KeyFloating, 1) == 1;
            set { Prefs.SetInt(KeyFloating, value ? 1 : 0); Prefs.Save(); }
        }

        /// <summary>Tamanho global dos botões (o tamanho de cada botão multiplica por este).</summary>
        public static float GlobalScale
        {
            get => Mathf.Clamp(Prefs.GetFloat(KeyScale, 1f), 0.6f, 1.6f);
            set => Prefs.SetFloat(KeyScale, Mathf.Clamp(value, 0.6f, 1.6f));
        }

        public static float Opacity
        {
            get => Mathf.Clamp(Prefs.GetFloat(KeyOpacity, 0.75f), 0.2f, 1f);
            set => Prefs.SetFloat(KeyOpacity, Mathf.Clamp(value, 0.2f, 1f));
        }

        /// <summary>Controlos táteis em uso (telemóvel, ou forçados nas definições).</summary>
        public static bool Active
        {
            get
            {
                var m = ControlMode;
                return s_Instance != null && (m == Mode.On || (m == Mode.Auto && Application.isMobilePlatform));
            }
        }

        /// <summary>No PC com os controlos táteis ligados, o rato faz de dedo: os botões do rato não contam como teclas.</summary>
        public static bool SuppressMouseButtons => Active;

        /// <summary>A editar a disposição (ecrã inteiro; o jogo não recebe input).</summary>
        public static bool Editing { get; private set; }

        // ------------------------------------------------------------------ disposição

        struct Layout
        {
            public Vector2 pos;      // normalizada dentro da área segura, origem em baixo à esquerda
            public float size;       // multiplicador do raio base
            public bool visible;
            public string label;
            public Color color;
        }

        static readonly TouchButton[] s_AllButtons = (TouchButton[])System.Enum.GetValues(typeof(TouchButton));

        static Layout Default(TouchButton b)
        {
            var fire = new Color(0.93f, 0.32f, 0.24f);
            var move = new Color(0.36f, 0.62f, 0.95f);
            var util = new Color(0.30f, 0.36f, 0.50f);
            var gold = new Color(1f, 0.74f, 0.18f);
            switch (b)
            {
                case TouchButton.Move: return L(0.15f, 0.33f, 1f, true, "", move);
                case TouchButton.FireLeft: return L(0.07f, 0.68f, 0.85f, true, "FIRE", fire);
                case TouchButton.Sprint: return L(0.29f, 0.60f, 0.70f, true, "SPRINT", move);
                case TouchButton.FireRight: return L(0.84f, 0.30f, 1.25f, true, "FIRE", fire);
                case TouchButton.Aim: return L(0.935f, 0.55f, 0.85f, true, "AIM", new Color(0.16f, 0.66f, 0.62f));
                case TouchButton.Jump: return L(0.955f, 0.30f, 0.85f, true, "JUMP", move);
                case TouchButton.Crouch: return L(0.955f, 0.11f, 0.85f, true, "CROUCH", move);
                case TouchButton.Melee: return L(0.84f, 0.09f, 0.70f, true, "KNIFE", util);
                case TouchButton.Super: return L(0.73f, 0.17f, 1.0f, true, "SUPER", gold);
                case TouchButton.Interact: return L(0.73f, 0.43f, 0.75f, true, "REVIVE", new Color(0.3f, 0.75f, 0.4f));
                case TouchButton.FeedPet: return L(0.625f, 0.10f, 0.60f, true, "PET", util);
                case TouchButton.Emote: return L(0.215f, 0.93f, 0.55f, true, "SPRAY", util);
                case TouchButton.LeanLeft: return L(0.80f, 0.57f, 0.60f, false, "LEAN", util);
                case TouchButton.LeanRight: return L(0.87f, 0.57f, 0.60f, false, "LEAN", util);
                case TouchButton.Thermal: return L(0.935f, 0.75f, 0.60f, true, "THERMAL", new Color(0.95f, 0.5f, 0.15f));
                case TouchButton.Scoreboard: return L(0.095f, 0.93f, 0.55f, true, "SCORE", util);
                case TouchButton.Pause: return L(0.035f, 0.93f, 0.55f, true, "MENU", util);
                default: return L(0.5f, 0.5f, 1f, false, b.ToString(), util);
            }
        }

        static Layout L(float x, float y, float size, bool visible, string label, Color color) =>
            new Layout { pos = new Vector2(x, y), size = size, visible = visible, label = label, color = color };

        static string Key(TouchButton b, string field) => Prefix + b + "." + field;

        static Layout Get(TouchButton b)
        {
            var l = Default(b);
            if (Prefs.HasKey(Key(b, "x"))) l.pos = new Vector2(Prefs.GetFloat(Key(b, "x")), Prefs.GetFloat(Key(b, "y")));
            if (Prefs.HasKey(Key(b, "s"))) l.size = Mathf.Clamp(Prefs.GetFloat(Key(b, "s")), 0.4f, 2f);
            if (Prefs.HasKey(Key(b, "v"))) l.visible = Prefs.GetInt(Key(b, "v")) == 1;
            return l;
        }

        static void SetPos(TouchButton b, Vector2 normalized)
        {
            Prefs.SetFloat(Key(b, "x"), Mathf.Clamp01(normalized.x));
            Prefs.SetFloat(Key(b, "y"), Mathf.Clamp01(normalized.y));
        }

        static void SetSize(TouchButton b, float size) => Prefs.SetFloat(Key(b, "s"), Mathf.Clamp(size, 0.4f, 2f));
        static void SetVisible(TouchButton b, bool v) => Prefs.SetInt(Key(b, "v"), v ? 1 : 0);

        public static void ResetLayout()
        {
            foreach (var b in s_AllButtons)
            {
                Prefs.DeleteKey(Key(b, "x"));
                Prefs.DeleteKey(Key(b, "y"));
                Prefs.DeleteKey(Key(b, "s"));
                Prefs.DeleteKey(Key(b, "v"));
            }
            Prefs.DeleteKey(KeyScale);
            Prefs.DeleteKey(KeyOpacity);
            Prefs.Save();
        }

        static Rect SafeArea
        {
            get
            {
                var a = Screen.safeArea;
                return a.width > 1f && a.height > 1f ? a : new Rect(0f, 0f, Screen.width, Screen.height);
            }
        }

        /// <summary>Raio base dos botões em píxeis (cresce com o ecrã).</summary>
        static float BaseRadius => Mathf.Clamp(Mathf.Min(Screen.height, Screen.width * 0.5f) * 0.085f, 30f, 150f) * GlobalScale;

        static float Radius(TouchButton b, Layout l) => BaseRadius * l.size * (b == TouchButton.Move ? 1.75f : 1f);

        /// <summary>Centro em píxeis de ecrã (origem em baixo à esquerda, como Input.touches).</summary>
        static Vector2 Center(Layout l)
        {
            var a = SafeArea;
            return new Vector2(a.xMin + l.pos.x * a.width, a.yMin + l.pos.y * a.height);
        }

        /// <summary>Botões que fazem sentido agora (a luneta térmica só com o Lince; reanimar só no cooperativo; pet só com pet).</summary>
        static bool Relevant(TouchButton b)
        {
            if (Editing) return true;
            var me = PlayerNetwork.Local;
            switch (b)
            {
                case TouchButton.Thermal:
                    return me != null && me.Brawler != null && me.Brawler.firstPerson.rig == RigStyle.Sniper;   // (ler AimHeld aqui gastaria o toque de mirar deste frame)
                case TouchButton.Interact:
                    return MatchManager.IsCoopActive;
                case TouchButton.FeedPet:
                    return me != null && me.Loadout.Value.petHash != 0;
                default:
                    return true;
            }
        }

        // ------------------------------------------------------------------ estado

        struct Finger
        {
            public TouchButton control;
            public bool look;
            public Vector2 origin;   // joystick: centro
            public Vector2 last;
        }

        struct Point
        {
            public int id;
            public Vector2 pos;
            public TouchPhase phase;
        }

        static TouchControls s_Instance;
        static readonly Dictionary<int, Finger> s_Fingers = new Dictionary<int, Finger>();
        static readonly List<Point> s_Points = new List<Point>();
        static readonly bool[] s_Held = new bool[32];
        static readonly bool[] s_Pressed = new bool[32];
        static Vector2 s_Move;
        static Vector2 s_LookDegrees;
        static Vector2 s_StickCenter, s_StickOffset;
        static bool s_StickActive;
        static bool s_SprintLatch, s_StickSprint, s_CrouchLatch;
        static float s_AutoFireUntil;
        static bool s_AutoFireOnTarget;
        static bool s_MouseDown;
        static Vector2 s_MouseLast;

        public static Vector2 Move => Active ? s_Move : Vector2.zero;

        /// <summary>Olhar deste frame em "unidades de rato" (InputReader.Look), já com a sensibilidade tátil.</summary>
        public static Vector2 LookAsMouse => Active ? s_LookDegrees / Mathf.Max(0.01f, GameSession.Sensitivity) : Vector2.zero;

        public static bool ActionHeld(GameAction a)
        {
            if (!Active) return false;
            switch (a)
            {
                case GameAction.Fire: return Held(TouchButton.FireRight) || Held(TouchButton.FireLeft) || Time.time < s_AutoFireUntil;
                case GameAction.Aim: return Held(TouchButton.Aim);
                case GameAction.Jump: return Held(TouchButton.Jump);
                case GameAction.Crouch: return s_CrouchLatch;
                case GameAction.Sprint: return s_SprintLatch || s_StickSprint;
                case GameAction.Melee: return Held(TouchButton.Melee);
                case GameAction.Super: return Held(TouchButton.Super);
                case GameAction.Interact: return Held(TouchButton.Interact);
                case GameAction.FeedPet: return Held(TouchButton.FeedPet);
                case GameAction.Emote: return Held(TouchButton.Emote);
                case GameAction.LeanLeft: return Held(TouchButton.LeanLeft);
                case GameAction.LeanRight: return Held(TouchButton.LeanRight);
                case GameAction.ThermalScope: return Held(TouchButton.Thermal);
                case GameAction.Scoreboard: return Held(TouchButton.Scoreboard);
                case GameAction.Pause: return Held(TouchButton.Pause);
                default: return false;
            }
        }

        public static bool ActionPressed(GameAction a)
        {
            if (!Active) return false;
            switch (a)
            {
                case GameAction.Fire: return Pressed(TouchButton.FireRight) || Pressed(TouchButton.FireLeft);
                case GameAction.Aim: return Pressed(TouchButton.Aim);
                case GameAction.Jump: return Pressed(TouchButton.Jump);
                case GameAction.Crouch: return Pressed(TouchButton.Crouch);
                case GameAction.Sprint: return Pressed(TouchButton.Sprint);
                case GameAction.Melee: return Pressed(TouchButton.Melee);
                case GameAction.Super: return Pressed(TouchButton.Super);
                case GameAction.Interact: return Pressed(TouchButton.Interact);
                case GameAction.FeedPet: return Pressed(TouchButton.FeedPet);
                case GameAction.Emote: return Pressed(TouchButton.Emote);
                case GameAction.LeanLeft: return Pressed(TouchButton.LeanLeft);
                case GameAction.LeanRight: return Pressed(TouchButton.LeanRight);
                case GameAction.ThermalScope: return Pressed(TouchButton.Thermal);
                case GameAction.Scoreboard: return Pressed(TouchButton.Scoreboard);
                case GameAction.Pause: return Pressed(TouchButton.Pause);
                default: return false;
            }
        }

        static bool Held(TouchButton b) => s_Held[(int)b];
        static bool Pressed(TouchButton b) => s_Pressed[(int)b];

        static void ResetState()
        {
            s_Fingers.Clear();
            System.Array.Clear(s_Held, 0, s_Held.Length);
            System.Array.Clear(s_Pressed, 0, s_Pressed.Length);
            s_Move = Vector2.zero;
            s_LookDegrees = Vector2.zero;
            s_StickActive = false;
            s_StickOffset = Vector2.zero;
            s_SprintLatch = s_StickSprint = s_CrouchLatch = false;
            s_AutoFireUntil = 0f;
            s_AutoFireOnTarget = false;
            s_MouseDown = false;
        }

        // ------------------------------------------------------------------ ciclo de vida

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            ResetState();
            Editing = false;
            if (s_Instance != null) return;
            var go = new GameObject("TouchControls");
            DontDestroyOnLoad(go);
            go.AddComponent<TouchControls>();

            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = 60;   // o Android fica nos 30 por defeito
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                // Primeiro arranque no telemóvel: mirar com um toque (liga/desliga), como nos FPS de telemóvel
                if (!Prefs.HasKey(KeyFirstRun))
                {
                    Prefs.SetInt(KeyFirstRun, 1);
                    GameSession.AimToggle = true;
                }
            }
        }

        void Awake()
        {
            if (s_Instance != null && s_Instance != this) { Destroy(gameObject); return; }
            s_Instance = this;
        }

        void OnDestroy()
        {
            if (s_Instance != this) return;
            s_Instance = null;
            TouchIcons.Release();
        }

        void Update()
        {
            System.Array.Clear(s_Pressed, 0, s_Pressed.Length);
            System.Array.Clear(s_Held, 0, s_Held.Length);
            s_Move = Vector2.zero;
            s_LookDegrees = Vector2.zero;
            s_StickActive = false;
            s_StickSprint = false;

            if (!Active || Editing || !GameUI.GameplayInputAllowed)
            {
                s_Fingers.Clear();
                s_SprintLatch = false;
                s_CrouchLatch = false;
                s_AutoFireUntil = 0f;
                s_AutoFireOnTarget = false;
                return;
            }

            var me = PlayerNetwork.Local;
            if (me == null || me.Health.IsDead) s_CrouchLatch = false;

            GatherPoints();
            float degPerPixel = DegreesPerScreenHeight / Mathf.Max(1f, Screen.height) * LookSensitivity;

            foreach (var p in s_Points)
            {
                if (p.phase == TouchPhase.Began) BeginFinger(p);
                if (!s_Fingers.TryGetValue(p.id, out var f)) continue;

                if (f.look)
                {
                    AddLook(p.pos - f.last, degPerPixel);
                }
                else if (f.control == TouchButton.Move)
                {
                    float r = Radius(TouchButton.Move, Get(TouchButton.Move));
                    var raw = p.pos - f.origin;
                    // Joystick flutuante: se o polegar passa muito da borda, o centro segue-o (não "prende")
                    if (FloatingStick && raw.magnitude > r * 1.6f)
                    {
                        f.origin = p.pos - raw.normalized * r * 1.6f;
                        raw = p.pos - f.origin;
                    }
                    s_StickCenter = f.origin;
                    s_StickOffset = Vector2.ClampMagnitude(raw, r);
                    s_StickActive = true;
                    var m = s_StickOffset / r;
                    s_Move = m.magnitude < 0.12f ? Vector2.zero : m;
                    // Empurrar o joystick para cima, além da borda: corre (e continua a correr enquanto o polegar ficar)
                    if (raw.y > r * 1.2f && Mathf.Abs(raw.x) < raw.y * 0.7f) s_StickSprint = true;
                }
                else
                {
                    s_Held[(int)f.control] = true;
                    // O disparo da direita e a roda de sprays também rodam a câmara ao arrastar
                    if (f.control == TouchButton.FireRight || f.control == TouchButton.FireLeft || f.control == TouchButton.Emote)
                        AddLook(p.pos - f.last, degPerPixel);
                }

                f.last = p.pos;
                if (p.phase == TouchPhase.Ended || p.phase == TouchPhase.Canceled) s_Fingers.Remove(p.id);
                else s_Fingers[p.id] = f;
            }

            // Correr acaba quando se deixa de andar para a frente
            if (s_Move.y < 0.1f) s_SprintLatch = false;
            if (s_StickSprint) s_SprintLatch = true;

            UpdateAutoFire(me);
        }

        static void AddLook(Vector2 pixels, float degPerPixel)
        {
            float y = InvertY ? -pixels.y : pixels.y;
            s_LookDegrees += new Vector2(pixels.x, y) * degPerPixel;
        }

        void BeginFinger(Point p)
        {
            var hit = HitTest(p.pos);
            var f = new Finger { last = p.pos, origin = p.pos };
            if (hit.HasValue)
            {
                f.control = hit.Value;
                if (f.control == TouchButton.Move)
                    f.origin = FloatingStick ? p.pos : Center(Get(TouchButton.Move));
                else
                    OnButtonDown(f.control);
            }
            else if (FloatingStick && IsStickZone(p.pos) && !StickTaken())
            {
                f.control = TouchButton.Move;
                f.origin = p.pos;
            }
            else
            {
                f.look = true;
            }
            s_Fingers[p.id] = f;
        }

        static bool StickTaken()
        {
            foreach (var kv in s_Fingers)
                if (!kv.Value.look && kv.Value.control == TouchButton.Move) return true;
            return false;
        }

        /// <summary>Zona do joystick flutuante: metade esquerda, abaixo dos botões de cima.</summary>
        static bool IsStickZone(Vector2 pos)
        {
            var a = SafeArea;
            return pos.x < a.xMin + a.width * 0.42f && pos.y < a.yMin + a.height * 0.82f;
        }

        static void OnButtonDown(TouchButton b)
        {
            s_Pressed[(int)b] = true;
            s_Held[(int)b] = true;
            switch (b)
            {
                case TouchButton.Crouch:
                    s_CrouchLatch = !s_CrouchLatch;
                    break;
                case TouchButton.Sprint:
                    s_SprintLatch = !s_SprintLatch;
                    if (s_SprintLatch) s_CrouchLatch = false;
                    break;
                case TouchButton.Jump:
                    s_CrouchLatch = false;   // saltar levanta
                    break;
            }
        }

        static TouchButton? HitTest(Vector2 pos)
        {
            TouchButton? best = null;
            float bestDist = float.MaxValue;
            foreach (var b in s_AllButtons)
            {
                var l = Get(b);
                if (!l.visible || !Relevant(b)) continue;
                if (b == TouchButton.Move && FloatingStick) continue;   // o flutuante usa a zona inteira
                float r = Radius(b, l) * (b == TouchButton.Move ? 1f : 1.12f);   // margem para dedos
                float d = (pos - Center(l)).magnitude;
                if (d <= r && d / r < bestDist) { bestDist = d / r; best = b; }
            }
            return best;
        }

        static void GatherPoints()
        {
            s_Points.Clear();
#if ENABLE_LEGACY_INPUT_MANAGER
            int n = Input.touchCount;
            for (int i = 0; i < n; i++)
            {
                var t = Input.GetTouch(i);
                s_Points.Add(new Point { id = t.fingerId, pos = t.position, phase = t.phase });
            }
            if (n > 0 || Application.isMobilePlatform) return;
            // PC: o rato faz de um dedo (para testar no Editor)
            var mp = (Vector2)Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) { s_MouseDown = true; s_Points.Add(new Point { id = -1, pos = mp, phase = TouchPhase.Began }); }
            else if (Input.GetMouseButtonUp(0) && s_MouseDown) { s_MouseDown = false; s_Points.Add(new Point { id = -1, pos = mp, phase = TouchPhase.Ended }); }
            else if (s_MouseDown) s_Points.Add(new Point { id = -1, pos = mp, phase = mp == s_MouseLast ? TouchPhase.Stationary : TouchPhase.Moved });
            s_MouseLast = mp;
#elif FPSLAN_INPUTSYS && ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts == null) return;
            foreach (var tc in ts.touches)
            {
                var ph = tc.phase.ReadValue();
                if (ph == UnityEngine.InputSystem.TouchPhase.None) continue;
                TouchPhase phase;
                switch (ph)
                {
                    case UnityEngine.InputSystem.TouchPhase.Began: phase = TouchPhase.Began; break;
                    case UnityEngine.InputSystem.TouchPhase.Moved: phase = TouchPhase.Moved; break;
                    case UnityEngine.InputSystem.TouchPhase.Ended: phase = TouchPhase.Ended; break;
                    case UnityEngine.InputSystem.TouchPhase.Canceled: phase = TouchPhase.Canceled; break;
                    default: phase = TouchPhase.Stationary; break;
                }
                s_Points.Add(new Point { id = tc.touchId.ReadValue(), pos = tc.position.ReadValue(), phase = phase });
            }
#endif
        }

        // ------------------------------------------------------------------ disparo automático

        static void UpdateAutoFire(PlayerNetwork me)
        {
            s_AutoFireOnTarget = false;
            if (!AutoFire || me == null || me.Health.IsDead || me.Brawler == null) { s_AutoFireUntil = 0f; return; }
            var attack = me.Brawler.primary.attack;
            float range = attack != null && attack.Range > 0.5f ? attack.Range : 25f;
            if (CombatMath.Raycast(me.Motor.EyePosition, me.Motor.AimDirection, range, me, out var hit))
            {
                var target = hit.collider.GetComponentInParent<PlayerNetwork>();
                if (target != null && target != me && !target.Health.IsDead && !MatchManager.AreTeammates(me, target))
                {
                    s_AutoFireOnTarget = true;
                    s_AutoFireUntil = Time.time + 0.12f;   // não larga o gatilho num frame em que o raio falha
                }
            }
        }

        // ------------------------------------------------------------------ desenho (chamado pelo GameUI.OnGUI)

        static GUIStyle s_Label, s_Small;

        static void EnsureStyles()
        {
            if (s_Label != null) return;
            s_Label = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
            };
            s_Small = new GUIStyle(s_Label);
        }

        static Rect GuiRect(Vector2 center, float radius) =>
            new Rect(center.x - radius, Screen.height - center.y - radius, radius * 2f, radius * 2f);

        /// <summary>HUD tátil durante a partida.</summary>
        public static void DrawOverlay()
        {
            if (!Active || Editing || !GameUI.GameplayInputAllowed || Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            float alpha = Opacity;
            var old = GUI.color;
            var me = PlayerNetwork.Local;
            bool dead = me == null || me.Health.IsDead;

            foreach (var b in s_AllButtons)
            {
                var l = Get(b);
                if (!l.visible || !Relevant(b)) continue;
                if (dead && b != TouchButton.Pause && b != TouchButton.Scoreboard) continue;
                float r = Radius(b, l);
                var c = Center(l);
                if (b == TouchButton.Move)
                {
                    if (FloatingStick && !s_StickActive) { DrawStickHint(c, r, alpha); continue; }
                    DrawStick(s_StickActive ? s_StickCenter : c, r, alpha);
                    continue;
                }
                bool down = Held(b) || (b == TouchButton.Crouch && s_CrouchLatch) || (b == TouchButton.Sprint && (s_SprintLatch || s_StickSprint)) ||
                            (b == TouchButton.Aim && InputReader.AimHeld);
                if ((b == TouchButton.FireRight || b == TouchButton.FireLeft) && s_AutoFireOnTarget) down = true;
                DrawButton(b, c, r, l, alpha, down, me);
            }
            if (FloatingStick && s_StickActive) DrawStick(s_StickCenter, Radius(TouchButton.Move, Get(TouchButton.Move)), alpha);
            if (AutoFire) DrawAutoFireTag(alpha);
            GUI.color = old;
        }

        static void DrawStickHint(Vector2 c, float r, float alpha)
        {
            Circle(c, r, new Color(1f, 1f, 1f, 0.10f * alpha), TouchIcons.Ring);
            Circle(c, r * 0.42f, new Color(1f, 1f, 1f, 0.18f * alpha), TouchIcons.Disc);
        }

        static void DrawStick(Vector2 c, float r, float alpha)
        {
            Circle(c, r, new Color(0.05f, 0.08f, 0.14f, 0.35f * alpha), TouchIcons.Disc);
            Circle(c, r, new Color(1f, 1f, 1f, 0.45f * alpha), TouchIcons.Ring);
            // seta de correr por cima do joystick
            var arrow = c + new Vector2(0f, r * 1.32f);
            Color ac = s_StickSprint || s_SprintLatch ? new Color(0.45f, 0.95f, 0.6f, 0.95f * alpha) : new Color(1f, 1f, 1f, 0.35f * alpha);
            Icon(arrow, r * 0.28f, TouchIcons.Get(TouchButton.Sprint), ac);
            var knob = c + s_StickOffset;
            Circle(knob, r * 0.45f, new Color(0.85f, 0.92f, 1f, 0.65f * alpha), TouchIcons.Disc);
        }

        static void DrawButton(TouchButton b, Vector2 c, float r, Layout l, float alpha, bool down, PlayerNetwork me)
        {
            var fill = l.color;
            fill.a = (down ? 0.85f : 0.45f) * alpha;
            float rr = down ? r * 0.94f : r;
            Circle(c, rr, new Color(0.02f, 0.03f, 0.06f, 0.35f * alpha), TouchIcons.Disc);
            Circle(c, rr * 0.92f, fill, TouchIcons.Disc);
            Circle(c, rr, new Color(1f, 1f, 1f, (down ? 0.95f : 0.6f) * alpha), TouchIcons.Ring);

            // Super: anel de carga
            if (b == TouchButton.Super && me != null && me.Combat != null)
            {
                float charge = Mathf.Clamp01(me.Combat.SuperCharge.Value);
                bool ready = me.Combat.SuperReady;
                if (ready)
                {
                    float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 8f);
                    Circle(c, r * 1.12f * pulse, new Color(1f, 0.85f, 0.25f, 0.9f * alpha), TouchIcons.Ring);
                }
                else
                {
                    var gr = GuiRect(c, rr * 0.92f);
                    float h = gr.height * charge;
                    GUI.BeginGroup(new Rect(gr.x, gr.yMax - h, gr.width, h));
                    GUI.color = new Color(1f, 0.85f, 0.25f, 0.55f * alpha);
                    GUI.DrawTexture(new Rect(0f, h - gr.height, gr.width, gr.height), TouchIcons.Disc);
                    GUI.EndGroup();
                }
            }

            Icon(c, r * 0.5f, TouchIcons.Get(b), new Color(1f, 1f, 1f, (down ? 1f : 0.9f) * Mathf.Max(alpha, 0.5f)));
            if (r > 34f && !string.IsNullOrEmpty(l.label))
            {
                s_Small.fontSize = Mathf.Clamp(Mathf.RoundToInt(r * 0.22f), 9, 22);
                var lr = new Rect(c.x - r * 1.4f, Screen.height - c.y + r * 0.98f, r * 2.8f, s_Small.fontSize + 6f);
                string label = l.label;
                if (b == TouchButton.Super && me != null && me.Combat != null && !me.Combat.SuperReady)
                    label = Mathf.RoundToInt(Mathf.Clamp01(me.Combat.SuperCharge.Value) * 100f) + "%";
                Shadowed(lr, label, s_Small, new Color(1f, 1f, 1f, 0.9f * Mathf.Max(alpha, 0.5f)));
            }
        }

        static void DrawAutoFireTag(float alpha)
        {
            s_Small.fontSize = Mathf.Clamp(Mathf.RoundToInt(BaseRadius * 0.24f), 10, 22);
            var l = Get(TouchButton.FireRight);
            var c = Center(l);
            float r = Radius(TouchButton.FireRight, l);
            var rect = new Rect(c.x - r * 1.5f, Screen.height - c.y - r * 1.45f - s_Small.fontSize, r * 3f, s_Small.fontSize + 6f);
            Shadowed(rect, s_AutoFireOnTarget ? "AUTO-FIRE ●" : "AUTO-FIRE", s_Small,
                s_AutoFireOnTarget ? new Color(1f, 0.45f, 0.35f, alpha) : new Color(1f, 1f, 1f, 0.6f * alpha));
        }

        static void Circle(Vector2 c, float r, Color color, Texture2D tex)
        {
            GUI.color = color;
            GUI.DrawTexture(GuiRect(c, r), tex);
        }

        static void Icon(Vector2 c, float r, Texture2D tex, Color color)
        {
            if (tex == null) return;
            GUI.color = color;
            GUI.DrawTexture(GuiRect(c, r), tex);
        }

        static void Shadowed(Rect r, string text, GUIStyle style, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            GUI.color = color;
            GUI.Label(r, text, style);
        }

        // ------------------------------------------------------------------ editor da disposição

        static TouchButton? s_EditSelected;
        static TouchButton? s_EditDragging;
        static Vector2 s_EditGrab;
        static System.Action s_EditDone;

        /// <summary>Abre o editor da disposição. onDone corre ao sair (o GameUI volta às definições).</summary>
        public static void BeginEditing(System.Action onDone)
        {
            Editing = true;
            s_EditSelected = null;
            s_EditDragging = null;
            s_EditDone = onDone;
            ResetState();
        }

        static void EndEditing()
        {
            Editing = false;
            s_EditDragging = null;
            Prefs.Save();
            var done = s_EditDone;
            s_EditDone = null;
            done?.Invoke();
        }

        /// <summary>Editor em ecrã inteiro: arrastar cada controlo, tocar para escolher e mudar tamanho / mostrar.</summary>
        public static void DrawEditor()
        {
            if (!Editing) return;
            EnsureStyles();
            var e = Event.current;
            var old = GUI.color;
            float u = Mathf.Clamp(Screen.height / 720f, 0.6f, 3f);

            GUI.color = new Color(0.02f, 0.04f, 0.09f, 0.82f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            // área segura (zona onde os controlos ficam)
            var sa = SafeArea;
            GUI.color = new Color(1f, 1f, 1f, 0.06f);
            GUI.DrawTexture(new Rect(sa.x, Screen.height - sa.yMax, sa.width, sa.height), Texture2D.whiteTexture);

            // Painel do topo (desenhado e testado primeiro: os botões dele ganham aos controlos por baixo)
            var panel = new Rect(Screen.width * 0.5f - 430f * u, 8f * u, 860f * u, 112f * u);
            bool overPanel = panel.Contains(e.mousePosition);

            // Arrastar controlos (os eventos do rato no IMGUI também vêm dos toques)
            if (!overPanel && e.type == EventType.MouseDown)
            {
                var p = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y);
                TouchButton? hit = null;
                float best = float.MaxValue;
                foreach (var b in s_AllButtons)
                {
                    var l = Get(b);
                    float r = Mathf.Max(Radius(b, l), 26f * u);
                    float d = (p - Center(l)).magnitude;
                    if (d <= r && d / r < best) { best = d / r; hit = b; }
                }
                if (hit.HasValue)
                {
                    s_EditSelected = hit;
                    s_EditDragging = hit;
                    s_EditGrab = Center(Get(hit.Value)) - p;
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag && s_EditDragging.HasValue)
            {
                var p = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y) + s_EditGrab;
                var b = s_EditDragging.Value;
                float r = Radius(b, Get(b));
                p.x = Mathf.Clamp(p.x, sa.xMin + r * 0.5f, sa.xMax - r * 0.5f);
                p.y = Mathf.Clamp(p.y, sa.yMin + r * 0.5f, sa.yMax - r * 0.5f);
                SetPos(b, new Vector2((p.x - sa.xMin) / sa.width, (p.y - sa.yMin) / sa.height));
                e.Use();
            }
            else if (e.type == EventType.MouseUp && s_EditDragging.HasValue)
            {
                s_EditDragging = null;
                Prefs.Save();
                e.Use();
            }

            // Controlos
            float alpha = Opacity;
            foreach (var b in s_AllButtons)
            {
                var l = Get(b);
                float r = Radius(b, l);
                var c = Center(l);
                float a = l.visible ? Mathf.Max(alpha, 0.6f) : 0.25f;
                if (b == TouchButton.Move)
                {
                    Circle(c, r, new Color(0.36f, 0.62f, 0.95f, 0.35f * a), TouchIcons.Disc);
                    Circle(c, r, new Color(1f, 1f, 1f, 0.7f * a), TouchIcons.Ring);
                    Circle(c, r * 0.45f, new Color(0.85f, 0.92f, 1f, 0.6f * a), TouchIcons.Disc);
                    s_Small.fontSize = Mathf.Clamp(Mathf.RoundToInt(16f * u), 10, 30);
                    Shadowed(new Rect(c.x - r, Screen.height - c.y + r * 0.6f, r * 2f, 24f * u), FloatingStick ? "JOYSTICK (FLOATING)" : "JOYSTICK", s_Small, Color.white);
                }
                else
                {
                    DrawButton(b, c, r, l, a, false, null);
                }
                if (!l.visible)
                {
                    s_Small.fontSize = Mathf.Clamp(Mathf.RoundToInt(14f * u), 9, 26);
                    Shadowed(GuiRect(c, r), "HIDDEN", s_Small, new Color(1f, 0.5f, 0.45f, 0.95f));
                }
                if (s_EditSelected == b)
                    Circle(c, r * 1.12f, new Color(0.3f, 0.95f, 1f, 0.95f), TouchIcons.Ring);
            }

            // Painel
            GUI.color = new Color(0.05f, 0.08f, 0.16f, 0.94f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;
            var bs = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Clamp(Mathf.RoundToInt(17f * u), 10, 34) };
            s_Label.fontSize = Mathf.Clamp(Mathf.RoundToInt(18f * u), 10, 36);
            float bh = 42f * u, gap = 8f * u;
            float x = panel.x + 10f * u, y = panel.y + 8f * u;

            string sel = s_EditSelected.HasValue ? NiceName(s_EditSelected.Value) : "Tap a control to select it · drag to move";
            Shadowed(new Rect(panel.x, y, panel.width, bh * 0.8f), sel, s_Label, new Color(0.85f, 0.95f, 1f));
            y += bh * 0.85f;

            float bw = 96f * u;
            if (s_EditSelected.HasValue)
            {
                var b = s_EditSelected.Value;
                var l = Get(b);
                if (Btn(new Rect(x, y, bw * 0.7f, bh), "−", bs)) SetSize(b, l.size - 0.1f);
                GUI.Label(new Rect(x + bw * 0.7f, y, bw, bh), Mathf.RoundToInt(l.size * 100f) + "%", s_Label);
                if (Btn(new Rect(x + bw * 1.7f, y, bw * 0.7f, bh), "+", bs)) SetSize(b, l.size + 0.1f);
                x += bw * 2.4f + gap;
                if (b != TouchButton.Move && b != TouchButton.Pause && Btn(new Rect(x, y, bw * 1.3f, bh), l.visible ? "HIDE" : "SHOW", bs)) SetVisible(b, !l.visible);
                if (b == TouchButton.Move && Btn(new Rect(x, y, bw * 1.3f, bh), FloatingStick ? "FLOATING" : "FIXED", bs)) FloatingStick = !FloatingStick;
                x += bw * 1.3f + gap;
            }
            else
            {
                if (Btn(new Rect(x, y, bw * 0.7f, bh), "−", bs)) GlobalScale -= 0.1f;
                GUI.Label(new Rect(x + bw * 0.7f, y, bw * 1.3f, bh), "SIZE " + Mathf.RoundToInt(GlobalScale * 100f) + "%", s_Label);
                if (Btn(new Rect(x + bw * 2f, y, bw * 0.7f, bh), "+", bs)) GlobalScale += 0.1f;
                x += bw * 2.7f + gap;
                if (Btn(new Rect(x, y, bw * 0.7f, bh), "−", bs)) Opacity -= 0.1f;
                GUI.Label(new Rect(x + bw * 0.7f, y, bw * 1.3f, bh), "ALPHA " + Mathf.RoundToInt(Opacity * 100f) + "%", s_Label);
                if (Btn(new Rect(x + bw * 2f, y, bw * 0.7f, bh), "+", bs)) Opacity += 0.1f;
                x += bw * 2.7f + gap;
            }
            float right = panel.xMax - 10f * u;
            if (Btn(new Rect(right - bw * 1.2f, y, bw * 1.2f, bh), "DONE", bs)) EndEditing();
            if (Btn(new Rect(right - bw * 2.5f - gap * 0.5f, y, bw * 1.2f, bh), "RESET", bs)) { ResetLayout(); s_EditSelected = null; }
            if (s_EditSelected.HasValue && Btn(new Rect(right - bw * 3.8f - gap, y, bw * 1.2f, bh), "DESELECT", bs)) s_EditSelected = null;

            GUI.color = old;
        }

        static bool Btn(Rect r, string text, GUIStyle style) => MenuTheme.Button(r, text, new Color(0.28f, 0.36f, 0.56f), true, style);

        static string NiceName(TouchButton b)
        {
            switch (b)
            {
                case TouchButton.Move: return "Joystick (move)";
                case TouchButton.FireRight: return "Fire (right · drag to aim)";
                case TouchButton.FireLeft: return "Fire (left)";
                case TouchButton.Aim: return "Aim down sights";
                case TouchButton.Jump: return "Jump";
                case TouchButton.Crouch: return "Crouch / slide";
                case TouchButton.Sprint: return "Sprint";
                case TouchButton.Melee: return "Knife";
                case TouchButton.Super: return "Super";
                case TouchButton.Interact: return "Revive (co-op)";
                case TouchButton.FeedPet: return "Feed pet";
                case TouchButton.Emote: return "Spray wheel (hold + drag)";
                case TouchButton.LeanLeft: return "Lean left";
                case TouchButton.LeanRight: return "Lean right";
                case TouchButton.Thermal: return "Thermal scope (Lince)";
                case TouchButton.Scoreboard: return "Scoreboard (hold)";
                case TouchButton.Pause: return "Menu";
                default: return b.ToString();
            }
        }
    }
}
