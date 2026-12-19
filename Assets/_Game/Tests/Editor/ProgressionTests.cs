using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace FPSLAN.Tests
{
    /// <summary>XP, níveis, persistência, melhorias, skins, missões e recompensas (sem rede nem cena).</summary>
    public class ProgressionTests
    {
        static readonly DateTime Day0 = new DateTime(2026, 10, 14, 12, 0, 0, DateTimeKind.Utc); // quarta-feira

        MemoryProfileStorage m_Storage;
        FixedClock m_Clock;

        [SetUp]
        public void SetUp()
        {
            m_Storage = new MemoryProfileStorage();
            m_Clock = new FixedClock(Day0);
        }

        GameExperienceContext NewCtx(string profile = "test") =>
            new GameExperienceContext(ProgressionConfig.CreateDefault(), SkinCatalog.CreateDefault(), QuestCatalog.CreateDefault(),
                m_Storage, profile, m_Clock);

        static MatchResultData Result(ProgressionConfig cfg, string matchId, string brawler = "sniper", short kills = 3, short assists = 2, bool won = true,
            short objectives = 1, short deaths = 1, bool participated = true, short killsOnBots = 0)
        {
            var r = new MatchResultData
            {
                matchId = new FixedString64Bytes(matchId),
                brawlerId = new FixedString32Bytes(brawler),
                participated = participated,
                won = won,
                kills = kills,
                killsOnBots = killsOnBots,
                assists = assists,
                deaths = deaths,
                objectives = objectives,
                headshots = 1,
                damageDealt = 250,
                secondsPlayed = 300,
            };
            XPManager.ComputeRewards(cfg, ref r);
            return r;
        }

        // ------------------------------------------------------------------ níveis

        [Test]
        public void LevelCurvesHaveRequestedCapsAndGrowGradually()
        {
            var cfg = ProgressionConfig.CreateDefault();
            Assert.AreEqual(50, cfg.playerLevels.maxLevel);
            Assert.AreEqual(30, cfg.characterLevels.maxLevel, "evolução em 30 níveis (3 formas de 10)");
            foreach (var curve in new[] { cfg.playerLevels, cfg.characterLevels })
            {
                for (int l = 2; l < curve.maxLevel; l++) Assert.Greater(curve.XpToNext(l), curve.XpToNext(l - 1), "cresce gradualmente");
                for (int l = 1; l <= curve.maxLevel; l++)
                {
                    long total = curve.TotalXpForLevel(l);
                    Assert.AreEqual(l, curve.LevelForXp(total), "limite do nível " + l);
                    if (total > 0) Assert.AreEqual(l - 1, curve.LevelForXp(total - 1));
                }
                Assert.AreEqual(curve.maxLevel, curve.LevelForXp(long.MaxValue / 4));
            }
        }

        // ------------------------------------------------------------------ XP por partida

        [Test]
        public void MatchXpUsesConfiguredValues()
        {
            var cfg = ProgressionConfig.CreateDefault();
            var r = Result(cfg, "m1", kills: 3, assists: 2, won: true, objectives: 1);
            Assert.AreEqual(50, r.xpParticipation);
            Assert.AreEqual(36, r.xpKills);
            Assert.AreEqual(12, r.xpAssists);
            Assert.AreEqual(75, r.xpVictory);
            Assert.AreEqual(15, r.xpObjectives);
            Assert.AreEqual(188, r.XpTotal);
            Assert.Greater(r.coins, 0);
        }

        [Test]
        public void InvalidParticipationGivesNothing()
        {
            var cfg = ProgressionConfig.CreateDefault();
            var r = Result(cfg, "m1", participated: false);
            Assert.AreEqual(0, r.XpTotal);
            Assert.AreEqual(0, r.coins);
        }

        [Test]
        public void BotKillsAreDiscountedAndKillsCapped()
        {
            var cfg = ProgressionConfig.CreateDefault();
            var r = Result(cfg, "m1", kills: 2, killsOnBots: 2, assists: 0, won: false, objectives: 0);
            Assert.AreEqual(Mathf.RoundToInt(2 * cfg.xpPerKill * cfg.xpVsBotsMultiplier), r.xpKills);
            var capped = Result(cfg, "m2", kills: 500, assists: 0, won: false, objectives: 0);
            Assert.AreEqual(cfg.maxKillsCounted * cfg.xpPerKill, capped.xpKills);
        }

        [Test]
        public void ParticipationNeedsTimeAndActivity()
        {
            var cfg = ProgressionConfig.CreateDefault();
            Assert.IsTrue(XPManager.IsParticipationValid(cfg, 120f, 300f, 10, 0f));
            Assert.IsTrue(XPManager.IsParticipationValid(cfg, 120f, 300f, 0, 50f));
            Assert.IsTrue(XPManager.IsParticipationValid(cfg, 120f, 300f, 0, 0f, true), "apoio cooperativo concluído");
            Assert.IsFalse(XPManager.IsParticipationValid(cfg, 10f, 300f, 0, 0f, true), "o apoio ainda exige tempo mínimo");
            Assert.IsFalse(XPManager.IsParticipationValid(cfg, 120f, 300f, 0, 0f), "parado e sem dano");
            Assert.IsFalse(XPManager.IsParticipationValid(cfg, 10f, 300f, 100, 100f), "pouco tempo");
            Assert.IsTrue(XPManager.IsParticipationValid(cfg, 12f, 20f, 100, 0f), "partida curta: fração da duração");
        }

        [Test]
        public void MatchResultIsAppliedOnlyOnce()
        {
            var ctx = NewCtx();
            var r = Result(ctx.Config, "match-A");
            var report = ctx.Progression.ApplyMatchResult(r);
            Assert.IsFalse(report.duplicate);
            long xp = ctx.Profile.playerXp;
            int coins = ctx.Profile.coins;
            Assert.AreEqual(188, xp);
            Assert.Greater(ctx.Profile.Character("sniper", false).xp, 0);

            var again = ctx.Progression.ApplyMatchResult(r);
            Assert.IsTrue(again.duplicate);
            Assert.AreEqual(xp, ctx.Profile.playerXp);
            Assert.AreEqual(coins, ctx.Profile.coins);

            // Mesmo depois de reiniciar o jogo (perfil recarregado do disco)
            var reloaded = NewCtx();
            Assert.IsTrue(reloaded.Progression.ApplyMatchResult(r).duplicate);
            Assert.AreEqual(xp, reloaded.Profile.playerXp);
        }

        [Test]
        public void ReportShowsBeforeAfterAndUnlocks()
        {
            var ctx = NewCtx();
            var report = ctx.Progression.ApplyMatchResult(Result(ctx.Config, "m1", kills: 10, assists: 5, objectives: 3));
            Assert.AreEqual(0, report.playerXpBefore);
            Assert.AreEqual(ctx.Profile.playerXp, report.playerXpAfter);
            Assert.Greater(report.levelAfter, report.levelBefore, "subiu de nível");
            Assert.IsTrue(report.unlocks.Exists(e => e.type == FeedbackType.LevelUp));
            Assert.AreEqual("sniper", report.brawlerId);
        }

        // ------------------------------------------------------------------ persistência

        [Test]
        public void SaveAndLoadRoundTrip()
        {
            var ctx = NewCtx();
            ctx.Inventory.AddCoins(1234);
            ctx.Progression.AddPlayerXp(500, "teste");
            ctx.Profile.Character("gunslinger", true).evolution = 3;
            ctx.Inventory.UnlockSkin("skin_ekko_neon");
            ctx.Skins.Equip(SkinTarget.Brawler, "gunslinger", "skin_ekko_neon");
            ctx.Save();

            var loaded = new SaveManager(m_Storage, "test").Load();
            Assert.AreEqual(ctx.Profile.playerId, loaded.playerId);
            Assert.AreEqual(ctx.Profile.coins, loaded.coins);
            Assert.AreEqual(ctx.Profile.playerXp, loaded.playerXp);
            Assert.AreEqual(3, loaded.Character("gunslinger", false).evolution);
            Assert.AreEqual("skin_ekko_neon", loaded.EquippedSkin("gunslinger"));
        }

        [Test]
        public void CorruptedSaveRecoversFromBackup()
        {
            var saves = new SaveManager(m_Storage, "slot");
            var first = SaveManager.NewProfile();
            first.coins = 100;
            saves.Save(first);
            var second = SaveManager.NewProfile();
            second.playerId = first.playerId;
            second.coins = 200;
            saves.Save(second); // o primeiro passa a ser a cópia de segurança

            m_Storage.Files[saves.Slot] = "{ isto não é json";
            var loaded = new SaveManager(m_Storage, "slot").Load();
            Assert.AreEqual(100, loaded.coins);
            Assert.IsTrue(m_Storage.Exists(saves.Slot + ".corrupt"), "guarda o ficheiro estragado");
        }

        [Test]
        public void TamperedChecksumIsDetected()
        {
            var saves = new SaveManager(m_Storage, "slot");
            var p = SaveManager.NewProfile();
            p.coins = 10;
            saves.Save(p);
            m_Storage.Files[saves.Slot] = m_Storage.Files[saves.Slot].Replace("\\\"coins\\\":10", "\\\"coins\\\":999999");
            var mgr = new SaveManager(m_Storage, "slot");
            var loaded = mgr.Load();
            Assert.AreNotEqual(999999, loaded.coins);
            Assert.AreNotEqual(ProfileLoadResult.Loaded, mgr.LastLoadResult);
        }

        [Test]
        public void BothFilesCorruptedStartsFreshProfile()
        {
            var saves = new SaveManager(m_Storage, "slot");
            m_Storage.Files[saves.Slot] = "lixo";
            m_Storage.Files[saves.BackupSlot] = "mais lixo";
            var mgr = new SaveManager(m_Storage, "slot");
            var loaded = mgr.Load();
            Assert.AreEqual(ProfileLoadResult.ResetAfterCorruption, mgr.LastLoadResult);
            Assert.AreEqual(0, loaded.coins);
            Assert.IsFalse(string.IsNullOrEmpty(loaded.playerId));
        }

        [Test]
        public void OldVersionIsMigratedAndInvalidValuesSanitized()
        {
            var p = new ProfileData { version = 0, playerId = "", coins = -50, playerXp = -10 };
            p.characters.Add(new CharacterProgress { brawlerId = "sniper", xp = -5, upgrades = new[] { 99, 1 } });
            SaveManager.Migrate(p);
            SaveManager.Sanitize(p);
            Assert.AreEqual(ProfileData.CurrentVersion, p.version);
            // As antigas melhorias são reembolsadas (no máximo 5 níveis por atributo: 99 é inválido) e postas a 0
            Assert.AreEqual(1950, SaveManager.LegacyUpgradeRefund(new[] { 99, 1 }), "99 conta como 5 níveis (1850) + 1 nível (100)");
            Assert.AreEqual(-50 + 1950, p.coins);
            Assert.AreEqual(0, p.playerXp);
            Assert.IsFalse(string.IsNullOrEmpty(p.playerId));
            Assert.AreEqual(6, p.characters[0].upgrades.Length);
            Assert.AreEqual(0, p.characters[0].upgrades[0]);
            Assert.AreEqual(1, p.characters[0].evolution);
        }

        // ------------------------------------------------------------------ evolução

        [Test]
        public void Evolution_NeedsXpThenCoins_AndStopsAtMax()
        {
            var ctx = NewCtx();
            Assert.AreEqual(1, ctx.Evolution.Level("sniper"), "todos começam no nível 1");
            Assert.AreEqual(EvolveResult.NeedXp, ctx.Evolution.TryEvolve("sniper"), "sem XP não evolui");

            ctx.XP.AddCharacterXp("sniper", (int)ctx.Config.characterLevels.TotalXpForLevel(3));
            Assert.AreEqual(2, ctx.Evolution.Pending("sniper"), "o XP chega ao nível 3: 2 evoluções prontas");
            Assert.AreEqual(1, ctx.Evolution.Level("sniper"), "o XP sozinho não sobe o nível");
            Assert.AreEqual(EvolveResult.NotEnoughCoins, ctx.Evolution.TryEvolve("sniper"));

            ctx.Inventory.AddCoins(100000);
            int coins = ctx.Inventory.Coins;
            Assert.AreEqual(EvolveResult.Ok, ctx.Evolution.TryEvolve("sniper"));
            Assert.AreEqual(2, ctx.Evolution.Level("sniper"));
            Assert.AreEqual(coins - ctx.Config.EvolveCost(2), ctx.Inventory.Coins, "paga o custo do nível");
            Assert.AreEqual(EvolveResult.Ok, ctx.Evolution.TryEvolve("sniper"));
            Assert.AreEqual(EvolveResult.NeedXp, ctx.Evolution.TryEvolve("sniper"), "não passa do XP ganho");

            ctx.XP.AddCharacterXp("sniper", 10000000);
            for (int i = 0; i < 100; i++) ctx.Evolution.TryEvolve("sniper");
            Assert.AreEqual(30, ctx.Evolution.Level("sniper"));
            coins = ctx.Inventory.Coins;
            Assert.AreEqual(EvolveResult.MaxLevel, ctx.Evolution.TryEvolve("sniper"));
            Assert.AreEqual(coins, ctx.Inventory.Coins);
            Assert.AreEqual(-1, ctx.Evolution.NextCost("sniper"));
        }

        [Test]
        public void Evolution_ThreeNamedForms_AndOpeningAFormCostsMore()
        {
            var cfg = ProgressionConfig.CreateDefault();
            Assert.AreEqual(3, cfg.FormCount);
            Assert.AreEqual("RECRUIT", cfg.FormName(1));
            Assert.AreEqual("RECRUIT", cfg.FormName(10));
            Assert.AreEqual("VETERAN", cfg.FormName(11));
            Assert.AreEqual("LEGEND", cfg.FormName(21));
            Assert.AreEqual("LEGEND", cfg.FormName(30));
            cfg.FormRange(1, out int from, out int to);
            Assert.AreEqual(11, from);
            Assert.AreEqual(20, to);
            Assert.IsTrue(cfg.IsFormStart(11));
            Assert.IsFalse(cfg.IsFormStart(1));
            Assert.Greater(cfg.EvolveCost(11), cfg.EvolveCost(10), "abrir VETERAN custa mais");
            Assert.Greater(cfg.EvolveCost(21), cfg.EvolveCost(11), "abrir LEGEND custa mais ainda");
            for (int l = 3; l <= 30; l++)
                if (!cfg.IsFormStart(l) && !cfg.IsFormStart(l - 1)) Assert.GreaterOrEqual(cfg.EvolveCost(l), cfg.EvolveCost(l - 1), "custos crescem");
        }

        [Test]
        public void Evolution_EveryoneStartsAt70Percent_AndReachesTheirTunedStats()
        {
            var cfg = ProgressionConfig.CreateDefault();
            foreach (var id in new[] { "gunslinger", "artillery", "trapper", "sprayer", "shotgunner", "sniper" })
            {
                var start = StatResolver.Resolve(cfg, id, new PlayerLoadout { characterLevel = 1 }, false);
                Assert.AreEqual(0.7f, start.healthMultiplier, 1e-4f, id + ": vida a 70%");
                Assert.AreEqual(0.7f, start.damageMultiplier, 1e-4f, id + ": dano a 70%");
                Assert.AreEqual(0.8f, start.superChargeMultiplier, 1e-4f, id + ": especial a 80%");
                Assert.AreEqual(1f / 0.8f, start.reloadTimeMultiplier, 1e-4f, id + ": recarga a 80%");
                Assert.AreEqual(1f, start.speedMultiplier, id + ": velocidade não muda");

                var end = StatResolver.Resolve(cfg, id, new PlayerLoadout { characterLevel = 30 }, false);
                Assert.AreEqual(1f, end.healthMultiplier, 1e-4f, id + ": forma final = valores afinados");
                Assert.AreEqual(1f, end.damageMultiplier, 1e-4f);
                Assert.AreEqual(1f, end.reloadTimeMultiplier, 1e-4f);
                Assert.AreEqual(1f, end.superChargeMultiplier, 1e-4f);

                float prev = 0f;
                for (int l = 1; l <= 30; l++)
                {
                    float h = StatResolver.Resolve(cfg, id, new PlayerLoadout { characterLevel = (byte)l }, false).healthMultiplier;
                    Assert.GreaterOrEqual(h, prev, id + ": nunca enfraquece ao evoluir");
                    prev = h;
                }
            }
        }

        [Test]
        public void Evolution_FollowsEachCharactersStyle()
        {
            var cfg = ProgressionConfig.CreateDefault();
            // A meio (fim de RECRUIT), o atributo principal já cresceu mais do que os outros
            foreach (var id in new[] { "gunslinger", "artillery", "trapper", "sprayer", "shotgunner", "sniper" })
            {
                var st = EvolutionStyles.Of(id);
                Assert.AreNotEqual(st.primary, st.secondary, id);
                Assert.IsFalse(string.IsNullOrEmpty(st.summary), id + ": frase de estilo");
                float Growth(EvolutionStat stat)
                {
                    float start = stat == EvolutionStat.Health || stat == EvolutionStat.Damage ? cfg.evolutionStartPower : cfg.evolutionStartUtility;
                    return (EvolutionStyles.Power(cfg, id, stat, 10) - start) / (1f - start);
                }
                foreach (EvolutionStat other in Enum.GetValues(typeof(EvolutionStat)))
                    if (other != st.primary) Assert.Greater(Growth(st.primary), Growth(other), id + ": " + st.primary + " cresce antes de " + other);
            }
            Assert.AreEqual(EvolutionStat.Health, EvolutionStyles.Of("shotgunner").primary, "Riot (tanque) começa pela vida");
            Assert.AreEqual(EvolutionStat.Damage, EvolutionStyles.Of("sniper").primary, "Lince começa pelo dano");
        }

        [Test]
        public void Evolution_ClientCannotClaimAboveMaxLevel_AndCompetitiveIsFinalForm()
        {
            var cfg = ProgressionConfig.CreateDefault();
            var cheat = StatResolver.Resolve(cfg, "sniper", new PlayerLoadout { characterLevel = 255 }, false);
            Assert.AreEqual(1f, cheat.damageMultiplier, 1e-4f, "nível acima do máximo fica no máximo, nunca acima de 100%");
            var zero = StatResolver.Resolve(cfg, "sniper", new PlayerLoadout { characterLevel = 0 }, false);
            Assert.AreEqual(0.7f, zero.damageMultiplier, 1e-4f, "nível 0 conta como 1");
            var comp = StatResolver.Resolve(cfg, "sniper", new PlayerLoadout { characterLevel = 1 }, true);
            Assert.AreEqual(1f, comp.healthMultiplier, 1e-4f, "competitivo: todos na forma final");

            var b = ScriptableObject.CreateInstance<BrawlerDefinition>();
            b.stats.maxHealth = 150;
            Assert.AreEqual(105, StatResolver.MaxHealth(b, StatResolver.Resolve(cfg, "shotgunner", new PlayerLoadout { characterLevel = 1 }, false)), "Riot RECRUIT: 70% de 150");
            UnityEngine.Object.DestroyImmediate(b);
        }

        [Test]
        public void Evolution_BotsScaleWithDifficulty()
        {
            Assert.AreEqual(1, PlayerNetwork.BotLoadout(BotDifficulty.Facil).characterLevel);
            Assert.Greater(PlayerNetwork.BotLoadout(BotDifficulty.Normal).characterLevel, 1);
            Assert.AreEqual(30, PlayerNetwork.BotLoadout(BotDifficulty.Dificil).characterLevel);
        }

        [Test]
        public void Migration_RefundsOldUpgradeCoins_AndKeepsXp()
        {
            var old = SaveManager.NewProfile();
            old.version = 1;
            old.coins = 50;
            var c = new CharacterProgress { brawlerId = "sniper", xp = 2000, upgrades = new[] { 2, 1, 0, 0, 0, 0 } };
            old.characters.Add(c);
            SaveManager.Migrate(old);
            Assert.AreEqual(ProfileData.CurrentVersion, old.version);
            Assert.AreEqual(50 + 100 + 200 + 100, old.coins, "devolve 100+200 (vida 2) + 100 (dano 1)");
            Assert.AreEqual(0, c.upgrades[0]);
            Assert.AreEqual(1, c.evolution, "começa a evoluir do nível 1");
            Assert.AreEqual(2000, c.xp, "o XP ganho fica, pronto a evoluir");
        }

        // ------------------------------------------------------------------ skins

        [Test]
        public void SkinsAreCosmeticOnly()
        {
            var forbidden = new[] { "damage", "health", "speed", "hp", "armor", "reload", "range" };
            foreach (var f in typeof(SkinDefinition).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                Assert.AreNotEqual(typeof(float), f.FieldType, "campo numérico de jogo: " + f.Name);
                foreach (var w in forbidden) StringAssert.DoesNotContain(w, f.Name.ToLowerInvariant(), "campo proibido: " + f.Name);
            }
        }

        [Test]
        public void SkinRaritiesAndStableIds()
        {
            var skins = SkinCatalog.CreateDefault();
            var rarities = new HashSet<Rarity>();
            var ids = new HashSet<string>();
            foreach (var s in skins.skins)
            {
                rarities.Add(s.rarity);
                Assert.IsTrue(ids.Add(s.skinId), "id repetido " + s.skinId);
                Assert.AreSame(s, skins.FindByHash(s.StableHash));
            }
            Assert.IsTrue(rarities.Contains(Rarity.Rare) && rarities.Contains(Rarity.Epic) && rarities.Contains(Rarity.Legendary));
            foreach (var s in skins.skins) Assert.AreEqual(SkinTarget.Brawler, s.target, "só há skins de personagens");
            Assert.Greater(skins.ForTarget(SkinTarget.Brawler, "gunslinger").Count, 0);
        }

        [Test]
        public void SkinPurchaseEquipAndNetworkResolve()
        {
            var ctx = NewCtx();
            Assert.IsFalse(ctx.Skins.Equip(SkinTarget.Brawler, "gunslinger", "skin_ekko_neon"), "bloqueada");
            Assert.IsFalse(ctx.Skins.TryPurchase("skin_ekko_neon"), "sem moedas");
            ctx.Inventory.AddCoins(300);
            Assert.IsTrue(ctx.Skins.TryPurchase("skin_ekko_neon"));
            Assert.AreEqual(0, ctx.Inventory.Coins);
            Assert.IsTrue(ctx.Skins.Equip(SkinTarget.Brawler, "gunslinger", "skin_ekko_neon"));
            var skin = ctx.Skins.EquippedSkinFor(SkinTarget.Brawler, "gunslinger");
            Assert.AreEqual(SkinState.Equipped, ctx.Skins.StateOf(skin));
            Assert.IsFalse(ctx.Skins.Equip(SkinTarget.Brawler, "sniper", "skin_ekko_neon"), "skin de outra personagem");

            // O que viaja pela rede: o hash no loadout resolve para a mesma skin noutra máquina
            var loadout = GameExperience.BuildLoadoutFor(ctx, "gunslinger");
            Assert.AreSame(skin, SkinManager.Resolve(ctx.SkinCatalog, loadout.skinHash, SkinTarget.Brawler, "gunslinger"));
            Assert.IsNull(SkinManager.Resolve(ctx.SkinCatalog, loadout.skinHash, SkinTarget.Brawler, "sniper"), "não se aplica a outra personagem");
            Assert.IsNull(SkinManager.Resolve(ctx.SkinCatalog, 12345, SkinTarget.Brawler, "gunslinger"), "hash desconhecido = aspeto original");
        }

        // ------------------------------------------------------------------ missões e recompensas

        [Test]
        public void DailyQuestCompletesAndClaimsOnce()
        {
            var ctx = NewCtx();
            var q = ctx.QuestCatalog.FindQuest("daily_play3");
            for (int i = 0; i < 3; i++) ctx.Progression.ApplyMatchResult(Result(ctx.Config, "d" + i));
            Assert.IsTrue(ctx.Quests.Progress(q).completed);
            int coins = ctx.Inventory.Coins;
            Assert.IsTrue(ctx.Quests.Claim(q));
            Assert.AreEqual(coins + q.reward.coins, ctx.Inventory.Coins);
            Assert.IsFalse(ctx.Quests.Claim(q), "não reclama duas vezes");
            Assert.AreEqual(coins + q.reward.coins, ctx.Inventory.Coins);
        }

        [Test]
        public void DuplicateMatchDoesNotAdvanceQuests()
        {
            var ctx = NewCtx();
            var q = ctx.QuestCatalog.FindQuest("daily_play3");
            var r = Result(ctx.Config, "same");
            for (int i = 0; i < 5; i++) ctx.Progression.ApplyMatchResult(r);
            Assert.AreEqual(1, ctx.Quests.Progress(q).progress);
        }

        [Test]
        public void QuestsResetEachPeriodAndUnclaimedAreDelivered()
        {
            var ctx = NewCtx();
            var q = ctx.QuestCatalog.FindQuest("daily_play3");
            for (int i = 0; i < 3; i++) ctx.Progression.ApplyMatchResult(Result(ctx.Config, "x" + i));
            int coins = ctx.Inventory.Coins;
            m_Clock.Now = Day0.AddDays(1);
            ctx.Quests.RefreshPeriods();
            Assert.AreEqual(0, ctx.Quests.Progress(q).progress, "novo dia");
            Assert.AreEqual(coins + q.reward.coins, ctx.Inventory.Coins, "recompensa não reclamada foi entregue");
            ctx.Quests.RefreshPeriods();
            Assert.AreEqual(coins + q.reward.coins, ctx.Inventory.Coins, "só uma vez");
            Assert.AreNotEqual(QuestManager.PeriodKey(QuestPeriod.Daily, Day0), QuestManager.PeriodKey(QuestPeriod.Daily, m_Clock.Now));
            Assert.AreEqual(QuestManager.PeriodKey(QuestPeriod.Weekly, Day0), QuestManager.PeriodKey(QuestPeriod.Weekly, m_Clock.Now), "mesma semana");
        }

        [Test]
        public void WeeklyDistinctCharacters()
        {
            var ctx = NewCtx();
            var brawlers = ctx.QuestCatalog.FindQuest("weekly_brawlers3");
            Assert.IsNull(ctx.QuestCatalog.FindQuest("daily_pet2"), "sem missões de pets");
            ctx.Progression.ApplyMatchResult(Result(ctx.Config, "a", brawler: "sniper"));
            ctx.Progression.ApplyMatchResult(Result(ctx.Config, "b", brawler: "sniper"));
            Assert.AreEqual(1, ctx.Quests.Progress(brawlers).progress, "a mesma personagem conta uma vez");
            ctx.Progression.ApplyMatchResult(Result(ctx.Config, "c", brawler: "gunslinger"));
            ctx.Progression.ApplyMatchResult(Result(ctx.Config, "d", brawler: "trapper"));
            Assert.IsTrue(ctx.Quests.Progress(brawlers).completed);
            Assert.IsTrue(ctx.Quests.Claim(brawlers));
            Assert.IsTrue(ctx.Inventory.IsSkinUnlocked("skin_mrs_graffiti"), "skin como recompensa");
        }

        [Test]
        public void RewardsAreIdempotentByKey()
        {
            var ctx = NewCtx();
            var bundle = new RewardBundle { coins = 10 };
            Assert.IsTrue(ctx.Rewards.Grant("evento:1", bundle, "teste"));
            Assert.IsFalse(ctx.Rewards.Grant("evento:1", bundle, "teste"));
            Assert.AreEqual(10, ctx.Inventory.Coins);
        }

        [Test]
        public void LevelRewardsArePendingUntilClaimed()
        {
            var ctx = NewCtx();
            ctx.Progression.AddPlayerXp((int)ctx.Config.playerLevels.TotalXpForLevel(5), "teste");
            CollectionAssert.IsSupersetOf(ctx.Profile.pendingLevelRewards, new[] { 2, 3, 5 });
            int coins = ctx.Inventory.Coins;
            int claimed = ctx.Rewards.ClaimAllLevelRewards();
            Assert.AreEqual(3, claimed);
            Assert.AreEqual(coins + 50 + 75 + 150, ctx.Inventory.Coins);
            Assert.AreEqual(0, ctx.Profile.pendingLevelRewards.Count);
            Assert.IsFalse(ctx.Rewards.ClaimLevelReward(2));
        }

        [Test]
        public void FeedbackEventsForProgression()
        {
            var ctx = NewCtx();
            var events = new List<FeedbackType>();
            ctx.Feedback += e => events.Add(e.type);
            ctx.Progression.ApplyMatchResult(Result(ctx.Config, "fb", kills: 5));
            CollectionAssert.Contains(events, FeedbackType.LevelUp);
            CollectionAssert.Contains(events, FeedbackType.Victory);
            CollectionAssert.Contains(events, FeedbackType.AchievementUnlocked, "primeira eliminação");
        }
    }
}
