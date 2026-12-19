using UnityEngine;

namespace FPSLAN
{
    public partial class GameUI
    {
        public static void DrawSharedMenuBackground()
        {
            MenuTheme.Ensure();
            if (s_Instance != null && !s_Instance.m_InGame)
            {
                s_Instance.EnsureMenuStyles();
                s_Instance.m_MAlpha = 1f;
                s_Instance.DrawMenuBackground();
            }
            else MenuTheme.Line(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.05f, 0.1f, 0.82f));
        }

        void DrawProgressionHub()
        {
            // Sem caixa: só o nome em destaque, o nível discreto e uma barra fina de progresso
            var panel = VR(1020, 106, 350, 72);
            bool hover = panel.Contains(Event.current.mousePosition);
            if (PadNav.Hit(panel, m_Name))
                ProgressionUI.Open(ProgressionScreen.Profile);
            var ctx = GameExperience.Current;
            ctx.Config.playerLevels.Progress(ctx.Profile.playerXp, out int level, out int into, out int span);
            float frac = span > 0 ? Mathf.Clamp01(into / (float)span) : 1f;

            MText(new Rect(panel.x, panel.y + 6 * K, panel.width - 90 * K, 34 * K), m_Name, m_MT24,
                hover ? Color.Lerp(MWhite, MCyan, 0.35f) : MWhite, TextAnchor.MiddleLeft);
            MText(new Rect(panel.xMax - 90 * K, panel.y + 12 * K, 90 * K, 26 * K), "LVL " + level, m_MT12,
                hover ? MCyan : MMuted, TextAnchor.MiddleRight);

            var bar = new Rect(panel.x, panel.y + 48 * K, panel.width, Mathf.Max(2f, 3 * K));
            MFill(bar, new Color(1f, 1f, 1f, 0.12f));
            var fill = new Rect(bar.x, bar.y, bar.width * frac, bar.height);
            MFill(new Rect(fill.x, fill.y - 1 * K, fill.width, fill.height + 2 * K), new Color(MCyan.r, MCyan.g, MCyan.b, 0.18f));
            MFill(fill, MCyan);
        }
    }
}
