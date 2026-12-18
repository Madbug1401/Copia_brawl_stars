using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Primeira pessoa como na Riot: braços e mãos são a malha do próprio personagem (prefab &lt;id&gt;_fparms).
    /// As mãos da vista (estilizadas ou esculpidas) continuam a ser animadas pelo ViewModelRig/ElencoView
    /// (balanço, coice, recarga, lançamento, corda), mas ficam invisíveis e servem de alvo: o pulso do modelo vai
    /// por IK até à pega descrita em <see cref="GripInfo"/>, a mão roda para o referencial da pega e os dedos do
    /// modelo envolvem o cilindro (o indicador no gatilho ou no bocal, o polegar do outro lado).
    /// Sem mãos do modelo (Lupus, sem ossos dos dedos) só os antebraços seguem o pulso das mãos esculpidas.
    /// Só apresentação: não mexe em armas, alvos, rede nem regras.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed class ModelFirstPersonArms : MonoBehaviour
    {
        /// <summary>Quanto a manga entra por cima do pulso da mão esculpida (metros). Só sem mãos do modelo.</summary>
        public static float Overlap = 0.012f;
        /// <summary>Ângulo dos nós dos dedos à volta da pega (o mesmo das mãos estilizadas).</summary>
        public static float KnuckleAngle = 18f;
        /// <summary>Altura do nó do dedo médio no eixo da pega (espaço da mão estilizada).</summary>
        public static float MiddleHeight = 0.009f;
        /// <summary>Folga entre os dedos e a pega (metros).</summary>
        public static float Skin = 0.002f;
        /// <summary>Raio de um dedo em relação à distância entre os nós do indicador e do médio.</summary>
        public static float FingerRadius = 0.5f;
        /// <summary>Quanto o ombro pode avançar quando a mão fica fora de alcance (metros, fora do ecrã).</summary>
        public static float MaxReach = 0.3f;

        sealed class Side
        {
            public bool left;
            public Transform upper, lower, hand;
            public readonly Transform[][] fingers = new Transform[4][];
            public Transform[] thumb;
            public Vector3 distalDir;   // direção local da falange distal sem osso da ponta
            public readonly List<Transform> targets = new List<Transform>();
            public Vector3 park;        // pulso quando não há mão (espaço do balanço, abaixo do ecrã)
        }

        Animator m_Anim;
        Transform m_Sway;
        Side m_R, m_L;
        bool m_Hands;
        Renderer[] m_Renderers;
        Transform[] m_RestBones;
        Vector3[] m_RestPos;
        Quaternion[] m_RestRot;
        readonly List<Renderer> m_Hidden = new List<Renderer>();
        readonly Dictionary<Transform, GripInfo> m_Grips = new Dictionary<Transform, GripInfo>();

        /// <summary>Cotovelos de referência no espaço do mundo (atualizados pelo ViewModelRig em cada fotograma).</summary>
        [System.NonSerialized] public Vector3 elbowR, elbowL;
        /// <summary>Diagnóstico do último fotograma (direita, esquerda): erro do pulso (m) e desvio da mão (graus).</summary>
        [System.NonSerialized] public readonly float[] wristError = new float[2], handAngle = new float[2];
        /// <summary>Mãos do modelo (true) ou só antebraços até às mãos esculpidas (false).</summary>
        public bool ModelHands => m_Hands;

        // Compatibilidade: só antebraços até ao "Wrist" das mãos esculpidas.
        public void Setup(Animator anim, Transform handR, Transform handL)
        {
            Setup(anim, null, false);
            AddTarget(false, handR);
            AddTarget(true, handL);
        }

        public void Setup(Animator anim, Transform sway, bool modelHands)
        {
            m_Anim = anim;
            m_Sway = sway;
            m_R = Build(false);
            m_L = Build(true);
            m_Hands = modelHands && m_R.hand != null && m_R.fingers[1] != null && m_L.hand != null && m_L.fingers[1] != null;
            m_Renderers = GetComponentsInChildren<Renderer>(true);
            // pose de repouso guardada: cada fotograma começa dela (sem acumular IK nem rotações dos dedos)
            var bones = new List<Transform>();
            foreach (var s in new[] { m_R, m_L })
            {
                if (s.upper == null) continue;
                foreach (var t in s.upper.GetComponentsInChildren<Transform>(true)) bones.Add(t);
            }
            m_RestBones = bones.ToArray();
            m_RestPos = new Vector3[m_RestBones.Length];
            m_RestRot = new Quaternion[m_RestBones.Length];
            for (int i = 0; i < m_RestBones.Length; i++)
            {
                m_RestPos[i] = m_RestBones[i].localPosition;
                m_RestRot[i] = m_RestBones[i].localRotation;
            }
            // O Animator só serve para encontrar os ossos: a pose é toda daqui.
            anim.enabled = false;
        }

        /// <summary>Junta um alvo para a mão (o primeiro ativo ganha). Com mãos do modelo, esconde a malha do alvo.</summary>
        public void AddTarget(bool left, Transform target)
        {
            if (target == null) return;
            var s = left ? m_L : m_R;
            if (!s.targets.Contains(target)) s.targets.Add(target);
            var g = target.GetComponent<GripInfo>();
            if (g != null) m_Grips[target] = g;
            if (m_Hands) Hide(target);
        }

        /// <summary>Esconde as malhas de uma mão da vista (continua a ser animada como alvo).</summary>
        public void Hide(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                if (r != null && !m_Hidden.Contains(r)) { m_Hidden.Add(r); r.enabled = false; }
        }

        Transform Bone(HumanBodyBones b, string name)
        {
            var t = m_Anim.GetBoneTransform(b);
            if (t != null) return t;
            foreach (var c in m_Anim.GetComponentsInChildren<Transform>(true))
                if (c.name.EndsWith(name)) return c;
            return null;
        }

        Side Build(bool left)
        {
            string p = left ? "Left" : "Right";
            var s = new Side { left = left };
            s.upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, p + "Arm");
            s.lower = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, p + "ForeArm");
            s.hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, p + "Hand");
            s.park = new Vector3(left ? -.32f : .32f, -.95f, .05f);
            HumanBodyBones first = left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal;
            string[] names = { "Index", "Middle", "Ring", "Pinky" };
            for (int f = 0; f < 4; f++)
            {
                var chain = new Transform[4];
                for (int j = 0; j < 3; j++)
                    chain[j] = Bone(first + f * 3 + j, p + "Hand" + names[f] + (j + 1));
                if (chain[0] == null || chain[1] == null || chain[2] == null) { s.fingers[f] = null; continue; }
                chain[3] = chain[2].childCount > 0 ? chain[2].GetChild(0) : null;
                s.fingers[f] = chain;
            }
            if (s.fingers[3] == null) s.fingers[3] = s.fingers[2];
            var th = new Transform[4];
            HumanBodyBones thumb = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
            for (int j = 0; j < 3; j++) th[j] = Bone(thumb + j, p + "HandThumb" + (j + 1));
            if (th[2] != null) th[3] = th[2].childCount > 0 ? th[2].GetChild(0) : null;
            s.thumb = th[0] != null && th[1] != null && th[2] != null ? th : null;
            return s;
        }

        void LateUpdate()
        {
            if (m_Anim == null) return;
            for (int i = 0; i < m_RestBones.Length; i++)
                if (m_RestBones[i] != null) m_RestBones[i].SetLocalPositionAndRotation(m_RestPos[i], m_RestRot[i]);
            bool r = PoseSide(m_R, elbowR);
            bool l = PoseSide(m_L, elbowL);
            bool show = r || l;
            if (m_Renderers != null)
                foreach (var x in m_Renderers) if (x != null && x.enabled != show) x.enabled = show;
            for (int i = 0; i < m_Hidden.Count; i++) if (m_Hidden[i] != null && m_Hidden[i].enabled) m_Hidden[i].enabled = false;
        }

        Transform Active(Side s)
        {
            foreach (var t in s.targets) if (t != null && t.gameObject.activeInHierarchy) return t;
            return null;
        }

        bool PoseSide(Side s, Vector3 pole)
        {
            if (s.upper == null || s.lower == null || s.hand == null) return false;
            var t = Active(s);
            if (t == null)
            {
                // sem mão (morte, faca do arco): o braço sai pelo fundo do ecrã
                if (m_Sway != null) Solve(s, m_Sway.TransformPoint(s.park), pole);
                return false;
            }
            if (!m_Hands || !m_Grips.TryGetValue(t, out var g) || g == null)
            {
                var wrist = t.Find("Wrist") ?? t;
                var target = wrist.position;
                var back = pole - target;
                if (back.sqrMagnitude > 1e-6f) target += back.normalized * Overlap;
                Solve(s, target, pole);
                return true;
            }

            // ---- referencial da pega (espaço local do alvo: eixo +Y na origem, nós a KnuckleAngle)
            float k = Mathf.Abs(t.lossyScale.y);
            if (k < 1e-5f) k = 1f;
            float ka = KnuckleAngle * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(ka), 0f, Mathf.Sin(ka));
            var F = t.TransformDirection(new Vector3(-Mathf.Sin(ka), 0f, Mathf.Cos(ka))).normalized;
            var P = t.TransformDirection(-radial).normalized;
            var index = s.fingers[0] != null ? s.fingers[0][0] : null;
            var middle = s.fingers[1][0];
            if (index == null) index = middle;
            float a = (middle.position - s.hand.position).magnitude;
            float fr = Mathf.Max(0.004f, (index.position - middle.position).magnitude * FingerRadius);
            float r = g.radius;
            float rf = r + (fr + Skin) / k;   // raio da linha média dos dedos (espaço do alvo)
            var knuckle = t.TransformPoint(radial * rf + new Vector3(0f, MiddleHeight, 0f));
            var wristGoal = knuckle - F * a;
            Solve(s, wristGoal, pole);
            Orient(s, F, P);
            int side = s.left ? 1 : 0;
            wristError[side] = (s.hand.position - wristGoal).magnitude;
            handAngle[side] = Vector3.Angle(middle.position - s.hand.position, F);

            float open = g.morph != null && g.morph.sharedMesh != null && g.morph.sharedMesh.blendShapeCount > 0
                ? Mathf.Clamp01(g.morph.GetBlendShapeWeight(0) / 100f) : 0f;
            for (int f = 0; f < 4; f++) Finger(s, f, t, g, rf, k, open);
            Thumb(s, t, g, rf, k, open);
            return true;
        }

        // Cadeia de dois ossos resolvida depois do viewmodel (sem atraso de um fotograma).
        void Solve(Side s, Vector3 target, Vector3 pole)
        {
            Transform a = s.upper, b = s.lower, c = s.hand;
            Vector3 ab = b.position - a.position;
            float upper = ab.magnitude, lower = (c.position - b.position).magnitude;
            if (upper < 1e-4f || lower < 1e-4f) return;
            var offset = target - a.position;
            float reach = (upper + lower) * 0.998f;
            if (offset.magnitude > reach)
            {
                // fora de alcance: o ombro (fora do ecrã) avança para a mão não largar a pega
                a.position += offset.normalized * Mathf.Min(MaxReach, offset.magnitude - reach);
                ab = b.position - a.position;
                offset = target - a.position;
            }
            float length = Mathf.Clamp(offset.magnitude, Mathf.Abs(upper - lower) + 1e-4f, upper + lower - 1e-4f);
            var dir = offset.normalized;
            var bend = Vector3.ProjectOnPlane(pole - a.position, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            float x = (length * length + upper * upper - lower * lower) / (2f * length);
            float y = Mathf.Sqrt(Mathf.Max(0f, upper * upper - x * x));
            a.rotation = Quaternion.FromToRotation(ab, dir * x + bend * y) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, target - b.position) * b.rotation;
        }

        // Roda a mão para o referencial pedido: F do pulso para os nós, P para fora da palma (para a pega).
        static void Orient(Side s, Vector3 F, Vector3 P)
        {
            var index = s.fingers[0] != null ? s.fingers[0][0] : s.fingers[1][0];
            var middle = s.fingers[1][0];
            var little = s.fingers[3] != null ? s.fingers[3][0] : s.fingers[2][0];
            var fa = middle.position - s.hand.position;
            var across = index.position - little.position;
            var pa = s.left ? Vector3.Cross(across, fa) : Vector3.Cross(fa, across);
            if (fa.sqrMagnitude < 1e-10f || pa.sqrMagnitude < 1e-10f) return;
            var now = Quaternion.LookRotation(fa.normalized, Vector3.ProjectOnPlane(pa, fa).normalized);
            var want = Quaternion.LookRotation(F, Vector3.ProjectOnPlane(P, F).normalized);
            s.hand.rotation = want * Quaternion.Inverse(now) * s.hand.rotation;
        }

        static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));
        static Vector3 Point(float deg, float y, float rad) => Dir(deg) * rad + new Vector3(0f, y, 0f);

        // Aponta a falange j para o ponto q (mundo); open=1 deixa a pose de repouso (dedos esticados).
        static void Aim(Transform[] chain, int j, Vector3 q, float open, Vector3 distalDir)
        {
            var b = chain[j];
            if (b == null) return;
            var next = j < 2 ? chain[j + 1] : chain[3];
            var cur = next != null ? next.position - b.position : b.TransformDirection(distalDir);
            var want = q - b.position;
            if (cur.sqrMagnitude < 1e-12f || want.sqrMagnitude < 1e-12f) return;
            var full = Quaternion.FromToRotation(cur, want) * b.rotation;
            b.rotation = open > 0f ? Quaternion.Slerp(full, b.rotation, open) : full;
        }

        static float Len(Transform[] chain, int j)
        {
            var b = chain[j];
            var next = j < 2 ? chain[j + 1] : chain[3];
            if (b == null) return 0f;
            if (next != null) return (next.position - b.position).magnitude;
            return (chain[1].position - chain[0].position).magnitude * 0.6f;
        }

        void Finger(Side s, int f, Transform t, GripInfo g, float rf, float k, float open)
        {
            var ch = s.fingers[f];
            if (ch == null || (f == 3 && ch == s.fingers[2])) return;
            var distalDir = ch[3] == null ? ch[2].InverseTransformDirection(ch[2].position - ch[1].position) : Vector3.forward;
            if (f == 0 && g.pose == HandPose.Pistol)
            {
                // indicador ao longo da arma, a dobrar para o gatilho (mesmo traçado da mão estilizada)
                var d = new[] { new Vector3(-0.004f, 0.03f, 0.03f), new Vector3(-0.012f, 0.008f, 0.016f), new Vector3(-0.01f, -0.006f, 0.005f) };
                for (int j = 0; j < 3; j++)
                {
                    var from = ch[j].position;
                    Aim(ch, j, from + t.TransformDirection(d[j]).normalized * Mathf.Max(0.01f, Len(ch, j)), open, distalDir);
                }
                return;
            }
            if (f == 0 && g.pose == HandPose.Can && g.hasTip)
            {
                // sobe por trás da lata, a falange do meio tapa o furo do bocal e a ponta carrega em cima
                var kl = t.InverseTransformPoint(ch[0].position);
                var kh = new Vector3(kl.x, 0f, kl.z).normalized;
                var th = new Vector3(g.indexTip.x, 0f, g.indexTip.z).normalized;
                var mid = (kh + th).normalized;
                float frl = (rf - g.radius);
                var q = new[]
                {
                    t.TransformPoint(mid * (g.radius * 0.75f + frl + 0.004f) + new Vector3(0f, g.canTop - 0.006f, 0f)),
                    t.TransformPoint(g.indexTip),
                    t.TransformPoint(-th * 0.006f + new Vector3(0f, g.valveTop + frl * 0.55f, 0f)),
                };
                for (int j = 0; j < 3; j++) Aim(ch, j, q[j], open, distalDir);
                return;
            }
            // dedo a envolver o cilindro: cada falange avança no círculo o seu comprimento
            var K = t.InverseTransformPoint(ch[0].position);
            float phi = Mathf.Atan2(K.z, K.x) * Mathf.Rad2Deg;
            float y = K.y;
            float maxSweep = g.pose == HandPose.Support ? 150f : 205f;
            float l0 = Len(ch, 0) / k, l1 = Len(ch, 1) / k, l2 = Len(ch, 2) / k;
            float total = l0 + l1 + l2;
            if (total < 1e-5f) return;
            float k01 = Mathf.Clamp01(Mathf.Max(0f, maxSweep - phi) * Mathf.Deg2Rad * rf / total);
            float ang = phi;
            float[] l = { l0, l1, l2 };
            for (int j = 0; j < 3; j++)
            {
                ang += l[j] * k01 / rf * Mathf.Rad2Deg;
                Aim(ch, j, t.TransformPoint(Point(ang, y - 0.002f * (j + 1), rf)), open, distalDir);
            }
        }

        void Thumb(Side s, Transform t, GripInfo g, float rf, float k, float open)
        {
            var th = s.thumb;
            if (th == null) return;
            float r = g.radius;
            float rt = r + (rf - r) * 1.05f + 0.002f / k;
            Vector3[] q;
            switch (g.pose)
            {
                case HandPose.Pistol:
                    // à volta das costas do punho, do lado oposto aos dedos
                    q = new[] { Point(-80f, 0.012f, rt), Point(-135f, 0.02f, rt), Point(-185f, 0.024f, rt) };
                    break;
                case HandPose.Support:
                    // deitado ao longo do cano, do lado de dentro
                    q = new[] { Point(-45f, 0.045f, rt), Point(-52f, 0.075f, rt), Point(-60f, 0.102f, rt) };
                    break;
                default:
                {
                    // punho fechado: o polegar dá a volta por cima dos dedos
                    float ty = -g.thumbDrop, ang = -35f;
                    var t1 = Point(ang -= 0.03f / rt * Mathf.Rad2Deg * 0.8f, 0.036f + ty, rt);
                    var t2 = Point(ang -= 0.025f / rt * Mathf.Rad2Deg, 0.039f + ty, rt);
                    var t3 = Point(ang -= 0.02f / rt * Mathf.Rad2Deg, 0.037f + ty, rt);
                    q = new[] { t1, t2, t3 };
                    break;
                }
            }
            var distalDir = th[3] == null ? th[2].InverseTransformDirection(th[2].position - th[1].position) : Vector3.forward;
            for (int j = 0; j < 3; j++) Aim(th, j, t.TransformPoint(q[j]), open, distalDir);
        }
    }

    /// <summary>Afinação por personagem dos braços do modelo na 1.ª pessoa (escala e ombros, no espaço do balanço).</summary>
    public static class FpHands
    {
        public sealed class Tune
        {
            public bool hands;
            /// <summary>Só antebraços: tira também os pedaços da mão do modelo (pesos refeitos antes do corte).</summary>
            public bool clean;
            public float scale = 1f;
            public Vector3 shoulders = new Vector3(0f, -0.40f, 0.16f);
            public bool hasElbows;
            public Vector3 elbowR, elbowL;
        }

        static readonly Dictionary<string, Tune> s_Tunes = new Dictionary<string, Tune>
        {
            { "sniper", new Tune { hands = true, scale = 1f, shoulders = new Vector3(0f, -0.42f, 0.10f) } },
            { "sprayer", new Tune { hands = true, scale = 0.75f, shoulders = new Vector3(0f, -0.62f, 0.02f) } },
            { "trapper", new Tune { hands = false, clean = true, scale = 0.84f, shoulders = new Vector3(0f, -0.50f, 0.12f) } },
            { "gunslinger", new Tune { hands = false, scale = 0.78f, shoulders = new Vector3(0f, -0.50f, 0.12f) } },
            { "artillery", new Tune { hands = false, scale = 1f, shoulders = new Vector3(0f, -0.40f, 0.16f) } },
        };

        public static Tune For(string id)
        {
            if (id != null && s_Tunes.TryGetValue(id, out var t)) return t;
            return new Tune();
        }

        static Vector3 V3(string s)
        {
            var p = s.Split(',');
            return new Vector3(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Afinação em texto (ensaios no Editor): linhas "id.campo=valor" (scale, shoulders, elbowR, elbowL, hands)
        /// ou "global.campo=valor" (knuckle, middle, skin, finger, reach).
        /// </summary>
        public static void Apply(string text)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('='), dot = line.IndexOf('.');
                if (eq < 0 || dot < 0 || dot > eq) continue;
                string id = line.Substring(0, dot), key = line.Substring(dot + 1, eq - dot - 1).Trim(), val = line.Substring(eq + 1).Trim();
                try
                {
                    if (id == "global")
                    {
                        float v = float.Parse(val, ci);
                        switch (key)
                        {
                            case "knuckle": ModelFirstPersonArms.KnuckleAngle = v; break;
                            case "middle": ModelFirstPersonArms.MiddleHeight = v; break;
                            case "skin": ModelFirstPersonArms.Skin = v; break;
                            case "finger": ModelFirstPersonArms.FingerRadius = v; break;
                            case "reach": ModelFirstPersonArms.MaxReach = v; break;
                            case "canyaw": ViewModelRig.CanHandYaw = v; break;
                            case "canlift": ViewModelRig.CanHandLift = v; break;
                        }
                        continue;
                    }
                    if (!s_Tunes.TryGetValue(id, out var t)) s_Tunes[id] = t = new Tune();
                    switch (key)
                    {
                        case "hands": t.hands = val == "1" || val == "true"; break;
                        case "clean": t.clean = val == "1" || val == "true"; break;
                        case "scale": t.scale = float.Parse(val, ci); break;
                        case "shoulders": t.shoulders = V3(val); break;
                        case "elbowR": t.elbowR = V3(val); t.hasElbows = true; break;
                        case "elbowL": t.elbowL = V3(val); t.hasElbows = true; break;
                    }
                }
                catch (System.FormatException) { Debug.LogWarning("FpHands: linha inválida " + line); }
            }
        }
    }
}
