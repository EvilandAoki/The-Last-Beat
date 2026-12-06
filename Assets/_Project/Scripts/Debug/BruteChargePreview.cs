using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Hace en la escena Test_47_Personajes lo que hará la IA del bruto con la Arremetida, para poder verla entera
    /// sin el nivel: mientras el Animator está en la carrera mueve al bruto hacia delante, al llegar al muro de
    /// prueba lanza el choque y lo deja aturdido, y cuando se recupera lo devuelve a su sitio.
    /// Sirve también de ejemplo de cómo se manejan los parámetros del Animator:
    ///  - Para arremeter: Charging = true y el trigger Charge (lo hace la pasarela de animaciones).
    ///  - Al chocar: Charging = false, Stunned = true y el trigger Crash.
    ///  - Al recuperarse: Stunned = false.
    /// Lo añade el menú The Last Beat > Arte > Bruto. No va en el prefab de modelo ni en el juego.
    /// </summary>
    public class BruteChargePreview : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private BruteAttackVisual brute;
        [Tooltip("Metros por segundo. El estado Charge del Animator está ajustado a esta velocidad.")]
        [SerializeField, Min(0.1f)] private float chargeSpeed = 7f;
        [Tooltip("Metros que corre hasta el muro de prueba.")]
        [SerializeField, Min(0.5f)] private float distance = 6f;
        [Tooltip("Segundos aturdido desde el choque (tabla de combate: 2).")]
        [SerializeField, Min(0f)] private float stunSeconds = 2f;

        private static readonly int ChargingHash = Animator.StringToHash("Charging");
        private static readonly int StunnedHash = Animator.StringToHash("Stunned");
        private static readonly int CrashHash = Animator.StringToHash("Crash");

        private Vector3 home;
        private Quaternion homeRotation;
        private float travelled;
        private float stunLeft;
        private float restTime;
        private bool crashed;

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
            crashed = false;
        }

        private void Update()
        {
            if (animator == null || brute == null) return;

            // Con la pasarela en pausa (Espacio) el Animator va a velocidad 0: el bruto tampoco avanza.
            float dt = Time.deltaTime * animator.speed;
            BrutePhase phase = brute.Phase;

            if (phase == BrutePhase.Charge && !crashed)
            {
                float step = Mathf.Min(chargeSpeed * dt, distance - travelled);
                transform.position += transform.forward * step;
                travelled += step;

                if (travelled >= distance - 0.001f)
                {
                    crashed = true;
                    stunLeft = stunSeconds;
                    animator.SetBool(ChargingHash, false);
                    animator.SetBool(StunnedHash, true);
                    animator.SetTrigger(CrashHash);
                }
            }

            if (crashed)
            {
                stunLeft -= dt;
                if (stunLeft <= 0f)
                {
                    crashed = false;
                    animator.SetBool(StunnedHash, false);
                }
            }

            // De vuelta a su sitio cuando ya está en reposo (o la pasarela reinició el Animator).
            bool away = (transform.position - home).sqrMagnitude > 0.0001f;
            if (away && !crashed && phase == BrutePhase.None)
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
