using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Orden de silencio de Varkas (K4), siguiendo el video de referencia. Escucha a VarkasAttackVisual:
    ///  - Mientras sostiene la alabarda en alto: un resplandor morado en la hoja.
    ///  - Al dar la orden: un anillo oscuro que crece por el suelo desde Varkas hasta su radio máximo en el tiempo
    ///    de la tabla, con una segunda onda detrás, y se apaga al llegar.
    /// Solo dibuja. Para que la IA corte la canción y los hechizos justo cuando el anillo alcanza a cada héroe,
    /// <see cref="Radius"/> dice por dónde va y <see cref="Centre"/> desde dónde salió. Si la IA lleva su propio
    /// reloj, apaga Play With Animation y llama a <see cref="Play"/>.
    /// </summary>
    public class VarkasSilenceVfx : MonoBehaviour
    {
        [SerializeField] private VarkasAttackVisual varkas;

        [Tooltip("Quad plano con el anillo oscuro.")]
        [SerializeField] private Renderer ring;
        [Tooltip("Quad plano con la segunda onda, por detrás de la primera.")]
        [SerializeField] private Renderer echo;
        [Tooltip("Quad plano y aditivo con el brillo morado del frente del anillo.")]
        [SerializeField] private Renderer ringGlow;
        [Tooltip("Quad aditivo con el resplandor de la hoja.")]
        [SerializeField] private Renderer bladeGlow;

        [Header("Orden de silencio")]
        [Tooltip("Radio final del anillo en metros (tabla de combate: 9).")]
        [SerializeField, Min(1f)] private float maxRadius = 9f;
        [Tooltip("Segundos que tarda en llegar a ese radio (tabla de combate: 1,5).")]
        [SerializeField, Min(0.1f)] private float growSeconds = 1.5f;
        [SerializeField] private bool playWithAnimation = true;

        [Header("Aspecto")]
        [Tooltip("Parte del quad que ocupa el anillo en su textura.")]
        [SerializeField, Range(0.1f, 1f)] private float textureRadius = 0.86f;
        [SerializeField] private float groundOffset = 0.05f;
        [SerializeField, Min(0.05f)] private float fadeSeconds = 0.35f;
        [Tooltip("Lo que va de retrasada la segunda onda, en parte del radio.")]
        [SerializeField, Range(0.1f, 0.95f)] private float echoLag = 0.62f;
        [SerializeField] private Color ringColor = new Color(0.1f, 0.03f, 0.2f, 0.9f);
        [SerializeField] private Color glowColor = new Color(0.62f, 0.25f, 1f, 0.7f);
        [SerializeField, Min(0.1f)] private float bladeGlowSize = 1.5f;

        private Vector3 centre;
        private float startTime;
        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => playing;

        private bool playing;
        private bool started;
        private float glowShown;

        /// <summary>Desde dónde salió el anillo en curso.</summary>
        public Vector3 Centre => centre;

        /// <summary>Radio actual del anillo en metros; 0 si no hay ninguno creciendo.</summary>
        public float Radius => playing ? maxRadius * Mathf.Clamp01((Time.time - startTime) / growSeconds) : 0f;

        public float MaxRadius
        {
            get { return maxRadius; }
            set { maxRadius = Mathf.Max(1f, value); }
        }

        private void Awake()
        {
            HideAll();
        }

        private void OnEnable()
        {
            if (varkas != null) varkas.SilenceStarted += OnSilence;
        }

        private void OnDisable()
        {
            if (varkas != null) varkas.SilenceStarted -= OnSilence;
            playing = false;
            started = false;
            glowShown = 0f;
            HideAll();
        }

        /// <summary>El anillo sale de ese punto del suelo y crece hasta su radio máximo.</summary>
        public void Play(Vector3 groundCentre)
        {
            centre = groundCentre;
            startTime = Time.time;
            playing = true;
        }

        private void OnSilence()
        {
            started = true;
        }

        private void LateUpdate()
        {
            if (started)
            {
                started = false;
                if (varkas != null && playWithAnimation) Play(varkas.transform.position);
            }

            // Resplandor de la hoja mientras sostiene la orden.
            bool holding = varkas != null && varkas.isActiveAndEnabled && varkas.Phase == VarkasPhase.Silence &&
                           varkas.PhaseTime >= varkas.SilenceFrom * 0.6f && varkas.PhaseTime <= varkas.SilenceTo;
            glowShown = Mathf.MoveTowards(glowShown, holding ? 1f : 0f, Time.deltaTime / 0.2f);
            if (glowShown > 0f && bladeGlow != null && varkas != null && varkas.Blade != null)
            {
                float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 9f);
                GroundQuad.Place(bladeGlow, varkas.Blade.position + Vector3.up * 0.05f, bladeGlowSize * pulse, glowColor, glowShown);
            }
            else
            {
                GroundQuad.Hide(bladeGlow);
            }

            if (!playing) return;

            float elapsed = Time.time - startTime;
            float t = Mathf.Clamp01(elapsed / growSeconds);
            float fade = elapsed <= growSeconds ? 1f : 1f - Mathf.Clamp01((elapsed - growSeconds) / fadeSeconds);
            if (fade <= 0f)
            {
                playing = false;
                GroundQuad.Hide(ring);
                GroundQuad.Hide(echo);
                GroundQuad.Hide(ringGlow);
                return;
            }

            // Aparece de golpe y crece a velocidad constante: así el jugador puede calcular cuándo le llega.
            float appear = Mathf.Clamp01(elapsed / 0.08f);
            Vector3 ground = centre + Vector3.up * groundOffset;
            float diameter = Mathf.Max(0.2f, maxRadius * t) * 2f / textureRadius;
            GroundQuad.Place(ring, ground, diameter, ringColor, fade * appear);
            GroundQuad.Place(ringGlow, ground + Vector3.up * 0.01f, diameter, glowColor, fade * appear * 0.8f);

            float echoT = Mathf.Clamp01((t - (1f - echoLag) * 0.5f) / echoLag);
            if (echoT > 0f) GroundQuad.Place(echo, ground - Vector3.up * 0.01f, Mathf.Max(0.2f, maxRadius * echoLag * echoT) * 2f / textureRadius, ringColor, fade * 0.55f);
            else GroundQuad.Hide(echo);
        }

        private void HideAll()
        {
            GroundQuad.Hide(ring);
            GroundQuad.Hide(echo);
            GroundQuad.Hide(ringGlow);
            GroundQuad.Hide(bladeGlow);
        }
    }
}
