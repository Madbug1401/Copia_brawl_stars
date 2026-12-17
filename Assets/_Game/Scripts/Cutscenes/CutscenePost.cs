using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Pós-processamento da câmara das cutscenes (Built-in RP, sem pacotes): bloom, profundidade de campo,
    /// vinheta, correção de cor e grão de filme. O shader está em Resources/Cutscenes/CutscenePost.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CutscenePost : MonoBehaviour
    {
        public float threshold = 0.92f, bloom = 0.5f, vignette = 0.6f, grain = 0.03f;
        public float contrast = 1.07f, saturation = 1.02f, exposure = 1f;
        public Color tint = Color.white;
        /// <summary>Distância de foco (m) e quantidade de desfoque do fundo (0 = desligado).</summary>
        public float focus = 5f, dof;

        Material m_Mat;

        void OnEnable()
        {
            var sh = Resources.Load<Shader>("Cutscenes/CutscenePost");
            if (sh != null && sh.isSupported) m_Mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            GetComponent<Camera>().depthTextureMode |= DepthTextureMode.Depth;
        }

        void OnDestroy() { if (m_Mat != null) Destroy(m_Mat); }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (m_Mat == null) { Graphics.Blit(src, dst); return; }
            int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
            var b0 = RenderTexture.GetTemporary(w, h, 0, src.format);
            var b1 = RenderTexture.GetTemporary(w, h, 0, src.format);
            b0.filterMode = b1.filterMode = FilterMode.Bilinear;
            m_Mat.SetVector("_Params", new Vector4(threshold, bloom, vignette, grain));
            m_Mat.SetVector("_Grade", new Vector4(contrast, saturation, exposure, Time.unscaledTime % 100f));
            m_Mat.SetColor("_Tint", tint);

            Graphics.Blit(src, b0, m_Mat, 0);
            for (int i = 0; i < 3; i++)
            {
                m_Mat.SetVector("_Dir", new Vector4(1f + i, 0f)); Graphics.Blit(b0, b1, m_Mat, 1);
                m_Mat.SetVector("_Dir", new Vector4(0f, 1f + i)); Graphics.Blit(b1, b0, m_Mat, 1);
            }

            RenderTexture d0 = null;
            if (dof > 0.001f)
            {
                d0 = RenderTexture.GetTemporary(w, h, 0, src.format); d0.filterMode = FilterMode.Bilinear;
                Graphics.Blit(src, d0);
                for (int i = 0; i < 2; i++)
                {
                    m_Mat.SetVector("_Dir", new Vector4(1f + i * 0.5f, 0f)); Graphics.Blit(d0, b1, m_Mat, 1);
                    m_Mat.SetVector("_Dir", new Vector4(0f, 1f + i * 0.5f)); Graphics.Blit(b1, d0, m_Mat, 1);
                }
                m_Mat.SetTexture("_BlurTex", d0);
            }
            m_Mat.SetVector("_Dof", new Vector4(focus, focus * 0.18f + 0.25f, focus * 0.9f + 1f, d0 != null ? Mathf.Clamp01(dof) : 0f));
            m_Mat.SetTexture("_BloomTex", b0);
            Graphics.Blit(src, dst, m_Mat, 2);

            RenderTexture.ReleaseTemporary(b0); RenderTexture.ReleaseTemporary(b1);
            if (d0 != null) RenderTexture.ReleaseTemporary(d0);
        }
    }
}
