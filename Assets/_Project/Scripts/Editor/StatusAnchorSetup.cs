using System.Linq;
using System.Text;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Anclaje_Cabeza de los prefabs de juego (#63): de ahí cuelgan los efectos de estado (aturdido, ralentizado) y el silencio de
    /// Lira. Sin él salen a 2,4 m del suelo: muy arriba sobre un soldado y metidos en la cabeza de los grandes.
    /// Uno solo por prefab, hijo de la raíz y no de un hueso (así no tiembla con la animación). Las variantes del soldado lo heredan y
    /// solo cambian su altura. Brasa y Gromm ya lo tienen (Fase2ModelIntegration.MountCompanion). Repetible.
    /// Lo llaman también Fase 2 > 1 y Fase 2 > 12, para que volver a montar un prefab no lo pierda.
    /// </summary>
    public static class StatusAnchorSetup
    {
        private const string Tag = "StatusAnchorSetup";
        private const string Prefabs = "Assets/_Project/Prefabs/";

        // Altura del ancla sobre el suelo, en metros del mundo: el alto del cuerpo medido con Measure más unos 0,3 m.
        private const float SoldierHeight = 2.10f;    // cuerpo 1,80
        private const float ArcherHeight = 2.10f;     // cuerpo 1,80
        private const float BruteHeight = 2.60f;      // cuerpo 2,30
        private const float LieutenantHeight = 2.75f; // cuerpo 2,45 (la alabarda va en otra malla y no cuenta)
        private const float KnightHeight = 2.05f;     // cuerpo 1,75
        private const float BardHeight = 1.90f;       // cuerpo 1,60

        // El soldado va primero: sus variantes heredan el ancla.
        private static readonly (string prefab, float height)[] Anchors =
        {
            ("Enemies/Soldado", SoldierHeight), ("Enemies/Arquero", ArcherHeight), ("Enemies/Bruto", BruteHeight),
            ("Enemies/Teniente", LieutenantHeight), ("Heroes/Knight", KnightHeight), ("Heroes/Bardo", BardHeight),
        };

        /// <summary>Comando: -executeMethod TheLastBeat.EditorTools.StatusAnchorSetup.PlaceAll</summary>
        [MenuItem("The Last Beat/Fase 2/15. Anclaje_Cabeza en los prefabs de juego (efectos de estado)")]
        public static void PlaceAll()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            int changed = 0;
            foreach ((string name, float _) in Anchors)
            {
                string path = Prefabs + name + ".prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!Place(root, path)) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Anclas revisadas en {Anchors.Length} prefabs; {changed} cambiados.");
        }

        /// <summary>
        /// Pone o recoloca el ancla en el contenido ya abierto de un prefab de juego. Devuelve true si cambió algo (hay que guardarlo).
        /// Los prefabs que no están en la lista se dejan como están.
        /// </summary>
        internal static bool Place(GameObject root, string path)
        {
            foreach ((string name, float height) in Anchors)
            {
                if (path != Prefabs + name + ".prefab") continue;

                // El ancla cuelga de la raíz: su Y local es la altura del mundo dividida por la escala (bruto 1,5; teniente 1,3).
                var local = new Vector3(0f, height / Mathf.Max(0.01f, root.transform.localScale.y), 0f);
                Transform anchor = root.transform.Find(StatusEffectVfx.AnchorName);
                if (anchor != null && (anchor.localPosition - local).sqrMagnitude < 0.00001f) return false;

                if (anchor == null) anchor = ModelSetupUtils.AddAnchor(root.transform, StatusEffectVfx.AnchorName, local);
                anchor.localPosition = local;
                anchor.gameObject.layer = root.layer;
                Debug.Log($"[{Tag}] {name}: {StatusEffectVfx.AnchorName} a {height:0.00} m del suelo (Y local {local.y:0.000}).");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Solo mide y escribe en la consola; no cambia nada. Comando: -executeMethod TheLastBeat.EditorTools.StatusAnchorSetup.Measure
        /// </summary>
        public static void Measure()
        {
            foreach ((string name, float _) in Anchors)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(Prefabs + name + ".prefab");
                try
                {
                    var log = new StringBuilder($"[{Tag}] MEDIDA {name}: escala de la raíz {root.transform.localScale.y:0.00}");
                    foreach (Transform child in root.transform)
                    {
                        if (!child.gameObject.activeSelf || !child.name.StartsWith("Modelo")) continue;
                        float floor = root.transform.position.y;
                        float mesh = 0f;
                        foreach (SkinnedMeshRenderer skin in child.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                        {
                            var baked = new Mesh();
                            skin.BakeMesh(baked, true);
                            Matrix4x4 place = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                            float top = baked.vertices.Length > 0 ? baked.vertices.Max(v => place.MultiplyPoint3x4(v).y) - floor : 0f;
                            log.Append($" | malla {skin.name} hasta {top:0.00}");
                            mesh = Mathf.Max(mesh, top);
                            Object.DestroyImmediate(baked);
                        }

                        foreach (Transform bone in child.GetComponentsInChildren<Transform>(false))
                        {
                            string lower = bone.name.ToLowerInvariant();
                            if (lower.EndsWith("head") || lower.EndsWith("cabeza") || lower.Contains("headtop"))
                                log.Append($" | hueso {bone.name} a {bone.position.y - floor:0.00}");
                        }

                        log.Append($" | {child.name}: cuerpo {mesh:0.00} m");
                    }

                    Debug.Log(log.ToString());
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }
    }
}
