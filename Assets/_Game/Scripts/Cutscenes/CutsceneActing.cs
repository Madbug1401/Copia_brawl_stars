using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FPSLAN
{
    /// <summary>
    /// Camada de atuação por cima do Animator (corre em LateUpdate): gestos de cabeça, tronco e braços
    /// definidos no espaço do personagem (direita / cima / frente), independente da orientação dos ossos do rig.
    /// Ângulos em graus: Right+ = inclina para a frente/baixo, Up+ = vira para a direita, Forward+ = inclina para a direita.
    /// </summary>
    public class CutsceneActing : MonoBehaviour
    {
        public enum Axis { Right, Up, Forward }

        public class Gesture
        {
            public HumanBodyBones bone;
            public Axis axis;
            public float t0, t1, fade = 0.5f;
            public float angle;          // valor base
            public float osc, freq = 2f; // oscilação somada (seno)
        }

        public List<Gesture> gestures = new List<Gesture>();
        public float breath = 1f;        // amplitude da respiração
        Animator m_Anim;
        Transform m_Root;

        public static CutsceneActing Attach(Transform actorRoot)
        {
            var a = actorRoot.gameObject.AddComponent<CutsceneActing>();
            a.m_Anim = actorRoot.GetComponentInChildren<Animator>();
            a.m_Root = actorRoot;
            return a;
        }

        public CutsceneActing Add(HumanBodyBones bone, Axis axis, float t0, float t1, float angle, float osc = 0f, float freq = 2f, float fade = 0.5f)
        {
            gestures.Add(new Gesture { bone = bone, axis = axis, t0 = t0, t1 = t1, angle = angle, osc = osc, freq = freq, fade = fade });
            return this;
        }

        // ------------------------------------------------------------ clips autorados no Blender (Resources/Cutscenes/Anims)
        public class ClipCue { public string name; public float t0, t1, fade = 0.6f, offset; public AnimationClipPlayable playable; public float len = 1f; }
        public List<ClipCue> clips = new List<ClipCue>();
        /// <summary>Clip (só braços) misturado por cima da caminhada do jogo, sincronizado com o passo; fase 0..1.</summary>
        public string walkArmsClip; public float walkArmsPhase;
        /// <summary>Velocidade da animação do controlador enquanto caminha.</summary>
        public float walkAnimSpeed = 1f;
        AnimationLayerMixerPlayable m_Layers; AnimationClipPlayable m_Arms; float m_ArmsLen = 1f, m_ArmsW, m_Speed; Vector3 m_LastPos; bool m_HasLast;
        PlayableGraph m_Graph; AnimationMixerPlayable m_Mix; AnimatorControllerPlayable m_Ctrl; bool m_HasCtrl, m_Init;

        /// <summary>Toca o clip (humanoide) entre t0 e t1 por cima do controlador, com crossfade. name = ficheiro em Resources/Cutscenes/Anims.</summary>
        public CutsceneActing Clip(string name, float t0, float t1, float fade = 0.6f, float offset = 0f)
        {
            clips.Add(new ClipCue { name = name, t0 = t0, t1 = t1, fade = fade, offset = offset });
            return this;
        }

        void InitGraph()
        {
            m_Init = true;
            if (clips.Count == 0 || m_Anim == null || !m_Anim.isHuman) return;
            m_Graph = PlayableGraph.Create("CutsceneActing"); m_Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            m_Mix = AnimationMixerPlayable.Create(m_Graph, 1 + clips.Count);
            var rc = m_Anim.runtimeAnimatorController;
            if (rc != null) { m_Ctrl = AnimatorControllerPlayable.Create(m_Graph, rc); m_Graph.Connect(m_Ctrl, 0, m_Mix, 0); m_HasCtrl = true; m_Mix.SetInputWeight(0, 1f); }
            for (int i = 0; i < clips.Count; i++)
            {
                AnimationClip ac = null;
                foreach (var c in Resources.LoadAll<AnimationClip>("Cutscenes/Anims/" + clips[i].name)) if (!c.name.StartsWith("__preview")) { ac = c; break; }
                if (ac == null) { Debug.LogWarning("[CutsceneActing] clip em falta: " + clips[i].name); continue; }
                var cp = AnimationClipPlayable.Create(m_Graph, ac); cp.SetSpeed(0.0); cp.SetApplyFootIK(false);
                m_Graph.Connect(cp, 0, m_Mix, 1 + i); m_Mix.SetInputWeight(1 + i, 0f);
                clips[i].playable = cp; clips[i].len = Mathf.Max(0.1f, ac.length);
            }
            m_Layers = AnimationLayerMixerPlayable.Create(m_Graph, 2);
            m_Graph.Connect(m_Mix, 0, m_Layers, 0); m_Layers.SetInputWeight(0, 1f);
            if (!string.IsNullOrEmpty(walkArmsClip))
            {
                AnimationClip wc = null;
                foreach (var c in Resources.LoadAll<AnimationClip>("Cutscenes/Anims/" + walkArmsClip)) if (!c.name.StartsWith("__preview")) { wc = c; break; }
                if (wc != null)
                {
                    m_Arms = AnimationClipPlayable.Create(m_Graph, wc); m_Arms.SetSpeed(0.0); m_Arms.SetApplyFootIK(false); m_ArmsLen = Mathf.Max(0.1f, wc.length);
                    m_Graph.Connect(m_Arms, 0, m_Layers, 1); m_Layers.SetInputWeight(1, 0f);
                    var mask = new AvatarMask();
                    for (int bp = 0; bp < (int)AvatarMaskBodyPart.LastBodyPart; bp++)
                    {
                        var part = (AvatarMaskBodyPart)bp;
                        mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
                    }
                    m_Layers.SetLayerMaskFromAvatarMask(1, mask);
                }
            }
            var o = AnimationPlayableOutput.Create(m_Graph, "acting", m_Anim); o.SetSourcePlayable(m_Layers);
            m_Graph.Play();
        }

        void Update()
        {
            var dir = CutsceneDirector.Current;
            if (dir == null) return;
            if (!m_Init) InitGraph();
            if (!m_Graph.IsValid()) return;
            float t = dir.T, sum = 0f;
            var ws = new float[clips.Count];
            for (int i = 0; i < clips.Count; i++)
            {
                var c = clips[i]; if (!c.playable.IsValid()) continue;
                float w = t < c.t0 || t > c.t1 ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - c.t0) / c.fade)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c.t1 - t) / c.fade));
                ws[i] = w; sum += w;
                if (w > 0f) c.playable.SetTime(Mathf.Repeat(t - c.t0 + c.offset, c.len));
            }
            float norm = sum > 1f ? 1f / sum : 1f;
            for (int i = 0; i < clips.Count; i++) if (clips[i].playable.IsValid()) m_Mix.SetInputWeight(1 + i, ws[i] * norm);
            // caminhada: velocidade real do ator → passo mais calmo e braços a balançar
            float dtA = Time.deltaTime; var rp = m_Root.position;
            if (m_HasLast && dtA > 0f) { var dv = rp - m_LastPos; dv.y = 0f; float sp = dv.magnitude / dtA; if (sp < 8f) m_Speed = Mathf.Lerp(m_Speed, sp, 1f - Mathf.Exp(-dtA * 12f)); }
            m_LastPos = rp; m_HasLast = true;
            bool moving = m_Speed > 0.35f;
            if (m_HasCtrl) m_Ctrl.SetSpeed(moving ? walkAnimSpeed : 1f);
            if (m_Arms.IsValid())
            {
                m_ArmsW = Mathf.MoveTowards(m_ArmsW, moving ? Mathf.Clamp01(1f - sum * norm) : 0f, dtA * 4f);
                m_Layers.SetInputWeight(1, m_ArmsW);
                float nt = m_HasCtrl ? m_Ctrl.GetCurrentAnimatorStateInfo(0).normalizedTime : Time.time;
                m_Arms.SetTime(Mathf.Repeat(nt + walkArmsPhase, 1f) * m_ArmsLen);
            }
            if (m_HasCtrl)
            {
                m_Mix.SetInputWeight(0, Mathf.Clamp01(1f - sum * norm));
                if (m_Anim.parameterCount > 0)
                    foreach (var p in m_Anim.parameters)
                    {
                        if (p.type == AnimatorControllerParameterType.Float) m_Ctrl.SetFloat(p.nameHash, m_Anim.GetFloat(p.nameHash));
                        else if (p.type == AnimatorControllerParameterType.Bool) m_Ctrl.SetBool(p.nameHash, m_Anim.GetBool(p.nameHash));
                    }
            }
        }

        void OnDestroy() { if (m_Graph.IsValid()) m_Graph.Destroy(); }

        void LateUpdate()
        {
            var dir = CutsceneDirector.Current;
            if (dir == null || m_Anim == null || !m_Anim.isHuman) return;
            float t = dir.T;

            // respiração: o tronco sobe e desce ligeiramente
            if (breath > 0f)
            {
                var chest = m_Anim.GetBoneTransform(HumanBodyBones.Chest) ?? m_Anim.GetBoneTransform(HumanBodyBones.Spine);
                if (chest != null) chest.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.9f) * 1.1f * breath, m_Root.right) * chest.rotation;
            }

            for (int i = 0; i < gestures.Count; i++)
            {
                var g = gestures[i];
                if (t < g.t0 || t > g.t1) continue;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - g.t0) / g.fade)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((g.t1 - t) / g.fade));
                var b = m_Anim.GetBoneTransform(g.bone);
                if (b == null) continue;
                Vector3 axis = g.axis == Axis.Right ? m_Root.right : g.axis == Axis.Up ? m_Root.up : m_Root.forward;
                float ang = (g.angle + Mathf.Sin((t - g.t0) * g.freq * Mathf.PI * 2f) * g.osc) * w;
                b.rotation = Quaternion.AngleAxis(ang, axis) * b.rotation;
            }
        }
    }
}
