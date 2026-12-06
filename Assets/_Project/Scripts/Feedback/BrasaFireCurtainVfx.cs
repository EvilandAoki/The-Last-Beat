using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Cortina de fuego de Brasa, siguiendo el video de referencia. Escucha a BrasaSpellVisual:
    ///  - Casteo: una línea naranja en el suelo que se abre desde el centro hasta el largo de la cortina y se va
    ///    encendiendo. Si el casteo se corta, se apaga.
    ///  - Al levantarla (evento OnCurtainRaise): fogonazo a lo largo de la línea y un muro de llamas con la base
    ///    encendida, humo y ascuas, que arde el tiempo de la tabla y después se apaga dejando la marca quemada.
    /// Solo dibuja: ralentizar y quemar es del código de Brasa. <see cref="IsBurning"/>, <see cref="Centre"/>,
    /// <see cref="Along"/> y <see cref="Length"/> dicen dónde está el muro. Sin IA (Play With Animation) sale por
    /// delante de Brasa, atravesada; con IA, esta llama a <see cref="Aim"/> antes de lanzar el hechizo. Con reloj
    /// propio: apagar Play With Animation y llamar a <see cref="Raise"/> y, si hace falta, a <see cref="Extinguish"/>.
    /// Vive en la raíz de efectos suelta (DetachedEffects): la cortina sigue ardiendo aunque Brasa muera.
    /// </summary>
    public class BrasaFireCurtainVfx : MonoBehaviour
    {
        [SerializeField] private BrasaSpellVisual brasa;

        [Header("Aviso")]
        [Tooltip("Línea del suelo mientras castea: LineRenderer de 2 puntos en espacio del mundo.")]
        [SerializeField] private LineRenderer warningLine;

        [Header("Fuego")]
        [Tooltip("Padre de las llamas. Raise lo coloca en el centro de la línea, con su eje X a lo largo de ella.")]
        [SerializeField] private Transform fireRoot;
        [Tooltip("Llamas del muro, en bucle. Sus hijos (el núcleo, el humo y las ascuas) arrancan y paran con ellas.")]
        [SerializeField] private ParticleSystem flames;
        [Tooltip("Fogonazo al encenderse: una sola tanda a lo largo de la línea.")]
        [SerializeField] private ParticleSystem ignition;
        [Tooltip("Franja encendida a ras de suelo.")]
        [SerializeField] private LineRenderer coreLine;
        [Tooltip("Resplandor ancho alrededor de la franja.")]
        [SerializeField] private LineRenderer glowLine;
        [Tooltip("Marca quemada que queda un momento al apagarse.")]
        [SerializeField] private LineRenderer scorchLine;

        [Header("Cortina de fuego")]
        [Tooltip("Largo de la línea en metros (tabla de combate: 8).")]
        [SerializeField, Min(1f)] private float length = 8f;
        [Tooltip("Segundos que arde (tabla de combate: 5).")]
        [SerializeField, Min(0.2f)] private float duration = 5f;
        [Tooltip("Sin blanco (escena de prueba): metros por delante de Brasa donde sale la línea.")]
        [SerializeField, Min(0f)] private float previewDistance = 3.5f;
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool drawWarning = true;

        [Header("Aspecto")]
        [Tooltip("Largo para el que se ajustaron las partículas. Con otro largo, la emisión se reparte igual por metro.")]
        [SerializeField, Min(1f)] private float designLength = 8f;
        [SerializeField] private float groundOffset = 0.05f;
        [Tooltip("Parte del casteo que tarda la línea de aviso en abrirse hasta su largo.")]
        [SerializeField, Range(0.05f, 1f)] private float growPart = 0.6f;
        [SerializeField, Min(0.01f)] private float warningWidth = 0.3f;
        [SerializeField] private Color warningColor = new Color(1f, 0.6f, 0.2f, 1f);
        [SerializeField, Min(0.01f)] private float igniteSeconds = 0.3f;
        [SerializeField, Min(0.05f)] private float fadeSeconds = 0.7f;
        [SerializeField, Min(0.05f)] private float scorchSeconds = 2.5f;
        [SerializeField, Min(0.01f)] private float coreWidth = 0.6f;
        [SerializeField, Min(0.01f)] private float glowWidth = 3.2f;
        [SerializeField, Min(0.01f)] private float scorchWidth = 1f;
        [SerializeField] private Color coreColor = new Color(1f, 0.86f, 0.45f, 1f);
        [SerializeField] private Color glowColor = new Color(1f, 0.42f, 0.08f, 0.6f);
        [SerializeField] private Color scorchColor = new Color(0.07f, 0.05f, 0.04f, 0.75f);

        private ParticleSystem[] systems = new ParticleSystem[0];
        private float[] baseRates = new float[0];
        private Vector3[] baseScales = new Vector3[0];
        private Vector3 ignitionScale = Vector3.one;

        private Vector3 lineCentre;
        private Vector3 lineAlong = Vector3.right;
        private Vector3 aimCentre;
        private Vector3 aimAlong;
        private bool hasAim;
        private bool wasCasting;
        private bool wasInSpell;
        private bool raised;
        private float warningShown;
        private float warningGrown;
        private float warningHeat;

        private bool burning;
        private bool emitting;
        private float burnStart;
        private float burnSeconds;
        private float burnEnd;
        private float burnLength;
        private Vector3 burnCentre;
        private Vector3 burnAlong = Vector3.right;

        /// <summary>Hay un muro encendido haciendo efecto (desde que se levanta hasta que se cumple su tiempo o se apaga).</summary>
        public bool IsBurning => burning && emitting;

        /// <summary>Centro del muro encendido, en el suelo.</summary>
        public Vector3 Centre => burnCentre;

        /// <summary>Dirección a lo largo del muro encendido, sin parte vertical.</summary>
        public Vector3 Along => burnAlong;

        /// <summary>Largo en metros: el del muro encendido o, si no hay ninguno, el de la próxima cortina.</summary>
        public float Length
        {
            get { return IsBurning ? burnLength : length; }
            set { length = Mathf.Max(1f, value); }
        }

        public float Duration
        {
            get { return duration; }
            set { duration = Mathf.Max(0.2f, value); }
        }

        private void Awake()
        {
            // Lo que emite cada sistema y el tamaño de su caja, tal como se montaron para designLength.
            if (flames != null) systems = flames.GetComponentsInChildren<ParticleSystem>(true);
            baseRates = new float[systems.Length];
            baseScales = new Vector3[systems.Length];
            for (int i = 0; i < systems.Length; i++)
            {
                baseRates[i] = systems[i].emission.rateOverTimeMultiplier;
                baseScales[i] = systems[i].shape.scale;
            }

            if (ignition != null) ignitionScale = ignition.shape.scale;
            HideAll();
        }

        private void OnEnable()
        {
            if (brasa != null) brasa.CurtainRaised += OnRaised;
        }

        private void OnDisable()
        {
            if (brasa != null) brasa.CurtainRaised -= OnRaised;
            raised = false;
            warningShown = 0f;
            burning = false;
            emitting = false;
            if (flames != null) flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            HideAll();
        }

        /// <summary>
        /// Dónde va la cortina: su centro en el suelo y la dirección a lo largo de la línea. La IA lo llama antes de
        /// lanzar el hechizo; se olvida cuando termina.
        /// </summary>
        public void Aim(Vector3 groundCentre, Vector3 alongLine)
        {
            aimCentre = groundCentre;
            aimAlong = alongLine;
            hasAim = true;
        }

        /// <summary>Levanta el muro de fuego con ese centro, esa dirección y ese largo, y lo deja arder esos segundos.</summary>
        public void Raise(Vector3 groundCentre, Vector3 alongLine, float lineLength, float seconds)
        {
            burnCentre = groundCentre;
            burnAlong = GroundQuad.Flat(alongLine);
            burnLength = Mathf.Max(1f, lineLength);
            burnSeconds = Mathf.Max(0.2f, seconds);
            burnStart = Time.time;
            burning = true;
            emitting = true;

            // El eje X del padre queda a lo largo de la línea: las cajas de las partículas se estiran por ahí.
            if (fireRoot != null)
            {
                Vector3 across = Vector3.Cross(burnAlong, Vector3.up);
                fireRoot.SetPositionAndRotation(groundCentre + Vector3.up * groundOffset, Quaternion.LookRotation(across, Vector3.up));
            }

            float stretch = burnLength / designLength;
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem.ShapeModule shape = systems[i].shape;
                shape.scale = new Vector3(baseScales[i].x * stretch, baseScales[i].y, baseScales[i].z);
                ParticleSystem.EmissionModule emission = systems[i].emission;
                emission.rateOverTimeMultiplier = baseRates[i] * stretch;
            }

            if (flames != null)
            {
                flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                flames.Play(true);
            }

            if (ignition != null)
            {
                ParticleSystem.ShapeModule shape = ignition.shape;
                shape.scale = new Vector3(ignitionScale.x * stretch, ignitionScale.y, ignitionScale.z);
                ignition.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ignition.Play(true);
            }

            DrawFire();
        }

        /// <summary>Apaga el muro antes de tiempo: las llamas que quedan se consumen y la franja se desvanece.</summary>
        public void Extinguish()
        {
            if (!burning || !emitting) return;
            emitting = false;
            burnEnd = Time.time;
            if (flames != null) flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnRaised()
        {
            raised = true;
        }

        private void LateUpdate()
        {
            BrasaPhase phase = brasa != null && brasa.isActiveAndEnabled ? brasa.Phase : BrasaPhase.None;
            bool casting = phase == BrasaPhase.CurtainCast;
            bool inSpell = casting || phase == BrasaPhase.CurtainRaise;

            if (casting && !wasCasting)
            {
                // La línea se fija al empezar el casteo.
                Transform owner = brasa.transform;
                if (hasAim)
                {
                    lineCentre = GroundQuad.OnGround(aimCentre, owner);
                    lineAlong = GroundQuad.Flat(aimAlong);
                }
                else
                {
                    lineCentre = owner.position + GroundQuad.Flat(owner.forward) * previewDistance;
                    lineAlong = GroundQuad.Flat(owner.right);
                }
            }

            if (wasInSpell && !inSpell) hasAim = false;
            wasCasting = casting;
            wasInSpell = inSpell;

            if (raised)
            {
                raised = false;
                if (brasa != null && playWithAnimation) Raise(lineCentre, lineAlong, length, duration);
            }

            bool charging = inSpell && brasa.Windup01 < 1f;
            if (drawWarning && charging)
            {
                float t = brasa.Windup01;
                warningGrown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / growPart));
                warningHeat = t * t;
                warningShown = 1f;
            }
            else if (warningShown > 0f)
            {
                warningShown = Mathf.MoveTowards(warningShown, 0f, Time.deltaTime / 0.2f);
            }

            Vector3 half = lineAlong * (length * 0.5f * Mathf.Max(0.05f, warningGrown));
            Vector3 ground = lineCentre + Vector3.up * groundOffset;
            DrawLine(warningLine, ground - half, ground + half, Mathf.Lerp(warningWidth * 1.6f, warningWidth, warningHeat), warningColor,
                warningShown * Mathf.Lerp(0.35f, 1f, warningHeat));
        }

        private void Update()
        {
            if (!burning) return;
            if (emitting && Time.time - burnStart >= burnSeconds) Extinguish();
            DrawFire();
        }

        /// <summary>La franja encendida, su resplandor y la marca quemada, según por dónde va el muro.</summary>
        private void DrawFire()
        {
            float elapsed = Time.time - burnStart;
            float rise = Mathf.Clamp01(elapsed / igniteSeconds);
            float sinceEnd = emitting ? 0f : Time.time - burnEnd;
            float fade = 1f - Mathf.Clamp01(sinceEnd / fadeSeconds);
            float scorchFade = 1f - Mathf.Clamp01(sinceEnd / scorchSeconds);

            if (!emitting && scorchFade <= 0f)
            {
                burning = false;
                HideFire();
                return;
            }

            Vector3 half = burnAlong * (burnLength * 0.5f);
            Vector3 ground = burnCentre + Vector3.up * groundOffset;
            float flicker = 1f + 0.08f * Mathf.Sin(Time.time * 17f) + 0.05f * Mathf.Sin(Time.time * 29.3f);

            DrawLine(scorchLine, ground - half, ground + half, scorchWidth, scorchColor, Mathf.Clamp01(elapsed / 0.6f) * scorchFade);
            DrawLine(glowLine, ground - half + Vector3.up * 0.01f, ground + half + Vector3.up * 0.01f,
                glowWidth * Mathf.Lerp(0.5f, 1f, rise) * flicker, glowColor, rise * fade);
            DrawLine(coreLine, ground - half + Vector3.up * 0.02f, ground + half + Vector3.up * 0.02f,
                coreWidth * Mathf.Lerp(0.4f, 1f, rise) * flicker, coreColor, rise * fade);
        }

        private static void DrawLine(LineRenderer line, Vector3 from, Vector3 to, float width, Color color, float alpha)
        {
            if (line == null) return;
            if (alpha <= 0.001f)
            {
                if (line.enabled) line.enabled = false;
                return;
            }

            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthMultiplier = width;
            color.a *= alpha;
            line.startColor = color;
            line.endColor = color;
            if (!line.enabled) line.enabled = true;
        }

        private void HideFire()
        {
            if (coreLine != null) coreLine.enabled = false;
            if (glowLine != null) glowLine.enabled = false;
            if (scorchLine != null) scorchLine.enabled = false;
        }

        private void HideAll()
        {
            if (warningLine != null) warningLine.enabled = false;
            HideFire();
        }
    }
}
