using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Arranque de teste das cutscenes: o menu FPS-LAN → Cutscenes marca a preferência e entra em Play na cena;
    /// esta classe cria o executor, que toca a C1. R repete, Esc sai.
    /// Folha de contacto (revisão): CutsceneTestRunner.SheetRequest = "5,13,22,..." tira um fotograma em cada tempo
    /// e mostra-os todos numa grelha (para rever a cutscene inteira de uma só vez).
    /// </summary>
    public static class CutsceneTestBootstrap
    {
        public const string Flag = "FPSLAN_CutsceneTest";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            if (Prefs.GetInt(Flag, 0) != 1) return;
            Prefs.DeleteKey(Flag);
            new GameObject("CutsceneTestRunner").AddComponent<CutsceneTestRunner>();
        }
    }

    public class CutsceneTestRunner : MonoBehaviour
    {
        /// <summary>Tempos (s) separados por vírgulas; quando preenchido, gera a folha de contacto.</summary>
        public static string SheetRequest;
        /// <summary>Estado da folha: "", "a capturar i/n" ou "pronta".</summary>
        public static string SheetStatus = "";
        /// <summary>Desempenho medido durante a cutscene (fotogramas normais, sem capturas).</summary>
        public static string Perf => s_Frames > 0 ? (s_Frames / s_Time).ToString("0.0") + " fps médio, pior fotograma " + (s_Worst * 1000f).ToString("0") + " ms, " + s_Frames + " fotogramas" : "sem dados";
        static int s_Frames; static float s_Time, s_Worst;

        bool m_Done;
        readonly List<Texture2D> m_Sheet = new List<Texture2D>();
        readonly List<float> m_SheetT = new List<float>();
        bool m_ShowSheet;
        int m_Cols = 3;

        System.Collections.IEnumerator Start()
        {
            yield return null;
            yield return null;
            Play();
        }

        void Play()
        {
            m_Done = false;
            CutsceneDirector.Play(CutsceneC1.Create(), () => { m_Done = true; });
        }

        void Update()
        {
            if (!string.IsNullOrEmpty(SheetRequest)) { var r = SheetRequest; SheetRequest = null; StartCoroutine(Sheet(r)); }
            if (CutsceneDirector.Current != null && SheetStatus != null && !SheetStatus.StartsWith("a capturar")) { float u = Time.unscaledDeltaTime; if (u < 0.5f) { s_Frames++; s_Time += u; if (u > s_Worst) s_Worst = u; } }
            if (!m_Done) return;
            if (Input.GetKeyDown(KeyCode.R)) { m_ShowSheet = false; Play(); }
#if UNITY_EDITOR
            else if (Input.GetKeyDown(KeyCode.Escape)) UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        System.Collections.IEnumerator Sheet(string req)
        {
            foreach (var t in m_Sheet) Destroy(t);
            m_Sheet.Clear(); m_SheetT.Clear(); m_ShowSheet = false;
            var parts = req.Split(',');
            m_Cols = parts.Length <= 4 ? 2 : parts.Length <= 9 ? 3 : 4;
            if (parts.Length == 12) m_Cols = 3;
            if (CutsceneDirector.Current == null) Play();
            yield return null;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float t)) continue;
                var d = CutsceneDirector.Current;
                if (d == null) { Play(); yield return null; d = CutsceneDirector.Current; }
                SheetStatus = "a capturar " + (i + 1) + "/" + parts.Length;
                d.Seek(Mathf.Max(0f, t - 0.8f));
                int guard = 0;
                while (CutsceneDirector.Current == d && d.T < t && guard++ < 400) yield return null;
                yield return new WaitForEndOfFrame();
                m_Sheet.Add(ScreenCapture.CaptureScreenshotAsTexture()); m_SheetT.Add(t);
            }
            if (CutsceneDirector.Current != null) CutsceneDirector.Current.Skip();
            m_ShowSheet = true; SheetStatus = "pronta";
        }

        void OnGUI()
        {
            float s = Screen.height / 1080f;
            if (m_ShowSheet && m_Sheet.Count > 0)
            {
                GUI.depth = -5000;
                GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
                int cols = m_Cols, rows = Mathf.CeilToInt(m_Sheet.Count / (float)cols);
                float cw = Screen.width / (float)cols, ch = Screen.height / (float)rows;
                var st2 = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * s), normal = { textColor = Color.yellow } };
                for (int i = 0; i < m_Sheet.Count; i++)
                {
                    var tex = m_Sheet[i];
                    float picH = Mathf.Min(tex.height, tex.width / 2.39f), bar = (tex.height - picH) * 0.5f / tex.height; // só a imagem, sem as barras
                    float aspect = tex.width / picH, w = cw - 4, h = w / aspect;
                    if (h > ch - 4) { h = ch - 4; w = h * aspect; }
                    var r = new Rect((i % cols) * cw + (cw - w) * 0.5f, (i / cols) * ch + (ch - h) * 0.5f, w, h);
                    GUI.DrawTextureWithTexCoords(r, tex, new Rect(0, bar, 1, 1 - 2 * bar));
                    GUI.Label(new Rect(r.x + 6, r.y + 2, 200, 40 * s), m_SheetT[i].ToString("0.0") + " s", st2);
                }
                return;
            }
            if (!m_Done) return;
            var st = new GUIStyle(GUI.skin.label) { font = GameTypography.Body, fontSize = Mathf.RoundToInt(30 * s), alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            GUI.Label(new Rect(0, Screen.height * 0.45f, Screen.width, 60 * s), "Fim da C1  ·  R = repetir  ·  Esc = sair do Play", st);
        }
    }
}
