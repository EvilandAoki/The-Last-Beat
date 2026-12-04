using System;
using UnityEngine;

namespace TheLastBeat.Combat
{
    /// <summary>Los estados que puede tener alguien (tarea 50).</summary>
    public enum StatusKind
    {
        Stun,   // aturdido: no se mueve ni ataca
        Slow,   // ralentizado: se mueve más lento
        Burn,   // quemadura: daño por segundo que no corta la canción
        Taunt   // provocado: está obligado a ir por un objetivo
    }

    /// <summary>
    /// Efectos de estado comunes a héroes y enemigos (tarea 50). Va junto al Health. Lo usan el Temblor de Gromm
    /// (aturdir), la Cortina de fuego de Brasa (ralentizar y quemar), la provocación de Gromm y el choque del bruto.
    ///
    /// Reglas para que nada se acumule sin control:
    ///  · Aturdir y provocar: la duración nueva solo reemplaza a la actual si es mayor, y nunca pasa de su tope.
    ///  · Ralentizar: manda la ralentización más fuerte; la duración es la mayor, con tope.
    ///  · Quemar: manda el daño por segundo más alto; la duración es la mayor, con tope.
    ///
    /// Los demás componentes solo leen IsStunned, SpeedMultiplier y TauntTarget (no hay que cambiar nada aquí para
    /// usarlos). Los efectos visuales se enganchan a Started y Ended sin tocar este código.
    /// Compatible con pooling: al desactivarse limpia todo; al morir, también.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public class StatusEffects : MonoBehaviour
    {
        [Header("Topes de duración (segundos)")]
        [SerializeField, Min(0.1f)] private float maxStun = 4f;
        [SerializeField, Min(0.1f)] private float maxSlow = 6f;
        [SerializeField, Min(0.1f)] private float maxBurn = 6f;
        [SerializeField, Min(0.1f)] private float maxTaunt = 5f;

        [Header("Ralentización")]
        [Tooltip("La velocidad nunca baja de este porcentaje de la normal (0.2 = como mínimo al 20 %).")]
        [SerializeField, Range(0f, 1f)] private float minSpeedFactor = 0.2f;

        [Header("Quemadura")]
        [Tooltip("Cada cuántos segundos aplica el daño de la quemadura.")]
        [SerializeField, Min(0.1f)] private float burnTickInterval = 0.5f;

        private Health health;

        private float stunEnd;
        private float slowEnd;
        private float slowFraction;
        private float burnEnd;
        private float burnDps;
        private float nextBurnTick;
        private GameObject burnSource;
        private Team burnTeam;
        private float tauntEnd;
        private Health tauntTarget;

        private bool stunned, slowed, burning, taunted;

        /// <summary>Un estado empezó (o se renovó desde cero). Para el indicador visual y el sonido.</summary>
        public event Action<StatusKind> Started;
        /// <summary>Un estado terminó (se acabó el tiempo, murió o se limpió).</summary>
        public event Action<StatusKind> Ended;

        public bool IsStunned => stunned;
        public bool IsSlowed => slowed;
        public bool IsBurning => burning;
        public bool IsTaunted => taunted;

        /// <summary>Multiplicador de velocidad por ralentización: 1 sin efecto, hasta MinSpeedFactor.</summary>
        public float SpeedMultiplier => slowed ? Mathf.Max(minSpeedFactor, 1f - slowFraction) : 1f;

        /// <summary>A quién está obligado a perseguir. Null si no está provocado o ese objetivo ya cayó.</summary>
        public Health TauntTarget => taunted && tauntTarget != null && !tauntTarget.IsDead ? tauntTarget : null;

        public bool Has(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Stun: return stunned;
                case StatusKind.Slow: return slowed;
                case StatusKind.Burn: return burning;
                default: return taunted;
            }
        }

        /// <summary>Segundos que le quedan a un estado (0 si no lo tiene).</summary>
        public float Remaining(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Stun: return stunned ? Mathf.Max(0f, stunEnd - Time.time) : 0f;
                case StatusKind.Slow: return slowed ? Mathf.Max(0f, slowEnd - Time.time) : 0f;
                case StatusKind.Burn: return burning ? Mathf.Max(0f, burnEnd - Time.time) : 0f;
                default: return taunted ? Mathf.Max(0f, tauntEnd - Time.time) : 0f;
            }
        }

        private void Awake() => health = GetComponent<Health>();

        private void OnEnable() => health.Died += OnDied;

        private void OnDisable()
        {
            health.Died -= OnDied;
            ClearAll();
        }

        private void OnDied(Health source, DamageInfo info) => ClearAll();

        // ---------------------------------------------------------------- Aplicar

        /// <summary>Aturde. Un aturdimiento más largo reemplaza al actual; uno más corto no lo acorta.</summary>
        public void Stun(float seconds)
        {
            if (health.IsDead || seconds <= 0f) return;
            stunEnd = Mathf.Max(stunEnd, Time.time + Mathf.Min(seconds, maxStun));
            if (!stunned) { stunned = true; Started?.Invoke(StatusKind.Stun); }
        }

        /// <summary>Ralentiza. fraction es cuánto baja la velocidad (0.4 = 40 % más lento).</summary>
        public void Slow(float fraction, float seconds)
        {
            if (health.IsDead || seconds <= 0f || fraction <= 0f) return;
            slowFraction = slowed ? Mathf.Max(slowFraction, Mathf.Clamp01(fraction)) : Mathf.Clamp01(fraction);
            slowEnd = Mathf.Max(slowEnd, Time.time + Mathf.Min(seconds, maxSlow));
            if (!slowed) { slowed = true; Started?.Invoke(StatusKind.Slow); }
        }

        /// <summary>Quema: damagePerSecond durante seconds. No corta la canción ni la bruja (Interrupts en falso).</summary>
        public void Burn(float damagePerSecond, float seconds, GameObject source = null, Team sourceTeam = Team.Neutral)
        {
            if (health.IsDead || seconds <= 0f || damagePerSecond <= 0f) return;
            burnDps = burning ? Mathf.Max(burnDps, damagePerSecond) : damagePerSecond;
            burnEnd = Mathf.Max(burnEnd, Time.time + Mathf.Min(seconds, maxBurn));
            if (source != null) { burnSource = source; burnTeam = sourceTeam; }
            if (!burning)
            {
                burning = true;
                nextBurnTick = Time.time + burnTickInterval;
                Started?.Invoke(StatusKind.Burn);
            }
        }

        /// <summary>Provoca: durante seconds, quien lo lleva solo puede ir por target.</summary>
        public void Taunt(Health target, float seconds)
        {
            if (health.IsDead || target == null || seconds <= 0f) return;
            bool sameTarget = taunted && tauntTarget == target;
            tauntTarget = target;
            tauntEnd = sameTarget ? Mathf.Max(tauntEnd, Time.time + Mathf.Min(seconds, maxTaunt)) : Time.time + Mathf.Min(seconds, maxTaunt);
            if (!taunted) { taunted = true; Started?.Invoke(StatusKind.Taunt); }
        }

        /// <summary>Quita un estado antes de tiempo (por ejemplo, un héroe que cura el aturdimiento).</summary>
        public void Clear(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Stun:
                    if (stunned) { stunned = false; stunEnd = 0f; Ended?.Invoke(kind); }
                    break;
                case StatusKind.Slow:
                    if (slowed) { slowed = false; slowEnd = 0f; slowFraction = 0f; Ended?.Invoke(kind); }
                    break;
                case StatusKind.Burn:
                    if (burning) { burning = false; burnEnd = 0f; burnDps = 0f; burnSource = null; Ended?.Invoke(kind); }
                    break;
                default:
                    if (taunted) { taunted = false; tauntEnd = 0f; tauntTarget = null; Ended?.Invoke(kind); }
                    break;
            }
        }

        public void ClearAll()
        {
            Clear(StatusKind.Stun);
            Clear(StatusKind.Slow);
            Clear(StatusKind.Burn);
            Clear(StatusKind.Taunt);
        }

        // ---------------------------------------------------------------- Tiempo

        private void Update()
        {
            float now = Time.time;

            if (stunned && now >= stunEnd) Clear(StatusKind.Stun);
            if (slowed && now >= slowEnd) Clear(StatusKind.Slow);
            if (taunted && (now >= tauntEnd || tauntTarget == null || tauntTarget.IsDead)) Clear(StatusKind.Taunt);

            if (burning)
            {
                // Tras un tirón de frames no aplica tics de más: ninguno pasa del final de la quemadura.
                while (burning && now >= nextBurnTick && nextBurnTick <= burnEnd + 0.001f)
                {
                    nextBurnTick += burnTickInterval;
                    ApplyBurnTick();
                    if (health.IsDead) return;
                }
                if (burning && now >= burnEnd) Clear(StatusKind.Burn);
            }
        }

        private void ApplyBurnTick()
        {
            Vector3 point = transform.position + Vector3.up;
            DamageInfo info = DamageInfo.Create(burnDps * burnTickInterval, burnSource, burnTeam, point,
                Vector3.zero, 0f, false, false);
            info.Quiet = true; // el número sale sin pausa de impacto ni sacudida
            health.TakeDamage(info);
        }
    }
}
