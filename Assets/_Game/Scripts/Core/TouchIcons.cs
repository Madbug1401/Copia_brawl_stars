using System.Collections.Generic;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Ícones dos controlos táteis, desenhados por código (formas simples com contorno suave): sem imagens no projeto.
    /// Cada ícone é uma textura branca com alfa, pintada com GUI.color.
    /// </summary>
    public static class TouchIcons
    {
        const int Size = 96;

        static Texture2D s_Disc, s_Ring;
        static readonly Dictionary<TouchButton, Texture2D> s_Icons = new Dictionary<TouchButton, Texture2D>();

        public static Texture2D Disc => s_Disc != null ? s_Disc : (s_Disc = Bake("TouchDisc", p => Circle(p, V(0.5f, 0.5f), 0.48f)));
        public static Texture2D Ring => s_Ring != null ? s_Ring : (s_Ring = Bake("TouchRing", p => RingShape(p, V(0.5f, 0.5f), 0.465f, 0.03f)));

        public static Texture2D Get(TouchButton b)
        {
            if (s_Icons.TryGetValue(b, out var t) && t != null) return t;
            t = Bake("TouchIcon_" + b, Shape(b));
            s_Icons[b] = t;
            return t;
        }

        public static void Release()
        {
            if (s_Disc != null) Object.Destroy(s_Disc);
            if (s_Ring != null) Object.Destroy(s_Ring);
            foreach (var t in s_Icons.Values) if (t != null) Object.Destroy(t);
            s_Icons.Clear();
            s_Disc = s_Ring = null;
        }

        // ------------------------------------------------------------------ formas (coordenadas 0..1, y para cima)
        // Cada forma devolve uma distância com sinal (negativa dentro), em unidades da textura.

        delegate float Sdf(Vector2 p);

        static Sdf Shape(TouchButton b)
        {
            switch (b)
            {
                case TouchButton.FireRight:
                case TouchButton.FireLeft:
                    // retícula: anel + ponto + quatro traços
                    return p => Min(RingShape(p, V(0.5f, 0.5f), 0.26f, 0.045f), Circle(p, V(0.5f, 0.5f), 0.07f),
                        Seg(p, V(0.5f, 0.05f), V(0.5f, 0.2f), 0.045f), Seg(p, V(0.5f, 0.8f), V(0.5f, 0.95f), 0.045f),
                        Seg(p, V(0.05f, 0.5f), V(0.2f, 0.5f), 0.045f), Seg(p, V(0.8f, 0.5f), V(0.95f, 0.5f), 0.045f));
                case TouchButton.Aim:
                    // cantos de mira à volta de um ponto
                    return p => Min(Circle(p, V(0.5f, 0.5f), 0.08f),
                        Seg(p, V(0.12f, 0.3f), V(0.12f, 0.12f), 0.05f), Seg(p, V(0.12f, 0.12f), V(0.3f, 0.12f), 0.05f),
                        Seg(p, V(0.88f, 0.3f), V(0.88f, 0.12f), 0.05f), Seg(p, V(0.88f, 0.12f), V(0.7f, 0.12f), 0.05f),
                        Seg(p, V(0.12f, 0.7f), V(0.12f, 0.88f), 0.05f), Seg(p, V(0.12f, 0.88f), V(0.3f, 0.88f), 0.05f),
                        Seg(p, V(0.88f, 0.7f), V(0.88f, 0.88f), 0.05f), Seg(p, V(0.88f, 0.88f), V(0.7f, 0.88f), 0.05f));
                case TouchButton.Jump:
                    return p => Min(Seg(p, V(0.2f, 0.42f), V(0.5f, 0.75f), 0.07f), Seg(p, V(0.5f, 0.75f), V(0.8f, 0.42f), 0.07f),
                        Seg(p, V(0.3f, 0.2f), V(0.7f, 0.2f), 0.06f));
                case TouchButton.Crouch:
                    return p => Min(Seg(p, V(0.2f, 0.62f), V(0.5f, 0.3f), 0.07f), Seg(p, V(0.5f, 0.3f), V(0.8f, 0.62f), 0.07f),
                        Seg(p, V(0.25f, 0.12f), V(0.75f, 0.12f), 0.06f));
                case TouchButton.Sprint:
                    // duas setas para cima
                    return p => Min(Seg(p, V(0.22f, 0.32f), V(0.5f, 0.56f), 0.065f), Seg(p, V(0.5f, 0.56f), V(0.78f, 0.32f), 0.065f),
                        Seg(p, V(0.22f, 0.6f), V(0.5f, 0.84f), 0.065f), Seg(p, V(0.5f, 0.84f), V(0.78f, 0.6f), 0.065f));
                case TouchButton.Melee:
                    // lâmina na diagonal com guarda e cabo
                    return p => Min(Tri(p, V(0.86f, 0.86f), V(0.36f, 0.48f), V(0.48f, 0.36f)),
                        Seg(p, V(0.28f, 0.54f), V(0.54f, 0.28f), 0.045f), Seg(p, V(0.38f, 0.38f), V(0.14f, 0.14f), 0.065f));
                case TouchButton.Super:
                    return p => Star(p, V(0.5f, 0.52f), 0.44f, 0.19f, 5);
                case TouchButton.Interact:
                    // cruz (reanimar)
                    return p => Min(Seg(p, V(0.5f, 0.18f), V(0.5f, 0.82f), 0.11f), Seg(p, V(0.18f, 0.5f), V(0.82f, 0.5f), 0.11f));
                case TouchButton.FeedPet:
                    // pegada
                    return p => Min(Circle(p, V(0.5f, 0.34f), 0.19f), Circle(p, V(0.22f, 0.6f), 0.09f), Circle(p, V(0.4f, 0.76f), 0.09f),
                        Circle(p, V(0.6f, 0.76f), 0.09f), Circle(p, V(0.78f, 0.6f), 0.09f));
                case TouchButton.Emote:
                    // lata de spray
                    return p => Min(RoundBox(p, V(0.45f, 0.38f), V(0.17f, 0.28f), 0.05f), RoundBox(p, V(0.45f, 0.72f), V(0.07f, 0.05f), 0.02f),
                        Circle(p, V(0.72f, 0.8f), 0.04f), Circle(p, V(0.84f, 0.7f), 0.035f), Circle(p, V(0.84f, 0.88f), 0.03f));
                case TouchButton.LeanLeft:
                    return p => Min(Tri(p, V(0.15f, 0.5f), V(0.45f, 0.78f), V(0.45f, 0.22f)), Seg(p, V(0.45f, 0.5f), V(0.82f, 0.5f), 0.07f));
                case TouchButton.LeanRight:
                    return p => Min(Tri(p, V(0.85f, 0.5f), V(0.55f, 0.22f), V(0.55f, 0.78f)), Seg(p, V(0.18f, 0.5f), V(0.55f, 0.5f), 0.07f));
                case TouchButton.Thermal:
                    // sol: disco + raios
                    return p =>
                    {
                        float d = Circle(p, V(0.5f, 0.5f), 0.17f);
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI / 4f;
                            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                            d = Mathf.Min(d, Seg(p, V(0.5f, 0.5f) + dir * 0.27f, V(0.5f, 0.5f) + dir * 0.42f, 0.04f));
                        }
                        return d;
                    };
                case TouchButton.Scoreboard:
                    return p => Min(Seg(p, V(0.2f, 0.25f), V(0.8f, 0.25f), 0.06f), Seg(p, V(0.2f, 0.5f), V(0.8f, 0.5f), 0.06f),
                        Seg(p, V(0.2f, 0.75f), V(0.8f, 0.75f), 0.06f));
                case TouchButton.Pause:
                    return p => Min(Seg(p, V(0.36f, 0.22f), V(0.36f, 0.78f), 0.08f), Seg(p, V(0.64f, 0.22f), V(0.64f, 0.78f), 0.08f));
                default:
                    return p => Circle(p, V(0.5f, 0.5f), 0.2f);
            }
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        static float Min(params float[] d)
        {
            float m = float.MaxValue;
            for (int i = 0; i < d.Length; i++) m = Mathf.Min(m, d[i]);
            return m;
        }

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        static float RingShape(Vector2 p, Vector2 c, float r, float halfWidth) => Mathf.Abs((p - c).magnitude - r) - halfWidth;

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float halfWidth)
        {
            var pa = p - a;
            var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, ba.sqrMagnitude));
            return (pa - ba * h).magnitude - halfWidth;
        }

        static float RoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            bool inside = Inside(p, a, b, c);
            float d = Mathf.Min(Seg(p, a, b, 0f), Seg(p, b, c, 0f), Seg(p, c, a, 0f));
            return inside ? -d : d;
        }

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        static float Star(Vector2 p, Vector2 c, float outer, float inner, int points)
        {
            var pts = new Vector2[points * 2];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / points;
                float r = (i % 2 == 0) ? outer : inner;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            bool inside = false;
            float d = float.MaxValue;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                d = Mathf.Min(d, Seg(p, pts[j], pts[i], 0f));
                if ((pts[i].y > p.y) != (pts[j].y > p.y) &&
                    p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
                    inside = !inside;
            }
            return inside ? -d : d;
        }

        static Texture2D Bake(string name, Sdf sdf)
        {
            var px = new Color32[Size * Size];
            float aa = 1.2f / Size;   // contorno suave de ~1 píxel
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                float a = Mathf.Clamp01(0.5f - sdf(p) / aa);
                px[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = name,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
