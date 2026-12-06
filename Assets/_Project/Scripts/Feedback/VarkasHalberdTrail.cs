using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Estela de la alabarda de Varkas (K4): se enciende mientras la hoja barre en el Barrido, durante la embestida de
    /// la Lanzada y cuando baja en el Salto. Va en el mismo objeto que los demás efectos; la estela (TrailRenderer)
    /// vive en el anclaje de la hoja.
    /// </summary>
    public class VarkasHalberdTrail : MonoBehaviour
    {
        [SerializeField] private VarkasAttackVisual varkas;
        [SerializeField] private TrailRenderer trail;
        [Tooltip("Margen antes y después de cada momento, en parte del clip.")]
        [SerializeField, Range(0f, 0.2f)] private float margin = 0.03f;
        [Tooltip("Salto: parte del clip, antes de caer, en que empieza a bajar la alabarda.")]
        [SerializeField, Range(0f, 0.5f)] private float leapChop = 0.09f;

        private void Awake()
        {
            if (trail != null) trail.emitting = false;
        }

        private void OnDisable()
        {
            if (trail != null) trail.emitting = false;
        }

        private void LateUpdate()
        {
            if (trail == null) return;

            bool on = false;
            if (varkas != null && varkas.isActiveAndEnabled)
            {
                float time = varkas.PhaseTime;
                switch (varkas.Phase)
                {
                    case VarkasPhase.Sweep:
                        on = time >= varkas.SweepFrom - margin && time <= varkas.SweepTo + margin;
                        break;
                    case VarkasPhase.Lunge:
                        on = true;
                        break;
                    case VarkasPhase.Leap:
                        on = time >= varkas.LeapLandAt - leapChop && time <= varkas.LeapLandAt + margin;
                        break;
                }
            }

            if (trail.emitting != on) trail.emitting = on;
        }
    }
}
