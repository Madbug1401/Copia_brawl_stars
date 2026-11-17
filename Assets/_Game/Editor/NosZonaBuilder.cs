using UnityEditor;
using UnityEngine;

namespace FPSLAN.EditorTools
{
    /// <summary>
    /// Mapa "NOS Zona" (Santiago): configuração do <see cref="GemMapBuilder"/> a partir dos FBX gerados da planta
    /// base NZS (Tools/Blender/NosZona/nz_extract.py + nz_build.py). Cria Scenes/NosZona.unity e PF_NosZona.
    /// Zona de 360 × 400 m: da rotunda central até ao limite sul do plano. Os edifícios são volumes aproximados
    /// (a planta só tem lotes e tipos). GEM_Land_* são os esconderijos possíveis da gema ("A Gema Perdida").
    /// Reutiliza o modo, a gema (PF_Gema) e os sistemas existentes.
    /// </summary>
    public static class NosZonaBuilder
    {
        const string ArtRoot = ProjectSetup.Root + "/Art/Environment/Santiago/NosZona";
        public const string ScenePath = ProjectSetup.Root + "/Scenes/NosZona.unity";

        static readonly GemMapMat[] Materials =
        {
            new GemMapMat("MAT_Terreno", null, new Color(0.76f, 0.66f, 0.50f), false, default, 0f),
            new GemMapMat("MAT_Asfalto", null, new Color(0.33f, 0.34f, 0.37f), false, default, 0f),
            new GemMapMat("MAT_Marcacao", null, new Color(0.95f, 0.95f, 0.92f), false, default, 0f),
            new GemMapMat("MAT_Ciclovia", null, new Color(0.72f, 0.33f, 0.25f), false, default, 0f),
            new GemMapMat("MAT_Passeio", null, new Color(0.82f, 0.80f, 0.74f), false, default, 0f),
            new GemMapMat("MAT_Praca", null, new Color(0.88f, 0.82f, 0.68f), false, default, 0f),
            new GemMapMat("MAT_Lote", null, new Color(0.86f, 0.80f, 0.66f), false, default, 0f),
            new GemMapMat("MAT_Relva", null, new Color(0.45f, 0.72f, 0.36f), false, default, 0f),
            new GemMapMat("MAT_Relva_Escura", null, new Color(0.32f, 0.60f, 0.38f), false, default, 0f),
            new GemMapMat("MAT_Parede_Amarela", null, new Color(0.96f, 0.80f, 0.36f)),
            new GemMapMat("MAT_Parede_Rosa", null, new Color(0.94f, 0.60f, 0.55f)),
            new GemMapMat("MAT_Parede_Azul", null, new Color(0.45f, 0.70f, 0.90f)),
            new GemMapMat("MAT_Parede_Branca", null, new Color(0.95f, 0.93f, 0.88f)),
            new GemMapMat("MAT_Parede_Verde", null, new Color(0.55f, 0.80f, 0.65f)),
            new GemMapMat("MAT_Parede_Laranja", null, new Color(0.95f, 0.55f, 0.30f)),
            new GemMapMat("MAT_Telhado", null, new Color(0.75f, 0.40f, 0.30f), false),
            new GemMapMat("MAT_Telhado_Cinza", null, new Color(0.60f, 0.60f, 0.62f), false),
            new GemMapMat("MAT_Vidro", null, new Color(0.20f, 0.35f, 0.50f), false, new Color(0.02f, 0.05f, 0.08f), 0f),
            new GemMapMat("MAT_Tronco", null, new Color(0.45f, 0.32f, 0.22f), false),
            new GemMapMat("MAT_Copa", null, new Color(0.25f, 0.55f, 0.25f), false, default, 0.25f),
            new GemMapMat("MAT_Copa_Clara", null, new Color(0.38f, 0.66f, 0.28f), false, default, 0.25f),
            new GemMapMat("MAT_Gerador", null, new Color(0.60f, 0.40f, 0.90f), false, new Color(0.15f, 0.08f, 0.25f), 0f),
            new GemMapMat("MAT_Colisor", null, new Color(1f, 0.2f, 0.6f), false),
        };

        /// <summary>
        /// Pedonal ODS (rua pedonal): pavimento, canteiros, flamboyants e as 17 placas dos ODS + portal.
        /// As placas usam uma textura cada (Textures/T_ODS_01..17.png e T_ODS_Portal.png, geradas por ods_textures.py).
        /// </summary>
        static GemMapMat[] AllMaterials()
        {
            var list = new System.Collections.Generic.List<GemMapMat>(Materials)
            {
                new GemMapMat("MAT_Pedonal", null, new Color(0.93f, 0.80f, 0.66f), false, default, 0f),
                new GemMapMat("MAT_Pedonal_Linha", null, new Color(0.96f, 0.74f, 0.28f), false, default, 0f),
                new GemMapMat("MAT_Canteiro", null, new Color(0.80f, 0.76f, 0.70f)),
                new GemMapMat("MAT_Flores_Rosa", null, new Color(0.93f, 0.33f, 0.56f), false, default, 0.25f),
                new GemMapMat("MAT_Flores_Amarelas", null, new Color(0.98f, 0.80f, 0.22f), false, default, 0.25f),
                new GemMapMat("MAT_ODS_Moldura", null, new Color(0.16f, 0.18f, 0.22f), false),
                new GemMapMat("MAT_Madeira", null, new Color(0.60f, 0.42f, 0.26f)),
                new GemMapMat("MAT_Metal", null, new Color(0.30f, 0.32f, 0.36f), false),
                new GemMapMat("MAT_Flamboyant", null, new Color(0.90f, 0.16f, 0.10f), false, default, 0.25f),
                new GemMapMat("MAT_Flamboyant_Claro", null, new Color(0.98f, 0.42f, 0.14f), false, default, 0.25f),
                new GemMapMat("MAT_ODS_Portal", "T_ODS_Portal", Color.white, false, default, 0f),
            };
            for (int i = 1; i <= 17; i++)
                list.Add(new GemMapMat("MAT_ODS_" + i.ToString("00"), "T_ODS_" + i.ToString("00"), Color.white, false, default, 0f));
            return list.ToArray();
        }

        /// <summary>
        /// Objetos GEN_Spin_Y&lt;graus por segundo&gt;_* (turbinas, anéis da escultura, drones) rodam à volta do próprio
        /// pivô com o Spinner do jogo. Os drones têm o pivô no centro do círculo, por isso dão voltas ao mapa.
        /// </summary>
        static void Animate(GameObject root, System.Text.StringBuilder log)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("GEN_Spin_Y")) continue;
                var rest = t.name.Substring("GEN_Spin_Y".Length);
                int end = rest.IndexOf('_');
                if (end <= 0 || !float.TryParse(rest.Substring(0, end), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var speed)) continue;
                var sp = t.gameObject.AddComponent<Spinner>();
                sp.speed = new Vector3(0f, speed, 0f);
                n++;
            }
            log.AppendLine($"Animados (Spinner): {n} (turbinas, anéis da escultura, drones).");
        }

        public static GemMapConfig Config => new GemMapConfig
        {
            displayName = "NOS Zona",
            artRoot = ArtRoot,
            filePrefix = "NosZona",
            materialPrefix = "M_NZ_",
            scenePath = ScenePath,
            mapPrefabPath = ProjectSetup.Root + "/Prefabs/Environment/PF_NosZona.prefab",
            sceneRootName = "Map_NosZona",
            mapName = "NosZona",
            materials = NosZonaMaterials.All,                    // gerado pelo nz_build.py (NosZonaMaterials.g.cs)
            decorateMap = Animate,
            gemFbx = null,                                       // reutiliza PF_Gema (construído pela Cidade Velha)
            gemSpawnName = "GEM_Spawn",
            emitterBaseName = "GEN_Emissor_Base",
            emitterStyle = GemEmitterStyle.Pelourinho,
            arcHeight = 2.2f,
            sunColor = new Color(1f, 0.95f, 0.85f),
            sunIntensity = 1.15f,
            sunEuler = new Vector3(50f, -35f, 0f),
            ambientSky = new Color(0.62f, 0.71f, 0.86f),
            ambientEquator = new Color(0.57f, 0.55f, 0.51f),
            ambientGround = new Color(0.34f, 0.30f, 0.26f),
            fogColor = new Color(0.80f, 0.88f, 0.97f),
            fogStart = 120f,                                     // mapa grande: nevoeiro só ao longe
            fogEnd = 520f,
            menuRadius = 170f,
            menuHeight = 120f,
            fallRecoveryY = -20f,
            expectedSize = "≈ 360 × 400",
        };

        [MenuItem("FPS-LAN/Mapas/Construir NOS Zona (planta NZS)", priority = 46)]
        static void BuildMenu() => GemMapBuilder.BuildFromMenu(Config, "Tools/Blender/NosZona/LEIA-ME.md");

        [MenuItem("FPS-LAN/Mapas/Abrir cena NOS Zona", priority = 47)]
        static void OpenMenu() => GemMapBuilder.OpenScene(Config);

        public static string Build() => GemMapBuilder.Build(Config);
    }
}
