using System.Reflection;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Demonio arquero (tarea 55). Menú The Last Beat > Enemigos > Crear o actualizar el arquero: crea Prefabs/Enemies/Arquero.prefab
    /// como variante del soldado (más bajo, verde oliva, sin cimitarra y con un arco provisional en la mano izquierda) y le pone ArcherAttack, sus valores de
    /// docs/DISENO_COMBATE.md y sus sonidos. Repetible: si el prefab ya existe solo vuelve a poner los valores y los sonidos.
    /// El modelo definitivo (#47) se cambia en el hijo del modelo de la variante, igual que el bruto.
    /// </summary>
    public static class ArcherSetup
    {
        private const string Tag = "Arquero";
        private const string Folder = "Assets/_Project/Prefabs/Enemies";
        public const string PrefabPath = Folder + "/Arquero.prefab";
        private static readonly Color Tint = new Color(0.5f, 0.68f, 0.36f);

        [MenuItem("The Last Beat/Enemigos/Crear o actualizar el arquero (tarea 55)")]
        public static void Setup()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null && !CreateVariant()) return;

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                SetupUtils.SetFloat(root.GetComponent<Health>(), "maxHealth", 40f);
                var soldier = root.GetComponent<EnemySoldier>();
                SetupUtils.SetFloat(soldier, "attackRange", 10f);          // se planta a distancia de tiro
                SetupUtils.SetFloat(soldier, "bardPriorityRadius", 30f);   // camina hacia Lira
                SetupUtils.SetFloat(soldier, "heavyHitStun", 0.5f);
                root.GetComponent<NavMeshAgent>().speed = 3.4f;

                var archer = root.GetComponent<ArcherAttack>() ?? root.AddComponent<ArcherAttack>();
                typeof(ArcherAttack).GetField("impact", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(archer, EnemySoundsSetup.Cue("Flecha_Impacto", 2, 0.8f, 0.06f));
                EditorUtility.SetDirty(archer);
                EnemyProps.HideSoldierWeapon(root);
                Bow(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            EnemySoundsSetup.Setup();
            Debug.Log($"[{Tag}] {PrefabPath} listo: 40 de vida, flecha apuntada, lluvia de flechas y huida.");
        }

        private static bool CreateVariant()
        {
            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Soldado.prefab");
            if (soldier == null)
            {
                Debug.LogError($"[{Tag}] No existe {Folder}/Soldado.prefab.");
                return false;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(soldier, SceneManager.GetActiveScene());
            instance.name = "Arquero";
            instance.transform.localScale = Vector3.one * 0.9f;

            // Verde oliva para distinguirlo del soldado en medio de una horda (como el rojo del bruto).
            SetupUtils.EnsureFolder(Folder + "/Materials");
            int n = 0;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "AvisoAtaque") continue;
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    var copy = new Material(materials[i]);
                    string colorProp = copy.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                    if (copy.HasProperty(colorProp)) copy.SetColor(colorProp, copy.GetColor(colorProp) * Tint);
                    string path = $"{Folder}/Materials/Mat_Arquero_{++n}.mat";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(copy, path);
                    materials[i] = copy;
                }

                r.sharedMaterials = materials;
            }

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            return true;
        }

        // Arco provisional en la mano izquierda (un arco de cinco tramos y la cuerda) y el anclaje para los efectos de la línea C.
        private static void Bow(GameObject rootObject)
        {
            Transform root = rootObject.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && (t.name == "Arco" || t.name == "Anclaje_Arco")) Object.DestroyImmediate(t.gameObject);
            var bow = new GameObject("Arco").transform;
            bow.SetParent(root, false);
            bow.localPosition = new Vector3(-0.55f, 1.15f, 0.25f);
            Material wood = SetupUtils.CreateMaterial(Folder + "/Materials/Mat_Arquero_Arco.mat", new Color(0.33f, 0.2f, 0.1f), false);
            Material cord = SetupUtils.CreateMaterial(Folder + "/Materials/Mat_Arquero_Cuerda.mat", new Color(0.85f, 0.82f, 0.7f), true);
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(-50f, 50f, i / 4f);
                float rad = a * Mathf.Deg2Rad;
                Piece(bow, "Tramo_" + (i + 1), new Vector3(0f, Mathf.Sin(rad) * 0.6f, Mathf.Cos(rad) * 0.6f - 0.45f),
                      Quaternion.Euler(-a, 0f, 0f), new Vector3(0.06f, 0.24f, 0.06f), wood);
            }

            Piece(bow, "Cuerda", new Vector3(0f, 0f, -0.07f), Quaternion.identity, new Vector3(0.015f, 0.92f, 0.015f), cord);
            var anchor = new GameObject("Anclaje_Arco").transform;
            anchor.SetParent(bow, false);
            anchor.localPosition = new Vector3(0f, 0f, 0.15f);
            // En la mano izquierda, vertical y con la empuñadura (el centro del arco, 15 cm por delante) en la palma.
            if (!EnemyProps.AttachToHand(rootObject, bow, false, false, new Vector3(0f, 0f, 0.15f)))
                Debug.LogWarning($"[{Tag}] El modelo no es humanoide: el arco queda junto al cuerpo.");
        }

        private static void Piece(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);
            piece.transform.SetLocalPositionAndRotation(position, rotation);
            piece.transform.localScale = scale;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
