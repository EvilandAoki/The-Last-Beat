using System.Linq;
using TheLastBeat.DebugTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Piezas comunes de los menús que montan los modelos de la fase 2 (tareas 46 y 47): importar un FBX de Mixamo
    /// como Humanoid, importar sus clips, crear los materiales de URP, armar estados del Animator y colocar el
    /// prefab de modelo en la escena de prueba Test_47_Personajes. Cada personaje tiene su menú propio, que usa esto.
    /// Todo es repetible: reutiliza los assets que ya existen para que conserven su GUID.
    /// </summary>
    internal static class ModelSetupUtils
    {
        /// <summary>Carpeta de los prefabs de modelo: malla, materiales, Animator y arma en la mano, sin código de juego.</summary>
        internal const string ModelPrefabFolder = "Assets/_Project/Prefabs/Modelos";

        internal const string TestScenePath = "Assets/_Project/Scenes/Test_47_Personajes.unity";
        private const int TestSlots = 6;
        private const float TestSpacing = 2.4f;

        /// <summary>Cómo se importa un clip. EventTime va de 0 a 1 (así lo pide el importador); negativo = sin evento.</summary>
        internal struct ClipSpec
        {
            public string Name;
            public bool Loop;
            public bool BakeXZ;
            public string EventName;
            public float EventTime;

            public ClipSpec(string name, bool loop, bool bakeXZ, string eventName = null, float eventTime = -1f)
            {
                Name = name;
                Loop = loop;
                BakeXZ = bakeXZ;
                EventName = eventName;
                EventTime = eventTime;
            }
        }

        /// <summary>
        /// Un tramo de la toma de un FBX, en cuadros contados desde el principio de la toma; ToFrame negativo = hasta
        /// el final. El evento de Spec va de 0 a 1 dentro del tramo, no de la toma entera.
        /// </summary>
        internal struct ClipPart
        {
            public ClipSpec Spec;
            public float FromFrame;
            public float ToFrame;

            public ClipPart(ClipSpec spec, float fromFrame = 0f, float toFrame = -1f)
            {
                Spec = spec;
                FromFrame = fromFrame;
                ToFrame = toFrame;
            }
        }

        // ---------------------------------------------------------------- Modelos

        /// <summary>Configura un FBX con esqueleto de Mixamo como Humanoid con su propio avatar. false si no existe.</summary>
        internal static bool ImportHumanoid(string tag, string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[{tag}] No existe {path}.");
                return false;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();

            if (IsValidHuman(path)) return true;

            // Mapa de huesos viejo guardado en el .meta (el FBX cambió de esqueleto): se borra y Unity vuelve a mapear.
            importer.humanDescription = new HumanDescription();
            importer.SaveAndReimport();
            if (IsValidHuman(path)) return true;

            Debug.LogError($"[{tag}] Unity no pudo crear el avatar Humanoid de {path}. Ábrelo en el Inspector > Rig > Configure para ver qué hueso falta.");
            return false;
        }

        /// <summary>
        /// Modelo cuyas animaciones se hicieron solo para él (Varkas, Brasa): Generic. Unity mueve cada hueso tal como viene
        /// en el clip, sin pasarlo por los músculos de Humanoid. Esa conversión reparte a su manera el giro del brazo,
        /// el antebrazo y la mano, y con un arma larga se nota: la alabarda daba tirones. A cambio no puede usar clips
        /// de otro personaje y sus huesos se buscan por nombre (FindDeep), no con Animator.GetBoneTransform.
        /// </summary>
        internal static bool ImportGeneric(string tag, string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[{tag}] No existe {path}.");
                return false;
            }

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.sourceAvatar = null;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
            return true;
        }

        internal static Avatar LoadAvatar(string path)
        {
            return LoadSubAsset<Avatar>(path, null);
        }

        private static bool IsValidHuman(string path)
        {
            Avatar avatar = LoadAvatar(path);
            return avatar != null && avatar.isValid && avatar.isHuman;
        }

        /// <summary>Arma, carcaj o cualquier pieza sin esqueleto.</summary>
        internal static GameObject ImportStatic(string tag, string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[{tag}] No existe {path}.");
                return null;
            }

            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Altura del modelo tal como lo importa Unity, para comprobarla en el mensaje final.</summary>
        internal static float MeasureHeight(GameObject asset)
        {
            if (asset == null) return 0f;
            GameObject temp = Object.Instantiate(asset);
            try
            {
                Renderer[] renderers = temp.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return 0f;
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
                return bounds.size.y;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        // ---------------------------------------------------------------- Clips

        /// <summary>
        /// Clip descargado de Mixamo sin skin: trae el mismo esqueleto que el modelo, así que usa su avatar.
        /// </summary>
        internal static AnimationClip ImportMixamoClip(string tag, string path, Avatar modelAvatar, ClipSpec spec)
        {
            if (!ConfigureClip(tag, path, modelAvatar, false, spec)) return null;
            return LoadSubAsset<AnimationClip>(path, spec.Name);
        }

        /// <summary>
        /// Clip hecho o ajustado en Blender sobre el esqueleto de Mixamo. Usa el avatar del modelo, igual que los de
        /// Mixamo: al importar, Unity funde con la raíz el nodo "Armature" que añade Blender y la jerarquía queda igual.
        /// No se le deja crear un avatar propio: Unity lo saca del primer cuadro de la animación, que no es una pose T,
        /// lo guarda en el .meta y a partir de ahí convierte mal las piernas (rodillas que doblan al revés).
        ///
        /// Ojo si el modelo también salió de Blender con sus mallas: ahí "Armature" no se funde (hay varios objetos en
        /// la raíz) y el clip solo acepta el avatar si se exportó con esos mismos objetos; si no, cae al avatar propio.
        /// </summary>
        internal static AnimationClip ImportBlenderClip(string tag, string path, Avatar modelAvatar, ClipSpec spec)
        {
            if (modelAvatar != null && ConfigureClip(tag, path, modelAvatar, false, spec))
            {
                AnimationClip copied = LoadSubAsset<AnimationClip>(path, spec.Name);
                if (copied != null && copied.isHumanMotion) return copied;
            }

            Debug.LogError($"[{tag}] {path} no aceptó el avatar del modelo (¿otro esqueleto?). Queda con un avatar propio, " +
                           "sacado del primer cuadro del clip, y las piernas pueden verse mal. Mira el aviso de importación de ese FBX.");
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return null;
            importer.humanDescription = new HumanDescription();
            if (!ConfigureClip(tag, path, null, true, spec)) return null;
            return LoadSubAsset<AnimationClip>(path, spec.Name);
        }

        private static bool ConfigureClip(string tag, string path, Avatar avatar, bool ownAvatar, ClipSpec spec)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[{tag}] Falta {path}.");
                return false;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            if (ownAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.sourceAvatar = null;
            }
            else
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                // El mapa de huesos y la pose T son los del modelo. Se copian también a mano: si el .meta guardaba
                // un avatar propio de una importación anterior, aquí queda reemplazado.
                var source = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(avatar)) as ModelImporter;
                if (source != null) importer.humanDescription = source.humanDescription;
                importer.sourceAvatar = avatar;
            }

            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0)
            {
                // Primera importación, sin la animación leída todavía: reimportar y volver a consultar.
                importer.SaveAndReimport();
                takes = importer.defaultClipAnimations;
            }

            if (takes == null || takes.Length == 0)
            {
                Debug.LogWarning($"[{tag}] {path} no trae ninguna animación.");
                return false;
            }

            ModelImporterClipAnimation take = takes[0];
            var clip = new ModelImporterClipAnimation
            {
                name = spec.Name,
                takeName = take.takeName,
                firstFrame = take.firstFrame,
                lastFrame = take.lastFrame,
                loopTime = spec.Loop,
                loopPose = spec.Loop,
                // Al personaje lo mueve su código (NavMeshAgent), no la animación: Animator.applyRootMotion = false.
                // La rotación y la altura quedan dentro de la pose, tal como vienen en el clip. El avance horizontal
                // se descarta (correr en el sitio) salvo con BakeXZ, que lo deja en la pose: disparos y muerte.
                lockRootRotation = true,
                keepOriginalOrientation = true,
                lockRootHeightY = true,
                keepOriginalPositionY = true,
                lockRootPositionXZ = spec.BakeXZ,
                keepOriginalPositionXZ = true,
            };

            if (!string.IsNullOrEmpty(spec.EventName) && spec.EventTime >= 0f)
                clip.events = new[] { new AnimationEvent { functionName = spec.EventName, time = Mathf.Clamp01(spec.EventTime) } };

            importer.clipAnimations = new[] { clip };
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>
        /// Clip de un modelo Generic (ImportGeneric). El FBX tiene que traer la misma jerarquía que el modelo, mallas
        /// incluidas, porque cada curva busca su hueso por la ruta. Se importa sin reducir cuadros: el error que
        /// admite la reducción se suma hueso a hueso y al final de un arma larga son centímetros.
        /// No hay nodo de movimiento raíz, así que spec.BakeXZ no se usa: el clip se ve como se exportó, en el sitio
        /// (caminar y correr) o con su avance dentro (todo lo demás).
        /// </summary>
        internal static AnimationClip ImportGenericClip(string tag, string path, ClipSpec spec)
        {
            AnimationClip[] clips = ImportGenericClipParts(tag, path, new ClipPart(spec));
            return clips != null ? clips[0] : null;
        }

        /// <summary>
        /// Como ImportGenericClip, pero saca varios clips de la misma toma, uno por tramo: el casteo de un hechizo y su
        /// lanzamiento, por ejemplo, para que cada uno sea un estado del Animator con su propia velocidad. Devuelve los
        /// clips en el orden de los tramos, o null si falta el FBX, no trae animación o alguno no sale.
        /// </summary>
        internal static AnimationClip[] ImportGenericClipParts(string tag, string path, params ClipPart[] parts)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[{tag}] Falta {path}.");
                return null;
            }

            if (parts == null || parts.Length == 0) return null;

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.sourceAvatar = null;
            importer.importAnimation = true;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0)
            {
                // Primera importación, sin la animación leída todavía: reimportar y volver a consultar.
                importer.SaveAndReimport();
                takes = importer.defaultClipAnimations;
            }

            if (takes == null || takes.Length == 0)
            {
                Debug.LogWarning($"[{tag}] {path} no trae ninguna animación.");
                return null;
            }

            ModelImporterClipAnimation take = takes[0];
            var clips = new ModelImporterClipAnimation[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                ClipSpec spec = parts[i].Spec;
                // Con el tramo entero (de 0 al final) quedan los cuadros de la toma, sin tocar.
                float first = Mathf.Min(take.firstFrame + Mathf.Max(0f, parts[i].FromFrame), take.lastFrame);
                float last = parts[i].ToFrame < 0f ? take.lastFrame : Mathf.Clamp(take.firstFrame + parts[i].ToFrame, first, take.lastFrame);

                var clip = new ModelImporterClipAnimation
                {
                    name = spec.Name,
                    takeName = take.takeName,
                    firstFrame = first,
                    lastFrame = last,
                    loopTime = spec.Loop,
                };

                if (!string.IsNullOrEmpty(spec.EventName) && spec.EventTime >= 0f)
                    clip.events = new[] { new AnimationEvent { functionName = spec.EventName, time = Mathf.Clamp01(spec.EventTime) } };

                clips[i] = clip;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            var result = new AnimationClip[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                result[i] = LoadSubAsset<AnimationClip>(path, parts[i].Spec.Name);
                if (result[i] == null)
                {
                    if (parts.Length > 1) Debug.LogWarning($"[{tag}] {path} no dio el clip \"{parts[i].Spec.Name}\".");
                    return null;
                }
            }

            return result;
        }

        // ---------------------------------------------------------------- Texturas y materiales

        /// <summary>palette: textura diminuta de colores planos, sin filtrado ni compresión.</summary>
        internal static void ConfigureTexture(string path, int maxSize, bool palette = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.maxTextureSize != maxSize)
            {
                importer.maxTextureSize = maxSize;
                changed = true;
            }

            if (palette && (importer.filterMode != FilterMode.Point || importer.mipmapEnabled ||
                            importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }

            if (changed) importer.SaveAndReimport();
        }

        /// <summary>
        /// Material URP Lit con la textura, guardado junto al modelo, y remap en el importador para que sustituya al
        /// material que trae el FBX. Reutiliza el .mat si ya existe.
        /// </summary>
        internal static Material TexturedMaterial(string tag, string modelPath, string texturePath, string materialPath, float smoothness)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                Debug.LogError($"[{tag}] Falta la textura {texturePath}.");
                return null;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError($"[{tag}] No encuentro el shader Universal Render Pipeline/Lit.");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            // Los enemigos de horda comparten material: con instancing se dibujan en menos lotes.
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();

            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer != null)
            {
                Material[] embedded = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().ToArray();
                if (embedded.Length > 0)
                {
                    foreach (Material source in embedded)
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), material);
                    importer.SaveAndReimport();
                }
            }

            return material;
        }

        /// <summary>Material URP Unlit de un color, para líneas como la cuerda de un arco.</summary>
        internal static Material UnlitColorMaterial(string tag, string materialPath, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                Debug.LogError($"[{tag}] No encuentro el shader Universal Render Pipeline/Unlit.");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Asegura el material en todos los renderers del objeto, por si el remap del importador no aplicó.</summary>
        internal static void UseMaterial(GameObject target, Material material)
        {
            if (target == null || material == null) return;
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                Material[] current = renderer.sharedMaterials;
                if (current.Length > 0 && current.All(m => m == material)) continue;
                renderer.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, current.Length)).ToArray();
            }
        }

        // ---------------------------------------------------------------- Animator

        /// <summary>Controller vacío (una capa, sin estados ni parámetros). Si ya existe se vacía en sitio: conserva el GUID.</summary>
        internal static AnimatorController EmptyController(string path)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) return AnimatorController.CreateAnimatorControllerAtPath(path);

            while (controller.layers.Length > 1) controller.RemoveLayer(controller.layers.Length - 1);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states.ToArray()) machine.RemoveState(child.state);
            foreach (AnimatorStateTransition any in machine.anyStateTransitions.ToArray()) machine.RemoveAnyStateTransition(any);
            foreach (AnimatorControllerParameter parameter in controller.parameters.ToArray()) controller.RemoveParameter(parameter);
            return controller;
        }

        /// <summary>
        /// Estado al que se entra desde cualquier otro con el trigger de su mismo nombre. Con returns vuelve solo a
        /// rest cuando termina el clip; sin él se queda en el último cuadro (la muerte: el pool hace Rebind).
        /// </summary>
        internal static AnimatorState AddTriggeredState(AnimatorStateMachine machine, AnimatorState rest, string name,
            AnimationClip clip, float speed, string tag, bool canRepeat, bool returns, Vector3 position)
        {
            AnimatorState state = machine.AddState(name, position);
            state.motion = clip;
            state.speed = speed;
            if (!string.IsNullOrEmpty(tag)) state.tag = tag;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, name);
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = 0.06f;
            enter.canTransitionToSelf = canRepeat;
            if (!returns) return state;

            const float blendOut = 0.12f;
            float seconds = clip != null && speed > 0.01f ? clip.length / speed : 1f;
            AnimatorStateTransition exit = state.AddTransition(rest);
            exit.hasExitTime = true;
            exit.exitTime = Mathf.Clamp(1f - blendOut / Mathf.Max(blendOut, seconds), 0.5f, 0.98f);
            exit.hasFixedDuration = true;
            exit.duration = blendOut;
            return state;
        }

        /// <summary>Transición simple entre dos estados, sin tiempo de salida. Las condiciones se añaden al resultado.</summary>
        internal static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration = 0.12f)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            return transition;
        }

        // ---------------------------------------------------------------- Jerarquía

        /// <summary>Busca un sub-recurso dentro de un FBX. Con name = null devuelve el primero de ese tipo.</summary>
        internal static T LoadSubAsset<T>(string path, string name) where T : Object
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var candidate = asset as T;
                if (candidate == null) continue;
                if (candidate.name.StartsWith("__preview__")) continue;
                if (name == null || candidate.name == name) return candidate;
            }

            return null;
        }

        /// <summary>Primer hijo (a cualquier profundidad) cuyo nombre termina así: "mixamorig:LeftHand" termina en ":LeftHand".</summary>
        internal static Transform FindDeep(Transform root, string nameEnding)
        {
            if (root.name.EndsWith(nameEnding)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), nameEnding);
                if (found != null) return found;
            }

            return null;
        }

        /// <summary>Borra todos los objetos con ese nombre exacto bajo root (los anclajes de un montaje anterior).</summary>
        internal static void DestroyNamed(Transform root, string name)
        {
            Transform[] matches = root.GetComponentsInChildren<Transform>(true).Where(t => t != root && t.name == name).ToArray();
            foreach (Transform match in matches)
                if (match != null) Object.DestroyImmediate(match.gameObject);
        }

        internal static Transform AddAnchor(Transform parent, string name, Vector3 localPosition)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, false);
            anchor.transform.localPosition = localPosition;
            return anchor.transform;
        }

        // ---------------------------------------------------------------- Escena de prueba

        internal static ModelAnimationPreview.Step Step(string label, ModelAnimationPreview.StepKind kind, string parameter, float value, float seconds)
        {
            return new ModelAnimationPreview.Step { label = label, kind = kind, parameter = parameter, value = value, seconds = seconds };
        }

        /// <summary>
        /// Abre (o crea) Test_47_Personajes, pone el prefab de modelo en su puesto de la fila con la pasarela de
        /// animaciones y guarda. Si el modelo ya estaba, lo reemplaza. false si el usuario canceló el cambio de escena.
        /// </summary>
        internal static bool PlaceInTestScene(string tag, GameObject prefab, int slot, float yaw, string title, ModelAnimationPreview.Step[] steps)
        {
            if (!SetupUtils.NotPlaying(tag)) return false;
            if (prefab == null)
            {
                Debug.LogError($"[{tag}] No hay prefab de modelo que poner en la escena de prueba.");
                return false;
            }

            if (SceneManager.GetActiveScene().path != TestScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) != null)
                {
                    EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
                }
                else
                {
                    Scene created = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                    BuildStage();
                    EditorSceneManager.SaveScene(created, TestScenePath);
                }
            }

            Scene scene = SceneManager.GetActiveScene();
            GameObject previous = SetupUtils.FindRoot(prefab.name);
            if (previous != null) Object.DestroyImmediate(previous);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            float x = (slot - (TestSlots - 1) * 0.5f) * TestSpacing;
            instance.transform.SetPositionAndRotation(new Vector3(x, 0f, 0f), Quaternion.Euler(0f, yaw, 0f));

            var preview = instance.AddComponent<ModelAnimationPreview>();
            var serialized = new SerializedObject(preview);
            serialized.FindProperty("animator").objectReferenceValue = instance.GetComponent<Animator>();
            serialized.FindProperty("title").stringValue = title;
            SerializedProperty list = serialized.FindProperty("steps");
            list.arraySize = steps.Length;
            for (int i = 0; i < steps.Length; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("label").stringValue = steps[i].label;
                element.FindPropertyRelative("kind").enumValueIndex = (int)steps[i].kind;
                element.FindPropertyRelative("parameter").stringValue = steps[i].parameter;
                element.FindPropertyRelative("value").floatValue = steps[i].value;
                element.FindPropertyRelative("seconds").floatValue = steps[i].seconds;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            FrameCamera();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = instance;
            return true;
        }

        /// <summary>Suelo y luz de la escena de prueba recién creada (la cámara y la luz vienen con la escena nueva).</summary>
        private static void BuildStage()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Suelo";
            ground.transform.localScale = new Vector3(3f, 1f, 2f);

            Light sun = SetupUtils.FindInScene<Light>();
            if (sun != null) sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        }

        /// <summary>
        /// Cámara alta y de frente, parecida a la del juego, encuadrando los modelos que haya. Deja sitio a la
        /// derecha, que es hacia donde miran los modelos y salen sus efectos.
        /// </summary>
        private static void FrameCamera()
        {
            Camera view = SetupUtils.FindInScene<Camera>();
            var previews = SetupUtils.FindAllInScene<ModelAnimationPreview>();
            if (view == null || previews.Count == 0) return;

            float min = previews.Min(p => p.transform.position.x);
            float max = previews.Max(p => p.transform.position.x);
            var target = new Vector3((min + max) * 0.5f + 2f, 1f, 0f);
            float distance = 11f + (max - min) * 1.1f;
            Vector3 direction = Quaternion.Euler(32f, 0f, 0f) * Vector3.forward;

            view.transform.SetPositionAndRotation(target - direction * distance, Quaternion.LookRotation(direction, Vector3.up));
            view.fieldOfView = 40f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
        }
    }
}
