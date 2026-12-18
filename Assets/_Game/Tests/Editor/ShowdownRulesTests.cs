using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace FPSLAN.Tests
{
    /// <summary>Showdown Online: variantes e lotação por mapa, condições de arranque e resultado das rondas.</summary>
    public class ShowdownRulesTests
    {
        [TestCase("santiago")]
        [TestCase("sal")]
        [TestCase("fogo")]
        public void TenPlayerMapsOfferSoloAndDuosButNotQuads(string map)
        {
            var allowed = ShowdownRules.AllowedVariants(map);
            CollectionAssert.AreEqual(new[] { ShowdownVariant.Solo, ShowdownVariant.Duos }, allowed.ToArray());
            Assert.IsFalse(ShowdownRules.IsAllowed(map, ShowdownVariant.Quads));
            StringAssert.Contains("choose solo or duos", ShowdownRules.ValidateCombination(map, ShowdownVariant.Quads).ToLowerInvariant());
            Assert.AreEqual(10, ShowdownRules.Capacity(map));
        }

        [Test]
        public void NosZonaOffersSoloDuosAndQuadsForTwenty()
        {
            CollectionAssert.AreEqual(new[] { ShowdownVariant.Solo, ShowdownVariant.Duos, ShowdownVariant.Quads },
                ShowdownRules.AllowedVariants("noszona").ToArray());
            Assert.AreEqual(20, ShowdownRules.Capacity("noszona"));
            foreach (var v in new[] { ShowdownVariant.Solo, ShowdownVariant.Duos, ShowdownVariant.Quads })
                Assert.AreEqual("", ShowdownRules.ValidateCombination("noszona", v));
        }

        [TestCase("pradaria")]
        [TestCase("boavista")]
        public void OtherMapsHaveNoShowdownOnline(string map)
        {
            Assert.IsFalse(ShowdownRules.HasShowdownOnline(map));
            Assert.AreEqual(0, ShowdownRules.Capacity(map));
            Assert.AreNotEqual("", ShowdownRules.ValidateCombination(map, ShowdownVariant.Solo));
        }

        [TestCase("Arena", "pradaria")]
        [TestCase("CidadeVelha", "santiago")]
        [TestCase("Buracona", "sal")]
        [TestCase("Fogo", "fogo")]
        [TestCase("NosZona", "noszona")]
        public void ScenesMapToMenuKeys(string scene, string key) => Assert.AreEqual(key, ShowdownRules.MapKeyForScene(scene));

        [Test]
        public void SoloNeedsTwoPlayers()
        {
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Solo, 0));
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Solo, 1));
            Assert.AreEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Solo, 2));
            Assert.AreEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Solo, 20));
        }

        [Test]
        public void DuosNeedTwoCompleteTeamsAndNoIncompleteOne()
        {
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Duos, 2));   // só uma equipa
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Duos, 3));   // equipa incompleta
            Assert.AreEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Duos, 4));
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Duos, 9));
            Assert.AreEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Duos, 10));
        }

        [Test]
        public void QuadsNeedTwoCompleteTeamsAndNoIncompleteOne()
        {
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Quads, 4));
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Quads, 6));
            Assert.AreEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Quads, 8));
            Assert.AreNotEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Quads, 18));
            Assert.AreEqual("", ShowdownRules.CanStartRound(ShowdownVariant.Quads, 20));
        }

        [Test]
        public void TeamsAreFilledInOrder()
        {
            Assert.AreEqual(new[] { 0, 1, 2, 3 }, Enumerable.Range(0, 4).Select(i => ShowdownRules.TeamForIndex(ShowdownVariant.Solo, i)).ToArray());
            Assert.AreEqual(new[] { 0, 0, 1, 1 }, Enumerable.Range(0, 4).Select(i => ShowdownRules.TeamForIndex(ShowdownVariant.Duos, i)).ToArray());
            Assert.AreEqual(new[] { 0, 0, 0, 0, 1, 1, 1, 1 }, Enumerable.Range(0, 8).Select(i => ShowdownRules.TeamForIndex(ShowdownVariant.Quads, i)).ToArray());
        }

        [Test]
        public void LastTeamStandingWinsAndNobodyLeftIsADraw()
        {
            Assert.AreEqual(-2, ShowdownRules.ResolveByAliveTeams(new[] { 0, 1 }));
            Assert.AreEqual(1, ShowdownRules.ResolveByAliveTeams(new[] { 1, 1 }));      // dois vivos da mesma equipa
            Assert.AreEqual(3, ShowdownRules.ResolveByAliveTeams(new[] { 3 }));
            Assert.AreEqual(-1, ShowdownRules.ResolveByAliveTeams(new int[0]));        // ninguém vivo: empate
        }

        [TestCase("Assets/_Game/Scenes/NosZona.unity", 20)]
        [TestCase("Assets/_Game/Scenes/CidadeVelha.unity", 10)]
        [TestCase("Assets/_Game/Scenes/Buracona.unity", 10)]
        [TestCase("Assets/_Game/Scenes/Fogo.unity", 10)]
        public void SceneHasEnoughSpawnPointsForItsCapacity(string path, int capacity)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int count = scene.GetRootGameObjects().Sum(g => g.GetComponentsInChildren<SpawnPoint>(true).Length);
                TestContext.WriteLine(path + ": " + count + " spawn points for " + capacity + " players");
                Assert.GreaterOrEqual(count, capacity, path + " has " + count + " spawn points");
            }
            finally
            {
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
