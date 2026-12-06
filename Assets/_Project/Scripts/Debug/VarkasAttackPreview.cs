using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Hace en la escena Test_47_Personajes lo que hará la IA de Varkas con los dos ataques que lo mueven, para verlos
    /// enteros sin el nivel:
    ///  - Lanzada: mientras el Animator está en la embestida lo mueve por la línea; al llegar al final lo clava
    ///    (Lunging = false, Stuck = true y el trigger Plant) y pasado el tiempo de la tabla lo suelta (Stuck = false).
    ///  - Salto: mientras está en el aire lo lleva hasta el centro del círculo.
    /// Cuando vuelve al reposo lo devuelve a su sitio. Sirve también de ejemplo de cómo se manejan los parámetros del
    /// Animator: para la Lanzada, Lunging = true y el trigger Lunge; para el Salto, el trigger Leap.
    /// Lo añade el menú The Last Beat > Arte > Varkas. No va en el prefab de modelo ni en el juego.
    /// </summary>
    public class VarkasAttackPreview : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private VarkasAttackVisual varkas;
        [SerializeField] private VarkasLungeVfx lunge;
        [SerializeField] private VarkasLeapVfx leap;

        [Header("Lanzada")]
        [Tooltip("Metros por segundo durante la embestida.")]
        [SerializeField, Min(0.1f)] private float lungeSpeed = 30f;
        [Tooltip("Metros que recorre el objeto. La punta se clava unos 2 m más allá: el clip adelanta el cuerpo 1,3 m por su cuenta.")]
        [SerializeField, Min(0.5f)] private float lungeDistance = 7f;
        [Tooltip("Segundos clavado desde que la punta entra en el suelo (tabla de combate: 1,5).")]
        [SerializeField, Min(0f)] private float stuckSeconds = 1.5f;

        private static readonly int LungingHash = Animator.StringToHash("Lunging");
        private static readonly int StuckHash = Animator.StringToHash("Stuck");
        private static readonly int PlantHash = Animator.StringToHash("Plant");

        private Vector3 home;
        private Quaternion homeRotation;
        private float travelled;
        private float stuckLeft;
        private float restTime;
        private bool planted;
        private bool leaping;
        private Vector3 leapStart;

        private void Awake()
        {
            home = transform.position;
            homeRotation = transform.rotation;
        }

        private void OnDisable()
        {
            transform.SetPositionAndRotation(home, homeRotation);
            travelled = 0f;
            restTime = 0f;
            planted = false;
            leaping = false;
        }

        private void Update()
        {
            if (animator == null || varkas == null) return;

            // Con la pasarela en pausa (Espacio) el Animator va a velocidad 0: Varkas tampoco avanza.
            float dt = Time.deltaTime * animator.speed;
            VarkasPhase phase = varkas.Phase;

            if (phase == VarkasPhase.Lunge && !planted)
            {
                Vector3 direction = lunge != null ? lunge.Direction : transform.forward;
                float step = Mathf.Min(lungeSpeed * dt, lungeDistance - travelled);
                transform.position += direction * step;
                travelled += step;

                if (travelled >= lungeDistance - 0.001f)
                {
                    planted = true;
                    stuckLeft = stuckSeconds;
                    animator.SetBool(LungingHash, false);
                    animator.SetBool(StuckHash, true);
                    animator.SetTrigger(PlantHash);
                }
            }

            if (planted)
            {
                stuckLeft -= dt;
                if (stuckLeft <= 0f)
                {
                    planted = false;
                    animator.SetBool(StuckHash, false);
                }
            }

            if (phase == VarkasPhase.Leap)
            {
                if (!leaping)
                {
                    leaping = true;
                    leapStart = transform.position;
                }

                // En el aire va del sitio donde despegó al centro del círculo; antes y después no se mueve.
                Vector3 target = leap != null ? leap.Target : leapStart + transform.forward * 4f;
                float air = Mathf.InverseLerp(varkas.LeapOffAt, varkas.LeapLandAt, varkas.PhaseTime);
                Vector3 position = Vector3.Lerp(leapStart, target, Mathf.SmoothStep(0f, 1f, air));
                position.y = leapStart.y;
                transform.position = position;
            }
            else
            {
                leaping = false;
            }

            // De vuelta a su sitio cuando ya está en reposo (o la pasarela reinició el Animator).
            bool away = (transform.position - home).sqrMagnitude > 0.0001f;
            if (away && !planted && phase == VarkasPhase.None)
            {
                restTime += dt;
                if (restTime >= 0.35f)
                {
                    transform.SetPositionAndRotation(home, homeRotation);
                    travelled = 0f;
                    restTime = 0f;
                }
            }
            else
            {
                restTime = 0f;
            }
        }
    }
}
