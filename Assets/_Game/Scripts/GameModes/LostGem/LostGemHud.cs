using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Tudo o que o jogador vê no modo Gema Perdida (IMGUI, como o resto do HUD): objetivo e pistas, medidor
    /// quente/frio, minimapa (M abre o mapa grande) com a zona de busca, e a própria gema no mundo com o feixe final.
    /// Cria-se sozinho no arranque e só trabalha quando a partida está em <see cref="GameMode.LostGem"/>, por isso
    /// não precisa de estar em nenhuma cena. O minimapa é uma fotografia de cima tirada ao mapa quando a partida
    /// começa (serve para qualquer mapa com MapInfo).
    /// </summary>
    public class LostGemHud : MonoBehaviour
    {
        static LostGemHud s_Instance;

        static readonly Color GemColor = new Color(0.82f, 0.6f, 1f);
        static readonly Color Cyan = new Color(0.45f, 0.9f, 1f);
        static readonly Color Warm = new Color(1f, 0.56f, 0.4f);
        static readonly string[] s_Compass = { "NORTH", "NORTH-EAST", "EAST", "SOUTH-EAST", "SOUTH", "SOUTH-WEST", "WEST", "NORTH-WEST" };

        // gema no mundo
        int m_Round = int.MinValue;
        GameObject m_Gem, m_Beacon;
        Material m_BeaconMat;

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
        int m_SeenLevel;
        float m_HintFlash = -10f, m_IntroAt = -100f, m_MapKeyAt = -10f;
        string m_Finder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (s_Instance != null) return;
            var go = new GameObject("LostGemHud");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<LostGemHud>();
        }

        /// <summary>Chamado em todos os PCs quando alguém encontra a gema (nome vazio = o tempo acabou).</summary>
        public static void NotifyFound(string finder)
        {
            if (s_Instance != null) s_Instance.m_Finder = finder;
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

            if (match.LostGemRound.Value != m_Round)
            {
                m_Round = match.LostGemRound.Value;
                m_SeenLevel = 0;
                m_Finder = null;
                m_IntroAt = Time.time;
                m_BigMap = false;
            }

            EnsureMap();
            EnsureGem();

            bool playing = match.Phase.Value == MatchPhase.Playing;
            var at = match.LostGemPosition.Value;
            if (m_Gem != null)
            {
                m_Gem.SetActive(playing);
                m_Gem.transform.position = at + Vector3.up * (0.35f + 0.14f * Mathf.Sin(Time.time * 2.2f));
                m_Gem.transform.rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
            if (m_Beacon != null)
            {
                bool on = playing && match.LostGemBeaconActive;
                m_Beacon.SetActive(on);
                if (on)
                {
                    m_Beacon.transform.position = at + Vector3.up * 45f;
                    if (m_BeaconMat != null)
                        m_BeaconMat.color = new Color(GemColor.r, GemColor.g, GemColor.b, 0.3f + 0.15f * Mathf.Sin(Time.time * 4f));
                }
            }

            int level = match.LostGemHintLevel.Value;
            if (level != m_SeenLevel)
            {
                if (level > m_SeenLevel && level > 1 && playing)
                {
                    m_HintFlash = Time.time;
                    GameUI.Toast(level >= MatchManager.LostGemMaxHintLevel ? "FINAL HINT · LOOK FOR THE BEAM OF LIGHT" : "NEW HINT · CHECK THE MAP", GemColor);
                }
                m_SeenLevel = level;
            }
        }

        void Cleanup()
        {
            if (m_Gem != null) Destroy(m_Gem);
            if (m_Beacon != null) Destroy(m_Beacon);
            if (m_BeaconMat != null) Destroy(m_BeaconMat);
            m_Gem = m_Beacon = null;
            m_BeaconMat = null;
            m_Round = int.MinValue;
            m_BigMap = false;
        }

        void EnsureGem()
        {
            if (m_Gem == null)
            {
                var prefab = GemGrabManager.Instance != null ? GemGrabManager.Instance.gemPrefab : null;
                if (prefab != null) m_Gem = Instantiate(prefab);
                else
                {
                    m_Gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    var r = m_Gem.GetComponent<Renderer>();
                    if (r != null) r.material.color = GemColor;
                }
                m_Gem.name = "LostGem";
                foreach (var c in m_Gem.GetComponentsInChildren<Collider>()) Destroy(c);
                m_Gem.transform.localScale = Vector3.one * (prefab != null ? 1.7f : 0.7f);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(m_Gem.transform, false);
                glow.type = LightType.Point;
                glow.color = GemColor;
                glow.range = 7f;
                glow.intensity = 2.2f;
                glow.shadows = LightShadows.None;
            }

            if (m_Beacon == null)
            {
                m_Beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                m_Beacon.name = "LostGemBeacon";
                foreach (var c in m_Beacon.GetComponentsInChildren<Collider>()) Destroy(c);
                m_Beacon.transform.localScale = new Vector3(1.3f, 45f, 1.3f);
                var shader = Shader.Find("FPSLAN/FxAlpha");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                var rend = m_Beacon.GetComponent<Renderer>();
                if (shader != null && rend != null)
                {
                    m_BeaconMat = new Material(shader);
                    if (m_BeaconMat.HasProperty("_VertexColor")) m_BeaconMat.SetFloat("_VertexColor", 0f);
                    m_BeaconMat.color = new Color(GemColor.r, GemColor.g, GemColor.b, 0.35f);
                    rend.sharedMaterial = m_BeaconMat;
                }
                if (rend != null)
                {
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
                m_Beacon.SetActive(false);
            }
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

            if (m_Gem != null) m_Gem.SetActive(false);
            if (m_Beacon != null) m_Beacon.SetActive(false);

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

        /// <summary>Em que parte do mapa está a gema (no referencial do minimapa).</summary>
        string CompassHint(Vector3 gem)
        {
            var local = Quaternion.Euler(0f, -m_MapYaw, 0f) * (gem - m_MapCenter);
            var flat = new Vector2(local.x, local.z);
            if (flat.magnitude < m_MapHalf * 0.22f) return "near the CENTRE of the map";
            float angle = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;   // 0 = norte, 90 = este
            int index = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;
            return "in the " + s_Compass[index] + " of the map";
        }

        // ================================================================== HUD

        void Styles(float s)
        {
            if (m_Title != null && m_StyleHeight == Screen.height) return;
            m_StyleHeight = Screen.height;
            m_Title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(19 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            m_Text = new GUIStyle(m_Title) { fontSize = Mathf.RoundToInt(15 * s), fontStyle = FontStyle.Normal };
            m_Small = new GUIStyle(m_Title) { fontSize = Mathf.RoundToInt(12 * s), fontStyle = FontStyle.Normal };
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

        string HintText(MatchManager match)
        {
            switch (match.LostGemHintLevel.Value)
            {
                case 0:
                case 1: return "HINT 1 · The search area is marked on the map";
                case 2: return "HINT 2 · The gem is " + CompassHint(match.LostGemPosition.Value);
                case 3: return "HINT 3 · The search area is much smaller now";
                default: return "FINAL HINT · A beam of light marks the gem!";
            }
        }

        void DrawObjective(MatchManager match, PlayerNetwork me, float s)
        {
            float cx = Screen.width * 0.5f;
            bool meter = match.LostGemMeterEnabled;
            var area = new Rect(cx - 250 * s, GameUI.HudObjectiveTop(s), 500 * s, (meter ? 112 : 74) * s);
            MenuTheme.Panel(area);

            float flash = Mathf.Clamp01(1f - (Time.time - m_HintFlash) / 2.5f);
            if (flash > 0f) Frame(area, new Color(GemColor.r, GemColor.g, GemColor.b, flash), 3 * s);

            Shadowed(new Rect(area.x, area.y + 6 * s, area.width, 26 * s), "FIND THE LOST GEM FIRST", m_Title, GemColor);
            Shadowed(new Rect(area.x + 10 * s, area.y + 32 * s, area.width - 20 * s, 22 * s), HintText(match), m_Text,
                Color.Lerp(Color.white, GemColor, flash));
            float next = match.LostGemSecondsToNextHint;
            string sub = next >= 0f ? "NEXT HINT IN " + (int)(next / 60f) + ":" + ((int)(next % 60f)).ToString("00") : "NO MORE HINTS · HURRY!";
            Shadowed(new Rect(area.x + 10 * s, area.y + 53 * s, area.width - 20 * s, 18 * s), sub + "   ·   M  MAP", m_Small, new Color(1f, 1f, 1f, 0.75f));

            if (!meter) return;

            // medidor quente/frio: distância à gema (só no plano do chão)
            var d = me.transform.position - match.LostGemPosition.Value;
            d.y = 0f;
            float dist = d.magnitude;
            float heat = 1f - Mathf.Clamp01(dist / 160f);
            heat *= heat;
            string label = dist > 120f ? "FREEZING" : dist > 75f ? "COLD" : dist > 42f ? "WARM" : dist > 18f ? "HOT" : "BURNING!";
            var color = Color.Lerp(new Color(0.35f, 0.62f, 1f), new Color(1f, 0.3f, 0.2f), heat);
            if (dist <= 18f) color = Color.Lerp(color, Color.white, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * 10f)));
            var bar = new Rect(area.x + 24 * s, area.y + 80 * s, area.width - 150 * s, 14 * s);
            Fill(bar, new Color(0f, 0f, 0f, 0.55f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Max(0.03f, heat), bar.height), color);
            Frame(bar, new Color(1f, 1f, 1f, 0.35f), Mathf.Max(1f, s));
            var old = m_Text.alignment;
            m_Text.alignment = TextAnchor.MiddleLeft;
            Shadowed(new Rect(bar.xMax + 12 * s, bar.y - 5 * s, 120 * s, 24 * s), label, m_Text, color);
            m_Text.alignment = old;
        }

        void DrawIntro(MatchManager match, float s)
        {
            float age = Time.time - m_IntroAt;
            if (age < 0f || age > 6f) return;
            float a = Mathf.Clamp01(age / 0.4f) * Mathf.Clamp01((6f - age) / 1f);
            float cy = Screen.height * 0.36f;
            Shadowed(new Rect(0, cy, Screen.width, 64 * s), "LOST GEM", m_Huge, new Color(GemColor.r, GemColor.g, GemColor.b, a));
            Shadowed(new Rect(0, cy + 66 * s, Screen.width, 28 * s), "A gem is hidden somewhere on the map. Be the first to find it!", m_Title, new Color(1f, 1f, 1f, a));
            string rules = match.LostGemPeaceful ? "No combat · just explore" : "Combat is ON · eliminations slow your rivals down";
            Shadowed(new Rect(0, cy + 98 * s, Screen.width, 24 * s), rules + "   ·   M opens the map", m_Text, new Color(1f, 1f, 1f, 0.85f * a));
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
            float scale = size / (2f * m_MapHalf);   // píxeis por metro

            // zona de busca
            var zone = match.LostGemZone.Value;
            if (zone.y > 0.5f)
            {
                var zc = MapPoint(new Vector3(zone.x, 0f, zone.z), size);
                float zr = zone.y * scale;
                var zrect = new Rect(zc.x - zr, zc.y - zr, zr * 2f, zr * 2f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
                GUI.color = new Color(GemColor.r, GemColor.g, GemColor.b, 0.16f + 0.06f * pulse);
                GUI.DrawTexture(zrect, m_Disc);
                GUI.color = new Color(GemColor.r, GemColor.g, GemColor.b, 0.95f);
                GUI.DrawTexture(zrect, m_Ring);
            }

            // feixe final: a gema aparece no mapa
            if (match.LostGemBeaconActive)
            {
                var gp = MapPoint(match.LostGemPosition.Value, size);
                float gr = (7f + 3f * Mathf.Sin(Time.time * 6f)) * (m_BigMap ? 1.6f : 1f) * s;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(gp.x - gr, gp.y - gr, gr * 2f, gr * 2f), m_Disc);
                GUI.color = GemColor;
                GUI.DrawTexture(new Rect(gp.x - gr * 0.65f, gp.y - gr * 0.65f, gr * 1.3f, gr * 1.3f), m_Disc);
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
                m_BigMap ? "M  CLOSE MAP   ·   PURPLE CIRCLE = SEARCH AREA" : "M  OPEN MAP", m_Small, new Color(1f, 1f, 1f, 0.8f));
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
