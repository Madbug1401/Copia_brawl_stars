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
