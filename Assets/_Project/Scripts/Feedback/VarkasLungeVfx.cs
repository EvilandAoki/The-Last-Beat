using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Lanzada de Varkas (K4), siguiendo los videos de referencia. Escucha a VarkasAttackVisual:
    ///  - Aviso: una línea roja y fina en el suelo, desde Varkas hacia su blanco, que crece durante el segundo de aviso.
    ///  - Embestida: polvo a su paso mientras recorre la línea, que se va apagando.
    ///  - Al clavarse: polvo, escombros y grietas donde la punta entra en el suelo.
    /// Solo dibuja: el daño y el movimiento son de la IA. Sin IA la línea sale hacia delante de Varkas; con IA, esta
    /// llama a <see cref="Aim"/> con la posición de Lira antes de lanzar el ataque, y la línea apunta hacia ella.
    /// Si el aviso lo dibuja otro componente (A1), se apaga Draw Warning.
    /// </summary>
    public class VarkasLungeVfx : MonoBehaviour
    {
        [SerializeField] private VarkasAttackVisual varkas;

        [Header("Aviso")]
        [SerializeField] private LineRenderer lane;

        [Header("Embestida")]
        [Tooltip("Polvo a su paso: emite por metro recorrido.")]
        [SerializeField] private ParticleSystem dashDust;

        [Header("Clavado")]
        [Tooltip("Padre de las grietas y el polvo. Se coloca donde la punta entra en el suelo.")]
        [SerializeField] private Transform plantRoot;
        [SerializeField] private Renderer plantCracks;
        [SerializeField] private ParticleSystem plantBurst;

        [Header("Lanzada")]
        [Tooltip("Largo de la línea en metros (tabla de combate: 9).")]
        [SerializeField, Min(1f)] private float distance = 9f;
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool drawWarning = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Aspecto")]
        [SerializeField, Min(0.02f)] private float laneWidth = 0.3f;
        [Tooltip("Metros por delante de Varkas donde empieza la línea.")]
        [SerializeField, Min(0f)] private float laneStart = 0.9f;
        [Tooltip("Parte del aviso en que la línea empieza y termina de crecer.")]
        [SerializeField, Range(0f, 1f)] private float growFrom = 0.08f;
        [SerializeField, Range(0f, 1f)] private float growTo = 0.45f;
        [SerializeField, Min(0.01f)] private float laneFade = 0.25f;
        [SerializeField] private Color laneColor = Color.white;
        [SerializeField] private float groundOffset = 0.06f;
        [SerializeField, Min(0.2f)] private float cracksSize = 2.2f;
        [SerializeField, Min(0f)] private float cracksHold = 2.5f;
        [SerializeField, Min(0.05f)] private float cracksFade = 1f;
        [SerializeField] private Color cracksColor = new Color(0.1f, 0.07f, 0.06f, 0.85f);

        private Vector3 origin;
        private Vector3 direction = Vector3.forward;
        private Vector3 aimPoint;
        private bool hasAim;
        private bool wasActive;
        private bool planted;
        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => lane != null && lane.enabled;

        private float shown;
        private float grown;
        private float plantTime;
        private bool playing;

        public float Distance
        {
            get { return distance; }
            set { distance = Mathf.Max(1f, value); }
        }

        /// <summary>Hacia dónde va la Lanzada en curso (horizontal). La escena de prueba y la IA lo mueven por aquí.</summary>
        public Vector3 Direction => direction;

        private void Awake()
        {
            if (lane != null) lane.enabled = false;
            GroundQuad.Hide(plantCracks);
            SetDust(false);
        }

        private void OnEnable()
        {
            if (varkas != null) varkas.LungePlanted += OnPlanted;
        }

        private void OnDisable()
        {
            if (varkas != null) varkas.LungePlanted -= OnPlanted;
            playing = false;
            planted = false;
            shown = 0f;
            if (lane != null) lane.enabled = false;
            GroundQuad.Hide(plantCracks);
            SetDust(false);
        }

        /// <summary>El blanco de esta Lanzada (Lira). La IA lo llama antes de lanzar el ataque; se olvida cuando termina.</summary>
        public void Aim(Vector3 target)
        {
            aimPoint = target;
            hasAim = true;
        }

        /// <summary>Polvo, escombros y grietas donde la punta se clava.</summary>
        public void Play(Vector3 groundPoint)
        {
            plantTime = Time.time;
            playing = true;
            if (plantRoot != null) plantRoot.SetPositionAndRotation(groundPoint, Quaternion.identity);
            if (plantCracks != null) plantCracks.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            ApplyPlant(0f);

            if (plantBurst != null)
            {
                plantBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                plantBurst.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(groundPoint, settings.shakeHeavy, false, settings);
            }
        }

        private void OnPlanted()
        {
            planted = true;   // se dibuja en el LateUpdate de este mismo cuadro, con la alabarda ya en su pose
        }

        private void LateUpdate()
        {
            VarkasPhase phase = varkas != null && varkas.isActiveAndEnabled ? varkas.Phase : VarkasPhase.None;
            bool windup = phase == VarkasPhase.LungeWindup;
            bool active = windup || phase == VarkasPhase.Lunge || phase == VarkasPhase.LungePlant || phase == VarkasPhase.Stuck || phase == VarkasPhase.LungeRecover;

            // La línea se fija al empezar el aviso: no gira con Varkas ni persigue a Lira si se mueve.
            if (windup && !wasActive) Anchor();
            if (wasActive && !active) hasAim = false;
            wasActive = active;

            if (planted)
            {
                planted = false;
                if (playWithAnimation && varkas.BladeTip != null) Play(GroundQuad.OnGround(varkas.BladeTip.position, varkas.transform));
            }

            bool dashing = phase == VarkasPhase.Lunge;
            if (dashDust != null && dashing) dashDust.transform.position = varkas.transform.position + Vector3.up * 0.15f;
            SetDust(dashing);

            if (windup && drawWarning)
            {
                grown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(growFrom, growTo, varkas.Windup01));
                shown = 1f;
            }
            else if (shown > 0f)
            {
                shown = Mathf.MoveTowards(shown, 0f, Time.deltaTime / laneFade);
            }

            if (lane == null) return;
            if (shown <= 0f || grown <= 0.001f)
            {
                if (lane.enabled) lane.enabled = false;
                return;
            }

            // Late un poco al final del aviso, justo antes de salir.
            float pulse = windup ? 0.8f + 0.2f * Mathf.Sin(Time.time * 22f) * Mathf.Clamp01((varkas.Windup01 - 0.6f) / 0.4f) : 1f;
            Vector3 lift = Vector3.up * groundOffset;
            lane.SetPosition(0, origin + direction * laneStart + lift);
            lane.SetPosition(1, origin + direction * Mathf.Lerp(laneStart, distance, grown) + lift);
            lane.widthMultiplier = laneWidth;
            Color color = laneColor;
            color.a *= shown * pulse;
            lane.startColor = color;
            lane.endColor = color;
            lane.enabled = true;
        }

        private void Update()
        {
            if (!playing) return;
            float elapsed = Time.time - plantTime;
            ApplyPlant(elapsed);
            if (elapsed >= cracksHold + cracksFade)
            {
                playing = false;
                GroundQuad.Hide(plantCracks);
            }
        }

        private void ApplyPlant(float elapsed)
        {
            if (plantCracks == null || plantRoot == null) return;
            float fade = elapsed <= cracksHold ? 1f : 1f - Mathf.Clamp01((elapsed - cracksHold) / cracksFade);
            GroundQuad.Place(plantCracks, plantRoot.position + Vector3.up * groundOffset, cracksSize, cracksColor, fade);
        }

        private void Anchor()
        {
            Transform owner = varkas.transform;
            origin = owner.position;
            direction = hasAim ? GroundQuad.Flat(aimPoint - origin) : GroundQuad.Flat(owner.forward);
            grown = 0f;
        }

        private void SetDust(bool on)
        {
            if (dashDust == null) return;
            ParticleSystem.EmissionModule emission = dashDust.emission;
            if (emission.enabled != on) emission.enabled = on;
        }
    }
}
