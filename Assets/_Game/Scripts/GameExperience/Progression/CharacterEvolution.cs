using UnityEngine;

namespace FPSLAN
{
    /// <summary>Atributos que crescem com a evolução de uma personagem.</summary>
    public enum EvolutionStat
    {
        Health,
        Damage,
        Reload,
        Special,
    }

    public enum EvolveResult
    {
        Ok,
        MaxLevel,
        NeedXp,
        NotEnoughCoins,
        UnknownCharacter,
    }

    /// <summary>
    /// Estilo de evolução de cada personagem: que atributo cresce primeiro (principal), qual a meio (secundário)
    /// e o nome das 3 formas. Todos começam igualmente fracos (percentagem da forma final) e acabam nos valores
    /// afinados do BrawlerDefinition no nível máximo.
    /// </summary>
    public static class EvolutionStyles
    {
        public struct Style
        {
            public EvolutionStat primary, secondary;
            /// <summary>Uma frase curta sobre como a personagem cresce (mostrada no ecrã de evolução).</summary>
            public string summary;
        }

        public static Style Of(string brawlerId)
        {
            switch (brawlerId)
            {
                case "shotgunner": return new Style { primary = EvolutionStat.Health, secondary = EvolutionStat.Damage, summary = "Grows into a wall: health first, then shotgun power." };
                case "sprayer": return new Style { primary = EvolutionStat.Health, secondary = EvolutionStat.Special, summary = "Gets tougher first, then fills the map with toxic smoke more often." };
                case "gunslinger": return new Style { primary = EvolutionStat.Reload, secondary = EvolutionStat.Damage, summary = "Fires more and more often, then hits harder." };
                case "artillery": return new Style { primary = EvolutionStat.Damage, secondary = EvolutionStat.Special, summary = "Explosions get bigger first, then the Mega TNT comes back faster." };
                case "trapper": return new Style { primary = EvolutionStat.Special, secondary = EvolutionStat.Reload, summary = "Sets traps more often, then shoots arrows faster." };
                case "sniper": return new Style { primary = EvolutionStat.Damage, secondary = EvolutionStat.Reload, summary = "Each shot gets deadlier first, then reloads faster." };
                default: return new Style { primary = EvolutionStat.Damage, secondary = EvolutionStat.Health, summary = "" };
            }
        }

        public static string Label(EvolutionStat s)
        {
            switch (s)
            {
                case EvolutionStat.Health: return "Health";
                case EvolutionStat.Damage: return "Damage";
                case EvolutionStat.Reload: return "Reload speed";
                default: return "Special charge";
            }
        }

        /// <summary>Expoente da curva: principal cresce cedo, secundário a meio, os outros mais tarde.</summary>
        static float Exponent(string brawlerId, EvolutionStat stat)
        {
            var st = Of(brawlerId);
            if (stat == st.primary) return 0.55f;
            if (stat == st.secondary) return 0.9f;
            return 1.35f;
        }

        /// <summary>
        /// Fração da força final (0..1] de um atributo nesse nível. Nível 1 = início configurado (ex.: 0,70);
        /// nível máximo = 1 (os valores afinados da personagem).
        /// </summary>
        public static float Power(ProgressionConfig cfg, string brawlerId, EvolutionStat stat, int level)
        {
            if (cfg == null) return 1f;
            int max = Mathf.Max(2, cfg.characterLevels.maxLevel);
            level = Mathf.Clamp(level, 1, max);
            float start = Mathf.Clamp01(stat == EvolutionStat.Health || stat == EvolutionStat.Damage ? cfg.evolutionStartPower : cfg.evolutionStartUtility);
            float t = (level - 1) / (float)(max - 1);
            return Mathf.Lerp(start, 1f, Mathf.Pow(t, Exponent(brawlerId, stat)));
        }
    }

    /// <summary>
    /// Evolução por personagem: o XP de jogar enche a barra e as moedas confirmam cada nível (EVOLVE).
    /// Só guarda o nível; os atributos resultam sempre de base × fração da forma (StatResolver).
    /// </summary>
    public class CharacterEvolutionManager
    {
        readonly GameExperienceContext m_Ctx;

        public CharacterEvolutionManager(GameExperienceContext ctx) { m_Ctx = ctx; }

        ProgressionConfig Cfg => m_Ctx.Config;
        int MaxLevel => Cfg.characterLevels.maxLevel;

        /// <summary>Nível evoluído (o que conta nas partidas).</summary>
        public int Level(string brawlerId)
        {
            var c = m_Ctx.Profile.Character(brawlerId, false);
            return c != null ? Mathf.Clamp(c.evolution, 1, MaxLevel) : 1;
        }

        /// <summary>Até que nível o XP já chega (pode estar à frente do nível evoluído).</summary>
        public int XpLevel(string brawlerId) => m_Ctx.XP.CharacterXpLevel(brawlerId);

        /// <summary>Evoluções pagas que o XP já permite.</summary>
        public int Pending(string brawlerId) => Mathf.Max(0, XpLevel(brawlerId) - Level(brawlerId));

        public int NextCost(string brawlerId)
        {
            int lvl = Level(brawlerId);
            return lvl >= MaxLevel ? -1 : Cfg.EvolveCost(lvl + 1);
        }

        public EvolveResult CanEvolve(string brawlerId)
        {
            if (string.IsNullOrEmpty(brawlerId) || BrawlerRegistry.FindById(brawlerId) == null) return EvolveResult.UnknownCharacter;
            int lvl = Level(brawlerId);
            if (lvl >= MaxLevel) return EvolveResult.MaxLevel;
            if (XpLevel(brawlerId) <= lvl) return EvolveResult.NeedXp;
            if (m_Ctx.Inventory.Coins < Cfg.EvolveCost(lvl + 1)) return EvolveResult.NotEnoughCoins;
            return EvolveResult.Ok;
        }

        public EvolveResult TryEvolve(string brawlerId)
        {
            var check = CanEvolve(brawlerId);
            if (check != EvolveResult.Ok) return check;
            int next = Level(brawlerId) + 1;
            if (!m_Ctx.Inventory.TrySpend(Cfg.EvolveCost(next))) return EvolveResult.NotEnoughCoins;
            m_Ctx.Profile.Character(brawlerId, true).evolution = next;

            var b = BrawlerRegistry.FindById(brawlerId);
            string name = b != null ? b.displayName.ToUpperInvariant() : brawlerId;
            var color = b != null ? Color.Lerp(b.Tint, Color.white, 0.3f) : Color.white;
            if (Cfg.IsFormStart(next))
                m_Ctx.Emit(FeedbackType.UpgradePurchased, name + " · " + Cfg.FormName(next) + " FORM!", "Evolved to level " + next, new Color(1f, 0.85f, 0.3f));
            else
                m_Ctx.Emit(FeedbackType.UpgradePurchased, name + " · LEVEL " + next, Cfg.FormName(next) + " form", color);
            m_Ctx.Save();
            return EvolveResult.Ok;
        }

        /// <summary>Atributos efetivos (para a UI) num nível.</summary>
        public EffectiveModifiers PreviewAt(string brawlerId, int level)
        {
            return StatResolver.Resolve(Cfg, brawlerId, new PlayerLoadout { characterLevel = (byte)Mathf.Clamp(level, 1, 255) }, false);
        }

        public static string Describe(EvolveResult r)
        {
            switch (r)
            {
                case EvolveResult.MaxLevel: return "Max level";
                case EvolveResult.NeedXp: return "Play to earn XP";
                case EvolveResult.NotEnoughCoins: return "Not enough coins";
                case EvolveResult.UnknownCharacter: return "Unknown character";
                default: return "Ready to evolve";
            }
        }
    }
}
