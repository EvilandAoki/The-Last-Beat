using UnityEditor;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta de una vez el caballero, la bardo y el soldado, en ese orden: la bardo y el soldado reutilizan los clips
    /// del caballero. Menú: The Last Beat/Arte/Caballero, bardo y soldado: montar los tres. Es repetible.
    /// </summary>
    public static class CharactersModelSetup
    {
        private const string Tag = "CharactersModelSetup";

        [MenuItem("The Last Beat/Arte/Caballero, bardo y soldado: montar los tres", false, 0)]
        public static void RunAll()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!KnightModelSetup.Build()) return;
            if (!BardModelSetup.Build()) return;
            if (!SoldierModelSetup.Build()) return;
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Caballero, bardo y soldado",
                "Los tres quedaron montados en sus prefabs (Knight, Bardo y Soldado) y sus modelos en " +
                ModelSetupUtils.ModelPrefabFolder + ".\n\nPara verlos en la fila de prueba usa los menús \"... verlo en la escena de prueba\".", "Listo");
        }
    }
}
