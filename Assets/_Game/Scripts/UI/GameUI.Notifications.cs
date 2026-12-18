using Unity.Collections;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Notificações do HUD durante a partida: um só sítio (topo ao centro, por baixo do placar), uma mensagem
    /// de cada vez, entrada/saída de ~0,2 s, fila com prioridades e junção de repetidas (ver HudNoticeQueue).
    /// Desenho em IMGUI como o resto do HUD, sem criar objetos por mensagem.
    /// </summary>
    public partial class GameUI
    {
        static readonly HudNoticeQueue s_Notices = new HudNoticeQueue();
        GUIStyle m_NoticeStyle;
        float m_NoticeStyleScale = -1f;
        static readonly GUIContent s_NoticeMeasure = new GUIContent();
        readonly Texture2D[] m_NoticeIcons = new Texture2D[3];

        /// <summary>Cores das notificações (paleta do HUD).</summary>
        public static readonly Color NoticeGood = new Color(0.55f, 1f, 0.6f);
        public static readonly Color NoticeBad = new Color(1f, 0.45f, 0.38f);
        public static readonly Color NoticeGem = new Color(0.82f, 0.6f, 1f);
        public static readonly Color NoticeSuper = new Color(1f, 0.8f, 0.2f);
        public static readonly Color NoticeInfo = new Color(0.8f, 0.92f, 1f);

        /// <summary>Mostra uma notificação no HUD. Iguais seguidas não se repetem; as mais importantes passam à frente.</summary>
        public static void Notify(string text, Color color, HudNoticePriority priority = HudNoticePriority.Normal,
            HudNoticeIcon icon = HudNoticeIcon.None, string key = null)
            => s_Notices.Push(Time.unscaledTime, text, color, priority, icon, key);

        /// <summary>Notificação com contagem que se junta (ex.: NotifyCount("gems", "+{0} GEMA", "+{0} GEMAS", 1, ...)).</summary>
        public static void NotifyCount(string key, string singular, string plural, int add, Color color,
            HudNoticePriority priority = HudNoticePriority.Low, HudNoticeIcon icon = HudNoticeIcon.None)
            => s_Notices.PushCount(Time.unscaledTime, key, singular, plural, add, color, priority, icon);

        public static void ClearNotifications() => s_Notices.Clear();

        /// <summary>Topo das notificações: abaixo do placar e dos painéis de objetivo, longe da mira.</summary>
        public static float NoticeTop(float s) => 244 * s;

        // ---------------- avisos que o próprio HUD deteta (sem RPC novo): ronda ganha/perdida no Knockout
        FixedString64Bytes m_NoticeMatch;
        bool m_NoticeMatchKnown;
        int m_NoticeBlue = -1, m_NoticeRed = -1;

        void WatchMatchNotices(MatchManager match, PlayerNetwork me)
        {
            var id = match.MatchId.Value;   // sem ToString(): nada é alocado por frame
            int blue = match.BlueScore.Value, red = match.RedScore.Value;
            if (!m_NoticeMatchKnown || !id.Equals(m_NoticeMatch))
            {
                m_NoticeMatchKnown = true;
                m_NoticeMatch = id;
                m_NoticeBlue = blue;
                m_NoticeRed = red;
                return;
            }
            bool knockout = match.Mode.Value == GameMode.Knockout && match.Phase.Value == MatchPhase.Playing;
            if (knockout && me != null && me.TeamId.Value >= 0 && (blue > m_NoticeBlue || red > m_NoticeRed))
            {
                int winner = blue > m_NoticeBlue ? 0 : 1;
                bool won = winner == me.TeamId.Value;
                Notify(won ? "RONDA GANHA!" : "RONDA PERDIDA", won ? NoticeGood : NoticeBad, HudNoticePriority.Critical,
                    won ? HudNoticeIcon.Round : HudNoticeIcon.Eliminated, "knockout.round");
            }
            m_NoticeBlue = blue;
            m_NoticeRed = red;
        }

        void TickNotifications()
        {
            if (!m_InGame) { if (s_Notices.HasCurrent || s_Notices.QueuedCount > 0) s_Notices.Clear(); return; }
            s_Notices.Tick(Time.unscaledTime);
        }

        void DrawNotifications()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!s_Notices.TryGetVisible(Time.unscaledTime, out var n, out float alpha, out float slide)) return;
            float s = Scale;
            if (m_NoticeStyle == null || !Mathf.Approximately(s, m_NoticeStyleScale))
            {
                m_NoticeStyleScale = s;
                m_NoticeStyle = HudStyle(20, s, TextAnchor.MiddleCenter);
                m_NoticeStyle.font = GameTypography.Body;
            }

            bool icon = n.icon != HudNoticeIcon.None;
            float height = 40 * s, iconSize = 24 * s, pad = 18 * s;
            s_NoticeMeasure.text = n.text;
            float textWidth = m_NoticeStyle.CalcSize(s_NoticeMeasure).x;
            float maxWidth = Mathf.Min(640 * s, Screen.width * 0.86f);
            float width = Mathf.Clamp(textWidth + pad * 2 + (icon ? iconSize + 10 * s : 0f), 200 * s, maxWidth);
            float top = NoticeTop(s);
            // Morto: o ecrã de eliminação ocupa o centro-alto; a notificação desce para baixo do «Respawning»
            var me = PlayerNetwork.Local;
            if (me != null && me.Health != null && me.Health.IsDead && !(MatchManager.IsCoopActive && !MatchManager.IsMatchOver))
                top = Screen.height * 0.28f + 215 * s;
            float y = top - slide * 14 * s;
            var r = new Rect(Mathf.Round(Screen.width * 0.5f - width * 0.5f), Mathf.Round(y), Mathf.Round(width), Mathf.Round(height));

            var edge = n.color;
            edge.a = alpha * (n.priority >= HudNoticePriority.High ? 0.95f : 0.7f);
            var fill = HudGlass;
            fill.a *= alpha;
            HudPlate(r, fill, edge, Mathf.Max(1f, 2 * s));

            var textRect = new Rect(r.x + pad, r.y, r.width - pad * 2, r.height);
            if (icon)
            {
                float contentWidth = Mathf.Min(textWidth, r.width - pad * 2 - iconSize - 10 * s) + iconSize + 10 * s;
                float startX = r.center.x - contentWidth * 0.5f;
                var ic = n.color;
                ic.a = alpha;
                Tex(new Rect(startX, r.center.y - iconSize * 0.5f, iconSize, iconSize), NoticeIcon(n.icon), ic);
                textRect = new Rect(startX + iconSize + 10 * s, r.y, contentWidth - iconSize - 10 * s, r.height);
            }
            var tc = Color.Lerp(n.color, Color.white, 0.35f);
            tc.a = alpha;
            m_NoticeStyle.alignment = icon ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            // Texto comprido em ecrãs pequenos: encolhe a letra em vez de cortar
            int baseSize = m_NoticeStyle.fontSize;
            if (textWidth > textRect.width && textWidth > 0f)
                m_NoticeStyle.fontSize = Mathf.Max(9, Mathf.FloorToInt(baseSize * textRect.width / textWidth));
            HudLabel(textRect, n.text, m_NoticeStyle, tc);
            m_NoticeStyle.fontSize = baseSize;
        }

        Texture2D NoticeIcon(HudNoticeIcon icon)
        {
            switch (icon)
            {
                case HudNoticeIcon.Elimination: return HudIcon(0);   // mira
                case HudNoticeIcon.Eliminated: return HudIcon(1);    // caveira
                case HudNoticeIcon.Round: return HudIcon(2);         // coroa
                case HudNoticeIcon.Super: return HudIcon(3);         // raio
            }
            int k = icon == HudNoticeIcon.Gem ? 0 : icon == HudNoticeIcon.Shield ? 1 : 2;
            if (m_NoticeIcons[k] != null) return m_NoticeIcons[k];
            m_NoticeIcons[k] = MakeMenuTex(64, (x, y) =>
            {
                float u = (x + 0.5f) / 64f - 0.5f, v = (y + 0.5f) / 64f - 0.5f;
                bool on;
                if (k == 0) on = Mathf.Abs(u) / 0.36f + Mathf.Abs(v) / 0.44f <= 1f;                       // gema (losango)
                else if (k == 1) on = Mathf.Abs(u) < 0.34f - Mathf.Max(0f, -v - 0.05f) * 0.9f && v < 0.38f && v > -0.42f;   // escudo
                else on = Mathf.Abs(u) < (0.42f - v) * 0.5f && v > -0.38f && v < 0.42f &&
                    !(Mathf.Abs(u) < 0.045f && (v > -0.06f && v < 0.22f || v > -0.24f && v < -0.14f));  // aviso (!)
                return new Color(1, 1, 1, on ? 1 : 0);
            });
            return m_NoticeIcons[k];
        }

        void ReleaseNotificationTextures()
        {
            for (int i = 0; i < m_NoticeIcons.Length; i++)
                if (m_NoticeIcons[i] != null) Destroy(m_NoticeIcons[i]);
        }
    }
}
