using NUnit.Framework;
using UnityEngine;

namespace FPSLAN.Tests
{
    /// <summary>Tempestade do Showdown com o ritmo do Brawl Stars: começa aos 20 s, 5 fases, dano a duplicar.</summary>
    public class ShowdownStormTests
    {
        StormManager MakeStorm(float startRadius)
        {
            var go = new GameObject("StormTest");
            go.AddComponent<Unity.Netcode.NetworkObject>();
            var storm = go.AddComponent<StormManager>();
            storm.startRadius = startRadius;
            storm.brawlStarsSchedule = true;
            typeof(StormManager).GetMethod("ApplyBrawlStarsSchedule",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(storm, null);
            return storm;
        }

        [TearDown]
        public void Clean()
        {
            var go = GameObject.Find("StormTest");
            if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void StartsClosingAfterTwentySecondsWithTenDamage()
        {
            var s = MakeStorm(100f);
            s.Evaluate(10.0, out int phase, out bool shrinking, out float r, out _, out _, out int dps);
            Assert.AreEqual(-1, phase);
            Assert.IsFalse(shrinking);
            Assert.AreEqual(0, dps, "antes dos 20 s não há dano");
            Assert.AreEqual(100f, r, 0.01f);

            s.Evaluate(25.0, out phase, out shrinking, out r, out _, out _, out dps);
            Assert.AreEqual(0, phase);
            Assert.IsTrue(shrinking);
            Assert.AreEqual(10, dps, "1.ª fase: 10 HP/s");
            Assert.Less(r, 100f);
        }

        [Test]
        public void DamageDoublesEveryPhase()
        {
            var s = MakeStorm(100f);
            CollectionAssert.AreEqual(new[] { 10, 20, 40, 80, 160 }, System.Array.ConvertAll(s.phases, p => p.damagePerSecond));
            s.Evaluate(10000.0, out _, out _, out float r, out _, out _, out int dps);
            Assert.AreEqual(320, dps, "zona final: continua a duplicar");
            Assert.AreEqual(5f, r, 0.01f, "zona final = 5% do raio inicial");
        }

        [Test]
        public void TenPlayerMapsCloseInAboutTwoMinutesFortyFive()
        {
            var s = MakeStorm(100f);
            float total = 0f;
            foreach (var p in s.phases) total += p.wait + p.shrink;
            Assert.AreEqual(167f, total, 0.01f);
        }
    }
}
