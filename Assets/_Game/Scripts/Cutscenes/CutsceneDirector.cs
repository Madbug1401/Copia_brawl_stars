using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSLAN
{
    /// <summary>Roteiro de uma cutscene (só dados): planos de câmara, atores, falas, hora do dia e extras.</summary>
    public class CutsceneScript
    {
        public string id = "cutscene";
        public float duration = 10f;
        public string audioResource;
        public List<CutsceneDirector.Shot> shots = new List<CutsceneDirector.Shot>();
        public List<CutsceneDirector.ActorTrack> actors = new List<CutsceneDirector.ActorTrack>();
        public List<CutsceneDirector.Cue> cues = new List<CutsceneDirector.Cue>();
        public List<CutsceneDirector.TextCard> cards = new List<CutsceneDirector.TextCard>();
        public List<CutsceneDirector.TodKey> timeOfDay = new List<CutsceneDirector.TodKey>();
        /// <summary>(tempo, opacidade do preto).</summary>
        public List<Vector2> fades = new List<Vector2>();
        public Action<CutsceneDirector> setup;
        public Action<CutsceneDirector, float> tick;
    }

    /// <summary>
    /// Cutscenes dentro do jogo: câmara própria, personagens reais (CharacterRig), hora do dia, legendas e barras
    /// cinemáticas. Não depende da rede: cada jogador vê a sua cópia (o sincronismo fica para o MatchManager).
    /// </summary>
    public class CutsceneDirector : MonoBehaviour
    {
        public class Shot
        {
            public float start, duration;
            public Vector3 posA, posB, lookA, lookB;
            public float fovA = 50f, fovB = 50f;
            public float shake;
            public bool linear;
            /// <summary>Desfoque do fundo (0..1) e distância de foco em metros (0 = distância ao ponto para onde a câmara olha).</summary>
            public float dof, focus;
        }

        public class Cue
        {
            public string speaker, text;
            public float t0, t1;
            public Color color = new Color(1f, 0.72f, 0.38f);
        }

        public class Key { public float t; public Vector3 pos; public float yaw; }

        public class ActorTrack
        {
            public string brawlerId;
            public Key[] keys;
            /// <summary>Se > 0, valor de "Speed" dado à animação enquanto caminha (passo de caminhada completo a qualquer velocidade real).</summary>
            public float walkParam;
            [NonSerialized] public Transform root;
            [NonSerialized] public CharacterRig rig;
            [NonSerialized] public float yaw;
            [NonSerialized] public Vector3 last;
            public Transform Body => root;
        }

        public class TextCard
        {
            public string title, subtitle;
            public float t0, t1, yFrac = 0.5f, fade = 0.6f;
            public int titleSize = 64, subtitleSize = 30;
            public bool left;
            public Color color = new Color(1f, 0.93f, 0.7f);
        }

        public class TodKey
        {
            public float t, sunElevation, sunYaw = 90f, sunIntensity = 1.2f, moonIntensity;
            public Color sunColor = Color.white, skyTint = new Color(.5f, .5f, .5f), ambSky, ambEquator, ambGround, fog;
            public float fogDensity = 0.004f, exposure = 1.2f, atmosphere = 1f, sunSize = 0.04f;
        }

        public static CutsceneDirector Current { get; private set; }

        public CutsceneScript Script { get; private set; }
        public float Time01 => Script != null ? Mathf.Clamp01(m_T / Script.duration) : 0f;
        public float T => m_T;
        public bool Finished { get; private set; }
        public readonly List<GameObject> Props = new List<GameObject>();
        public Camera Cam => m_Cam;
        public CutscenePost Post => m_Post;
        CutscenePost m_Post;

        Action m_OnDone;
        float m_T;
        Camera m_Cam;
        AudioSource m_Audio;
        readonly List<Camera> m_HiddenCams = new List<Camera>();
        readonly List<AudioListener> m_HiddenListeners = new List<AudioListener>();

        // luz e ambiente originais
        Light m_Sun, m_Moon;
        Quaternion m_SunRot; Color m_SunColor; float m_SunIntensity;
        AmbientMode m_AmbMode; Color m_AmbSky, m_AmbEq, m_AmbGround;
        bool m_Fog; Color m_FogColor; float m_FogDensity; FogMode m_FogMode;
        Material m_OrigSkybox, m_Skybox;

        static Texture2D s_White;

        // ============================================================== API

        public static CutsceneDirector Play(CutsceneScript script, Action onDone = null)
        {
            if (Current != null) Current.End(false);
            var go = new GameObject("CutsceneDirector_" + script.id);
            var d = go.AddComponent<CutsceneDirector>();
            d.Begin(script, onDone);
            return d;
        }

        public void Skip() => End(true);

        /// <summary>Salta para um instante (revisão/testes): reposiciona câmara e atores sem velocidade.</summary>
        public void Seek(float t)
        {
            if (Finished || Script == null) return;
            m_T = Mathf.Clamp(t, 0f, Script.duration - 0.05f);
            Evaluate(m_T, 0f);
            if (m_Audio != null && m_Audio.clip != null) m_Audio.time = Mathf.Min(m_T, m_Audio.clip.length - 0.05f);
        }

        // ============================================================== início / fim

        void Begin(CutsceneScript script, Action onDone)
        {
            Current = this;
            Script = script; m_OnDone = onDone; m_T = 0f;
            if (s_White == null) s_White = Texture2D.whiteTexture;

            foreach (var c in Camera.allCameras) if (c.enabled) { m_HiddenCams.Add(c); c.enabled = false; }
            foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) if (l.enabled) { m_HiddenListeners.Add(l); l.enabled = false; }

            var camGo = new GameObject("CutsceneCamera");
            camGo.transform.SetParent(transform, false);
            m_Cam = camGo.AddComponent<Camera>();
            m_Cam.clearFlags = CameraClearFlags.Skybox;
            m_Cam.nearClipPlane = 0.08f; m_Cam.farClipPlane = 1500f;
            m_Cam.allowHDR = true; m_Cam.depth = 50;
            camGo.AddComponent<AudioListener>();
            m_Post = camGo.AddComponent<CutscenePost>();

            SetupLighting();

            foreach (var a in script.actors) BuildActor(a);
            script.setup?.Invoke(this);

            if (!string.IsNullOrEmpty(script.audioResource))
            {
                var clip = Resources.Load<AudioClip>(script.audioResource);
                if (clip != null)
                {
                    m_Audio = gameObject.AddComponent<AudioSource>();
                    m_Audio.clip = clip; m_Audio.spatialBlend = 0f; m_Audio.volume = 0.9f; m_Audio.Play();
                }
            }
            Evaluate(0f, 0f);
        }

        void SetupLighting()
        {
            m_Sun = RenderSettings.sun;
            if (m_Sun == null) foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.type == LightType.Directional) { m_Sun = l; break; }
            if (m_Sun != null) { m_SunRot = m_Sun.transform.rotation; m_SunColor = m_Sun.color; m_SunIntensity = m_Sun.intensity; }
            m_AmbMode = RenderSettings.ambientMode; m_AmbSky = RenderSettings.ambientSkyColor; m_AmbEq = RenderSettings.ambientEquatorColor; m_AmbGround = RenderSettings.ambientGroundColor;
            m_Fog = RenderSettings.fog; m_FogColor = RenderSettings.fogColor; m_FogDensity = RenderSettings.fogDensity; m_FogMode = RenderSettings.fogMode;
            m_OrigSkybox = RenderSettings.skybox;
            if (m_OrigSkybox != null) { m_Skybox = new Material(m_OrigSkybox); RenderSettings.skybox = m_Skybox; }

            var moon = new GameObject("CutsceneMoon");
            moon.transform.SetParent(transform, false);
            moon.transform.rotation = Quaternion.Euler(38f, 215f, 0f);
            m_Moon = moon.AddComponent<Light>();
            m_Moon.type = LightType.Directional; m_Moon.color = new Color(0.55f, 0.65f, 1f); m_Moon.intensity = 0f; m_Moon.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        void BuildActor(ActorTrack a)
        {
            var def = BrawlerRegistry.FindById(a.brawlerId);
            var go = new GameObject("CutsceneActor_" + a.brawlerId);
            go.transform.SetParent(transform, false);
            a.root = go.transform;
            a.root.position = a.keys[0].pos; a.yaw = a.keys[0].yaw;
            a.root.rotation = Quaternion.Euler(0f, a.yaw, 0f);
            a.last = a.root.position;
            if (def == null) { Debug.LogWarning("[Cutscene] Brawler não encontrado: " + a.brawlerId); return; }
            a.rig = CharacterRig.Build(def, a.root, ShadowCastingMode.On, 0);
        }

        public void End(bool invokeDone)
        {
            if (Finished) return;
            Finished = true;
            if (Current == this) Current = null;
            foreach (var c in m_HiddenCams) if (c != null) c.enabled = true;
            foreach (var l in m_HiddenListeners) if (l != null) l.enabled = true;
            if (m_Sun != null) { m_Sun.transform.rotation = m_SunRot; m_Sun.color = m_SunColor; m_Sun.intensity = m_SunIntensity; }
            RenderSettings.ambientMode = m_AmbMode; RenderSettings.ambientSkyColor = m_AmbSky; RenderSettings.ambientEquatorColor = m_AmbEq; RenderSettings.ambientGroundColor = m_AmbGround;
            RenderSettings.fog = m_Fog; RenderSettings.fogColor = m_FogColor; RenderSettings.fogDensity = m_FogDensity; RenderSettings.fogMode = m_FogMode;
            RenderSettings.skybox = m_OrigSkybox;
            if (m_Skybox != null) Destroy(m_Skybox);
            foreach (var a in Script.actors) if (a.rig != null) a.rig.Destroy();
            foreach (var p in Props) if (p != null) Destroy(p);
            Props.Clear();
            var done = m_OnDone; m_OnDone = null;
            Destroy(gameObject);
            if (invokeDone) done?.Invoke();
        }

        void OnDestroy() { if (Current == this) Current = null; }

        // ============================================================== frame

        void Update()
        {
            if (Finished) return;
            float dt = UnityEngine.Time.deltaTime;
            m_T += dt;
            bool skip = false;
            try { skip = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space); } catch (InvalidOperationException) { }
            if (skip || m_T >= Script.duration) { End(true); return; }
            Evaluate(m_T, dt);
        }

        void Evaluate(float t, float dt)
        {
            EvaluateCamera(t);
            foreach (var a in Script.actors) EvaluateActor(a, t, dt);
            EvaluateTimeOfDay(t);
            Script.tick?.Invoke(this, t);
        }

        // ------------------------------------------------------------- câmara
        void EvaluateCamera(float t)
        {
            Shot s = null;
            foreach (var sh in Script.shots) if (t >= sh.start && t < sh.start + sh.duration + 0.0001f) s = sh;
            if (s == null) s = Script.shots[Script.shots.Count - 1];
            float u = Mathf.Clamp01((t - s.start) / Mathf.Max(0.01f, s.duration));
            float e = s.linear ? u : u * u * (3f - 2f * u);
            var pos = Vector3.Lerp(s.posA, s.posB, e);
            var look = Vector3.Lerp(s.lookA, s.lookB, e);
            if (s.shake > 0f)
            {
                float n = UnityEngine.Time.time * 0.9f;
                pos += new Vector3(Mathf.PerlinNoise(n, 1.7f) - .5f, Mathf.PerlinNoise(n, 8.3f) - .5f, Mathf.PerlinNoise(n, 4.1f) - .5f) * s.shake;
            }
            m_Cam.transform.position = pos;
            var fwd = look - pos;
            if (fwd.sqrMagnitude > 0.0001f) m_Cam.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            m_Cam.fieldOfView = Mathf.Lerp(s.fovA, s.fovB, e);
            if (m_Post != null) { m_Post.dof = s.dof; m_Post.focus = s.focus > 0f ? s.focus : Mathf.Max(0.3f, fwd.magnitude); }
        }

        // ------------------------------------------------------------- atores
        void EvaluateActor(ActorTrack a, float t, float dt)
        {
            if (a.root == null) return;
            var k = a.keys; int i = 0;
            while (i < k.Length - 2 && t >= k[i + 1].t) i++;
            Key k0 = k[i], k1 = k.Length > 1 ? k[Mathf.Min(i + 1, k.Length - 1)] : k[i];
            float u = k1.t > k0.t ? Mathf.Clamp01((t - k0.t) / (k1.t - k0.t)) : 1f;
            if (t >= k[k.Length - 1].t) { k0 = k1 = k[k.Length - 1]; u = 1f; }
            var pos = Vector3.Lerp(k0.pos, k1.pos, u);
            var vel = dt > 0f ? (pos - a.last) / dt : Vector3.zero;
            vel.y = 0f;
            if (vel.sqrMagnitude > 64f) vel = Vector3.zero; // salto de posição num corte de plano
            float targetYaw = vel.magnitude > 0.35f
                ? Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg
                : Mathf.LerpAngle(k0.yaw, k1.yaw, Mathf.SmoothStep(0f, 1f, u));
            a.yaw = dt > 0f ? Mathf.MoveTowardsAngle(a.yaw, targetYaw, 300f * dt) : targetYaw;
            a.root.position = pos;
            a.root.rotation = Quaternion.Euler(0f, a.yaw, 0f);
            a.last = pos;
            if (a.rig != null && dt > 0f)
                a.rig.Tick(dt, new RigFrame { worldVelocity = a.walkParam > 0f && vel.magnitude > 0.35f ? vel.normalized * a.walkParam : vel, grounded = true, pitch = 0f, superReady = false });
        }

        // ------------------------------------------------------------- hora do dia
        void EvaluateTimeOfDay(float t)
        {
            var keys = Script.timeOfDay;
            if (keys.Count == 0) return;
            TodKey a = keys[0], b = keys[0];
            for (int i = 0; i < keys.Count; i++) { if (keys[i].t <= t) a = b = keys[i]; if (keys[i].t > t) { b = keys[i]; break; } }
            float u = b.t > a.t ? Mathf.SmoothStep(0f, 1f, (t - a.t) / (b.t - a.t)) : 0f;
            if (m_Sun != null)
            {
                float elev = Mathf.Lerp(a.sunElevation, b.sunElevation, u);
                float yaw = Mathf.LerpAngle(a.sunYaw, b.sunYaw, u);
                m_Sun.transform.rotation = Quaternion.Euler(elev, yaw, 0f);
                m_Sun.color = Color.Lerp(a.sunColor, b.sunColor, u);
                m_Sun.intensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, u);
            }
            if (m_Moon != null) m_Moon.intensity = Mathf.Lerp(a.moonIntensity, b.moonIntensity, u);
            RenderSettings.ambientSkyColor = Color.Lerp(a.ambSky, b.ambSky, u);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.ambEquator, b.ambEquator, u);
            RenderSettings.ambientGroundColor = Color.Lerp(a.ambGround, b.ambGround, u);
            RenderSettings.fogColor = Color.Lerp(a.fog, b.fog, u);
            RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, u);
            if (m_Skybox != null)
            {
                m_Skybox.SetColor("_SkyTint", Color.Lerp(a.skyTint, b.skyTint, u));
                m_Skybox.SetFloat("_Exposure", Mathf.Lerp(a.exposure, b.exposure, u));
                m_Skybox.SetFloat("_AtmosphereThickness", Mathf.Lerp(a.atmosphere, b.atmosphere, u));
                m_Skybox.SetFloat("_SunSize", Mathf.Lerp(a.sunSize, b.sunSize, u));
            }
        }

        // ============================================================== GUI

        void OnGUI()
        {
            if (Finished || Script == null) return;
            GUI.depth = -1000;
            float W = Screen.width, H = Screen.height, s = H / 1080f;
            float picH = Mathf.Min(H, W / 2.39f);
            float bar = (H - picH) * 0.5f;
            var old = GUI.color;

            // cartões de texto
            foreach (var c in Script.cards) DrawCard(c, W, H, s);

            // legendas
            foreach (var q in Script.cues)
            {
                if (m_T < q.t0 || m_T > q.t1) continue;
                float a = Mathf.Clamp01(Mathf.Min((m_T - q.t0) / 0.25f, (q.t1 - m_T) / 0.25f));
                var spk = Style(GameTypography.Title, Mathf.RoundToInt(26 * s), q.color, TextAnchor.LowerCenter);
                var txt = Style(GameTypography.Body, Mathf.RoundToInt(40 * s), Color.white, TextAnchor.UpperCenter);
                int lines = q.text.Split('\n').Length;
                float th = 54 * s * lines;
                float yBottom = H - bar - 36 * s;
                var tr = new Rect(W * 0.1f, yBottom - th, W * 0.8f, th);
                var sr = new Rect(W * 0.1f, tr.y - 38 * s, W * 0.8f, 36 * s);
                if (!string.IsNullOrEmpty(q.speaker)) Outlined(sr, q.speaker, spk, a, s);
                Outlined(tr, q.text, txt, a, s);
            }

            // barras cinemáticas
            if (bar > 1f)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, W, bar), s_White);
                GUI.DrawTexture(new Rect(0, H - bar, W, bar), s_White);
            }

            // fade para preto
            float fade = 0f;
            var f = Script.fades;
            if (f.Count > 0)
            {
                Vector2 pa = f[0], pb = f[0];
                for (int i = 0; i < f.Count; i++) { if (f[i].x <= m_T) pa = pb = f[i]; if (f[i].x > m_T) { pb = f[i]; break; } }
                fade = pb.x > pa.x ? Mathf.Lerp(pa.y, pb.y, (m_T - pa.x) / (pb.x - pa.x)) : pa.y;
            }
            if (fade > 0.001f) { GUI.color = new Color(0, 0, 0, fade); GUI.DrawTexture(new Rect(0, 0, W, H), s_White); }

            // dica para saltar
            if (m_T < 6f)
            {
                var hint = Style(GameTypography.Body, Mathf.RoundToInt(20 * s), new Color(1, 1, 1, 0.7f), TextAnchor.UpperRight);
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01((6f - m_T) / 1.5f));
                GUI.Label(new Rect(W - 420 * s, bar + 18 * s, 400 * s, 30 * s), "ESC / ESPAÇO · saltar", hint);
            }
            GUI.color = old;
        }

        void DrawCard(TextCard c, float W, float H, float s)
        {
            if (m_T < c.t0 || m_T > c.t1) return;
            float a = Mathf.Clamp01(Mathf.Min((m_T - c.t0) / c.fade, (c.t1 - m_T) / c.fade));
            var anchor = c.left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            float x = c.left ? 110 * s : 0f, w = c.left ? W * 0.6f : W;
            float y = H * c.yFrac;
            var t = Style(GameTypography.Title, Mathf.RoundToInt(c.titleSize * s), c.color, anchor);
            Outlined(new Rect(x, y - c.titleSize * s * 0.6f, w, c.titleSize * s * 1.2f), c.title, t, a, s);
            if (!string.IsNullOrEmpty(c.subtitle))
            {
                var st = Style(GameTypography.Display, Mathf.RoundToInt(c.subtitleSize * s), new Color(1f, 0.82f, 0.45f), anchor);
                Outlined(new Rect(x, y + c.titleSize * s * 0.62f, w, c.subtitleSize * s * 1.5f), c.subtitle, st, a * 0.95f, s);
            }
        }

        static GUIStyle Style(Font f, int size, Color col, TextAnchor anchor) => new GUIStyle(GUI.skin.label)
        { font = f, fontSize = size, alignment = anchor, wordWrap = true, richText = false, normal = { textColor = col } };

        static void Outlined(Rect r, string text, GUIStyle st, float alpha, float s)
        {
            float o = Mathf.Max(1.5f, 2.2f * s);
            var col = st.normal.textColor;
            st.normal.textColor = new Color(0.02f, 0.02f, 0.06f, alpha * 0.9f);
            foreach (var d in new[] { new Vector2(-o, 0), new Vector2(o, 0), new Vector2(0, -o), new Vector2(0, o), new Vector2(o, o), new Vector2(-o, o) })
                GUI.Label(new Rect(r.x + d.x, r.y + d.y, r.width, r.height), text, st);
            st.normal.textColor = new Color(col.r, col.g, col.b, col.a * alpha);
            GUI.Label(r, text, st);
            st.normal.textColor = col;
        }
    }
}
