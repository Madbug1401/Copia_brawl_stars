using NUnit.Framework;
using UnityEngine;

namespace FPSLAN.Tests
{
    /// <summary>Estudos de mira (Resources/Mira) e a camada que os aplica sem acumular nem estragar a pose do rig.</summary>
    public class AimPoseTests
    {
        static readonly string[] Keys = { "shotgunner", "sniper", "trapper", "sprayer", "gunslinger", "minigun", "artillery" };

        [Test]
        public void EveryCharacterHasFirstAndThirdPersonAimStudy()
        {
            foreach (var id in Keys)
                foreach (var view in new[] { "_FP", "_TP" })
                {
                    var t = Resources.Load<TextAsset>("Mira/" + id + view);
                    Assert.IsNotNull(t, id + view);
                    StringAssert.Contains("\"a\":[{", t.text, id + view + ": pose de mira vazia");
                }
            // Lupus: a segunda metade do clipe prepara com a mão esquerda
            StringAssert.Contains("\"b\":[{", Resources.Load<TextAsset>("Mira/artillery_TP").text);
            StringAssert.Contains("\"b\":[{", Resources.Load<TextAsset>("Mira/artillery_FP").text);
        }

        [Test]
        public void AimingTravelsInTheMovementSnapshot()
        {
            Assert.IsTrue(new MotorState { Flags = 16 }.Aiming);
            Assert.IsFalse(new MotorState { Flags = 15 }.Aiming, "os outros bits não ligam a mira");
            Assert.IsFalse(new MotorState { Flags = 16 }.Sliding);
        }

        [Test]
        public void LayerAddsOnlyTheDeltaWithoutAccumulatingAndRestoresAtZero()
        {
            var root = new GameObject("ViewModel_Bow").transform;
            var sway = new GameObject("Sway").transform;
            sway.SetParent(root, false);
            var bow = new GameObject("Bow").transform;
            bow.SetParent(sway, false);
            var rest = new Vector3(-0.14f, -0.15f, 0.68f);
            var restRot = Quaternion.Euler(10f, -20f, 5f);
            bow.localPosition = rest;
            bow.localRotation = restRot;
            try
            {
                var layer = AimPoseLayer.Ensure(root, "trapper_FP");
                Assert.IsNotNull(layer);
                Assert.Greater(layer.BoundCount, 0);
                layer.weight = 1f;
                layer.Apply();
                var aimed = bow.localPosition;
                Assert.Greater((aimed - rest).magnitude, 0.05f, "o arco desloca-se para a mira");
                layer.Apply();
                layer.Apply();
                Assert.Less((bow.localPosition - aimed).magnitude, 1e-5f, "frames seguidos não acumulam");

                // O rig volta a escrever a pose (como faz em cada frame): a diferença é aplicada sobre o novo valor
                var moved = rest + Vector3.up * 0.01f;
                bow.localPosition = moved;
                layer.Apply();
                Assert.Less((bow.localPosition - (aimed + Vector3.up * 0.01f)).magnitude, 1e-5f);

                layer.weight = 0f;
                layer.Apply();
                Assert.Less((bow.localPosition - moved).magnitude, 1e-5f, "peso 0 repõe a pose do rig");
                Assert.Greater(Quaternion.Dot(bow.localRotation, restRot), 0.99999f);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
    }
}
