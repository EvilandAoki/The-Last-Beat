using System.Linq;
using TheLastBeat.DebugTools;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Instala todo lo traído del repositorio de Kevin. Menú: The Last Beat/Instalar extras de Kevin.
    ///  1. El combate de la bardo y el audio (BardCombatSetup, que incluye la capa para tocar mientras corre).
    ///  2. Reacciones al golpe según el lado en Hero.controller (clips HitLeft, HitRight y HitGut).
    ///  3. Efectos del caballero en Knight.prefab: media luna del Giro, polvo y estela de la Embestida y anillo dorado.
    ///  4. Teclas de prueba 7, 8 y 9 en Bardo.prefab.
    /// Es repetible. Abre Pueblo y la guarda.
    /// </summary>
    public static class KevinExtrasSetup
    {
        private const string Tag = "KevinExtrasSetup";
        private const string HeroControllerPath = "Assets/_Project/Art/Models/Hero/Hero.controller";
        private const string HitClipFolder = "Assets/_Project/Art/Models/Hero/Clips";
        private const string HitLayer = "Golpes";       // la capa que usa DamageAnimations
        private const float HitSpeed = 1.5f;
        private const string KnightPrefabPath = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string BardPrefabPath = "Assets/_Project/Prefabs/Heroes/Bardo.prefab";
        private const string VfxFolder = "Assets/_Project/VFX/Knight/";
        private const string RingMaterialPath = VfxFolder + "M_VFX_BuffRing.mat";
        private const string Prefix = "VFX_";           // HitFlash no hace destellar lo que empieza así

        private const float ArcRadius = 2f;
        private const float ArcHeight = 0.9f;
        private const float RingRadius = 0.9f;
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 0.85f);
        private static readonly Color DeepBlue = new Color(0.10f, 0.42f, 1f, 1f);
        private static readonly Color PaleBlue = new Color(0.85f, 0.97f, 1f, 1f);
        private static readonly Color Dust = new Color(0.62f, 0.58f, 0.52f, 0.60f);

        [MenuItem("The Last Beat/Instalar extras de Kevin")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;

            BardCombatSetup.Run();
            InstallHitReactions();
            EditPrefab(KnightPrefabPath, InstallKnightVfx);
            EditPrefab(BardPrefabPath, root =>
            {
                if (root.GetComponent<BardAbilityTester>() == null) root.AddComponent<BardAbilityTester>();
            });
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Listo: sonidos, combate de la bardo, reacciones al golpe y efectos del caballero instalados.");
        }

        // ---------------------------------------------------------------- Reacciones al golpe

        /// <summary>Lo llaman también los menús que rehacen Hero.controller.</summary>
        internal static void InstallHitReactions()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroControllerPath);
            AnimatorControllerLayer layer = controller != null ? controller.layers.FirstOrDefault(l => l.name == HitLayer) : null;
            if (layer == null)
            {
                Debug.LogWarning($"[{Tag}] {HeroControllerPath} no tiene la capa {HitLayer}: sin reacciones por lado.");
                return;
            }

            AnimatorStateMachine machine = layer.stateMachine;
            foreach (string name in new[] { "HitLeft", "HitRight", "HitGut" })
            {
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath($"{HitClipFolder}/Knight@{name}.fbx")
                    .OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
                if (clip == null)
                {
                    Debug.LogWarning($"[{Tag}] Falta el clip {name} en {HitClipFolder}.");
                    continue;
                }

                AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name)
                                      ?? machine.AddState(name);
                state.motion = clip;
                state.speed = HitSpeed;
                EditorUtility.SetDirty(state);
            }

            EditorUtility.SetDirty(controller);
        }

        // ---------------------------------------------------------------- Efectos del caballero

        private static void InstallKnightVfx(GameObject knight)
        {
            var arcMaterial = Load("M_VFX_SpinArc.mat");
            var dustMaterial = Load("M_VFX_Dust.mat");
            var trailMaterial = Load("M_VFX_SwordTrail.mat");
            Material ringMaterial = RingMaterial();
            Animator animator = knight.GetComponentInChildren<Animator>(true);
            if (arcMaterial == null || dustMaterial == null || trailMaterial == null || ringMaterial == null || animator == null)
            {
                Debug.LogError($"[{Tag}] Faltan materiales en {VfxFolder} o el Animator del caballero.");
                return;
            }

            RemoveEffects(knight.transform);

            // La media luna cuelga del modelo, que es lo que gira durante el Giro.
            Transform model = animator.transform;
            GameObject arc = Quad(model, Prefix + "SpinArc", arcMaterial);
            arc.transform.position = knight.transform.position + Vector3.up * ArcHeight;
            arc.transform.rotation = knight.transform.rotation * Quaternion.Euler(90f, 0f, 0f);
            SetWorldSize(arc.transform, ArcRadius * 2f);
            arc.SetActive(false);

            GameObject ring = Quad(knight.transform, Prefix + "BuffRing", ringMaterial);
            ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            SetWorldSize(ring.transform, RingRadius * 2f);
            ring.SetActive(false);

            ParticleSystem dust = CreateDust(knight.transform, dustMaterial);
            TrailRenderer streak = CreateStreak(knight.transform, animator, trailMaterial);

            var vfx = knight.GetComponent<KnightAbilityVfx>();
            if (vfx == null) vfx = knight.AddComponent<KnightAbilityVfx>();
            SetupUtils.Set(vfx, "spinArc", arc);
            SetupUtils.Set(vfx, "chargeDust", dust);
            SetupUtils.Set(vfx, "chargeStreak", streak);
            SetupUtils.Set(vfx, "buffRing", ring);
        }

        private static Material Load(string file) => AssetDatabase.LoadAssetAtPath<Material>(VfxFolder + file);

        /// <summary>El anillo de Kevin teñido de dorado.</summary>
        private static Material RingMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
            if (material != null) return material;

            Material source = Load("M_VFX_Ring.mat");
            var soft = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/VFX/Textures/Ring.png");
            if (source == null) return null;
            material = new Material(source);
            if (soft != null) material.SetTexture("_BaseMap", soft); // anillo blanco: así el dorado no se mezcla con el azul
            material.SetColor("_BaseColor", Gold);
            AssetDatabase.CreateAsset(material, RingMaterialPath);
            return material;
        }

        private static GameObject Quad(Transform parent, string name, Material material)
        {
            GameObject go = Child(parent, name);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>Deja el quad midiendo "size" metros, sin importar la escala de sus padres.</summary>
        private static void SetWorldSize(Transform quad, float size)
        {
            Vector3 parent = quad.parent.lossyScale;
            float scale = Mathf.Abs(parent.x) > 0.0001f ? size / Mathf.Abs(parent.x) : size;
            quad.localScale = new Vector3(scale, scale, scale);
        }

        private static ParticleSystem CreateDust(Transform knight, Material material)
        {
            GameObject go = Child(knight, Prefix + "ChargeDust");
            go.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(Dust);
            main.simulationSpace = ParticleSystemSimulationSpace.World; // el polvo se queda atrás mientras avanza
            main.gravityModifier = -0.03f;
            main.maxParticles = 60;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 5f; // partículas por metro

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.7f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>Estela en la punta del espadón. Si no lo encuentra, la cuelga de la mano derecha o del frente.</summary>
        private static TrailRenderer CreateStreak(Transform knight, Animator animator, Material material)
        {
            MeshFilter sword = knight.GetComponentsInChildren<MeshFilter>(true)
                .FirstOrDefault(f => f.sharedMesh != null && IsSword(f.transform, knight));
            Transform parent = sword != null ? sword.transform
                : (animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null);
            if (parent == null) parent = knight;

            GameObject go = Child(parent, Prefix + "ChargeStreak");
            if (sword != null) go.transform.localPosition = Tip(sword.sharedMesh.bounds);
            else if (parent == knight) go.transform.localPosition = new Vector3(0f, 1f, 1f);
            else Debug.LogWarning($"[{Tag}] No encuentro la malla del espadón: la estela sale de la mano.");

            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = 0.25f;
            trail.minVertexDistance = 0.05f;
            trail.widthMultiplier = 0.42f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.75f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(PaleBlue, 0f), new GradientColorKey(DeepBlue, 0.35f), new GradientColorKey(DeepBlue, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.numCapVertices = 2;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        private static bool IsSword(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
                if (t.name.IndexOf("Espad", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>El extremo del eje más largo de la malla que queda más lejos de su origen (la empuñadura).</summary>
        private static Vector3 Tip(Bounds bounds)
        {
            Vector3 size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Vector3 tip = bounds.center;
            tip[axis] = Mathf.Abs(bounds.max[axis]) >= Mathf.Abs(bounds.min[axis]) ? bounds.max[axis] : bounds.min[axis];
            return tip;
        }

        // ---------------------------------------------------------------- Utilidades

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Quita los efectos de un montaje anterior (solo los que crea este menú).</summary>
        private static void RemoveEffects(Transform knight)
        {
            string[] names = { Prefix + "SpinArc", Prefix + "BuffRing", Prefix + "ChargeDust", Prefix + "ChargeStreak" };
            foreach (Transform t in knight.GetComponentsInChildren<Transform>(true).Where(t => names.Contains(t.name)).ToArray())
                Object.DestroyImmediate(t.gameObject);
        }

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning($"[{Tag}] No existe {path}.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
