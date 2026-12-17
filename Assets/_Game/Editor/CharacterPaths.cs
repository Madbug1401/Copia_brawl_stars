using UnityEditor;

namespace FPSLAN.EditorTools
{
    /// <summary>
    /// Estrutura única das personagens: Assets/_Game/Characters/&lt;Nome&gt;/
    ///   Model/        FBX com rig (Humanoid), textura e material
    ///   Animations/   clips (&lt;Nome&gt;@Clip.fbx), Animator Controller e máscaras
    ///   FirstPerson/  malha dos braços da 1.ª pessoa
    ///   Weapons/      modelos 3D das armas, malhas da 1.ª pessoa, materiais e texturas
    ///   Resources/Characters/&lt;brawlerId&gt;(.prefab|_fparms.prefab)   (carregados pelo jogo)
    ///   Resources/Weapons/&lt;Estilo&gt;.prefab                          (carregados pelo jogo)
    /// </summary>
    public static class CharacterPaths
    {
        public const string Root = "Assets/_Game/Characters";

        public static string Folder(string name) => Root + "/" + name;
        public static string Model(string folder) => Ensure(folder + "/Model");
        public static string Animations(string folder) => Ensure(folder + "/Animations");
        public static string FirstPerson(string folder) => Ensure(folder + "/FirstPerson");
        public static string Weapons(string folder) => Ensure(folder + "/Weapons");
        public static string ResCharacters(string folder) => Ensure(folder + "/Resources/Characters");
        public static string ResWeapons(string folder) => Ensure(folder + "/Resources/Weapons");

        /// <summary>Cria a pasta (e as pastas-mãe) se não existir. Devolve o caminho.</summary>
        public static string Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return path;
            int i = path.LastIndexOf('/');
            var parent = Ensure(path.Substring(0, i));
            AssetDatabase.CreateFolder(parent, path.Substring(i + 1));
            return path;
        }
    }
}
