using UnityEngine;

namespace TheLastBeat.Environment
{
    /// <summary>
    /// Parpadeo de una antorcha: la luz y la llama suben y bajan con ruido suave. Barato (una luz, sin partículas).
    /// </summary>
    public class TorchFlicker : MonoBehaviour
    {
        [SerializeField] private Light torchLight;
        [Tooltip("Llama que late junto con la luz (opcional).")]
        [SerializeField] private Transform flame;
        [SerializeField, Range(0f, 0.6f)] private float amount = 0.25f;
        [SerializeField, Min(0.1f)] private float speed = 7f;

        private float baseIntensity;
        private Vector3 baseScale;
        private float seed;

        private void Awake()
        {
            if (torchLight == null) torchLight = GetComponentInChildren<Light>();
            baseIntensity = torchLight != null ? torchLight.intensity : 1f;
            baseScale = flame != null ? flame.localScale : Vector3.one;
            seed = Random.value * 100f; // cada antorcha late distinto
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f;
            float k = 1f + n * amount;
            if (torchLight != null) torchLight.intensity = baseIntensity * k;
            if (flame != null) flame.localScale = new Vector3(baseScale.x, baseScale.y * (1f + n * amount * 0.8f), baseScale.z);
        }
    }
}
