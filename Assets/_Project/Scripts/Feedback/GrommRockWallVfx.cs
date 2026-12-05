using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Muro de roca de Gromm: una grieta se abre a lo largo, las rocas salen del suelo con polvo, aguantan lo que
    /// dura el muro y se derrumban. Solo dibuja: lo que frena a los enemigos y a las flechas es de la IA (#53).
    ///
    /// Con Play With Animation el muro sale solo cuando termina el empuje, delante de Gromm y de lado a lado.
    /// La IA puede decir dónde con Aim(centro, a lo largo) antes del empuje, o apagar Play With Animation y llamar
    /// a Raise(centro, a lo largo, segundos) y a Collapse() con su propio reloj.
    /// </summary>
    public class GrommRockWallVfx : MonoBehaviour
    {
        private enum State
        {
            Hidden,
            Rising,
            Standing,
            Crumbling,
        }

        [SerializeField] private GrommAttackVisual gromm;

        [Header("Piezas")]
        [Tooltip("Padre del muro. Raise lo coloca en el centro, con su eje X a lo largo.")]
        [SerializeField] private Transform wallRoot;
        [Tooltip("Las rocas: crecen desde el suelo.")]
        [SerializeField] private Transform wall;
        [Tooltip("Quad plano con la grieta que corre bajo el muro.")]
        [SerializeField] private Renderer groundLine;
        [SerializeField] private ParticleSystem riseDust;
        [Tooltip("Escombros del derrumbe. Sus hijos salen con él.")]
        [SerializeField] private ParticleSystem crumble;

        [Header("Muro (tabla de #42: 5 m durante 5 s)")]
        [SerializeField, Min(1f)] private float length = 5f;
        [SerializeField, Min(0.5f)] private float duration = 5f;
        [Tooltip("Largo con el que se modeló la malla: el muro se estira desde ahí hasta Length.")]
        [SerializeField, Min(0.5f)] private float designLength = 5f;
        [Tooltip("Sin Aim, metros por delante de Gromm donde sale el muro.")]
        [SerializeField, Min(0f)] private float previewDistance = 2.4f;
        [Tooltip("El muro sale solo con la animación. Apágalo si la IA llama a Raise por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Tiempos")]
        [SerializeField, Min(0.05f)] private float riseSeconds = 0.45f;
        [SerializeField, Min(0.05f)] private float crumbleSeconds = 0.7f;

        [Header("Grieta del suelo")]
        [SerializeField, Min(0.1f)] private float lineWidth = 1.5f;
        [SerializeField] private float groundOffset = 0.05f;
        [SerializeField] private Color lineHot = new Color(1f, 0.76f, 0.32f, 1f);
        [SerializeField] private Color lineCold = new Color(0.2f, 0.13f, 0.06f, 0.85f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private State state = State.Hidden;
        private float stateTime;
        private float standSeconds;
        private float raisedAt;
        private bool raiseAsked;
        private Vector3 aimCentre;
        private Vector3 aimAlong;
        private bool hasAim;

        public bool IsStanding => state == State.Rising || state == State.Standing;

        /// <summary>Centro del muro que está en pie (o del último).</summary>
        public Vector3 Centre { get; private set; }

        /// <summary>Dirección a lo largo del muro, sobre el suelo.</summary>
        public Vector3 Along { get; private set; } = Vector3.right;

        public float Length
        {
            get { return length; }
            set { length = Mathf.Max(1f, value); }
        }

        /// <summary>Segundos que aguanta en pie. Con la canción de Lira la IA lo sube 2 s.</summary>
        public float Duration
        {
            get { return duration; }
            set { duration = Mathf.Max(0.5f, value); }
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            HideAll();
        }

        private void OnEnable()
        {
            if (gromm != null) gromm.WallRaised += OnWallRaised;
        }

        private void OnDisable()
        {
            if (gromm != null) gromm.WallRaised -= OnWallRaised;
            raiseAsked = false;
            state = State.Hidden;
            HideAll();
        }

        /// <summary>Dónde sale el próximo muro: su centro sobre el suelo y la dirección a lo largo.</summary>
        public void Aim(Vector3 groundCentre, Vector3 alongLine)
        {
            aimCentre = groundCentre;
            aimAlong = GroundQuad.Flat(alongLine);
            hasAim = true;
        }

        /// <summary>Levanta el muro ya. Se derrumba solo a los seconds segundos, o antes con Collapse.</summary>
        public void Raise(Vector3 groundCentre, Vector3 alongLine, float seconds)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Centre = groundCentre;
            Along = GroundQuad.Flat(alongLine);
            standSeconds = Mathf.Max(0.5f, seconds);
            raisedAt = Time.time;
            state = State.Rising;
            stateTime = Time.time;

            if (wallRoot != null)
            {
                wallRoot.SetPositionAndRotation(groundCentre, Quaternion.FromToRotation(Vector3.right, Along));
                wallRoot.localScale = new Vector3(length / Mathf.Max(0.5f, designLength), 1f, 1f);
            }

            if (wall != null)
            {
                wall.localRotation = Quaternion.identity;
                wall.localScale = new Vector3(1f, 0.02f, 1f);
                wall.gameObject.SetActive(true);
            }

            if (crumble != null) crumble.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (riseDust != null)
            {
                riseDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                riseDust.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(groundCentre, settings.shakeHeavy, false, settings);
            }

            ApplyLine(0f, 1f);
        }

        /// <summary>Derrumba el muro que esté en pie.</summary>
        public void Collapse()
        {
            if (!IsStanding) return;
            state = State.Crumbling;
            stateTime = Time.time;
            if (riseDust != null) riseDust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (crumble != null) crumble.Play(true);
        }

        private void OnWallRaised()
        {
            raiseAsked = true;
        }

        private void LateUpdate()
        {
            if (!raiseAsked) return;
            raiseAsked = false;
            if (gromm == null || !playWithAnimation)
            {
                hasAim = false;
                return;
            }

            Transform owner = gromm.transform;
            Vector3 centre = hasAim ? aimCentre : owner.position + GroundQuad.Flat(owner.forward) * previewDistance;
            Vector3 along = hasAim ? aimAlong : GroundQuad.Flat(owner.right);
            hasAim = false;
            Raise(centre, along, duration);
        }

        private void Update()
        {
            if (state == State.Hidden) return;

            float elapsed = Time.time - stateTime;
            switch (state)
            {
                case State.Rising:
                {
                    float t = Mathf.Clamp01(elapsed / riseSeconds);
                    float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                    // Sale con un pequeño rebote: se pasa un poco y se asienta.
                    float height = eased + Mathf.Sin(t * Mathf.PI) * 0.08f;
                    if (wall != null) wall.localScale = new Vector3(1f, Mathf.Max(0.02f, height), 1f);
                    ApplyLine(Time.time - raisedAt, 1f);
                    if (t >= 1f)
                    {
                        if (wall != null) wall.localScale = Vector3.one;
                        state = State.Standing;
                    }

                    break;
                }
                case State.Standing:
                    ApplyLine(Time.time - raisedAt, 1f);
                    if (Time.time - raisedAt >= standSeconds) Collapse();
                    break;
                case State.Crumbling:
                {
                    float t = Mathf.Clamp01(elapsed / crumbleSeconds);
                    if (wall != null)
                    {
                        wall.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.02f, t * t), 1f);
                        wall.localRotation = Quaternion.Euler(Mathf.Sin(elapsed * 38f) * 1.5f * (1f - t), 0f, 0f);
                    }

                    ApplyLine(Time.time - raisedAt, 1f - t);
                    if (t >= 1f)
                    {
                        state = State.Hidden;
                        if (wall != null) wall.gameObject.SetActive(false);
                        if (groundLine != null) groundLine.gameObject.SetActive(false);
                    }

                    break;
                }
            }
        }

        private void ApplyLine(float sinceRaised, float alpha)
        {
            if (groundLine == null) return;
            if (!groundLine.gameObject.activeSelf) groundLine.gameObject.SetActive(true);

            // La grieta se abre desde el centro hacia los lados mientras el muro sale, y luego se enfría.
            float open = Mathf.Clamp01(sinceRaised / Mathf.Max(0.05f, riseSeconds * 0.6f));
            Transform target = groundLine.transform;
            target.position = Centre + Vector3.up * groundOffset;
            target.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Along, Vector3.up));
            target.localScale = new Vector3(length * 1.15f * Mathf.Lerp(0.15f, 1f, open), lineWidth, 1f);

            Color color = Color.Lerp(lineHot, lineCold, Mathf.Clamp01((sinceRaised - riseSeconds) / 0.6f));
            color.a *= alpha;
            groundLine.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            groundLine.SetPropertyBlock(block);
        }

        private void HideAll()
        {
            if (wall != null && wall.gameObject.activeSelf) wall.gameObject.SetActive(false);
            if (groundLine != null && groundLine.gameObject.activeSelf) groundLine.gameObject.SetActive(false);
        }
    }
}
