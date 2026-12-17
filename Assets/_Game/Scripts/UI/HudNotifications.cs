using UnityEngine;

namespace FPSLAN
{
    /// <summary>Importância de uma notificação do HUD: as maiores passam à frente das menores.</summary>
    public enum HudNoticePriority : byte { Low = 0, Normal = 1, High = 2, Critical = 3 }

    /// <summary>Ícone opcional à esquerda do texto da notificação.</summary>
    public enum HudNoticeIcon : byte { None = 0, Gem, Elimination, Eliminated, Round, Super, Shield, Warning }

    /// <summary>
    /// Fila de notificações do HUD (lógica pura, testável em EditMode). Mostra uma mensagem de cada vez,
    /// por ordem de prioridade (e de chegada entre iguais). Mensagens com a mesma chave juntam-se:
    /// com formato de contagem passam a «+3 gemas», sem formato a mais recente substitui o texto.
    /// Usa um array fixo: não cria objetos por mensagem (só a string do texto quando ele muda).
    /// </summary>
    public sealed class HudNoticeQueue
    {
        public const int Capacity = 8;
        public const float FadeIn = 0.2f;
        public const float FadeOut = 0.2f;
        public const float MinShow = 0.35f;      // tempo mínimo visível antes de ceder o lugar a uma mais importante
        public const float BacklogHold = 0.9f;   // com mensagens à espera, a atual encurta para isto

        public struct Notice
        {
            public string key, text, singular, plural;
            public int count;
            public Color color;
            public HudNoticePriority priority;
            public HudNoticeIcon icon;
            public float hold;
            public float queuedAt;
            public int order;
        }

        readonly Notice[] m_Queue = new Notice[Capacity];
        int m_Count;
        int m_Order;
        Notice m_Current;
        bool m_HasCurrent;
        float m_ShownAt, m_FadeAt;

        public int QueuedCount => m_Count;
        public bool HasCurrent => m_HasCurrent;
        public Notice Current => m_Current;

        public static float DefaultHold(HudNoticePriority p) => p >= HudNoticePriority.High ? 2f : p == HudNoticePriority.Normal ? 1.7f : 1.5f;

        /// <summary>Mensagem simples. Igual (mesma chave/texto) à que está visível ou à espera: renova-a em vez de repetir.</summary>
        public void Push(float now, string text, Color color, HudNoticePriority priority = HudNoticePriority.Normal,
            HudNoticeIcon icon = HudNoticeIcon.None, string key = null, float hold = -1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            Enqueue(now, new Notice
            {
                key = string.IsNullOrEmpty(key) ? text : key, text = text, count = 1, color = color,
                priority = priority, icon = icon, hold = hold > 0f ? hold : DefaultHold(priority),
            });
        }

        /// <summary>Mensagem com contagem («+{0} gema» / «+{0} gemas»): seguidas com a mesma chave somam-se.</summary>
        public void PushCount(float now, string key, string singular, string plural, int add, Color color,
            HudNoticePriority priority = HudNoticePriority.Low, HudNoticeIcon icon = HudNoticeIcon.None, float hold = -1f)
        {
            if (string.IsNullOrEmpty(key) || add <= 0) return;
            var n = new Notice
            {
                key = key, singular = singular, plural = plural, count = add, color = color,
                priority = priority, icon = icon, hold = hold > 0f ? hold : DefaultHold(priority),
            };
            n.text = Format(n);
            Enqueue(now, n);
        }

        static string Format(Notice n)
        {
            string f = n.count == 1 || string.IsNullOrEmpty(n.plural) ? n.singular : n.plural;
            return string.IsNullOrEmpty(f) ? n.text : string.Format(f, n.count);
        }

        static void Merge(ref Notice into, Notice from)
        {
            if (!string.IsNullOrEmpty(into.singular) && !string.IsNullOrEmpty(from.singular))
            {
                into.count += from.count;
                into.text = Format(into);
            }
            else into.text = from.text;
            into.color = from.color;
            into.icon = from.icon;
            if (from.priority > into.priority) into.priority = from.priority;
            into.hold = Mathf.Max(into.hold, from.hold);
        }

        void Enqueue(float now, Notice n)
        {
            // 1) Junta-se à que está visível (se ainda não começou a desaparecer)
            if (m_HasCurrent && m_Current.key == n.key && now < m_FadeAt)
            {
                Merge(ref m_Current, n);
                m_FadeAt = Mathf.Max(m_FadeAt, now + n.hold);
                return;
            }
            // 2) ...ou a uma igual que está à espera
            for (int i = 0; i < m_Count; i++)
                if (m_Queue[i].key == n.key)
                {
                    Merge(ref m_Queue[i], n);
                    return;
                }

            n.queuedAt = now;
            n.order = ++m_Order;
            if (m_Count == Capacity)
            {
                // Fila cheia: sai a menos importante e mais antiga, se a nova não for ainda menos importante
                int worst = 0;
                for (int i = 1; i < m_Count; i++)
                    if (m_Queue[i].priority < m_Queue[worst].priority ||
                        (m_Queue[i].priority == m_Queue[worst].priority && m_Queue[i].order < m_Queue[worst].order)) worst = i;
                if (n.priority < m_Queue[worst].priority) return;
                m_Queue[worst] = n;
            }
            else m_Queue[m_Count++] = n;

            // Uma mais importante não espera pelo fim da atual
            if (m_HasCurrent && n.priority > m_Current.priority)
                m_FadeAt = Mathf.Min(m_FadeAt, Mathf.Max(now, m_ShownAt + MinShow));
        }

        /// <summary>Avança o tempo: termina a atual, descarta as velhas sem importância e mostra a próxima.</summary>
        public void Tick(float now)
        {
            // Mensagens pequenas que esperaram demasiado já não interessam
            for (int i = m_Count - 1; i >= 0; i--)
            {
                float maxWait = m_Queue[i].priority == HudNoticePriority.Low ? 2.5f : m_Queue[i].priority == HudNoticePriority.Normal ? 5f : 12f;
                if (now - m_Queue[i].queuedAt > maxWait) RemoveAt(i);
            }

            if (m_HasCurrent)
            {
                if (m_Count > 0) m_FadeAt = Mathf.Min(m_FadeAt, Mathf.Max(now, m_ShownAt + FadeIn + BacklogHold));
                if (now < m_FadeAt + FadeOut) return;
                m_HasCurrent = false;
            }
            if (m_Count == 0) return;

            int best = 0;
            for (int i = 1; i < m_Count; i++)
                if (m_Queue[i].priority > m_Queue[best].priority ||
                    (m_Queue[i].priority == m_Queue[best].priority && m_Queue[i].order < m_Queue[best].order)) best = i;
            m_Current = m_Queue[best];
            RemoveAt(best);
            m_HasCurrent = true;
            m_ShownAt = now;
            m_FadeAt = now + FadeIn + m_Current.hold;
        }

        void RemoveAt(int index)
        {
            for (int i = index; i < m_Count - 1; i++) m_Queue[i] = m_Queue[i + 1];
            m_Count--;
            m_Queue[m_Count] = default;
        }

        /// <summary>Opacidade (0–1) da mensagem visível; 'slide' vai de 1 (a entrar/sair) a 0 (no sítio).</summary>
        public bool TryGetVisible(float now, out Notice notice, out float alpha, out float slide)
        {
            notice = m_Current;
            alpha = 0f;
            slide = 1f;
            if (!m_HasCurrent) return false;
            float fadeIn = Mathf.Clamp01((now - m_ShownAt) / FadeIn);
            float fadeOut = Mathf.Clamp01((now - m_FadeAt) / FadeOut);
            alpha = Mathf.Min(fadeIn, 1f - fadeOut);
            float t = 1f - alpha;
            slide = t * t;   // ease-out: chega depressa e assenta suave
            return alpha > 0f;
        }

        public void Clear()
        {
            for (int i = 0; i < m_Count; i++) m_Queue[i] = default;
            m_Count = 0;
            m_HasCurrent = false;
            m_Current = default;
        }
    }
}
