using TheLastBeat.Level;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Lo que el guion del capítulo 1 (tarea 60) y el granero opcional (tarea 124) piden en Nivel1_v2, SIN regenerar la escena:
    ///  · T_Puerta: bajo la puerta de la muralla, de la muralla al camino; suena `llegada` (Nivel1Director.OnPuertaEntered).
    ///  · T_Puente: entre la barricada norte del patio y la rampa del puente; suena `puente` cuando el patio ya terminó
    ///    (Nivel1Director.OnPuenteEntered). No es de un solo uso: el director decide cuándo vale.
    ///  · Puntos Aldeanos_Puerta_1..4: donde los aldeanos sujetan la puerta de los brutos (Barricada_Brutos, x 12), mirándola.
    ///  · Punto Salida_Granero: en la calle mayor, junto a Escombros_3. Esos escombros tapan la boca del desvío del granero y lo
    ///    dejan aislado en el NavMesh (el caballero lo rodea por el pasto, que no es NavMesh), así que los aldeanos aparecen ahí,
    ///    como si acabaran de pasar los escombros, y de ahí caminan al patio.
    ///  · CamaraLlegada y CamaraTeniente (tarea 125): tomas apagadas, como CamaraFinal, de los estandartes de la puerta y del
    ///    portón del ayuntamiento; el director las enciende antes de llegada y de teniente.
    /// Menú: The Last Beat > Nivel v2 > Guion: puerta, puente y granero (sin regenerar). Es repetible: borra y vuelve a crear
    /// esos objetos. "1. Construir escena" también los crea.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        // Disparadores del guion: nombre, centro (x, z), tamaño (x, z), alto 4 m.
        private static readonly (string name, float x, float z, float sx, float sz)[] GuionTriggers =
        {
            ("T_Puerta", 0f, -48.5f, 14f, 4f),  // de la cara de la muralla (z -46,5) hacia el camino: no se entra a la puerta sin pisarlo
            ("T_Puente", 0f, 17.5f, 7f, 2f),    // entre Barricada_Patio_N (z 16) y la rampa del puente (z 18,5)
        };

        // Puestos de los aldeanos frente a Barricada_Brutos (de z 2 a z 10, en x 12), del lado del patio.
        private static readonly Vector2[] PuestosPuerta = { new Vector2(11f, 3f), new Vector2(11f, 5f), new Vector2(11f, 7f), new Vector2(11f, 9f) };
        // Tomas (tarea 125): posición y punto al que miran. Los estandartes cuelgan en la cara sur de las torres (x ±4,5, y 4, z -47,6).
        private static readonly (string name, Vector3 pos, Vector3 look)[] Tomas =
        {
            ("CamaraLlegada", new Vector3(0f, 8f, -58f), new Vector3(0f, 4f, -47f)),
            // Desde la plaza, alta: el portón del ayuntamiento (z 63) y el camino por el que Varkas (sale en x -6) baja hacia el grupo.
            // (mira un poco por delante del portón: Varkas camina hacia el grupo y así queda en el centro, por encima del diálogo)
            ("CamaraTeniente", new Vector3(0f, 10f, 42f), new Vector3(-3.5f, 1f, 56.5f)),
        };

        private static readonly Vector3 SalidaGranero = new Vector3(-0.5f, 0f, -10.5f); // calle mayor, al este de Escombros_3

        [MenuItem("The Last Beat/Nivel v2/Guion: puerta, puente y granero (sin regenerar)")]
        public static void ApplyGuionLevel()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject root = SetupUtils.FindRoot(RootName);
            Transform gen = root != null ? root.transform.Find("Generado") : null;
            var director = Object.FindFirstObjectByType<Nivel1Director>();
            if (gen == null || director == null)
            {
                Debug.LogError($"[{Tag}] La escena no tiene {RootName}/Generado o Nivel1Director. Corre antes 1. Construir escena.");
                return;
            }

            BuildGuion(gen, director);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Guion listo: T_Puerta (llegada), T_Puente (puente), {PuestosPuerta.Length} puestos en la puerta de los brutos, " +
                      "la salida del granero y las tomas de la llegada y de Varkas, conectados a Nivel1Director. No hace falta hornear el NavMesh otra vez.");
        }

        /// <summary>Crea (o rehace) los disparadores y los puntos del guion y se los da al director.</summary>
        private static void BuildGuion(Transform gen, Nivel1Director director)
        {
            Transform triggers = FindOrGroup(gen, "Triggers");
            UnityEngine.Events.UnityAction[] actions = { director.OnPuertaEntered, director.OnPuenteEntered };
            for (int i = 0; i < GuionTriggers.Length; i++)
            {
                var t = GuionTriggers[i];
                Remove(triggers, t.name);
                var go = new GameObject(t.name);
                go.transform.SetParent(triggers, false);
                go.transform.position = new Vector3(t.x, 2f, t.z);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(t.sx, 4f, t.sz);
                var zone = go.AddComponent<ZoneTrigger>();
                SetupUtils.SetBool(zone, "once", t.name == "T_Puerta");
                UnityEventTools.AddPersistentListener(zone.OnPlayerEnter, actions[i]);
                EditorUtility.SetDirty(zone);
            }

            Transform points = FindOrGroup(gen, "Puntos");
            var spots = new Transform[PuestosPuerta.Length];
            for (int i = 0; i < PuestosPuerta.Length; i++)
            {
                string name = $"Aldeanos_Puerta_{i + 1}";
                Remove(points, name);
                spots[i] = NewPoint(points, name, new Vector3(PuestosPuerta[i].x, 0f, PuestosPuerta[i].y), Quaternion.LookRotation(Vector3.right));
            }

            Remove(points, "Salida_Granero");
            Transform exit = NewPoint(points, "Salida_Granero", SalidaGranero, Quaternion.LookRotation(Vector3.right));

            SetRefs(director, "puestosPuerta", spots);
            SetupUtils.Set(director, "salidaGranero", exit);

            foreach ((string name, Vector3 pos, Vector3 look) in Tomas)
            {
                Remove(points, name);
                var camObject = new GameObject(name);
                camObject.transform.SetParent(points, false);
                camObject.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                var cam = camObject.AddComponent<CinemachineCamera>();
                cam.Lens.FieldOfView = 45f;
                camObject.SetActive(false);
                SetupUtils.Set(director, name == "CamaraLlegada" ? "camaraLlegada" : "camaraTeniente", cam);
            }
            EditorUtility.SetDirty(director);
        }

        private static Transform FindOrGroup(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            return found != null ? found : Group(parent, name);
        }

        private static Transform NewPoint(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(position, rotation);
            return t;
        }

        private static void Remove(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            while (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
                old = parent.Find(name);
            }
        }
    }
}
