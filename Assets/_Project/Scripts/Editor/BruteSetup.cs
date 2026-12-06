using TheLastBeat.Enemies;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Demonio bruto (tarea 56). Menú The Last Beat > Enemigos > Actualizar el bruto: le pone a Prefabs/Enemies/Bruto.prefab (la
    /// variante grande del soldado que ya usa la arena del patio) el componente BruteAttack con el Mazazo y la Arremetida, una maza
    /// provisional en la mano derecha (en lugar de la cimitarra) con su anclaje para los efectos de la línea C, y lo deja sin tambalearse con los golpes pesados. Repetible.
    /// </summary>
    public static class BruteSetup
    {
        private const string Tag = "Bruto";
        private const string Folder = "Assets/_Project/Prefabs/Enemies";
        public const string PrefabPath = Folder + "/Bruto.prefab";

        [MenuItem("The Last Beat/Enemigos/Actualizar el bruto (tarea 56)")]
        public static void Setup()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Debug.LogError($"[{Tag}] No existe {PrefabPath}: se crea con The Last Beat > Nivel v2 > 1. Construir.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var soldier = root.GetComponent<EnemySoldier>();
                SetupUtils.SetFloat(soldier, "heavyHitStun", 0f);  // no se tambalea: solo el aturdimiento le corta un ataque
                SetupUtils.SetFloat(soldier, "attackRange", 2.2f); // se acerca hasta el alcance del Mazazo
                if (root.GetComponent<BruteAttack>() == null) root.AddComponent<BruteAttack>();
                EnemyProps.HideSoldierWeapon(root);
                Mace(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"[{Tag}] {PrefabPath} listo: Mazazo, Arremetida y maza provisional.");
        }

        // Maza provisional en la mano derecha: mango y cabeza. El modelo definitivo (#47) la trae en el hijo del modelo.
        private static void Mace(GameObject rootObject)
        {
            Transform root = rootObject.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == "Maza") Object.DestroyImmediate(t.gameObject);
            var mace = new GameObject("Maza").transform;
            mace.SetParent(root, false);
            mace.localPosition = new Vector3(0.5f, 0.95f, 0.3f);
            mace.localRotation = Quaternion.Euler(35f, 0f, 0f);
            Material wood = SetupUtils.CreateMaterial(Folder + "/Materials/Mat_Bruto_Mango.mat", new Color(0.3f, 0.18f, 0.1f), false);
            Material iron = SetupUtils.CreateMaterial(Folder + "/Materials/Mat_Bruto_Maza.mat", new Color(0.32f, 0.3f, 0.3f), false);
            Piece(mace, "Mango", new Vector3(0f, 0.25f, 0f), new Vector3(0.08f, 0.6f, 0.08f), wood);
            Piece(mace, "Cabeza", new Vector3(0f, 0.62f, 0f), new Vector3(0.26f, 0.26f, 0.26f), iron);
            var anchor = new GameObject("Anclaje_Maza").transform;
            anchor.SetParent(mace, false);
            anchor.localPosition = new Vector3(0f, 0.62f, 0f);
            // En la mano derecha, con el mango en la prolongación del antebrazo (como la cimitarra, para la que son las animaciones).
            if (!EnemyProps.AttachToHand(rootObject, mace, true, true, Vector3.zero))
                Debug.LogWarning($"[{Tag}] El modelo no es humanoide: la maza queda junto al cuerpo.");
        }

        private static void Piece(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
