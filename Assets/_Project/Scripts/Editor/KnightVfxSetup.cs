using System.Linq;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta los efectos del caballero en Knight.prefab y los conecta a KnightAbilityVfx:
    ///  - VFX_SpinArc: media luna azul hija del modelo, que gira con él durante el Giro.
    ///  - VFX_SpinWave y VFX_SpinSparks: anillo que se abre en el suelo y chispas cuando remata el Giro.
    ///  - VFX_ChargeDust y VFX_ChargeStreak: polvo a sus pies y estela en la punta del espadón durante la Embestida.
    ///  - VFX_BuffRing: anillo dorado a sus pies mientras la canción lo potencia.
    /// Usa los materiales y texturas de VFX/Knight. Lo llama "Caballero: montar el modelo" al terminar, porque varios
    /// efectos cuelgan del modelo y del espadón. Menú: The Last Beat/Arte/Caballero: montar solo los efectos. Es repetible.
    /// </summary>
    public static class KnightVfxSetup
    {
        private const string Tag = "KnightVfxSetup";
        private const string KnightPrefabPath = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string VfxFolder = "Assets/_Project/VFX/Knight/";
        private const string RingMaterialPath = VfxFolder + "M_VFX_BuffRing.mat";
        private const string Prefix = "VFX_";           // HitFlash no hace destellar lo que empieza así

        private const float ArcRadius = 2f;
        private const float ArcHeight = 0.9f;
        private const float RingRadius = 0.9f;
        private const int SparkCount = 28;
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 0.85f);
        private static readonly Color DeepBlue = new Color(0.10f, 0.42f, 1f, 1f);
        private static readonly Color PaleBlue = new Color(0.85f, 0.97f, 1f, 1f);
        private static readonly Color SparkBlue = new Color(0.20f, 0.55f, 1f, 1f);
        private static readonly Color Dust = new Color(0.62f, 0.58f, 0.52f, 0.60f);

        private static readonly string[] OwnEffects =
        {
            Prefix + "SpinArc", Prefix + "SpinWave", Prefix + "SpinSparks", Prefix + "BuffRing", Prefix + "ChargeDust", Prefix + "ChargeStreak",
        };

        [MenuItem("The Last Beat/Arte/Caballero: montar solo los efectos")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            bool mounted = false;
            EditPrefab(KnightPrefabPath, root =>
            {
                Animator animator = root.GetComponentInChildren<Animator>(true);
                if (animator == null)
                {
                    Debug.LogError($"[{Tag}] Knight.prefab no tiene Animator. Ejecuta antes The Last Beat > Arte > Caballero: montar el modelo.");
                    return;
                }

                mounted = Mount(root, animator);
            });
            if (!mounted) return;
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Efectos del caballero montados en {KnightPrefabPath}.");
        }

        /// <summary>Crea los efectos sobre el caballero ya montado (la raíz de Knight.prefab abierta para editar) y los conecta.</summary>
        internal static bool Mount(GameObject knight, Animator animator)
        {
            var arcMaterial = Load("M_VFX_SpinArc.mat");
            var dustMaterial = Load("M_VFX_Dust.mat");
            var trailMaterial = Load("M_VFX_SwordTrail.mat");
            var waveMaterial = Load("M_VFX_Ring.mat");
            var sparkMaterial = Load("M_VFX_Spark.mat");
            Material ringMaterial = RingMaterial();
            if (arcMaterial == null || dustMaterial == null || trailMaterial == null || waveMaterial == null ||
                sparkMaterial == null || ringMaterial == null || animator == null)
            {
                Debug.LogError($"[{Tag}] Faltan materiales en {VfxFolder} o el Animator del caballero.");
                return false;
            }

            RemoveEffects(knight.transform);

            // La media luna cuelga del modelo, que es lo que gira durante el Giro.
            Transform model = animator.transform;
            GameObject arc = Quad(model, Prefix + "SpinArc", arcMaterial);
            arc.transform.position = knight.transform.position + Vector3.up * ArcHeight;
            arc.transform.rotation = knight.transform.rotation * Quaternion.Euler(90f, 0f, 0f);
            SetWorldSize(arc.transform, ArcRadius * 2f);
            arc.SetActive(false);

            // Remate del Giro: KnightAbilityVfx abre el anillo hasta el radio de la explosión y suelta las chispas.
            GameObject wave = Quad(knight.transform, Prefix + "SpinWave", waveMaterial);
            wave.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            wave.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            wave.SetActive(false);
            ParticleSystem sparks = CreateSparks(knight.transform, sparkMaterial);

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
            SetupUtils.Set(vfx, "spinWave", wave.transform);
            SetupUtils.Set(vfx, "spinSparks", sparks);
            SetupUtils.Set(vfx, "chargeDust", dust);
            SetupUtils.Set(vfx, "chargeStreak", streak);
            SetupUtils.Set(vfx, "buffRing", ring);
            return true;
        }

        /// <summary>Chispas del remate: salen en círculo a ras de suelo. KnightAbilityVfx ajusta su velocidad al radio real.</summary>
        private static ParticleSystem CreateSparks(Transform knight, Material material)
        {
            GameObject go = Child(knight, Prefix + "SpinSparks");
            go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(SparkBlue, PaleBlue);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = SparkCount * 2;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)SparkCount) });

            // Círculo horizontal: las chispas salen hacia fuera a ras de suelo.
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.4f;
            shape.radiusThickness = 0f;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var fadeGradient = new Gradient();
            fadeGradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(fadeGradient);

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1.5f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>Quita los efectos de un montaje anterior (solo los que crea este menú).</summary>
        internal static void RemoveEffects(Transform knight)
        {
            foreach (Transform t in knight.GetComponentsInChildren<Transform>(true).Where(t => OwnEffects.Contains(t.name)).ToArray())
                if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        private static Material Load(string file) => AssetDatabase.LoadAssetAtPath<Material>(VfxFolder + file);

        /// <summary>El anillo azul del remate, teñido de dorado.</summary>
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

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            return go;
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
