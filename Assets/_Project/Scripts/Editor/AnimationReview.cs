using System.Collections.Generic;
using System.Linq;
using System.Text;
using TheLastBeat.Abilities;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Revisor de lo que entrega la línea C (arte 3D y animación), contra lo que el código espera (tareas K1, K2, K3, #43 a #47 y S1).
    /// Menú: The Last Beat > Fase 2 > 10. Revisar animaciones y modelos entregados. Escribe Logs/revision_animaciones.md y un resumen en la
    /// consola. No modifica nada. Es para que quien entrega sepa si lo suyo está completo, y para que la línea A ajuste el combate (S1)
    /// con datos. Cada fila sale ✅ (bien), ❌ (hay que corregirlo), ⚠️ (revisar a mano) o ⏳ (todavía no se entregó).
    /// Las reglas salen de docs/ARTE_Y_AUDIO.md (sección 6) y de los «Hecho cuando» de cada tarea.
    /// </summary>
    public static class AnimationReview
    {
        private const string Tag = "AnimationReview";
        public const string ReportPath = "Logs/revision_animaciones.md";

        private const string HeroController = "Assets/_Project/Art/Models/Hero/Hero.controller";
        private const string BardController = "Assets/_Project/Art/Models/Bard/Bard.controller";
        private const string SoldierController = "Assets/_Project/Art/Models/Soldado/Soldado.controller";
        private const string KnightPrefab = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string BardPrefab = "Assets/_Project/Prefabs/Heroes/Bardo.prefab";
        private const string SoldierPrefab = "Assets/_Project/Prefabs/Enemies/Soldado.prefab";
        private const string ModelsFolder = "Assets/_Project/Prefabs/Modelos";
        private const long SoldierTriangleBudget = 13500; // lo que pesa hoy: no puede subir (K3)
        private const long HeroTriangleBudget = 20000;    // #43 y #44 (Brasa, Gromm, Varkas) y la bardo (K2)
        private const long KnightTriangleBudget = 30000;  // lo que pesa hoy (27 306): K1 no fija un número, solo que no suba mucho

        private static readonly string[] KnightStates = { "Idle", "Run", "Light1", "Light2", "Heavy1", "Heavy2", "Spin", "Charge", "Hit", "Die" };
        private static readonly string[] KnightAttackStates = { "Light1", "Light2", "Heavy1", "Heavy2" };
        private static readonly string[] BardParameters = { "Speed", "Singing", "Hit", "Die", "Note", "BassDrop", "DanceFloor" }; // `Attack` salió de la lista: ningún código lo usa (la Nota es el ataque)
        private static readonly string[] BardLayers = { "Tocar", "Ataque", "Habilidades" };

        // Cuántos fotogramas tenían los clips de la bardo cuando se fijaron los instantes de BardActionMoments.
        private static readonly (string state, int frames, float moment)[] BardClips =
        {
            ("Note", 15, 0.43f), ("BassDrop", 37, 0.39f), ("DanceFloor", 41, 0.525f),
        };

        private sealed class Report
        {
            public readonly StringBuilder Text = new StringBuilder();
            public int Ok, Fail, Warn, Pending;

            public void Section(string title) => Text.AppendLine().AppendLine("## " + title);
            public void Good(string s) { Ok++; Text.AppendLine("- ✅ " + s); }
            public void Bad(string s) { Fail++; Text.AppendLine("- ❌ " + s); }
            public void Maybe(string s) { Warn++; Text.AppendLine("- ⚠️ " + s); }
            public void Later(string s) { Pending++; Text.AppendLine("- ⏳ " + s); }
            public void Check(bool ok, string good, string bad) { if (ok) Good(good); else Bad(bad); }
        }

        [MenuItem("The Last Beat/Fase 2/10. Revisar animaciones y modelos entregados")]
        public static void Run()
        {
            Report r = Build();
            Write(r);
            string summary = $"[{Tag}] {r.Ok} bien, {r.Fail} por corregir, {r.Warn} por revisar a mano, {r.Pending} sin entregar. Informe: {ReportPath}";
            if (r.Fail > 0) Debug.LogWarning(summary);
            else Debug.Log(summary);
        }

        /// <summary>Para batchmode: -executeMethod TheLastBeat.EditorTools.AnimationReview.RunBatch. Sale con 1 si algo está por corregir.</summary>
        public static void RunBatch()
        {
            Report r = Build();
            Write(r);
            EditorApplication.Exit(r.Fail == 0 ? 0 : 1);
        }

        private static void Write(Report r)
        {
            string header = $"# Revisión de animaciones y modelos\n\nGenerada el {System.DateTime.Now:yyyy-MM-dd HH:mm}. " +
                            $"**{r.Ok} bien · {r.Fail} por corregir · {r.Warn} por revisar a mano · {r.Pending} sin entregar.**\n" +
                            "Las reglas están en `docs/ARTE_Y_AUDIO.md` (sección 6) y en cada tarea (K1, K2, K3, #43 a #47).\n";
            System.IO.Directory.CreateDirectory("Logs");
            System.IO.File.WriteAllText(ReportPath, header + r.Text);
        }

        private static Report Build()
        {
            var r = new Report();
            ReviewKnight(r);
            ReviewBard(r);
            ReviewSoldier(r);
            ReviewNewCharacters(r);
            return r;
        }

        /// <summary>El controller que de verdad usa el prefab (el del Animator de su modelo), o null si no tiene Animator.</summary>
        private static AnimatorController ControllerOf(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return null;
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            if (animator == null) return null;
            RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
            if (runtime is AnimatorOverrideController overrideController) runtime = overrideController.runtimeAnimatorController;
            return runtime as AnimatorController;
        }

        /// <summary>
        /// La explosión del Giro (GiroConExplosion.explosionState) pide el estado SpinFinish, que la línea C dejó solo en Caballero.controller; el controller que usa
        /// el juego es Hero.controller. Copia ese estado (con su clip) a Hero.controller si falta. Menú: The Last Beat > Fase 2 > 11. Integrar SpinFinish en el Hero.controller.
        /// </summary>
        [MenuItem("The Last Beat/Fase 2/11. Integrar SpinFinish en el Hero.controller")]
        public static void FixKnightSpinFinish()
        {
            var hero = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroController);
            var model = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/Models/Caballero/Caballero.controller");
            if (hero == null || model == null) { Debug.LogError($"[{Tag}] Faltan Hero.controller o Caballero.controller."); return; }
            if (StatesByName(hero).ContainsKey("SpinFinish")) { Debug.Log($"[{Tag}] Hero.controller ya tiene SpinFinish."); return; }
            if (!StatesByName(model).TryGetValue("SpinFinish", out AnimatorState source) || source.motion == null)
            {
                Debug.LogError($"[{Tag}] Caballero.controller no tiene un estado SpinFinish con clip.");
                return;
            }

            AnimatorState created = hero.layers[0].stateMachine.AddState("SpinFinish");
            created.motion = source.motion;
            created.speed = source.speed;
            created.writeDefaultValues = source.writeDefaultValues;
            EditorUtility.SetDirty(hero);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Hero.controller: añadido el estado SpinFinish con el clip «{source.motion.name}».");
        }

        // ---------------------------------------------------------------- K1 · el caballero

        private static void ReviewKnight(Report r)
        {
            AnimatorController controller = ControllerOf(KnightPrefab) ?? AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroController);
            r.Section($"K1 · Caballero ({(controller != null ? controller.name : "sin controller")}.controller)");
            if (controller == null) { r.Bad($"El prefab del caballero no tiene Animator con controller ni existe {HeroController}."); return; }

            RequireParameters(r, controller, new[] { ("Speed", AnimatorControllerParameterType.Float), ("MoveX", AnimatorControllerParameterType.Float), ("MoveZ", AnimatorControllerParameterType.Float) });
            var states = StatesByName(controller);
            string missing = string.Join(", ", KnightStates.Where(s => !states.ContainsKey(s)));
            r.Check(missing.Length == 0, "Conserva los 10 estados (Idle, Run, Light1, Light2, Heavy1, Heavy2, Spin, Charge, Hit y Die)", $"Faltan estados: {missing}");

            foreach (string name in KnightAttackStates)
            {
                if (!states.TryGetValue(name, out AnimatorState state)) continue;
                AnimationClip clip = ClipOf(state);
                if (clip == null) { r.Bad($"{name}: el estado no tiene clip."); continue; }
                float time = EventTime(clip, "OnHit");
                if (time < 0f) r.Bad($"{name} (clip «{clip.name}»): **sin el evento `OnHit`** en el frame del golpe; sin él, el ataque no hace daño.");
                else if (time > clip.length) r.Bad($"{name}: el evento `OnHit` está en {time:0.00} s, pasado el final del clip ({clip.length:0.00} s).");
                else r.Good($"{name}: `OnHit` a los {time:0.00} s de {clip.length:0.00} s ({Frames(clip, time):0} de {Frames(clip):0} fotogramas)");
            }

            // Los tiempos de las habilidades en sus assets (S1): el Giro dura lo que su animación y la Embestida avanza sin patinar.
            foreach (string guid in AssetDatabase.FindAssets("t:AbilityData", new[] { "Assets/_Project/ScriptableObjects/Abilities" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<AbilityData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                foreach (string field in new[] { "animatorState", "endAnimatorState", "explosionState" })
                {
                    var property = new SerializedObject(data).FindProperty(field);
                    if (property == null || string.IsNullOrEmpty(property.stringValue)) continue;
                    if (!states.ContainsKey(property.stringValue))
                        r.Bad($"La habilidad «{data.name}» usa el estado `{property.stringValue}` ({field}) y el controller no lo tiene.");
                }

                if (data is SpinAbilityData spin && states.TryGetValue(StateOf(spin, "animatorState"), out AnimatorState spinState) && ClipOf(spinState) != null)
                {
                    float clip = ClipOf(spinState).length;
                    if (ClipOf(spinState).isLooping) r.Good($"Giro: la animación está en bucle, sirve para los {spin.spinDuration:0.00} s de `spinDuration`");
                    else if (Mathf.Abs(clip - spin.spinDuration) <= 0.25f) r.Good($"Giro: la animación ({clip:0.00} s) dura lo que `spinDuration` ({spin.spinDuration:0.00} s)");
                    else r.Maybe($"Giro: la animación dura {clip:0.00} s y `spinDuration` es {spin.spinDuration:0.00} s → ajustar en {data.name}.asset (tarea S1)");
                }

                if (data is ChargeAbilityData charge && states.TryGetValue(StateOf(charge, "animatorState"), out AnimatorState chargeState) && ClipOf(chargeState) != null)
                {
                    float clip = ClipOf(chargeState).length;
                    float total = charge.windup + charge.chargeDuration + charge.recovery;
                    if (Mathf.Abs(clip - total) <= 0.3f) r.Good($"Embestida: la animación ({clip:0.00} s) cubre la anticipación, la carga y la recuperación ({total:0.00} s)");
                    else r.Maybe($"Embestida: la animación dura {clip:0.00} s y la habilidad {total:0.00} s (anticipación {charge.windup:0.00} + carga {charge.chargeDuration:0.00} + recuperación {charge.recovery:0.00}) → ajustar en {data.name}.asset (S1)");
                }
            }

            ReviewPrefab(r, KnightPrefab, "Caballero", KnightTriangleBudget, 1.8f, 0.4f, null);
        }

        // ---------------------------------------------------------------- K2 · la bardo

        private static void ReviewBard(Report r)
        {
            AnimatorController controller = ControllerOf(BardPrefab) ?? AssetDatabase.LoadAssetAtPath<AnimatorController>(BardController);
            r.Section($"K2 · Bardo ({(controller != null ? controller.name : "sin controller")}.controller)");
            if (controller == null) { r.Bad($"El prefab de la bardo no tiene Animator con controller ni existe {BardController}."); return; }

            var wanted = new List<(string, AnimatorControllerParameterType)>();
            foreach (string p in BardParameters)
                wanted.Add((p, p == "Speed" ? AnimatorControllerParameterType.Float : p == "Singing" ? AnimatorControllerParameterType.Bool : AnimatorControllerParameterType.Trigger));
            RequireParameters(r, controller, wanted.ToArray());

            string missingLayers = string.Join(", ", BardLayers.Where(l => controller.layers.All(x => x.name != l)));
            r.Check(missingLayers.Length == 0, "Conserva las capas Tocar, Ataque y Habilidades", $"Faltan capas: {missingLayers}");

            var states = StatesByName(controller);
            foreach (var (state, frames, moment) in BardClips)
            {
                if (!states.TryGetValue(state, out AnimatorState s)) { r.Bad($"Falta el estado `{state}`."); continue; }
                AnimationClip clip = ClipOf(s);
                if (clip == null) { r.Bad($"`{state}` no tiene clip."); continue; }
                float now = Frames(clip);
                if (Mathf.Abs(now - frames) <= frames * 0.1f) r.Good($"{state}: {now:0} fotogramas (antes {frames}); el instante del efecto sigue en {moment * now:0} ({moment:0.###} del clip)");
                else r.Maybe($"{state}: ahora tiene {now:0} fotogramas (antes {frames}). `BardActionMoments` marca el efecto en {moment:0.###} del clip: **revisar a qué fotograma queda el gesto** y cambiar el valor (tarea S1)");
            }

            foreach (string path in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Project/Art/Models/Bard/Clips" }).Select(AssetDatabase.GUIDToAssetPath))
                if (AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Any())
                    r.Maybe($"{System.IO.Path.GetFileName(path)}: el archivo de la animación **lleva malla**; los clips se guardan sin malla para que el repositorio pese poco");
            ReviewPrefab(r, BardPrefab, "Bardo", HeroTriangleBudget, 0f, 0f, null);
        }

        // ---------------------------------------------------------------- K3 · el soldado

        private static void ReviewSoldier(Report r)
        {
            AnimatorController controller = ControllerOf(SoldierPrefab) ?? AssetDatabase.LoadAssetAtPath<AnimatorController>(SoldierController);
            r.Section($"K3 · Soldado ({(controller != null ? controller.name : "sin controller")}.controller)");
            if (controller == null) { r.Bad($"El prefab del soldado no tiene Animator con controller ni existe {SoldierController}."); return; }

            RequireParameters(r, controller, new[] { ("Speed", AnimatorControllerParameterType.Float), ("Attack", AnimatorControllerParameterType.Trigger),
                ("Hit", AnimatorControllerParameterType.Trigger), ("Die", AnimatorControllerParameterType.Trigger) });

            float windup = 0.6f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefab);
            var soldier = prefab != null ? prefab.GetComponent<TheLastBeat.Enemies.EnemySoldier>() : null;
            if (soldier != null) windup = new SerializedObject(soldier).FindProperty("windupTime").floatValue;

            var states = StatesByName(controller);
            if (states.TryGetValue("Attack", out AnimatorState attack) && ClipOf(attack) != null)
            {
                AnimationClip clip = ClipOf(attack);
                float strike = EventTime(clip, "OnHit");
                if (strike >= 0f)
                {
                    if (Mathf.Abs(strike - windup) <= 0.15f) r.Good($"Attack: el golpe del clip sale a los {strike:0.00} s y el aviso del soldado dura {windup:0.00} s");
                    else r.Maybe($"Attack: el golpe del clip sale a los {strike:0.00} s y el aviso dura {windup:0.00} s (`windupTime`): **la anticipación debe durar lo mismo** para que el jugador lo vea venir (K3)");
                }
                else if (clip.length >= windup) r.Maybe($"Attack: el clip dura {clip.length:0.00} s y el soldado golpea a los {windup:0.00} s; sin evento `OnHit` no se puede comprobar que la anticipación coincida: **ponle uno** en el frame del golpe");
                else r.Bad($"Attack: el clip dura {clip.length:0.00} s, menos que el aviso del soldado ({windup:0.00} s).");
            }
            else r.Bad("Falta el estado `Attack` con su clip.");

            ReviewPrefab(r, SoldierPrefab, "Soldado", SoldierTriangleBudget, 0f, 0f, null);
            if (prefab != null)
            {
                long tris = Triangles(prefab);
                if (tris > 8000) r.Maybe($"Soldado: {tris} triángulos. Con 30 en pantalla pesa mucho; el objetivo propuesto es 5 000 o menos (docs/RENDIMIENTO.md)");
            }
        }

        // ---------------------------------------------------------------- #43 a #47 · personajes nuevos

        private static void ReviewNewCharacters(Report r)
        {
            r.Section("#43 a #47 · Personajes nuevos");
            var sheets = new[]
            {
                ("Brasa", "Assets/_Project/Prefabs/Heroes/Brasa.prefab", new[] { "Speed:f", "Hit:t", "Die:t", "Spark:t", "FireballCast:t", "FireballThrow:t", "CurtainCast:t", "CastInterrupted:t" },
                    new[] { "Anclaje_PuntaBaculo", "Anclaje_Cabeza" }),
                ("Gromm", "Assets/_Project/Prefabs/Heroes/Gromm.prefab", new[] { "Speed:f", "Hit:t", "Die:t", "Beat:t", "Quake:t", "Wall:t", "Kneel:b" },
                    new[] { "Anclaje_PunoIzq", "Anclaje_PunoDer", "Anclaje_Cabeza" }),
            };

            foreach (var (name, path, parameters, anchors) in sheets)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { r.Bad($"{name}: no existe {path}."); continue; }
                Animator animator = prefab.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.runtimeAnimatorController == null)
                    r.Later($"{name}: el modelo es el provisional (sin Animator). Cuando llegue el definitivo, el controller debe traer: {string.Join(", ", parameters.Select(Pretty))}");
                else CheckAnimatorParameters(r, name, animator.runtimeAnimatorController as AnimatorController, parameters);
                string missingAnchors = string.Join(", ", anchors.Where(a => FindDeep(prefab.transform, a) == null));
                r.Check(missingAnchors.Length == 0, $"{name}: tiene los anclajes de efectos ({string.Join(", ", anchors)})", $"{name}: faltan los anclajes {missingAnchors} (hijos vacíos del prefab, para los efectos)");
                ReviewPrefab(r, path, name, HeroTriangleBudget, 0f, 0f, null);
            }

            // Los prefabs de modelo de la línea C (#43 a #47): Prefabs/Modelos, con los parámetros de docs/ARTE_Y_AUDIO.md (sección 6).
            var models = new[]
            {
                ("Caballero", new[] { "Speed:f" }, new[] { "Anclaje_Cabeza" }),
                ("Bardo", new[] { "Speed:f", "Hit:t", "Die:t" }, new[] { "Anclaje_Cabeza" }),
                ("Soldado", new[] { "Speed:f", "Attack:t", "Hit:t", "Die:t" }, new[] { "Anclaje_Cabeza" }),
                ("Brasa", new[] { "Speed:f", "Hit:t", "Die:t", "Spark:t", "FireballCast:t", "FireballThrow:t", "CurtainCast:t", "CastInterrupted:t" },
                    new[] { "Anclaje_PuntaBaculo", "Anclaje_Cabeza" }),
                ("Gromm", new[] { "Speed:f", "Hit:t", "Die:t", "Beat:t", "Quake:t", "Wall:t", "Kneel:b" },
                    new[] { "Anclaje_PunoIzq", "Anclaje_PunoDer", "Anclaje_Cabeza" }),
                ("Arquero", new[] { "Speed:f", "Attack:t", "Hit:t", "Die:t", "Aim:t", "Rain:t", "Retreat:t" }, new[] { "Anclaje_Arco", "Anclaje_Cabeza" }),
                ("Bruto", new[] { "Speed:f", "Attack:t", "Hit:t", "Die:t", "Charge:t", "Stunned:t" }, new[] { "Anclaje_Maza", "Anclaje_Cabeza" }),
                ("Varkas", new[] { "Speed:f", "Hit:t", "Die:t", "Sweep:t", "Lance:t", "Silence:t", "Leap:t", "PhaseChange:t" }, new[] { "Anclaje_Alabarda", "Anclaje_Cabeza" }),
                ("Aldeano", new[] { "Speed:f", "Cower:b", "Push:b", "Celebrate:t" }, new[] { "Anclaje_Cabeza" }),
            };
            foreach (var (file, parameters, anchors) in models)
            {
                string path = $"{ModelsFolder}/{file}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { r.Later($"Modelo {file}: todavía no hay {path}"); continue; }
                AnimatorController controller = ControllerOf(path);
                if (controller == null) r.Bad($"Modelo {file}: el prefab no tiene Animator con controller.");
                else CheckAnimatorParameters(r, $"Modelo {file} ({controller.name}.controller)", controller, parameters);
                string missingAnchors = string.Join(", ", anchors.Where(x => FindDeep(prefab.transform, x) == null));
                r.Check(missingAnchors.Length == 0, $"Modelo {file}: tiene los anclajes {string.Join(", ", anchors)}", $"Modelo {file}: faltan los anclajes {missingAnchors} (hijos vacíos del modelo, para los efectos)");
                r.Check(prefab.GetComponentsInChildren<Collider>(true).Length == 0, $"Modelo {file}: sin colliders", $"Modelo {file}: lleva colliders; el collider es del padre del prefab de juego");
                long tris = Triangles(prefab);
                long budget = file == "Soldado" || file == "Arquero" || file == "Bruto" || file == "Aldeano" ? 8000 : 20000;
                r.Check(tris <= budget, $"Modelo {file}: {tris} triángulos (presupuesto {budget})", $"Modelo {file}: {tris} triángulos, pasa del presupuesto de {budget}");
            }

            foreach (string enemy in new[] { "Bruto", "Teniente" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Enemies/{enemy}.prefab");
                var soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPrefab);
                if (prefab == null) continue;
                bool sameModel = Triangles(prefab) == Triangles(soldierPrefab);
                if (sameModel) r.Later($"{enemy}: sigue siendo el soldado agrandado (cambiar el hijo del modelo en la variante cuando llegue el modelo nuevo)");
                else r.Good($"{enemy}: ya tiene un modelo propio ({Triangles(prefab)} triángulos)");
            }
        }

        // ---------------------------------------------------------------- Ayudas

        private static void RequireParameters(Report r, AnimatorController controller, (string name, AnimatorControllerParameterType type)[] wanted)
        {
            var missing = new List<string>();
            var wrong = new List<string>();
            foreach (var (name, type) in wanted)
            {
                AnimatorControllerParameter p = controller.parameters.FirstOrDefault(x => x.name == name);
                if (p == null) missing.Add(name);
                else if (p.type != type) wrong.Add($"{name} (es {p.type}, debe ser {type})");
            }

            if (missing.Count == 0 && wrong.Count == 0) r.Good($"Parámetros: {string.Join(", ", wanted.Select(w => w.name))}");
            if (missing.Count > 0) r.Bad($"Faltan parámetros: {string.Join(", ", missing)}");
            if (wrong.Count > 0) r.Bad($"Parámetros con el tipo equivocado: {string.Join(", ", wrong)}");
        }

        private static void CheckAnimatorParameters(Report r, string name, AnimatorController controller, string[] parameters)
        {
            if (controller == null) { r.Maybe($"{name}: el controller no es un AnimatorController del proyecto, revisarlo a mano"); return; }
            var wanted = parameters.Select(p => (p.Split(':')[0], TypeOf(p.Split(':')[1]))).ToArray();
            RequireParameters(r, controller, wanted);
        }

        private static AnimatorControllerParameterType TypeOf(string code) =>
            code == "f" ? AnimatorControllerParameterType.Float : code == "b" ? AnimatorControllerParameterType.Bool : AnimatorControllerParameterType.Trigger;

        private static string Pretty(string p) => p.Split(':')[0] + (p.EndsWith(":f") ? " (float)" : p.EndsWith(":b") ? " (bool)" : " (trigger)");

        private static Dictionary<string, AnimatorState> StatesByName(AnimatorController controller)
        {
            var map = new Dictionary<string, AnimatorState>();
            foreach (AnimatorControllerLayer layer in controller.layers) Collect(layer.stateMachine, map);
            return map;
        }

        private static void Collect(AnimatorStateMachine machine, Dictionary<string, AnimatorState> map)
        {
            foreach (ChildAnimatorState child in machine.states) if (!map.ContainsKey(child.state.name)) map[child.state.name] = child.state;
            foreach (ChildAnimatorStateMachine sub in machine.stateMachines) Collect(sub.stateMachine, map);
        }

        private static AnimationClip ClipOf(AnimatorState state)
        {
            if (state.motion is AnimationClip clip) return clip;
            if (state.motion is BlendTree tree)
                foreach (ChildMotion child in tree.children) if (child.motion is AnimationClip c) return c;
            return null;
        }

        private static float EventTime(AnimationClip clip, string function)
        {
            foreach (AnimationEvent e in AnimationUtility.GetAnimationEvents(clip)) if (e.functionName == function) return e.time;
            return -1f;
        }

        private static float Frames(AnimationClip clip, float time = -1f) => (time < 0f ? clip.length : time) * clip.frameRate;

        private static string StateOf(Object asset, string field)
        {
            var p = new SerializedObject(asset).FindProperty(field);
            return p != null ? p.stringValue : string.Empty;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static long Triangles(GameObject prefab)
        {
            long tris = 0;
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;
                Mesh mesh = renderer is SkinnedMeshRenderer smr ? smr.sharedMesh : renderer.GetComponent<MeshFilter>() != null ? renderer.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh != null) tris += mesh.triangles.Length / 3;
            }

            return tris;
        }

        /// <summary>Peso (triángulos), tamaño y origen de un prefab de personaje. height = 0 no comprueba la altura.</summary>
        private static void ReviewPrefab(Report r, string path, string label, long triangleBudget, float height, float heightTolerance, string[] unused)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            long tris = Triangles(prefab);
            r.Check(tris <= triangleBudget, $"{label}: {tris} triángulos (presupuesto {triangleBudget})", $"{label}: {tris} triángulos, pasa del presupuesto de {triangleBudget}");

            if (height <= 0f) return;
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Bounds bounds = default;
                bool any = false;
                foreach (Renderer renderer in contents.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer is ParticleSystemRenderer || renderer.name.StartsWith("VFX_")) continue;
                    if (renderer.transform.parent != null && renderer.GetComponentInParent<ParticleSystem>() != null) continue;
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }

                if (!any) { r.Maybe($"{label}: no encontré una malla para medir la altura"); return; }
                float h = bounds.size.y;
                if (Mathf.Abs(h - height) <= heightTolerance) r.Good($"{label}: mide {h:0.00} m de alto con su arma (debe ser {height:0.0} m) y sus pies están a {bounds.min.y:0.00} m del origen");
                else r.Maybe($"{label}: mide {h:0.00} m y debería medir {height:0.0} m (o el modelo lleva piezas sueltas dentro del prefab); origen en y = {bounds.min.y:0.00}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
