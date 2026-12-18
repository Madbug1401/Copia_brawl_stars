using NUnit.Framework;

namespace FPSLAN.Tests
{
    /// <summary>Regressões da auditoria de polimento final (troca de personagem, minas entre rondas, upgrades, notificações do HUD).</summary>
    public class PolishRegressionTests
    {
        // ------------------------------------------------------------------ troca de personagem

        [Test]
        public void HeroSwap_KeepsHealthFraction_DoesNotHeal()
        {
            Assert.AreEqual(50, PlayerHealth.HeroSwapHealth(0.5f, 100), "metade da vida continua metade");
            Assert.AreEqual(1, PlayerHealth.HeroSwapHealth(0.001f, 100), "nunca morre por trocar");
            Assert.AreEqual(140, PlayerHealth.HeroSwapHealth(1f, 140), "vida cheia continua cheia");
            Assert.AreEqual(1, PlayerHealth.HeroSwapHealth(0.3f, 0), "máximo inválido não rebenta");
            Assert.LessOrEqual(PlayerHealth.HeroSwapHealth(0.25f, 200), 50);
        }

        // ------------------------------------------------------------------ 1.ª pessoa: braços cortados

        [Test]
        public void ViewModelCamera_NeverWidensPastTheTunedFrame()
        {
            // O mundo abre no sprint (90), no lançamento (92) e no deslize (98); as mãos e a arma não,
            // senão aparecem as pontas cortadas dos braços nos cantos (ex.: Riot a deslizar).
            Assert.AreEqual(85f, PlayerVisuals.ViewModelFov(98f));
            Assert.AreEqual(85f, PlayerVisuals.ViewModelFov(92f));
            Assert.AreEqual(85f, PlayerVisuals.ViewModelFov(90f));
            Assert.AreEqual(85f, PlayerVisuals.ViewModelFov(85f));
            Assert.AreEqual(72f, PlayerVisuals.ViewModelFov(72f), "a mira continua a aproximar as mãos");
        }

        [Test]
        public void EnemyHealthBar_ShowsOnlyForFourSecondsAfterYourLastHit()
        {
            Assert.IsFalse(GameUI.ShowsEnemyBar(-1f, 10f), "nunca atingido: sem barra");
            Assert.IsTrue(GameUI.ShowsEnemyBar(10f, 10f), "acabou de levar dano");
            Assert.IsTrue(GameUI.ShowsEnemyBar(10f, 13.9f));
            Assert.IsFalse(GameUI.ShowsEnemyBar(10f, 14.1f), "4 s depois do último dano desaparece");
            Assert.IsTrue(GameUI.ShowsEnemyBar(13f, 16.5f), "novo dano renova os 4 s");
        }

        // ------------------------------------------------------------------ Deathmatch em equipa (até 5 contra 5)

        [Test]
        public void TeamDeathmatch_UpToFiveVersusFiveWithTenPlayers()
        {
            Assert.AreEqual(10, BotManager.MaxTotalPlayers, "5 contra 5 cabe no servidor");
            Assert.AreEqual(10, ConnectionManager.MaxPlayers, "até 10 pessoas na LAN/online");
            Assert.AreEqual(2, MatchManager.ClampTeamSize(1));
            Assert.AreEqual(5, MatchManager.ClampTeamSize(9));
            Assert.AreEqual(3, MatchManager.TeamFillBots(2), "2v2: o anfitrião + 3 bots");
            Assert.AreEqual(9, MatchManager.TeamFillBots(5), "5v5: o anfitrião + 9 bots (quem entra substitui um bot)");
            Assert.AreEqual(10, MatchManager.TeamKillLimit(2));
            Assert.AreEqual(25, MatchManager.TeamKillLimit(5));
        }

        // ------------------------------------------------------------------ notificações do HUD

        static readonly UnityEngine.Color C = UnityEngine.Color.white;

        [Test]
        public void Notices_ShowOneAtATime_InArrivalOrder()
        {
            var q = new HudNoticeQueue();
            q.Push(0f, "A", C);
            q.Push(0f, "B", C);
            q.Tick(0f);
            Assert.AreEqual("A", q.Current.text);
            Assert.AreEqual(1, q.QueuedCount, "B espera, não se sobrepõe");
            q.Tick(1.5f);   // com fila à espera, A encurta (≈1,1 s) e começa a sair
            Assert.AreEqual("A", q.Current.text);
            q.Tick(1.8f);
            Assert.AreEqual("B", q.Current.text);
        }

        [Test]
        public void Notices_SameKeyMergesIntoCount()
        {
            var q = new HudNoticeQueue();
            q.PushCount(0f, "gems", "+{0} GEMA", "+{0} GEMAS", 1, C);
            q.Tick(0f);
            q.PushCount(0.3f, "gems", "+{0} GEMA", "+{0} GEMAS", 1, C);
            q.PushCount(0.5f, "gems", "+{0} GEMA", "+{0} GEMAS", 1, C);
            Assert.AreEqual("+3 GEMAS", q.Current.text);
            Assert.AreEqual(0, q.QueuedCount, "nada ficou em fila");
        }

        [Test]
        public void Notices_IdenticalPlainMessagesDoNotRepeat()
        {
            var q = new HudNoticeQueue();
            q.Push(0f, "SUPER PRONTO!", C);
            q.Push(0f, "SUPER PRONTO!", C);
            q.Tick(0f);
            Assert.AreEqual(0, q.QueuedCount);
        }

        [Test]
        public void Notices_HigherPriorityJumpsTheQueueAndCutsTheCurrent()
        {
            var q = new HudNoticeQueue();
            q.Push(0f, "pequena", C, HudNoticePriority.Low);
            q.Tick(0f);
            q.Push(0.1f, "normal", C, HudNoticePriority.Normal);
            q.Push(0.2f, "RONDA GANHA!", C, HudNoticePriority.Critical);
            // A pequena cede o lugar logo depois do tempo mínimo + saída
            q.Tick(HudNoticeQueue.MinShow + HudNoticeQueue.FadeOut + 0.01f);
            Assert.AreEqual("RONDA GANHA!", q.Current.text);
            q.Tick(3f);
            Assert.AreEqual("normal", q.Current.text);
        }

        [Test]
        public void Notices_FadeInAndOutAreShort()
        {
            var q = new HudNoticeQueue();
            q.Push(0f, "X", C, HudNoticePriority.Normal);
            q.Tick(0f);
            Assert.IsTrue(q.TryGetVisible(0.1f, out _, out float a, out _));
            Assert.AreEqual(0.5f, a, 0.01f, "meio da entrada de 0,2 s");
            Assert.IsTrue(q.TryGetVisible(1f, out _, out a, out float slide));
            Assert.AreEqual(1f, a, 0.001f);
            Assert.AreEqual(0f, slide, 0.001f);
            float end = HudNoticeQueue.FadeIn + HudNoticeQueue.DefaultHold(HudNoticePriority.Normal) + HudNoticeQueue.FadeOut;
            Assert.LessOrEqual(end, 2.3f, "duração total curta");
            Assert.IsFalse(q.TryGetVisible(end + 0.01f, out _, out _, out _));
        }

        [Test]
        public void Notices_StaleSmallMessagesAreDroppedAndQueueIsBounded()
        {
            var q = new HudNoticeQueue();
            for (int i = 0; i < 20; i++) q.Push(0f, "msg" + i, C, HudNoticePriority.Low);
            Assert.LessOrEqual(q.QueuedCount, HudNoticeQueue.Capacity);
            q.Tick(0f);
            q.Tick(5f);
            Assert.AreEqual(0, q.QueuedCount, "mensagens pequenas antigas já não aparecem");
            q.Clear();
            Assert.IsFalse(q.HasCurrent);
        }

        // ------------------------------------------------------------------ classes

        [Test]
        public void Classes_EveryCharacterHasOne_AndNoClassHasMoreThanTwo()
        {
            var counts = new int[BrawlerClasses.Count];
            foreach (var b in BrawlerRegistry.All)
                if (b != null && b.available) counts[(int)BrawlerClasses.Of(b)]++;
            for (int i = 0; i < counts.Length; i++)
            {
                Assert.LessOrEqual(counts[i], 2, BrawlerClasses.Name((BrawlerClass)i) + " tem no máximo 2 personagens");
                Assert.IsFalse(string.IsNullOrEmpty(BrawlerClasses.Explanation((BrawlerClass)i)));
            }
            Assert.AreEqual(BrawlerClass.Tank, BrawlerClasses.Of("sprayer"));
            Assert.AreEqual(BrawlerClass.Tank, BrawlerClasses.Of("shotgunner"));
            Assert.AreEqual(BrawlerClass.Attack, BrawlerClasses.Of("gunslinger"));
            Assert.AreEqual(BrawlerClass.Support, BrawlerClasses.Of("trapper"));
            Assert.AreEqual(BrawlerClass.Precision, BrawlerClasses.Of("sniper"));
            Assert.AreEqual(BrawlerClass.Attack, BrawlerClasses.Of("artillery"), "Lupus Marinus passou para Ataque");
        }

        // ------------------------------------------------------------------ upgrades (asset real)

        [Test]
        public void ProgressionAsset_HasValidCostForEveryUpgradeLevel()
        {
            var cfg = UnityEngine.Resources.Load<ProgressionConfig>(ProgressionConfig.ResourcePath);
            Assert.IsNotNull(cfg, "ProgressionConfig.asset em Resources");
            Assert.IsNotNull(cfg.upgradeCosts);
            Assert.GreaterOrEqual(cfg.upgradeCosts.Length, cfg.maxUpgradeLevel, "um custo por nível de melhoria");
            for (int level = 0; level < cfg.maxUpgradeLevel; level++)
                Assert.Greater(cfg.UpgradeCost(level), 0, "custo do nível " + (level + 1));
            for (int i = 1; i < cfg.upgradeCosts.Length; i++)
                Assert.GreaterOrEqual(cfg.upgradeCosts[i], cfg.upgradeCosts[i - 1], "custos não descem");
        }
    }
}
