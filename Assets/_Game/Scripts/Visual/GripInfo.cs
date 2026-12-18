using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Pega descrita no espaço local de uma mão da vista em 1.ª pessoa (a mão estilizada ou um alvo sem malha):
    /// cilindro de raio <see cref="radius"/> com eixo +Y na origem; nós dos dedos a 18° (+X, um pouco à frente),
    /// pulso para trás. Usada por <see cref="ModelFirstPersonArms"/> para pôr a mão do próprio modelo na mesma pega.
    /// Só apresentação.
    /// </summary>
    public sealed class GripInfo : MonoBehaviour
    {
        public float radius = 0.03f;
        public HandPose pose = HandPose.Fist;
        /// <summary>Lata: ponta do indicador (espaço da mão), topo da lata e topo da válvula.</summary>
        public bool hasTip;
        public Vector3 indexTip;
        public float canTop, valveTop, thumbDrop;
        /// <summary>Malha esculpida com abertura (blendshape 0): os dedos abrem com ela.</summary>
        public SkinnedMeshRenderer morph;

        public static GripInfo Add(Transform hand, float radius, HandPose pose)
        {
            var g = hand.GetComponent<GripInfo>();
            if (g == null) g = hand.gameObject.AddComponent<GripInfo>();
            g.radius = radius;
            g.pose = pose;
            return g;
        }
    }
}
