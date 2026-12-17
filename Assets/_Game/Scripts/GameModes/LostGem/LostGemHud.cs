using UnityEngine;

namespace FPSLAN
{
    /// <summary>Passaporte pessoal e mapa das descobertas do Bloco 4.</summary>
    public class LostGemHud : MonoBehaviour
    {
        static LostGemHud s_Instance;

        static readonly Color GemColor = new Color(0.82f, 0.6f, 1f);
        static readonly Color Cyan = new Color(0.45f, 0.9f, 1f);
        static readonly Color Warm = new Color(1f, 0.56f, 0.4f);
        readonly GameObject[] m_Gems = new GameObject[MatchManager.Discoveries.Length];
        int m_Round = int.MinValue, m_Target = -1, m_Discovered = -1;
        byte m_LastMask;
        float m_DiscoveredAt;
        // minimapa
        RenderTexture m_Map;
        string m_MapOf;
        Vector3 m_MapCenter;
        float m_MapHalf = 100f, m_MapYaw;
        bool m_BigMap;
        Texture2D m_Disc, m_Ring, m_Arrow;

        // HUD
        GUIStyle m_Title, m_Text, m_Small, m_Huge;
        int m_StyleHeight;
        float m_IntroAt = -100f, m_MapKeyAt = -10f;


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (s_Instance != null) return;
            var go = new GameObject("LostGemHud");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<LostGemHud>();
        }

        void Awake() => useGUILayout = false;

        void OnDestroy()
        {
            Cleanup();
            if (m_Map != null) { m_Map.Release(); Destroy(m_Map); }
            if (s_Instance == this) s_Instance = null;
        }

        static MatchManager ActiveMatch
        {
            get
            {
                var match = MatchManager.Instance;
                return match != null && match.IsLostGem ? match : null;
            }
        }

        // ================================================================== mundo: gema, feixe e fotografia do mapa

        void Update()
        {
            var match = ActiveMatch;
            if (match == null)
            {
                Cleanup();
                return;
            }

            var me = PlayerNetwork.Local;
            if (me == null) return;
            byte mask = me.DiscoveryMask.Value;
            if (match.LostGemRound.Value != m_Round)
            {
                m_Round = match.LostGemRound.Value;
                m_IntroAt = Time.time;
                m_Discovered = -1;
                m_LastMask = mask;
                m_BigMap = false;
            }

            EnsureMap();
            m_Target = -1;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < m_Gems.Length; i++)
            {
                var stop = MatchManager.Discoveries[i];
                var hiding = match.RoundSpot(i);
                bool collected = (mask & (1 << i)) != 0;
                if (collected && (m_LastMask & (1 << i)) == 0)
                {
                    m_Discovered = i;
                    m_DiscoveredAt = Time.time;
                    // Curta: o facto completo aparece no painel do passaporte por baixo
                    GameUI.Notify("GEMA " + MatchManager.DiscoveryCount(mask) + "/5 · " + stop.name.ToUpperInvariant(), GemColor,
                        HudNoticePriority.High, HudNoticeIcon.Gem, "lostgem.found");
                }
                if (!collected)
                {
                    float distance = (me.transform.position - hiding.position).sqrMagnitude;
                    if (distance < closest) { closest = distance; m_Target = i; }
                }
                if (m_Gems[i] == null) m_Gems[i] = CreateGem(i);
                var gem = m_Gems[i];
                bool visible = !collected && match.Phase.Value == MatchPhase.Playing;
                if (gem.activeSelf != visible) gem.SetActive(visible);
                if (!visible) continue;
                gem.transform.position = hiding.position + Vector3.up * (0.35f + 0.14f * Mathf.Sin(Time.time * 2.2f + i));
                gem.transform.rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
            m_LastMask = mask;
        }

        GameObject CreateGem(int i)
        {
            var source = GemGrabManager.Instance != null ? GemGrabManager.Instance.gemPrefab : null;
            var gem = source != null ? Instantiate(source) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            if (source == null) gem.GetComponent<Renderer>().material.color = GemColor;
            gem.name = "Gema · " + MatchManager.Discoveries[i].name;
            foreach (var collider in gem.GetComponentsInChildren<Collider>()) Destroy(collider);
            gem.transform.localScale = Vector3.one * (source != null ? 1.7f : 0.7f);
            return gem;
        }

        void Cleanup()
        {
            if (m_Round == int.MinValue) return;
            for (int i = 0; i < m_Gems.Length; i++)
            {
                if (m_Gems[i] != null) Destroy(m_Gems[i]);
                m_Gems[i] = null;
            }
            m_Round = int.MinValue;
            m_BigMap = false;
        }

        /// <summary>Fotografia de cima do mapa atual (uma vez por mapa), com o norte da planta para cima.</summary>
        void EnsureMap()
        {
            var info = MapInfo.Instance;
            if (info == null) return;
            string key = info.mapName + "|" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (m_Map != null && m_Map.IsCreated() && m_MapOf == key) return;

            m_MapOf = key;
            m_MapCenter = Vector3.zero;
            m_MapHalf = Mathf.Max(20f, MapInfo.HalfSize + 3f);
            m_MapYaw = info.mapName == "NosZona" ? 180f : 0f;   // NOS Zona: o norte da planta fica em -Z no Unity

            if (m_Map == null) m_Map = new RenderTexture(1024, 1024, 24) { name = "LostGemMinimap", antiAliasing = 4 };
            if (!m_Map.IsCreated()) m_Map.Create();

            foreach (var gem in m_Gems) if (gem != null) gem.SetActive(false);

            var go = new GameObject("LostGemMapCamera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = m_MapHalf;
            cam.aspect = 1f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 700f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.14f, 0.2f);
            cam.transform.position = m_MapCenter + Vector3.up * 320f;
            cam.transform.rotation = Quaternion.Euler(90f, m_MapYaw, 0f);
            cam.targetTexture = m_Map;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            cam.Render();
            RenderSettings.fog = fog;
            cam.targetTexture = null;
            Destroy(go);
        }

        /// <summary>Posição no mundo → posição dentro de um retângulo do mapa (origem no canto superior esquerdo).</summary>
        Vector2 MapPoint(Vector3 world, float size)
        {
            var local = Quaternion.Euler(0f, -m_MapYaw, 0f) * (world - m_MapCenter);
            float u = 0.5f + local.x / (2f * m_MapHalf), v = 0.5f + local.z / (2f * m_MapHalf);
            return new Vector2(u * size, (1f - v) * size);
        }

        void Styles(float s)
        {
            if (m_Title != null && m_StyleHeight == Screen.height) return;
            m_StyleHeight = Screen.height;
            m_Title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(19 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            m_Text = new GUIStyle(m_Title) { fontSize = Mathf.RoundToInt(15 * s), fontStyle = FontStyle.Normal };
            m_Text.wordWrap = true;
            m_Small = new GUIStyle(m_Title) { wordWrap = true, fontSize = Mathf.RoundToInt(12 * s), fontStyle = FontStyle.Normal };
            m_Huge = new GUIStyle(m_Title) { fontSize = Mathf.RoundToInt(52 * s) };
        }

        static void Shadowed(Rect r, string text, GUIStyle st, Color c)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f * c.a);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);
            GUI.color = c;
            GUI.Label(r, text, st);
            GUI.color = old;
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Frame(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void OnGUI()
        {
            var match = ActiveMatch;
            if (match == null || !GameUI.IsGameplayOverlayVisible) return;
            var me = PlayerNetwork.Local;
            if (me == null) return;

            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.M)
            {
                // manter a tecla premida repete o evento: só conta um toque de cada vez
                if (Time.unscaledTime - m_MapKeyAt > 0.3f) m_BigMap = !m_BigMap;
                m_MapKeyAt = Time.unscaledTime;
                e.Use();
            }

            if (match.Phase.Value != MatchPhase.Playing) return;
            float s = MenuTheme.Scale;
            Styles(s);
            m_Title.font = GameTypography.Numbers;
            m_Huge.font = GameTypography.Numbers;
            m_Text.font = GameTypography.Body;
            m_Small.font = GameTypography.Body;

            DrawObjective(match, me, s);
            DrawMinimap(match, me, s);
            DrawIntro(match, s);
        }

        void DrawObjective(MatchManager match, PlayerNetwork me, float s)
        {
            bool discovery = m_Discovered >= 0 && Time.time - m_DiscoveredAt < 7f;
            int index = discovery ? m_Discovered : m_Target;
            if (index < 0 || m_BigMap) return;
            var stop = MatchManager.Discoveries[index];
            var hiding = match.RoundSpot(index);
            var area = new Rect(Screen.width * 0.5f - 280 * s, GameUI.HudObjectiveTop(s), 560 * s, 112 * s);
            MenuTheme.Panel(area);
            int score = MatchManager.DiscoveryCount(me.DiscoveryMask.Value);
            Shadowed(new Rect(area.x, area.y + 4*s, area.width, 25*s), "PASSAPORTE DO BLOCO 4   ·   " + score + "/5", m_Title, GemColor);
            Shadowed(new Rect(area.x, area.y + 31*s, area.width, 22*s),
                discovery ? "Descobriste · " + stop.name : "Pista · " + stop.name, m_Text, Cyan);
            Shadowed(new Rect(area.x + 10*s, area.y + 53*s, area.width - 20*s, 36*s),
                discovery ? stop.fact : hiding.clue, m_Text, Color.white);
            string footer = "M · Mapa e passaporte";
            if (!discovery && match.LostGemDifficultyValue.Value != (byte)LostGemDifficulty.Hard)
                footer += "     " + Mathf.RoundToInt(Vector3.Distance(me.transform.position, hiding.position)) + " m até à gema mais próxima";
            Shadowed(new Rect(area.x, area.yMax - 24*s, area.width, 20*s), footer, m_Small, Color.white);
        }

        void DrawIntro(MatchManager match, float s)
        {
            if (m_BigMap || Time.time - m_IntroAt > 5f) return;
            float y = Screen.height * 0.4f;
            Shadowed(new Rect(0, y, Screen.width, 58*s), "GEMAS DO BLOCO 4", m_Huge, GemColor);
            Shadowed(new Rect(0, y+60*s, Screen.width, 28*s), "Visita os cinco locais, por qualquer ordem. O primeiro passaporte completo vence.", m_Title, Color.white);
            Shadowed(new Rect(0, y+93*s, Screen.width, 24*s), "Se o tempo acabar, ganha quem tiver mais gemas.   ·   M abre o mapa.", m_Text, Color.white);
        }

        void DrawMinimap(MatchManager match, PlayerNetwork me, float s)
        {
            if (m_Map == null || !m_Map.IsCreated()) return;
            EnsureIcons();

            float size = m_BigMap ? Mathf.Min(Screen.height * 0.74f, Screen.width * 0.6f) : 214 * s;
            var rect = m_BigMap
                ? new Rect((Screen.width - size) * 0.5f, (Screen.height - size) * 0.5f + 30 * s, size, size)
                : new Rect(22 * s, 150 * s, size, size);
            float pad = 6 * s;
            if (m_BigMap) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.45f));
            MenuTheme.Panel(new Rect(rect.x - pad, rect.y - pad, rect.width + pad * 2f, rect.height + pad * 2f + 22 * s));
            var old = GUI.color;
            GUI.color = new Color(0.8f, 0.83f, 0.88f);   // a fotografia sai muito clara: escurece um pouco para os ícones se lerem
            GUI.DrawTexture(rect, m_Map, ScaleMode.StretchToFill, false);
            GUI.color = old;

            GUI.BeginGroup(rect);
            for (int i = 0; i < MatchManager.Discoveries.Length; i++)
            {
                bool visited = (me.DiscoveryMask.Value & (1 << i)) != 0;
                bool easy = match.LostGemDifficultyValue.Value == (byte)LostGemDifficulty.Easy;
                if (!visited && !easy && match.LostGemDifficultyValue.Value == (byte)LostGemDifficulty.Hard) continue;
                var pos = match.RoundSpot(i).position;
                bool approximate = !visited;
                float grid = easy ? 16f : 30f;
                if (approximate) { pos.x = grid * Mathf.Round(pos.x / grid); pos.z = grid * Mathf.Round(pos.z / grid); }
                var pt = MapPoint(pos, size);
                float r = approximate ? grid * 0.76f * size / (2f * m_MapHalf) : 6f*s;
                GUI.color = visited ? Cyan : GemColor;
                GUI.DrawTexture(new Rect(pt.x-r, pt.y-r, 2*r, 2*r), approximate ? m_Ring : m_Disc);
                GUI.color = Color.white;
                if (m_BigMap) Shadowed(new Rect(pt.x-90*s, pt.y+6*s, 180*s, 22*s), MatchManager.Discoveries[i].name, m_Small, Color.white);
            }

            // outros jogadores
            float dot = (m_BigMap ? 7f : 4.5f) * s;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || p == me || !p.IsSpawned || p.Health.IsDead) continue;
                var pp = MapPoint(p.transform.position, size);
                GUI.color = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(new Rect(pp.x - dot - 1.5f, pp.y - dot - 1.5f, dot * 2f + 3f, dot * 2f + 3f), m_Disc);
                GUI.color = p.IsBot ? new Color(0.75f, 0.75f, 0.75f) : Warm;
                GUI.DrawTexture(new Rect(pp.x - dot, pp.y - dot, dot * 2f, dot * 2f), m_Disc);
            }

            // eu: seta na direção para onde olho
            var mp = MapPoint(me.transform.position, size);
            float ar = (m_BigMap ? 13f : 9f) * s;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(me.transform.eulerAngles.y - m_MapYaw, mp);
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(mp.x - ar - 2f, mp.y - ar - 2f, ar * 2f + 4f, ar * 2f + 4f), m_Arrow);
            GUI.color = Cyan;
            GUI.DrawTexture(new Rect(mp.x - ar, mp.y - ar, ar * 2f, ar * 2f), m_Arrow);
            GUI.matrix = matrix;
            GUI.EndGroup();
            GUI.color = old;

            Frame(rect, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f), Mathf.Max(1f, 1.5f * s));
            Shadowed(new Rect(rect.x, rect.y + 2 * s, rect.width, 18 * s), "N", m_Small, Color.white);
            Shadowed(new Rect(rect.x, rect.yMax + 2 * s, rect.width, 20 * s),
                m_BigMap ? "M · Fechar     Azul · visitado     Roxo · pista" : "M · Ver mapa e passaporte", m_Small, new Color(1f, 1f, 1f, 0.8f));
            if (m_BigMap)
            {
                float left = rect.xMax + 10*s;
                float width = Mathf.Min(300*s, Screen.width-left-8*s);
                if (width > 105*s)
                {
                    var journal = new Rect(left, rect.y, width, rect.height);
                    MenuTheme.Panel(journal);
                    float row = journal.height / MatchManager.Discoveries.Length;
                    for (int i=0; i<MatchManager.Discoveries.Length; i++)
                    {
                        var stop = MatchManager.Discoveries[i];
                        bool found = (me.DiscoveryMask.Value & (1 << i)) != 0;
                        Shadowed(new Rect(left+4*s, journal.y+i*row, width-8*s, row*.38f), stop.name, m_Text, found ? Cyan : GemColor);
                        Shadowed(new Rect(left+6*s, journal.y+i*row+row*.38f, width-12*s, row*.62f), found ? stop.fact : match.RoundSpot(i).clue, m_Small, Color.white);
                    }
                }
            }
        }

        void EnsureIcons()
        {
            if (m_Disc != null) return;
            const int n = 128;
            m_Disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            m_Ring = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            m_Arrow = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var disc = new Color32[n * n];
            var ring = new Color32[n * n];
            var arrow = new Color32[n * n];
            float c = (n - 1) * 0.5f, radius = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                    byte inside = (byte)(255f * Mathf.Clamp01(radius - r));
                    byte edge = (byte)(255f * Mathf.Clamp01(radius - r) * Mathf.Clamp01(r - (radius - 4f)));
                    disc[y * n + x] = new Color32(255, 255, 255, inside);
                    ring[y * n + x] = new Color32(255, 255, 255, edge);
                    // seta a apontar para cima (y cresce para cima na textura), com um entalhe na base
                    float t = y / (float)(n - 1);
                    float halfWidth = (1f - t) * 0.46f * n;
                    float notch = (0.28f - t) * 0.9f * n;
                    bool on = Mathf.Abs(dx) <= halfWidth && Mathf.Abs(dx) >= notch && t > 0.04f;
                    arrow[y * n + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            m_Disc.SetPixels32(disc);
            m_Disc.Apply(false, true);
            m_Ring.SetPixels32(ring);
            m_Ring.Apply(false, true);
            m_Arrow.SetPixels32(arrow);
            m_Arrow.Apply(false, true);
        }
    }
}
