using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Chispa, el ataque básico de Brasa, siguiendo el video de referencia. Escucha a BrasaSpellVisual:
    /// cuando la chispa sale del cristal (evento OnSparkFire) vuela en línea recta hasta el blanco dejando una estela
    /// naranja, y al llegar revienta en un destello con chispas y ascuas. El destello del cristal lo pone BrasaStaffVfx.
    /// Solo dibuja: el daño es del código de Brasa. Sin IA (Play With Animation) sale hacia donde mira Brasa, que es
    /// como se ve en la escena de prueba. Con IA, esta llama a <see cref="Aim"/> con la posición del enemigo antes de
    /// lanzar el ataque; si quiere decidir ella dónde termina, apaga Play With Animation y llama a <see cref="Fire"/>.
    /// Vive en la raíz de efectos suelta (DetachedEffects): una chispa ya lanzada llega aunque Brasa caiga.
    /// </summary>
    public class BrasaSparkVfx : MonoBehaviour
    {
        [SerializeField] private BrasaSpellVisual brasa;
        [SerializeField] private BrasaProjectileVfx bolt;

        [Header("Chispa")]
        [Tooltip("Alcance en metros (tabla de combate: 10).")]
        [SerializeField, Min(1f)] private float range = 10f;
        [Tooltip("Velocidad de la chispa en metros por segundo.")]
        [SerializeField, Min(1f)] private float boltSpeed = 32f;
        [Tooltip("Altura a la que golpea, medida desde los pies del blanco.")]
        [SerializeField, Min(0f)] private float hitHeight = 1.15f;
        [Tooltip("Sin blanco (escena de prueba): metros por delante de Brasa donde revienta.")]
        [SerializeField, Min(1f)] private float previewDistance = 6f;
        [Tooltip("La chispa sale sola con la animación. Apágalo si la IA llama a Fire por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;

        private Vector3 aimPoint;
        private bool hasAim;
        private bool fired;
        private bool wasCasting;

        /// <summary>La chispa llegó al blanco. Trae el punto del impacto.</summary>
        public event System.Action<Vector3> Hit;

        public float Range
        {
            get { return range; }
            set { range = Mathf.Max(1f, value); }
        }

        /// <summary>Segundos que tarda la chispa en recorrer esa distancia.</summary>
        public float FlightSeconds(float distance)
        {
            return distance / Mathf.Max(1f, boltSpeed);
        }

        private void OnEnable()
        {
            if (brasa != null) brasa.SparkFired += OnFired;
            if (bolt != null) bolt.Arrived += OnArrived;
        }

        private void OnDisable()
        {
            if (brasa != null) brasa.SparkFired -= OnFired;
            if (bolt != null) bolt.Arrived -= OnArrived;
            fired = false;
        }

        /// <summary>Los pies del enemigo al que va esta Chispa. La IA lo llama antes de lanzarla; se olvida cuando termina.</summary>
        public void Aim(Vector3 targetFeet)
        {
            aimPoint = targetFeet;
            hasAim = true;
        }

        /// <summary>Lanza la chispa de un punto a otro. Al llegar revienta.</summary>
        public void Fire(Vector3 from, Vector3 to)
        {
            if (bolt != null) bolt.Launch(from, to, FlightSeconds(Vector3.Distance(from, to)), 0f, true);
        }

        private void OnFired()
        {
            fired = true;
        }

        private void OnArrived(Vector3 point)
        {
            Hit?.Invoke(point);
        }

        private void LateUpdate()
        {
            // El evento llega a mitad del cuadro; se dispara aquí, con el cristal ya en su sitio.
            if (fired)
            {
                fired = false;
                if (brasa != null && playWithAnimation)
                {
                    Transform owner = brasa.transform;
                    Transform crystal = brasa.Crystal;
                    Vector3 from = crystal != null ? crystal.position : owner.position + Vector3.up * 1.6f;
                    Fire(from, TargetPoint(owner));
                }
            }

            bool casting = brasa != null && brasa.isActiveAndEnabled && brasa.Phase == BrasaPhase.Spark;
            if (wasCasting && !casting) hasAim = false;
            wasCasting = casting;
        }

        /// <summary>Donde revienta: sobre el blanco, sin pasar del alcance; sin blanco, por delante de Brasa.</summary>
        private Vector3 TargetPoint(Transform owner)
        {
            Vector3 feet = owner.position;
            if (!hasAim) return feet + GroundQuad.Flat(owner.forward) * previewDistance + Vector3.up * hitHeight;

            Vector3 toTarget = aimPoint - feet;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 ground = distance > range ? feet + toTarget / distance * range : GroundQuad.OnGround(aimPoint, owner);
            return ground + Vector3.up * hitHeight;
        }
    }
}
