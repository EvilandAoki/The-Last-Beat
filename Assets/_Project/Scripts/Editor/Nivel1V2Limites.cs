using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Muros invisibles en los bordes del Nivel1_v2. El terreno con collider (Terreno/Pasto_Sur) termina en z -80 y en x ±34;
    /// más allá solo hay suelo de adorno (Ambiente/Entorno, sin collider), así que el caballero se caía al vacío si salía del
    /// camino de entrada hacia el sur o hacia los lados.
    ///
    /// Los muros cierran la zona A (el camino de entrada, fuera de la muralla) por el sur (z -80) y por los lados (x ±30) y se
    /// meten en las esquinas de la muralla del pueblo, así que tampoco se puede rodear el pueblo por fuera. Dentro del pueblo ya
    /// cierran la muralla y las orillas invisibles del río.
    ///  · Solo BoxCollider, sin malla ni renderer: no se ven en el juego (en la escena se ven como cajas verdes al seleccionarlas).
    ///  · Capa Ignore Raycast: frenan al CharacterController del jugador, pero no la puntería con el ratón ni las líneas de visión.
    ///    No entran al NavMesh (que solo hornea la capa Ground), así que no hace falta volver a hornearlo.
    /// Junto a las barricadas del puente (tarea 60): Barricada_Patio_N (z 16) y Barricada_Puente (z 29) solo miden el ancho del
    /// camino y el caballero las rodeaba por el pasto. Dos tramos por barricada, del extremo de la barricada a la muralla, con
    /// NavMeshObstacle (carve) para que tampoco las rodeen los enemigos ni los compañeros.
    /// Menú: The Last Beat > Nivel v2 > Muros invisibles en los bordes (sin regenerar). Es repetible: borra y vuelve a crear
    /// Generado/Limites. "1. Construir escena" también los crea.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        private const string LimitsName = "Limites";
        private const float LimitHeight = 6f;     // de y -1 a 5: más alto que cualquier empujón o embestida
        private const float LimitThickness = 1f;
        private const float LimitX = 30f;          // cara exterior de la muralla del pueblo
        private const float LimitSouthZ = -80f;    // borde sur del terreno (el caballero empieza en z -78)
        private const float LimitWallZ = -46f;     // muralla sur del pueblo
        private static readonly float[] BarricadeWallZ = { 16f, 29f }; // Barricada_Patio_N y Barricada_Puente
        private const float BarricadeHalf = 3.4f;  // las barricadas llegan a x ±3,5: el muro se mete 10 cm para no dejar rendija

        [MenuItem("The Last Beat/Nivel v2/Muros invisibles en los bordes (sin regenerar)")]
        public static void AddLimits()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject root = SetupUtils.FindRoot(RootName);
            Transform gen = root != null ? root.transform.Find("Generado") : null;
            if (gen == null)
            {
                Debug.LogError($"[{Tag}] La escena no tiene {RootName}/Generado. Corre antes 1. Construir escena.");
                return;
            }

            BuildLimits(gen);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Muros invisibles listos en {RootName}/Generado/{LimitsName}: sur (z {LimitSouthZ}) y lados (x ±{LimitX}) " +
                      "del camino de entrada, y a los lados de las barricadas del puente (z 16 y 29). No hace falta hornear el NavMesh otra vez.");
        }

        /// <summary>Crea (o rehace) Generado/Limites con los tres muros invisibles de la zona A.</summary>
        private static void BuildLimits(Transform gen)
        {
            Transform old = gen.Find(LimitsName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform g = Group(gen, LimitsName);

            float t = LimitThickness, half = t / 2f;
            float y = LimitHeight / 2f - 1f;

            // Sur: de x -31 a 31, justo por fuera del borde del terreno (cara interior en z -80).
            Limit(g, "Limite_Sur", new Vector3(0f, y, LimitSouthZ - half), new Vector3(2f * (LimitX + t), LimitHeight, t));

            // Lados: desde el muro sur hasta medio metro dentro de la esquina de la muralla, para no dejar rendija.
            float z0 = LimitSouthZ - t, z1 = LimitWallZ + 0.5f;
            foreach (float side in new[] { -1f, 1f })
                Limit(g, side < 0f ? "Limite_Oeste" : "Limite_Este", new Vector3(side * (LimitX + half), y, (z0 + z1) / 2f),
                    new Vector3(t, LimitHeight, z1 - z0));

            // A los lados de las barricadas del puente, hasta la cara interior de la muralla.
            float x0 = BarricadeHalf, x1 = LimitX - half;
            foreach (float z in BarricadeWallZ)
                foreach (float side in new[] { -1f, 1f })
                {
                    var size = new Vector3(x1 - x0, LimitHeight, t);
                    GameObject wall = Limit(g, $"Limite_Barricada_z{z:0}_{(side < 0f ? "O" : "E")}", new Vector3(side * (x0 + x1) / 2f, y, z), size);
                    var obstacle = wall.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                    obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                    obstacle.size = size;
                    obstacle.carving = true;
                    obstacle.carveOnlyStationary = true;
                }
        }

        private static GameObject Limit(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
            go.layer = ignoreRaycast >= 0 ? ignoreRaycast : 0;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
            return go;
        }
    }
}
