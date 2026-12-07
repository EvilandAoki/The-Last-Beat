using System.Collections.Generic;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Core;
using TheLastBeat.Level;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// "3. Validar nivel": informe de comprobaciones del Nivel 1 v2 en la consola (✅ y ❌). No modifica la escena:
    /// para probar las barricadas cerradas hornea un NavMesh temporal con ellas incluidas y al final recarga la escena.
    /// </summary>
    internal static class Nivel1V2Validator
    {
        private const string Tag = "Nivel1V2";
        private static readonly StringBuilder Report = new StringBuilder();
        private static int failures;

        public static void Validate()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (SceneManager_Path() != Nivel1V2Builder.ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            }

            Report.Clear();
            failures = 0;
            Report.AppendLine("[Nivel1V2] Informe de validación");

            CheckCounts();
            CheckSemantics();
            NavMeshSurface main = SetupUtils.FindInScene<NavMeshSurface>();
            if (main == null || main.navMeshData == null)
            {
                Check(false, "El NavMesh está horneado (corre 2. Hornear NavMesh antes)");
            }
            else
            {
                CheckOpenPaths();
                CheckClosedArenas(main);
            }

            Report.AppendLine(failures == 0 ? "[Nivel1V2] Todo en orden." : $"[Nivel1V2] {failures} comprobación(es) con ❌.");
            if (failures == 0) Debug.Log(Report.ToString());
            else Debug.LogWarning(Report.ToString());

            // Deja la escena como estaba en disco (el horneado temporal la ensució).
            EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
        }

        private static string SceneManager_Path() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;

        private static void Check(bool ok, string text)
        {
            if (!ok) failures++;
            Report.AppendLine((ok ? "  ✅ " : "  ❌ ") + text);
        }

        private static Transform Find(string name)
        {
            foreach (Transform t in SetupUtils.FindAllInScene<Transform>())
                if (t.name == name) return t;
            return null;
        }

        private static void CheckCounts()
        {
            int flows = 0, encounters = 0;
            foreach (LevelFlow f in SetupUtils.FindAllInScene<LevelFlow>())
            {
                flows++;
                var so = new SerializedObject(f);
                if (so.FindProperty("useEncounters").boolValue) encounters++;
            }

            Check(flows == 1 && encounters == 1, $"1 LevelFlow con useEncounters = true (hay {flows}, con encuentros {encounters})");
            Check(SetupUtils.FindAllInScene<Nivel1Director>().Count == 1, "1 Nivel1Director");
            Check(SetupUtils.FindAllInScene<ArenaEncounter>().Count == 4, $"4 arenas (hay {SetupUtils.FindAllInScene<ArenaEncounter>().Count})");
            Check(SetupUtils.FindAllInScene<Barricade>().Count == 4, $"4 barricadas (hay {SetupUtils.FindAllInScene<Barricade>().Count})");
            Check(SetupUtils.FindAllInScene<ZoneTrigger>().Count == 4, $"4 triggers (hay {SetupUtils.FindAllInScene<ZoneTrigger>().Count})");
            Check(SetupUtils.FindAllInScene<GrommCompanion>().Count == 1, "1 Gromm (el demonio tanque)");
            Check(SetupUtils.FindAllInScene<TankPlaceholder>().Count == 0, "ya no queda el tanque provisional");
            Check(SetupUtils.FindAllInScene<BrasaCompanion>().Count == 1, "1 Brasa desde el inicio");
            var lieutenant = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Teniente.prefab");
            Check(lieutenant != null && lieutenant.GetComponent<Varkas>() != null, "el Teniente del pool de la arena F2 lleva a Varkas");
            Check(SetupUtils.FindAllInScene<WaveSpawner>().Count == 7, $"7 spawners (hay {SetupUtils.FindAllInScene<WaveSpawner>().Count})");
            Check(SetupUtils.FindAllInScene<VillagerPlaceholder>().Count == 8, "8 aldeanos");
            Transform limits = Find("Limites");
            Check(limits != null && limits.GetComponentsInChildren<BoxCollider>().Length == 3,
                "3 muros invisibles en los bordes del camino de entrada (Nivel v2 > Muros invisibles en los bordes)");
            Transform oldRoad = Find("A_Camino_1");
            bool oldHidden = oldRoad != null && oldRoad.TryGetComponent(out MeshRenderer oldRenderer) && !oldRenderer.enabled;
            Check(Find("Camino_Cinta") != null && Find("Bordes_Pasto") != null && oldHidden,
                "camino continuo y bordes de pasto, con los tramos viejos sin renderer (Nivel v2 > Arreglos del mapa)");
        }

        private static void CheckSemantics()
        {
            bool ok = true;
            foreach (GrommCompanion tank in SetupUtils.FindAllInScene<GrommCompanion>())
            {
                Health h = tank.GetComponent<Health>();
                ok &= tank.gameObject.layer == GameLayers.Ally && h != null && h.Team == Team.Heroes;
                ok &= tank.gameObject.layer != GameLayers.Enemy;
            }

            foreach (VillagerPlaceholder v in SetupUtils.FindAllInScene<VillagerPlaceholder>())
                ok &= v.GetComponent<Health>() == null && v.gameObject.layer != GameLayers.Enemy;
            Check(ok, "Ningún aldeano ni el tanque está en el bando Demons ni en la capa Enemy");

            // Cada spawner tiene su WaveData, su pool y puntos de aparición.
            bool spawnersOk = true;
            foreach (WaveSpawner s in SetupUtils.FindAllInScene<WaveSpawner>())
            {
                var so = new SerializedObject(s);
                spawnersOk &= so.FindProperty("data").objectReferenceValue != null && so.FindProperty("pool").objectReferenceValue != null
                              && so.FindProperty("spawnPointsRoot").objectReferenceValue != null && !so.FindProperty("autoStart").boolValue;
            }

            Check(spawnersOk, "Todos los spawners tienen WaveData, pool y puntos, y AutoStart apagado");

            // Los arqueros se mezclan en la 2.ª etapa de cada arena: 4 hordas con extraCount y su spawner con el segundo pool.
            int mixed = 0;
            bool mixOk = true;
            foreach (WaveSpawner s in SetupUtils.FindAllInScene<WaveSpawner>())
            {
                var so = new SerializedObject(s);
                var data = so.FindProperty("data").objectReferenceValue as WaveData;
                bool hasExtraPool = so.FindProperty("extraPool").objectReferenceValue != null;
                bool hasExtras = false;
                if (data != null) foreach (Wave w in data.waves) hasExtras |= w.extraCount > 0;
                if (hasExtras) mixed++;
                mixOk &= !hasExtras || hasExtraPool;
            }

            int heavyMixed = 0;
            bool heavyOk = true;
            foreach (WaveSpawner s in SetupUtils.FindAllInScene<WaveSpawner>())
            {
                var so = new SerializedObject(s);
                var data = so.FindProperty("data").objectReferenceValue as WaveData;
                bool hasHeavyPool = so.FindProperty("heavyPool").objectReferenceValue != null;
                bool hasHeavy = false;
                if (data != null) foreach (Wave w in data.waves) hasHeavy |= w.heavyCount > 0;
                if (hasHeavy) heavyMixed++;
                heavyOk &= !hasHeavy || hasHeavyPool;
            }

            Check(heavyOk && heavyMixed == 2, $"Un bruto más en los refuerzos del rescate y en los adds del teniente, con el pool de brutos en su spawner (hay {heavyMixed})");
            Check(mixOk && mixed == 4, $"Los arqueros van mezclados en 4 hordas (2.ª etapa de cada arena) y sus spawners tienen el pool de arqueros (hay {mixed})");
        }

        private static Vector3 P(string name)
        {
            Transform t = Find(name);
            if (t == null)
            {
                Check(false, $"Existe el punto '{name}'");
                return Vector3.zero;
            }

            return t.position;
        }

        private static List<Transform> Spawns(params string[] spawnerNames)
        {
            var list = new List<Transform>();
            foreach (string name in spawnerNames)
            {
                Transform root = Find("Spawns_" + name);
                if (root == null)
                {
                    Check(false, $"Existe Spawns_{name}");
                    continue;
                }

                foreach (Transform child in root) list.Add(child);
            }

            return list;
        }

        private static bool OnNavMesh(Vector3 p, float range, out Vector3 snapped)
        {
            bool ok = NavMesh.SamplePosition(p, out NavMeshHit hit, range, NavMesh.AllAreas);
            snapped = hit.position;
            return ok;
        }

        private static bool Reachable(Vector3 from, Vector3 to)
        {
            if (!OnNavMesh(from, 4f, out Vector3 a) || !OnNavMesh(to, 4f, out Vector3 b)) return false;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private static void CheckOpenPaths()
        {
            Vector3 start = P("Inicio_Caballero");

            bool spawnsOk = true;
            var all = Spawns("B_Soldados", "D_Soldados", "D_Brutos", "F1_Tanque", "F1_Callejones", "F2_Teniente", "F2_Adds");
            foreach (Transform t in all)
            {
                if (!NavMesh.SamplePosition(t.position, out _, 4f, NavMesh.AllAreas))
                {
                    spawnsOk = false;
                    Report.AppendLine($"     sin NavMesh a 4 m: {t.name} {t.position}");
                }
            }

            Check(spawnsOk && all.Count == 16, $"Los {all.Count} spawns tienen NavMesh a 4 m o menos");

            bool pathsOk = true;
            foreach (Transform t in all)
                if (!Reachable(start, t.position))
                {
                    pathsOk = false;
                    Report.AppendLine($"     sin camino desde el inicio: {t.name}");
                }

            Check(pathsOk, "Con las barricadas abiertas hay camino completo desde el inicio hasta cada spawn");

            bool keyOk = true;
            foreach (string n in new[] { "PuntoBardo", "PuntoTanque", "PuntoTanqueFinal", "EntradaAldeanos_O", "EntradaAldeanos_E", "Publico_1", "Publico_4", "Publico_8" })
                if (!Reachable(start, P(n)))
                {
                    keyOk = false;
                    Report.AppendLine($"     sin camino desde el inicio: {n}");
                }

            Check(keyOk, "Hay camino completo desde el inicio hasta la tarima (PuntoBardo), el tanque, el público y los callejones");
            Check(OnNavMesh(P("PuntoBardo"), 0.5f, out _), "PuntoBardo está sobre el NavMesh de la tarima");
            Check(!NavMesh.SamplePosition(new Vector3(10f, 0f, 22f), out _, 0.5f, NavMesh.AllAreas) &&
                  !NavMesh.SamplePosition(new Vector3(-20f, 0f, 22f), out _, 0.5f, NavMesh.AllAreas), "El agua del río no tiene NavMesh");
            Check(OnNavMesh(new Vector3(0f, 0.55f, 22f), 0.3f, out _), "El puente tiene NavMesh");
        }

        private static void CheckClosedArenas(NavMeshSurface main)
        {
            // Hornea en memoria con las barricadas (cerradas, como las deja el builder) incluidas: pasan a la capa Ground un momento.
            var barricades = SetupUtils.FindAllInScene<Barricade>();
            var original = new Dictionary<Barricade, int>();
            foreach (Barricade b in barricades)
            {
                original[b] = b.gameObject.layer;
                b.gameObject.layer = GameLayers.Ground;
            }

            main.ignoreNavMeshObstacle = false; // los objetos con NavMeshObstacle (las barricadas) solo entran al horneado así
            main.BuildNavMesh(); // reemplaza los datos en memoria; la escena se recarga desde disco al terminar

            Check(AllBlocked(Spawns("B_Soldados"), new Vector3(0f, 0f, -18f)), "Con Barricada_Mercado_N cerrada, los spawns de la arena B no llegan a la calle mayor");
            Check(AllBlocked(Spawns("D_Soldados"), new Vector3(0f, 0f, 17.5f)), "Con Barricada_Patio_N cerrada, los spawns de la arena D no llegan al puente");
            Check(AllBlocked(Spawns("D_Brutos"), new Vector3(0f, 0f, 0f)), "Con Barricada_Brutos cerrada, los brutos no llegan al patio (se abre al salir)");
            Check(AllBlocked(Spawns("F1_Tanque", "F1_Callejones", "F2_Teniente", "F2_Adds"), new Vector3(0f, 0f, 27f)),
                "Con Barricada_Puente cerrada, los spawns de la plaza no llegan al puente");
            Check(AllReach(Spawns("D_Soldados"), new Vector3(0f, 0f, -10f)), "Los spawns de la arena D sí llegan al patio y a la calle mayor (el jugador no queda aislado)");

            foreach (var kv in original) kv.Key.gameObject.layer = kv.Value;
        }

        private static bool AllBlocked(List<Transform> from, Vector3 target)
        {
            if (from.Count == 0) return false;
            foreach (Transform t in from)
                if (Reachable(t.position, target)) return false;
            return true;
        }

        private static bool AllReach(List<Transform> from, Vector3 target)
        {
            if (from.Count == 0) return false;
            foreach (Transform t in from)
                if (!Reachable(t.position, target)) return false;
            return true;
        }
    }
}
