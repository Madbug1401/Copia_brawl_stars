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
    }
}
