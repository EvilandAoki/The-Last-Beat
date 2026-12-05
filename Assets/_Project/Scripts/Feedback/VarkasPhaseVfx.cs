using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto del cambio de fase de Varkas (K4): cuando golpea el suelo con la contera de la alabarda sale una onda
    /// roja desde ese punto, saltan brasas y la cámara se sacude. Mientras ruge, la onda se repite más floja.
    /// Solo dibuja; el letrero «¡Basta de ruido!» y el cambio de ataques son de la IA. Si esta lleva su propio reloj,
    /// apaga Play With Animation y llama a <see cref="Play"/>.
    /// </summary>
    public class VarkasPhaseVfx : MonoBehaviour
    {
        [SerializeField] private VarkasAttackVisual varkas;
        [Tooltip("Quad plano y aditivo con la onda.")]
        [SerializeField] private Renderer shockwave;
        [Tooltip("Brasas que suben. Sus hijos salen con ellas.")]
        [SerializeField] private ParticleSystem embers;
        [Tooltip("Hueso de la mano que sujeta la alabarda: la onda sale del suelo que queda debajo.")]
        [SerializeField] private Transform hand;

        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Aspecto")]
        [Tooltip("Hasta dónde llega la onda, en metros.")]
        [SerializeField, Min(0.5f)] private float reach = 6f;
        [SerializeField, Min(0.05f)] private float waveTime = 0.55f;
        [Tooltip("Ondas en total: la del golpe y las que la siguen mientras ruge.")]
        [SerializeField, Range(1, 4)] private int waves = 3;
        [SerializeField, Min(0.05f)] private float waveGap = 0.4f;
        [SerializeField, Range(0.1f, 1f)] private float textureRadius = 0.86f;
        [SerializeField] private float groundOffset = 0.06f;
        [SerializeField] private Color waveColor = new Color(1f, 0.25f, 0.2f, 0.9f);

        private Vector3 centre;
        private float startTime;
        private bool playing;
        private bool slammed;

        private void Awake()
        {
            GroundQuad.Hide(shockwave);
        }

        private void OnEnable()
        {
            if (varkas != null) varkas.PhaseSlammed += OnSlam;
        }

        private void OnDisable()
        {
            if (varkas != null) varkas.PhaseSlammed -= OnSlam;
            playing = false;
            slammed = false;
            GroundQuad.Hide(shockwave);
        }

        /// <summary>Ondas, brasas y sacudida con centro en ese punto del suelo.</summary>
        public void Play(Vector3 groundCentre)
        {
            centre = groundCentre;
            startTime = Time.time;
            playing = true;

            if (embers != null)
            {
                embers.transform.position = groundCentre;
                embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                embers.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(groundCentre, settings.shakeExplosion, true, settings);
            }
        }

        private void OnSlam()
        {
            slammed = true;
        }

        private void LateUpdate()
        {
            if (slammed)
            {
                slammed = false;
                if (varkas != null && playWithAnimation)
                    Play(GroundQuad.OnGround(hand != null ? hand.position : varkas.transform.position, varkas.transform));
            }

            if (!playing) return;

            float elapsed = Time.time - startTime;
            int index = Mathf.Min(waves - 1, Mathf.FloorToInt(elapsed / waveGap));
            float w = Mathf.Clamp01((elapsed - index * waveGap) / waveTime);
            if (elapsed >= (waves - 1) * waveGap + waveTime)
            {
                playing = false;
                GroundQuad.Hide(shockwave);
                return;
            }

            // Cada onda sale más floja que la anterior.
            float strength = 1f / (1f + index);
            float eased = 1f - (1f - w) * (1f - w);
            GroundQuad.Place(shockwave, centre + Vector3.up * groundOffset, Mathf.Lerp(0.3f, reach, eased) * 2f / textureRadius, waveColor, (1f - w) * strength);
        }
    }
}
