using UnityEngine;

namespace TheLastBeat.Combat
{
    /// <summary>
    /// Anima el daño y la muerte de un personaje con Animator. Al recibir daño reproduce "Hit" en la capa de golpes
    /// (solo el torso, para no cortar el ataque en curso ni su evento OnHit) y sube el peso de esa capa mientras dura;
    /// al morir reproduce "Die" en la capa base, donde queda tendido hasta que un Rebind (Respawn) lo devuelve a Idle.
    /// Si la capa tiene HitLeft, HitRight y HitGut, reproduce el que toque según de dónde vino el golpe; si no, "Hit".
    /// Va en el objeto del Animator (el modelo) y busca el Health en sus padres: no hay que asignar nada.
    /// Si el controller no tiene esos estados o esa capa, no hace nada.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DamageAnimations : MonoBehaviour
    {
        [SerializeField] private string hitState = "Hit";
        [SerializeField] private string dieState = "Die";
        [SerializeField] private string hitLayerName = "Golpes";
        [Tooltip("Cuánto tiempo pesa la capa de golpes tras recibir daño (s).")]
        [SerializeField, Min(0.05f)] private float hitDuration = 0.4f;
        [Tooltip("Tiempo para subir o bajar el peso de la capa de golpes (s).")]
        [SerializeField, Min(0.01f)] private float layerFade = 0.08f;

        private Animator animator;
        private Health health;
        private int hitLayer = -1;
        private float hitUntil;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            health = GetComponentInParent<Health>();
            hitLayer = animator.GetLayerIndex(hitLayerName);
        }

        private void OnEnable()
        {
            if (health == null) return;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (health == null) return;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void Update()
        {
            if (hitLayer < 0) return;
            float target = Time.time < hitUntil ? 1f : 0f;
            float weight = Mathf.MoveTowards(animator.GetLayerWeight(hitLayer), target, Time.deltaTime / layerFade);
            animator.SetLayerWeight(hitLayer, weight);
        }

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (source.IsDead || hitLayer < 0) return;
            string state = SideState(source.transform, info.Direction);
            if (!HasState(hitLayer, state)) state = hitState;
            if (!HasState(hitLayer, state)) return;
            animator.CrossFadeInFixedTime(state, 0.05f, hitLayer, 0f);
            hitUntil = Time.time + hitDuration;
        }

        /// <summary>
        /// Direction va del atacante al golpeado: si en ejes del personaje apunta a la izquierda, el golpe llegó por la
        /// derecha. De frente o por la espalda es HitGut.
        /// </summary>
        private static string SideState(Transform body, Vector3 direction)
        {
            float side = body.InverseTransformDirection(direction).x;
            if (side < -0.6f) return "HitRight";
            return side > 0.6f ? "HitLeft" : "HitGut";
        }

        private void OnDied(Health source, DamageInfo info)
        {
            hitUntil = 0f;
            if (HasState(0, dieState)) animator.CrossFadeInFixedTime(dieState, 0.1f, 0, 0f);
        }

        private bool HasState(int layer, string state) => animator.HasState(layer, Animator.StringToHash(state));
    }
}
