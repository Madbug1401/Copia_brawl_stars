using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPSLAN
{
    /// <summary>
    /// Ecrã de loading ao entrar numa partida (criar servidor ou juntar-se). Cobre a mudança de cena, a ligação e o
    /// aparecimento do jogador, e desaparece sozinho quando o jogador local já está no mapa. Fica por cima de toda a UI.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        static LoadingScreen s_Instance;

        /// <summary>Está à vista (a UI por baixo não deve reagir ao rato).</summary>
        public static bool Visible => s_Instance != null;

        const float MinShowSeconds = 1.2f;
        const float FadeSeconds = 0.45f;
        const float TimeoutSeconds = 45f;
        const float CancelAfterSeconds = 6f;

        static readonly string[] s_Tips =
        {
            "Press your SPECIAL key to arm it, then fire to release it. Press it again to keep it for later.",
            "Hitting enemies charges your special faster.",
            "Evolve your characters with XP and coins to reach their LEGEND form.",
            "Stay out of combat for a moment and your health regenerates.",
            "Cover can be destroyed. Keep moving!",
            "Hold TAB to see the scoreboard.",
            "Each class has a job: Tanks hold the front, Precision picks from afar.",
        };

        string m_MapKey;
        bool m_Joining;
        AsyncOperation m_SceneOp;
        float m_Start;
        float m_FadeStart = -1f;
        float m_Shown;          // progresso mostrado (suavizado)
        int m_TipIndex;
        float m_TipAt;

        Texture2D m_MapTex, m_CharTex, m_Gradient, m_Logo;
        string m_TexKey, m_CharKey;
        GUIStyle m_Big, m_Mid, m_Small, m_Tiny;
        float m_StyleScale;

        // ------------------------------------------------------------------ API

        /// <summary>Mostra o ecrã. mapKey: santiago, sal, fogo, noszona (null ao juntar-se: descobre pela cena).</summary>
        public static void Begin(string mapKey, bool joining, AsyncOperation sceneOp = null)
        {
            if (s_Instance == null)
            {
                var go = new GameObject("LoadingScreen");
                DontDestroyOnLoad(go);
                s_Instance = go.AddComponent<LoadingScreen>();
                s_Instance.m_Start = Time.unscaledTime;
                s_Instance.m_TipIndex = Random.Range(0, s_Tips.Length);
                s_Instance.m_TipAt = Time.unscaledTime;
            }
            var ls = s_Instance;
            ls.m_FadeStart = -1f;
            if (!string.IsNullOrEmpty(mapKey)) ls.m_MapKey = mapKey;
            ls.m_Joining = joining;
            if (sceneOp != null) ls.m_SceneOp = sceneOp;
        }

        /// <summary>Esconde já (cancelar, erro de ligação).</summary>
        public static void Abort()
        {
            if (s_Instance != null) Destroy(s_Instance.gameObject);
            s_Instance = null;
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
            if (m_Gradient != null) Destroy(m_Gradient);
        }

        // ------------------------------------------------------------------ estado

        static NetworkManager NM => NetworkManager.Singleton;

        /// <summary>Mapa a partir da cena carregada (quem se junta só sabe o mapa quando a cena chega).</summary>
        static string MapFromScene(string scene)
        {
            switch (scene)
            {
                case "CidadeVelha": return "santiago";
                case "Buracona": return "sal";
                case "Fogo": return "fogo";
                case "NosZona": return "noszona";
                default: return null;
            }
        }

        static bool LocalPlayerReady
        {
            get
            {
                var me = PlayerNetwork.Local;
                return me != null && me.IsSpawned && me.Brawler != null;
            }
        }

        /// <summary>Fase atual: 0 a carregar o mapa, 1 a ligar, 2 a entrar no jogo.</summary>
        int Phase
        {
            get
            {
                if (m_SceneOp != null && !m_SceneOp.isDone) return 0;
                bool connected = NM != null && (NM.IsServer || NM.IsConnectedClient);
                if (!connected) return m_Joining ? 1 : 0;
                return 2;
            }
        }

        float TargetProgress
        {
            get
            {
                float t = Time.unscaledTime - m_Start;
                switch (Phase)
                {
                    case 0: return m_SceneOp != null ? Mathf.Lerp(0.05f, 0.6f, Mathf.Clamp01(m_SceneOp.progress / 0.9f)) : Mathf.Min(0.6f, 0.1f + t * 0.25f);
                    case 1: return Mathf.Min(0.8f, 0.25f + t * 0.08f);
                    default: return LocalPlayerReady ? 1f : Mathf.Min(0.95f, 0.8f + (t % 10f) * 0.01f);
                }
            }
        }

        string PhaseLabel
        {
            get
            {
                switch (Phase)
                {
                    case 0: return "LOADING MAP";
                    case 1: return "CONNECTING TO HOST";
                    default: return LocalPlayerReady ? "READY" : "ENTERING MATCH";
                }
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            float age = now - m_Start;

            if (string.IsNullOrEmpty(m_MapKey)) m_MapKey = MapFromScene(SceneManager.GetActiveScene().name);
            m_Shown = Mathf.MoveTowards(m_Shown, TargetProgress, Time.unscaledDeltaTime * (TargetProgress >= 1f ? 2.5f : 0.6f));

            if (now - m_TipAt > 4.5f) { m_TipAt = now; m_TipIndex = (m_TipIndex + 1) % s_Tips.Length; }

            if (m_FadeStart < 0f)
            {
                bool done = LocalPlayerReady && age >= MinShowSeconds && m_Shown >= 0.99f;
                // Falhou ou cancelou: já não há ligação nem carregamento em curso
                bool idle = age > 2f && (m_SceneOp == null || m_SceneOp.isDone) &&
                            (NM == null || !NM.IsListening) && (ConnectionManager.Instance == null || !ConnectionManager.Instance.IsBusy);
                if (done || idle || age > TimeoutSeconds) m_FadeStart = now;
            }
            else if (now - m_FadeStart >= FadeSeconds) Abort();
        }

        // ------------------------------------------------------------------ desenho

        void OnGUI()
        {
            GUI.depth = -1000;
            var e = Event.current;
            float alpha = m_FadeStart < 0f ? 1f : Mathf.Clamp01(1f - (Time.unscaledTime - m_FadeStart) / FadeSeconds);
            float age = Time.unscaledTime - m_Start;
            float s = MenuTheme.Scale;
            EnsureStyles(s);
            EnsureTextures();

            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var old = GUI.color;

            // Fundo: imagem do mapa com um leve zoom lento e escurecido em baixo
            GUI.color = new Color(0.02f, 0.05f, 0.1f, alpha);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            if (m_MapTex != null)
            {
                float z = 1.04f + 0.03f * Mathf.Clamp01(age / 20f);
                var img = new Rect(screen.center.x - screen.width * z / 2f, screen.center.y - screen.height * z / 2f, screen.width * z, screen.height * z);
                GUI.color = new Color(0.75f, 0.8f, 0.9f, alpha);
                GUI.DrawTexture(img, m_MapTex, ScaleMode.ScaleAndCrop);
            }
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(screen, m_Gradient, ScaleMode.StretchToFill);

            // Personagem à direita
            if (m_CharTex != null)
            {
                float h = Screen.height * 0.82f;
                float w = h * m_CharTex.width / Mathf.Max(1f, m_CharTex.height);
                float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.5f));
                var cr = new Rect(Screen.width - w * 0.92f + (1f - slide) * 60f * s, Screen.height - h - 40 * s, w, h);
                GUI.color = new Color(1f, 1f, 1f, alpha * slide);
                GUI.DrawTexture(cr, m_CharTex, ScaleMode.ScaleToFit);
            }

            float left = 72 * s;
            float bottom = Screen.height - 70 * s;

            // Mapa e modo
            MapTitle(m_MapKey, out string mapName, out string mapSub);
            Label(new Rect(left, bottom - 230 * s, Screen.width * 0.6f, 24 * s), ModeText(), m_Small, MenuTheme.Cyan, alpha);
            Label(new Rect(left, bottom - 206 * s, Screen.width * 0.6f, 80 * s), mapName, m_Big, MenuTheme.White, alpha);
            Label(new Rect(left, bottom - 128 * s, Screen.width * 0.6f, 30 * s), mapSub, m_Mid, MenuTheme.Muted, alpha);

            // Personagem escolhido (texto)
            var b = BrawlerRegistry.Get(PlayerNetwork.Local != null ? PlayerNetwork.Local.HeroId.Value : GameSession.LocalHeroId);
            if (b != null)
            {
                var cls = BrawlerClasses.Of(b);
                Label(new Rect(left, bottom - 92 * s, Screen.width * 0.6f, 24 * s),
                    "PLAYING AS  " + b.displayName.ToUpperInvariant() + "  ·  " + BrawlerClasses.Name(cls), m_Small, BrawlerClasses.ColorOf(cls), alpha);
            }

            // Barra de progresso fina + fase
            var bar = new Rect(left, bottom - 40 * s, Mathf.Min(620 * s, Screen.width - left * 2f), Mathf.Max(2f, 4 * s));
            GUI.color = new Color(1f, 1f, 1f, 0.12f * alpha);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            var c = MenuTheme.Cyan;
            GUI.color = new Color(c.r, c.g, c.b, 0.25f * alpha);
            GUI.DrawTexture(new Rect(bar.x, bar.y - 2 * s, bar.width * m_Shown, bar.height + 4 * s), Texture2D.whiteTexture);
            GUI.color = new Color(c.r, c.g, c.b, alpha);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * m_Shown, bar.height), Texture2D.whiteTexture);
            string dots = new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3);
            Label(new Rect(bar.x, bar.y - 30 * s, bar.width, 24 * s), PhaseLabel + (m_Shown < 1f ? dots : ""), m_Tiny, MenuTheme.White, alpha);
            Label(new Rect(bar.x, bar.y - 30 * s, bar.width, 24 * s), Mathf.RoundToInt(m_Shown * 100f) + "%", m_Tiny, MenuTheme.Muted, alpha, TextAnchor.MiddleRight);

            // Dica
            Label(new Rect(left, bar.yMax + 14 * s, Mathf.Min(760 * s, Screen.width - left * 2f), 40 * s),
                "TIP  ·  " + s_Tips[m_TipIndex], m_Tiny, MenuTheme.Muted, alpha, TextAnchor.UpperLeft, true);

            // Cancelar (só se demorar)
            if (age > CancelAfterSeconds && m_FadeStart < 0f)
            {
                var cancel = new Rect(Screen.width - 190 * s, 28 * s, 160 * s, 40 * s);
                bool hover = cancel.Contains(e.mousePosition);
                Label(cancel, "CANCEL", m_Small, hover ? MenuTheme.Coral : MenuTheme.Muted, alpha, TextAnchor.MiddleRight);
                if (e.type == EventType.MouseUp && e.button == 0 && hover)
                {
                    ConnectionManager.Instance?.Leave();
                    Abort();
                    e.Use();
                }
            }

            GUI.color = old;

            // Nada por baixo reage ao rato nem ao teclado enquanto o loading está à vista
            if (alpha > 0.5f && (e.isMouse || e.type == EventType.ScrollWheel || (e.isKey && e.keyCode != KeyCode.Escape))) e.Use();
        }

        string ModeText()
        {
            var mm = MatchManager.Instance;
            var mode = mm != null && mm.IsSpawned ? mm.Mode.Value : MatchManager.MenuSelectedMode;
            if (m_Joining && (mm == null || !mm.IsSpawned)) return "JOINING MATCH";
            return GameUI.GameModeLabel(mode);
        }

        static void MapTitle(string key, out string name, out string sub)
        {
            switch (key)
            {
                case "santiago": name = "SANTIAGO"; sub = "Cidade Velha"; break;
                case "sal": name = "SAL"; sub = "Buracona"; break;
                case "fogo": name = "FOGO"; sub = "Chã das Caldeiras"; break;
                case "noszona": name = "NOS ZONA"; sub = "Smart City"; break;
                default: name = "CHIEFS & GEMS"; sub = "Cabo Verde"; break;
            }
        }

        static string CharArt(string brawlerId)
        {
            switch (brawlerId)
            {
                case "gunslinger": return "char_ekko";
                case "artillery": return "char_lupus";
                case "trapper": return "char_ncage";
                case "sprayer": return "char_mrs";
                case "shotgunner": return "char_riot";
                case "sniper": return "char_lince";
                default: return null;
            }
        }

        void EnsureTextures()
        {
            if (m_Gradient == null)
            {
                // Escurece o fundo em baixo e à esquerda, para o texto se ler bem sobre qualquer mapa
                const int n = 64;
                m_Gradient = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float v = 1f - y / (n - 1f);          // 1 em baixo
                        float h = 1f - x / (n - 1f);          // 1 à esquerda
                        float a = Mathf.Clamp01(0.25f + 0.65f * Mathf.Pow(v, 1.4f) + 0.25f * h * v);
                        m_Gradient.SetPixel(x, y, new Color(0.01f, 0.03f, 0.07f, a));
                    }
                m_Gradient.Apply();
            }
            if (m_TexKey != m_MapKey)
            {
                m_TexKey = m_MapKey;
                m_MapTex = string.IsNullOrEmpty(m_MapKey) ? Resources.Load<Texture2D>("UI/Menu/bg_archipelago")
                                                          : Resources.Load<Texture2D>("UI/Menu/map_" + m_MapKey);
            }
            var b = BrawlerRegistry.Get(PlayerNetwork.Local != null ? PlayerNetwork.Local.HeroId.Value : GameSession.LocalHeroId);
            string art = b != null ? CharArt(b.brawlerId) : null;
            if (m_CharKey != art)
            {
                m_CharKey = art;
                m_CharTex = string.IsNullOrEmpty(art) ? null : Resources.Load<Texture2D>("UI/Menu/" + art);
            }
        }

        void EnsureStyles(float s)
        {
            if (m_Big != null && Mathf.Approximately(s, m_StyleScale)) return;
            m_StyleScale = s;
            m_Big = Make(GameTypography.Title, 64, s, FontStyle.Normal);
            m_Mid = Make(GameTypography.Body, 26, s, FontStyle.Normal);
            m_Small = Make(GameTypography.Body, 18, s, FontStyle.Bold);
            m_Tiny = Make(GameTypography.Body, 15, s, FontStyle.Normal);
        }

        static GUIStyle Make(Font f, int size, float s, FontStyle style) => new GUIStyle
        {
            font = f,
            fontSize = Mathf.Max(8, Mathf.RoundToInt(size * s)),
            fontStyle = style,
            alignment = TextAnchor.MiddleLeft,
            richText = false,
            clipping = TextClipping.Overflow,
        };

        static void Label(Rect r, string text, GUIStyle st, Color c, float alpha, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            st.alignment = anchor;
            st.wordWrap = wrap;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.55f * alpha * c.a);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 2f, r.width, r.height), text, st);
            st.normal.textColor = new Color(c.r, c.g, c.b, alpha * c.a);
            GUI.Label(r, text, st);
        }
    }
}
