using UnityEngine;

namespace FPSLAN
{
    /// <summary>Ícones e etiquetas das classes (Tank, Attack, Support, Precision) para menu, HUD e placar.</summary>
    public partial class GameUI
    {
        static readonly Texture2D[] s_ClassIcons = new Texture2D[BrawlerClasses.Count];

        /// <summary>Ícone branco da classe (pinta-se com a cor da classe): escudo, estrela, cruz, mira.</summary>
        public static Texture2D ClassIcon(BrawlerClass c)
        {
            int k = (int)c;
            if (s_ClassIcons[k] != null) return s_ClassIcons[k];
            s_ClassIcons[k] = MakeMenuTex(64, (x, y) =>
            {
                float u = (x + 0.5f) / 64f - 0.5f, v = (y + 0.5f) / 64f - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v);
                bool on;
                switch (c)
                {
                    case BrawlerClass.Tank:      // escudo
                        on = Mathf.Abs(u) < 0.36f - Mathf.Max(0f, -v - 0.02f) * 0.85f && v < 0.4f && v > -0.44f;
                        break;
                    case BrawlerClass.Support:   // cruz
                        on = (Mathf.Abs(u) < 0.12f && Mathf.Abs(v) < 0.4f) || (Mathf.Abs(v) < 0.12f && Mathf.Abs(u) < 0.4f);
                        break;
                    case BrawlerClass.Precision: // mira
                        on = Mathf.Abs(r - 0.32f) < 0.05f || r < 0.07f ||
                             (Mathf.Abs(u) < 0.035f && Mathf.Abs(v) > 0.18f && Mathf.Abs(v) < 0.46f) ||
                             (Mathf.Abs(v) < 0.035f && Mathf.Abs(u) > 0.18f && Mathf.Abs(u) < 0.46f);
                        break;
                    default:                     // ataque: estrela de 4 pontas
                        on = Mathf.Abs(u) * Mathf.Abs(v) < 0.012f && r < 0.46f || r < 0.14f;
                        break;
                }
                return new Color(1, 1, 1, on ? 1 : 0);
            });
            return s_ClassIcons[k];
        }

        /// <summary>Etiqueta da classe (ícone + nome) para o HUD/IMGUI do jogo.</summary>
        void DrawClassChip(Rect r, BrawlerClass c, float alpha, GUIStyle style)
        {
            var col = BrawlerClasses.ColorOf(c);
            var bg = new Color(col.r * 0.25f, col.g * 0.25f, col.b * 0.25f, 0.85f * alpha);
            Panel(r, bg);
            float ic = r.height - 6;
            var icCol = col;
            icCol.a = alpha;
            Tex(new Rect(r.x + 4, r.y + 3, ic, ic), ClassIcon(c), icCol);
            HudLabel(new Rect(r.x + ic + 9, r.y, r.width - ic - 12, r.height), BrawlerClasses.Name(c), style, icCol);
        }

        static string ClassTag(BrawlerDefinition b) => b != null ? BrawlerClasses.Name(BrawlerClasses.Of(b)) : "";
    }
}
