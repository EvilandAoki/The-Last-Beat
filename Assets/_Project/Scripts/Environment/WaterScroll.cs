using UnityEngine;

namespace TheLastBeat.Environment
{
    /// <summary>
    /// Corre la textura del agua (y su normal, que comparte el mismo desfase en URP Lit) para que el río fluya.
    /// Usa una instancia del material solo en este renderer.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class WaterScroll : MonoBehaviour
    {
        [Tooltip("Desfase por segundo en las coordenadas de la textura.")]
        [SerializeField] private Vector2 speed = new Vector2(0.03f, 0.012f);

        private Material material;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        private void Awake() => material = GetComponent<Renderer>().material;

        private void Update()
        {
            if (material == null) return;
            material.SetTextureOffset(BaseMap, speed * Time.time);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
