using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Pose de mira (estudos "Mira" gravados no Elenco01, Resources/Mira/&lt;brawlerId&gt;_FP|TP.json).
    /// Cada ficheiro guarda, para os ossos/armas que mudam, a pose de repouso (início do clipe) e a pose de mira
    /// (média da parte sustentada). Aqui aplica-se só a DIFERENÇA repouso → mira, por cima do que os rigs já
    /// calcularam neste frame (recuo, passada, IK das mãos, alternância do Lupus), com um peso 0..1 suave.
    /// Corre depois de todos os outros scripts (ordem 32000), por isso vê a pose final do frame.
    /// Ossos que ninguém volta a escrever não acumulam: guarda-se a base e o último valor escrito.
    /// Só apresentação: não mexe em tiros, dano, rede nem hierarquias.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class AimPoseLayer : MonoBehaviour
    {
        [Serializable] class Entry { public string p; public float[] r0, r1, p0, p1; }
        [Serializable] class Data { public string clip; public Entry[] a; public Entry[] b; }

        class Bound
        {
            public Transform t;
            public bool rot, pos;
            public Quaternion dqA = Quaternion.identity, dqB = Quaternion.identity;
            public Vector3 dpA, dpB;
            public Quaternion baseR, lastR;
            public Vector3 baseP, lastP;
            public bool written;
        }

        readonly List<Bound> m_Bound = new List<Bound>();
        static readonly Dictionary<string, Data> s_Cache = new Dictionary<string, Data>();

        /// <summary>Peso da mira (0 = repouso, 1 = mira completa). Quem chama já suaviza.</summary>
        public float weight;
        /// <summary>Lupus: 0 = mão direita prepara, 1 = mão esquerda (segunda metade do clipe).</summary>
        public float side;
        public string Key { get; private set; }
        /// <summary>Quantos objetos do clipe foram encontrados nesta hierarquia (diagnóstico/testes).</summary>
        public int BoundCount => m_Bound.Count;
        public int MissingCount { get; private set; }

        /// <summary>Liga (ou troca) a pose de mira de uma hierarquia. Devolve null se não houver dados para a chave.</summary>
        public static AimPoseLayer Ensure(Transform root, string key)
        {
            if (root == null || string.IsNullOrEmpty(key)) return null;
            var layer = root.GetComponent<AimPoseLayer>();
            if (layer != null && layer.Key == key) return layer;
            var data = Load(key);
            if (data == null)
            {
                if (layer != null) layer.SetData(null, null); // personagem sem estudo de mira: desliga a anterior
                return null;
            }
            if (layer == null) layer = root.gameObject.AddComponent<AimPoseLayer>();
            layer.SetData(key, data);
            return layer;
        }

        static Data Load(string key)
        {
            if (s_Cache.TryGetValue(key, out var cached)) return cached;
            var text = Resources.Load<TextAsset>("Mira/" + key);
            Data data = null;
            if (text != null)
            {
                try { data = JsonUtility.FromJson<Data>(text.text); }
                catch (Exception e) { Debug.LogWarning("[Mira] " + key + ": " + e.Message); }
            }
            s_Cache[key] = data;
            return data;
        }

        bool SetData(string key, Data data)
        {
            Restore();
            m_Bound.Clear();
            MissingCount = 0;
            Key = key;
            if (data == null) return false;
            var byPath = new Dictionary<string, Bound>();
            Bind(data.a, false, byPath);
            Bind(data.b, true, byPath);
            // Clipes de um só lado (todos menos o Lupus): o lado B é igual ao A
            if (data.b == null || data.b.Length == 0)
                foreach (var b in m_Bound) { b.dqB = b.dqA; b.dpB = b.dpA; }
            return true;
        }

        void Bind(Entry[] list, bool sideB, Dictionary<string, Bound> byPath)
        {
            if (list == null) return;
            foreach (var e in list)
            {
                if (e == null || string.IsNullOrEmpty(e.p)) continue;
                if (!byPath.TryGetValue(e.p, out var b))
                {
                    var t = transform.Find(e.p);
                    if (t == null) { MissingCount++; continue; }
                    b = new Bound { t = t };
                    byPath[e.p] = b;
                    m_Bound.Add(b);
                }
                if (e.r0 != null && e.r0.Length == 4 && e.r1 != null && e.r1.Length == 4)
                {
                    var r0 = new Quaternion(e.r0[0], e.r0[1], e.r0[2], e.r0[3]);
                    var r1 = new Quaternion(e.r1[0], e.r1[1], e.r1[2], e.r1[3]);
                    var dq = Quaternion.Inverse(r0) * r1; // diferença no espaço do próprio objeto
                    if (sideB) b.dqB = dq; else b.dqA = dq;
                    b.rot = true;
                }
                if (e.p0 != null && e.p0.Length == 3 && e.p1 != null && e.p1.Length == 3)
                {
                    var dp = new Vector3(e.p1[0] - e.p0[0], e.p1[1] - e.p0[1], e.p1[2] - e.p0[2]);
                    if (sideB) b.dpB = dp; else b.dpA = dp;
                    b.pos = true;
                }
            }
        }

        static bool Same(Quaternion a, Quaternion b) => Mathf.Abs(Quaternion.Dot(a, b)) > 0.9999999f;
        static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-12f;

        void LateUpdate() => Apply();

        /// <summary>Aplica a pose ao frame atual (chamado no LateUpdate; público para os testes).</summary>
        public void Apply()
        {
            float w = Mathf.Clamp01(weight);
            float s = Mathf.Clamp01(side);
            for (int i = 0; i < m_Bound.Count; i++)
            {
                var b = m_Bound[i];
                var t = b.t;
                if (t == null) continue;
                // Base deste frame: o que o rig escreveu; se ninguém escreveu, a base guardada.
                if (b.rot)
                {
                    var cur = t.localRotation;
                    if (!(b.written && Same(cur, b.lastR))) b.baseR = cur;
                }
                if (b.pos)
                {
                    var cur = t.localPosition;
                    if (!(b.written && Same(cur, b.lastP))) b.baseP = cur;
                }
                if (w <= 0.0001f)
                {
                    if (b.written)
                    {
                        if (b.rot) t.localRotation = b.baseR;
                        if (b.pos) t.localPosition = b.baseP;
                        b.written = false;
                    }
                    continue;
                }
                if (b.rot)
                {
                    var dq = Quaternion.Slerp(Quaternion.identity, b.dqA, w * (1f - s)) * Quaternion.Slerp(Quaternion.identity, b.dqB, w * s);
                    t.localRotation = b.baseR * dq;
                    b.lastR = t.localRotation;
                }
                if (b.pos)
                {
                    t.localPosition = b.baseP + (b.dpA * (1f - s) + b.dpB * s) * w;
                    b.lastP = t.localPosition;
                }
                b.written = true;
            }
        }

        /// <summary>Repõe a base nos objetos que ninguém voltou a escrever (troca de clipe ou componente desligado).</summary>
        void Restore()
        {
            foreach (var b in m_Bound)
            {
                if (!b.written || b.t == null) continue;
                if (b.rot && Same(b.t.localRotation, b.lastR)) b.t.localRotation = b.baseR;
                if (b.pos && Same(b.t.localPosition, b.lastP)) b.t.localPosition = b.baseP;
                b.written = false;
            }
        }

        void OnDisable() => Restore();
    }
}
