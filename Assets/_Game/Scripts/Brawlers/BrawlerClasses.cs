using UnityEngine;

namespace FPSLAN
{
    /// <summary>As 4 classes de personagem (2 personagens por classe; 8 no total quando entrarem os 2 novos).</summary>
    public enum BrawlerClass : byte { Tank = 0, Attack = 1, Support = 2, Precision = 3 }

    /// <summary>
    /// Classe de cada personagem, cor, nome e explicação curta. Só identidade visual por agora
    /// (as vantagens passivas por classe ainda estão em decisão — ver DECISIONS.md).
    /// </summary>
    public static class BrawlerClasses
    {
        public const int Count = 4;

        public static BrawlerClass Of(string brawlerId)
        {
            switch (brawlerId)
            {
                case "sprayer":    // Mr.S
                case "shotgunner": // Riot
                    return BrawlerClass.Tank;
                case "gunslinger": // Ekko
                    return BrawlerClass.Attack;
                case "trapper":    // N.Cage
                    return BrawlerClass.Support;
                case "sniper":     // Lince
                case "artillery":  // Lupus Marinus
                    return BrawlerClass.Precision;
                default:
                    return BrawlerClass.Attack;
            }
        }

        public static BrawlerClass Of(BrawlerDefinition b) => b != null ? Of(b.brawlerId) : BrawlerClass.Attack;

        public static string Name(BrawlerClass c)
        {
            switch (c)
            {
                case BrawlerClass.Tank: return "TANK";
                case BrawlerClass.Support: return "SUPPORT";
                case BrawlerClass.Precision: return "PRECISION";
                default: return "ATTACK";
            }
        }

        /// <summary>Uma frase que explica o papel da classe.</summary>
        public static string Explanation(BrawlerClass c)
        {
            switch (c)
            {
                case BrawlerClass.Tank: return "Lots of health. Leads the push and holds the front line.";
                case BrawlerClass.Support: return "Helps the team win fights: traps, control and protection.";
                case BrawlerClass.Precision: return "Deals damage from afar. Deadly at range, fragile up close.";
                default: return "Steady damage at mid range. Hunts down and finishes targets.";
            }
        }

        public static Color ColorOf(BrawlerClass c)
        {
            switch (c)
            {
                case BrawlerClass.Tank: return new Color(1f, 0.58f, 0.24f);       // laranja
                case BrawlerClass.Support: return new Color(0.42f, 0.95f, 0.52f); // verde
                case BrawlerClass.Precision: return new Color(0.4f, 0.78f, 1f);   // azul
                default: return new Color(1f, 0.36f, 0.36f);                      // vermelho
            }
        }
    }
}
