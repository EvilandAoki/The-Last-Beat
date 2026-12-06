using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Piezas comunes de los menús que montan los efectos de un modelo de la fase 2 (K4): texturas generadas por
    /// código, materiales de partículas de URP, objetos planos para el suelo y sistemas de partículas con los ajustes
    /// que se repiten. Cada personaje tiene su menú de efectos, que usa esto.
    /// </summary>
    internal static class ModelVfxUtils
    {
        private const string Tag = "ModelVfxUtils";

        /// <summary>Color de un píxel a partir de su posición en la textura, con u y v de 0 a 1.</summary>
        internal delegate Color PixelFunction(float u, float v);

        // ---------------------------------------------------------------- Texturas y materiales

        internal static float Smooth(float from, float to, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
        }

        /// <summary>Punto suave blanco: opaco en el centro y transparente en el borde. El color lo pone la partícula.</summary>
        internal static Color SoftDotPixel(float u, float v)
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a);
        }

        /// <summary>Genera la textura con una función por píxel y la guarda como PNG. Se reescribe en cada ejecución.</summary>
        internal static Texture2D WriteTexture(string path, int width, int height, PixelFunction pixel)
        {
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
            }

            var generated = new Texture2D(width, height, TextureFormat.RGBA32, false);
            generated.SetPixels(pixels);
            generated.Apply();
            File.WriteAllBytes(path, generated.EncodeToPNG());
            Object.DestroyImmediate(generated);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool changed = !importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp ||
                               importer.filterMode != FilterMode.Bilinear || !importer.mipmapEnabled;
                if (changed)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) Debug.LogWarning($"[{Tag}] No se pudo cargar la textura {path}.");
            return texture;
        }

        /// <summary>
        /// Material de partículas de URP, transparente y sin iluminación; con mezcla alfa o, si additive, sumando
        /// luz (chispas, ondas y estelas). Se reconfigura en cada ejecución. El color se deja en blanco: lo ponen la
        /// textura, la partícula o el script del efecto.
        /// </summary>
        internal static Material WriteMaterial(string path, Texture2D texture, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogError($"[{Tag}] No encuentro el shader 'Universal Render Pipeline/Particles/Unlit'.");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(shader);
            else material.shader = shader;

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);

            // Lo mismo que hace el Inspector con Surface Type = Transparent y Blending Mode = Alpha o Additive.
            SetFloat(material, "_Surface", 1f);
            SetFloat(material, "_Blend", additive ? 2f : 0f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_Cull", (float)CullMode.Off);
            SetFloat(material, "_AlphaClip", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);

            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        // ---------------------------------------------------------------- Objetos

        internal static GameObject CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        /// <summary>Asigna un campo privado ([SerializeField]) que guarda una referencia.</summary>
        internal static void SetReference(Object component, string propertyName, Object value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogWarning($"[{Tag}] {component.GetType().Name} no tiene el campo '{propertyName}'.");
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Quad con una textura, apagado: lo enciende, lo coloca y le da tamaño el script del efecto. Con flat queda
        /// tumbado sobre el suelo; sin él, de pie mirando por el eje Z de su padre (grietas en un muro).
        /// </summary>
        internal static Renderer CreateQuad(Transform parent, string name, Material material, int sortingOrder, bool flat)
        {
            GameObject go = CreateChild(parent, name);
            if (flat) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = sortingOrder;

            go.SetActive(false);
            return renderer;
        }

        // ---------------------------------------------------------------- Partículas

        /// <summary>Sistema de partículas nuevo, parado y vacío, como hijo de parent.</summary>
        internal static ParticleSystem NewSystem(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.localPosition = localPosition;
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return system;
        }

        /// <summary>Una sola tanda de partículas al empezar, sin emisión continua.</summary>
        internal static void SingleBurst(ParticleSystem system, int count)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        }

        internal static void SetupRenderer(ParticleSystem system, Material material, int sortingOrder)
        {
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Se mantiene visible la primera mitad de su vida y se apaga en la segunda.</summary>
        internal static void FadeOut(ParticleSystem system)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        internal static void Shrink(ParticleSystem system, float endScale)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endScale));
        }

        internal static void Grow(ParticleSystem system, float endScale)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(endScale, AnimationCurve.Linear(0f, 1f / endScale, 1f, 1f));
        }

        /// <summary>Degradado de la cabeza a la cola de una estela: del primer color al segundo, apagándose.</summary>
        internal static Gradient Fade(Color head, Color tail, float headAlpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 0.4f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(headAlpha, 0f), new GradientAlphaKey(headAlpha * 0.6f, 0.35f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        internal static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
