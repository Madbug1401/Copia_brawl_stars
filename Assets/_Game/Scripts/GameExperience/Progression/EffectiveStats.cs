using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// O que o dono declara usar nesta vida (skin, níveis). Escrito pelo dono; o host NUNCA confia nos valores:
    /// limita tudo ao permitido pela configuração (StatResolver) antes de afetar o jogo.
    /// </summary>
    public struct PlayerLoadout : INetworkSerializeByMemcpy, IEquatable<PlayerLoadout>
    {
        public int skinHash;
        public byte characterLevel;
        public byte upHealth, upDamage, upRegen, upSpeed, upReload, upSuper;

        public int Upgrade(UpgradeStat stat)
        {
            switch (stat)
            {
                case UpgradeStat.Health: return upHealth;
                case UpgradeStat.Damage: return upDamage;
                case UpgradeStat.Regeneration: return upRegen;
                case UpgradeStat.Speed: return upSpeed;
                case UpgradeStat.Reload: return upReload;
                default: return upSuper;
            }
        }

        public void SetUpgrade(UpgradeStat stat, int level)
        {
            byte v = (byte)Mathf.Clamp(level, 0, 255);
            switch (stat)
            {
                case UpgradeStat.Health: upHealth = v; break;
                case UpgradeStat.Damage: upDamage = v; break;
                case UpgradeStat.Regeneration: upRegen = v; break;
                case UpgradeStat.Speed: upSpeed = v; break;
                case UpgradeStat.Reload: upReload = v; break;
                default: upSuper = v; break;
            }
        }

        public bool Equals(PlayerLoadout o) =>
            skinHash == o.skinHash &&
            characterLevel == o.characterLevel && upHealth == o.upHealth && upDamage == o.upDamage && upRegen == o.upRegen &&
            upSpeed == o.upSpeed && upReload == o.upReload && upSuper == o.upSuper;

        public override bool Equals(object obj) => obj is PlayerLoadout o && Equals(o);
        public override int GetHashCode() => skinHash ^ characterLevel;
    }

    /// <summary>
    /// Modificadores efetivos de um jogador, calculados no host (base do BrawlerDefinition × estes valores).
    /// Sincronizados para todos (UI, movimento do dono). Os dados base nunca são alterados.
    /// </summary>
    public struct EffectiveModifiers : INetworkSerializeByMemcpy, IEquatable<EffectiveModifiers>
    {
        public float healthMultiplier;
        public float damageMultiplier;
        public float regenMultiplier;
        public float regenDelayReduction;
        public float speedMultiplier;
        public float sprintMultiplier;
        /// <summary>Multiplicador do tempo de recarga (menor = mais rápido).</summary>
        public float reloadTimeMultiplier;
        public float superChargeMultiplier;
        public bool competitive;

        public static EffectiveModifiers Neutral => new EffectiveModifiers
        {
            healthMultiplier = 1f,
            damageMultiplier = 1f,
            regenMultiplier = 1f,
            regenDelayReduction = 0f,
            speedMultiplier = 1f,
            sprintMultiplier = 1f,
            reloadTimeMultiplier = 1f,
            superChargeMultiplier = 1f,
        };

        public bool Equals(EffectiveModifiers o) =>
            healthMultiplier == o.healthMultiplier && damageMultiplier == o.damageMultiplier && regenMultiplier == o.regenMultiplier &&
            regenDelayReduction == o.regenDelayReduction && speedMultiplier == o.speedMultiplier && sprintMultiplier == o.sprintMultiplier &&
            reloadTimeMultiplier == o.reloadTimeMultiplier && superChargeMultiplier == o.superChargeMultiplier &&
            competitive == o.competitive;

        public override bool Equals(object obj) => obj is EffectiveModifiers o && Equals(o);
        public override int GetHashCode() => healthMultiplier.GetHashCode() ^ damageMultiplier.GetHashCode();
    }

    /// <summary>
    /// Combina valores base + evolução. Nível 1 = fração inicial da forma final; nível máximo = valores afinados.
    /// O host nunca confia no cliente: o nível declarado é sempre limitado ao máximo da configuração.
    /// </summary>
    public static class StatResolver
    {
        /// <summary>Modificadores efetivos para a personagem 'brawlerId' com o nível declarado no loadout.</summary>
        public static EffectiveModifiers Resolve(ProgressionConfig cfg, string brawlerId, PlayerLoadout loadout, bool competitive)
        {
            var m = EffectiveModifiers.Neutral;
            m.competitive = competitive;
            if (cfg == null) return m;

            int max = cfg.characterLevels.maxLevel;
            // Competitivo: todos na forma final (iguais); casual: o nível evoluído de cada um
            int level = competitive && cfg.competitiveDisablesUpgrades ? max : Mathf.Clamp(loadout.characterLevel, 1, max);
            m.healthMultiplier = EvolutionStyles.Power(cfg, brawlerId, EvolutionStat.Health, level);
            m.damageMultiplier = EvolutionStyles.Power(cfg, brawlerId, EvolutionStat.Damage, level);
            m.reloadTimeMultiplier = 1f / Mathf.Max(0.1f, EvolutionStyles.Power(cfg, brawlerId, EvolutionStat.Reload, level));
            m.superChargeMultiplier = EvolutionStyles.Power(cfg, brawlerId, EvolutionStat.Special, level);
            return m;
        }

        /// <summary>Vida máxima efetiva de um Brawler com estes modificadores.</summary>
        public static int MaxHealth(BrawlerDefinition b, EffectiveModifiers m)
        {
            int baseHp = b != null ? b.stats.maxHealth : 100;
            float mult = m.healthMultiplier > 0.01f ? m.healthMultiplier : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(baseHp * mult));
        }
    }

    /// <summary>
    /// Resultado de uma partida para um jogador, calculado e validado no host e enviado só ao dono.
    /// O cliente aplica estes valores tal como chegam (não recalcula nem acrescenta).
    /// </summary>
    public struct MatchResultData : INetworkSerializable
    {
        public FixedString64Bytes matchId;
        public FixedString32Bytes brawlerId;
        public byte mode;
        public bool competitive;
        public bool participated;
        public bool won;
        public bool draw;
        public short kills, killsOnBots, assists, assistsOnBots, deaths, objectives, headshots, placement;
        public int damageDealt;
        public short secondsPlayed;
        public int xpParticipation, xpKills, xpAssists, xpVictory, xpObjectives;
        public int coins;

        public int XpTotal => xpParticipation + xpKills + xpAssists + xpVictory + xpObjectives;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref matchId);
            s.SerializeValue(ref brawlerId);
            s.SerializeValue(ref mode);
            s.SerializeValue(ref competitive);
            s.SerializeValue(ref participated);
            s.SerializeValue(ref won);
            s.SerializeValue(ref draw);
            s.SerializeValue(ref kills);
            s.SerializeValue(ref killsOnBots);
            s.SerializeValue(ref assists);
            s.SerializeValue(ref assistsOnBots);
            s.SerializeValue(ref deaths);
            s.SerializeValue(ref objectives);
            s.SerializeValue(ref headshots);
            s.SerializeValue(ref placement);
            s.SerializeValue(ref damageDealt);
            s.SerializeValue(ref secondsPlayed);
            s.SerializeValue(ref xpParticipation);
            s.SerializeValue(ref xpKills);
            s.SerializeValue(ref xpAssists);
            s.SerializeValue(ref xpVictory);
            s.SerializeValue(ref xpObjectives);
            s.SerializeValue(ref coins);
        }
    }
}
