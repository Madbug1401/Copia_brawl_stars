using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Nuvem de fumo da granada do Mr.S (só visual): muitas "bolas" de fumo suaves, viradas para a câmara, numa
    /// elipsoide do tamanho da zona. Entra e sai suave. Tapa de verdade quem está lá dentro (a interface também
    /// esconde nomes e barras, e os bots deixam de ver através dela: ver CombatSystem.SmokeBlocks).
    /// </summary>
    public class SmokeCloudVisual : MonoBehaviour
    {
        const int Puffs = 64;
        static readonly Stack<SmokeCloudVisual> s_Pool = new Stack<SmokeCloudVisual>();

        readonly List<Transform> m_Puffs = new List<Transform>();
        readonly List<Renderer> m_Renderers = new List<Renderer>();
        readonly List<Vector3> m_Base = new List<Vector3>();
        readonly List<float> m_Size = new List<float>(), m_Phase = new List<float>(), m_Shade = new List<float>();
        float m_Age, m_Duration, m_Radius;
        Color m_Tint;

        public static SmokeCloudVisual Create(Vector3 ground, float radius, float duration, Color tint)
        {
            SmokeCloudVisual v = null;
            while (s_Pool.Count > 0 && v == null) v = s_Pool.Pop();
            if (v == null)
            {
                var go = new GameObject("SmokeCloud");
                v = go.AddComponent<SmokeCloudVisual>();
                for (int i = 0; i < Puffs; i++)
                {
                    var q = Art.FxQuad(go.transform, Art.CircleTexture, Color.white, false);
                    q.name = "Puff";
                    v.m_Puffs.Add(q);
                    v.m_Renderers.Add(q.GetComponent<Renderer>());
                    v.m_Base.Add(Vector3.zero);
                    v.m_Size.Add(1f);
                    v.m_Phase.Add(0f);
                    v.m_Shade.Add(1f);
                }
            }
            v.gameObject.SetActive(true);
            v.transform.position = ground;
            v.m_Age = 0f;
            v.m_Duration = Mathf.Max(0.5f, duration);
            v.m_Radius = Mathf.Max(1f, radius);
            v.m_Tint = Color.Lerp(new Color(0.55f, 0.6f, 0.52f), tint, 0.25f);
            for (int i = 0; i < Puffs; i++)
            {
                // distribuição na elipsoide (mais densa no meio), achatada como o volume que tapa a visão
                var p = Random.insideUnitSphere;
                p = p * Mathf.Lerp(0.35f, 1f, Mathf.Sqrt(Random.value));
                v.m_Base[i] = new Vector3(p.x * v.m_Radius * 0.95f, 1.2f + p.y * v.m_Radius * 0.5f, p.z * v.m_Radius * 0.95f);
                if (v.m_Base[i].y < 0.4f) v.m_Base[i] = new Vector3(v.m_Base[i].x, 0.4f + Random.value * 0.4f, v.m_Base[i].z);
                v.m_Size[i] = Random.Range(2.6f, 4.6f) * Mathf.Clamp(v.m_Radius / 8f, 0.5f, 1.2f);
                v.m_Phase[i] = Random.value * 10f;
                v.m_Shade[i] = Random.Range(0.82f, 1.05f);
            }
            v.Pose();
            return v;
        }

        public static void Release(SmokeCloudVisual v)
        {
            if (v == null) return;
            v.gameObject.SetActive(false);
            s_Pool.Push(v);
        }

        void LateUpdate()
        {
            m_Age += Time.deltaTime;
            Pose();
        }

        void Pose()
        {
            // 0,5 s a crescer, sustentado, 0,8 s a desaparecer
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_Age / 0.5f));
            float fade = Mathf.Clamp01((m_Duration - m_Age) / 0.8f);
            float density = grow * fade;
            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : transform.position + Vector3.back * 10f;
            for (int i = 0; i < m_Puffs.Count; i++)
            {
                var t = m_Puffs[i];
                float ph = m_Phase[i] + m_Age * 0.35f;
                var drift = new Vector3(Mathf.Sin(ph) * 0.35f, Mathf.Sin(ph * 0.7f) * 0.2f + m_Age * 0.05f, Mathf.Cos(ph * 0.8f) * 0.35f);
                var pos = transform.position + m_Base[i] * Mathf.Lerp(0.3f, 1f, grow) + drift;
                t.position = pos;
                // quad deitado (XZ): virar a face para a câmara
                var toCam = camPos - pos;
                if (toCam.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(toCam) * Quaternion.Euler(90f, 0f, 0f);
                t.localScale = Vector3.one * m_Size[i] * Mathf.Lerp(0.5f, 1f, grow);
                var c = m_Tint * m_Shade[i];
                c.a = 0.55f * density;
                Art.SetColor(m_Renderers[i], c);
            }
        }
    }
}
