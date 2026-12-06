using System;
using System.Collections.Generic;
using TheLastBeat.Buffs;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using UnityEngine;

namespace TheLastBeat.Companions.Abilities
{
    /// <summary>
    /// Lanza las habilidades de un compañero (tarea 51): lleva las recargas, el casteo y el "una habilidad a la vez".
    ///  · TryUse(ranura, punto) empieza el casteo si la habilidad está lista y el compañero puede actuar.
    ///  · Mientras castea se queda quieto (si la habilidad lo pide) y mira hacia el punto.
    ///  · Un golpe que interrumpe (DamageInfo.Interrupts) cancela el casteo, y también aturdirlo o que caiga.
    ///  · Al terminar el casteo sale el efecto y empieza la recarga; si se cancela, queda una recarga corta.
    /// Eventos para animación, efectos y HUD: CastStarted, Released, Cancelled, CooldownStarted y CooldownFinished.
    /// CastSpeedMultiplier acorta el casteo (la canción de Lira hará que Brasa castee más rápido) y AreaMultiplier agranda
    /// el área; quien los use los pide aquí, sin que el caster sepa de dónde vienen.
    /// </summary>
    [RequireComponent(typeof(CompanionBrain))]
    public class CompanionAbilityCaster : MonoBehaviour
    {
        private static readonly int CastSpeedHash = Animator.StringToHash("CastSpeed");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int CastInterruptedHash = Animator.StringToHash("CastInterrupted");

        [Header("La canción de Lira")]
        [Tooltip("Con la potenciación de la canción castea más rápido (Brasa: +40 %).")]
        [SerializeField] private bool songAffectsCastSpeed;
        [Tooltip("Con la potenciación de la canción sus hechizos tienen más área (Brasa: +30 %).")]
        [SerializeField] private bool songAffectsArea;

        private CompanionBrain brain;
        private BuffReceiver buffs;
        private Health health;
        private StatusEffects status;
        private Animator animator;
        private AnimatorParams anim;
        private readonly List<CompanionAbility> abilities = new List<CompanionAbility>(4);
        private float[] readyAt;
        private bool[] onCooldown;

        private CompanionAbility current;
        private int currentIndex = -1;
        private float castElapsed;
        private float castDuration;
        private Vector3 aim;
        private bool lockHeld;

        public CompanionBrain Brain => brain;
        public bool IsCasting => current != null;
        public CompanionAbility Current => current;
        /// <summary>De 0 a 1: cuánto del casteo actual ya pasó.</summary>
        public float CastProgress => current != null && castDuration > 0f ? Mathf.Clamp01(castElapsed / castDuration) : 0f;
        public int SlotCount => abilities.Count;

        /// <summary>Multiplicadores propios (una orden de arriba, un objeto). La canción se suma aparte si el caster lo permite.</summary>
        public float BaseCastSpeed { get; set; } = 1f;
        public float BaseArea { get; set; } = 1f;

        /// <summary>1 = normal, 1,4 = castea un 40 % más rápido (con la canción si Song Affects Cast Speed).</summary>
        public float CastSpeedMultiplier => BaseCastSpeed * (songAffectsCastSpeed && buffs != null ? buffs.CastSpeedMultiplier : 1f);
        /// <summary>1 = normal, 1,3 = un 30 % más de área (con la canción si Song Affects Area).</summary>
        public float AreaMultiplier => BaseArea * (songAffectsArea && buffs != null ? buffs.AreaMultiplier : 1f);

        public event Action<CompanionAbility> CastStarted;
        public event Action<CompanionAbility> Released;
        public event Action<CompanionAbility> Cancelled;
        public event Action<int, float> CooldownStarted;
        public event Action<int> CooldownFinished;

        private void Awake()
        {
            brain = GetComponent<CompanionBrain>();
            health = GetComponent<Health>();
            buffs = GetComponent<BuffReceiver>();
            status = GetComponent<StatusEffects>();
            animator = GetComponentInChildren<Animator>();
            anim = new AnimatorParams(animator);

            GetComponents(abilities);
            abilities.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            readyAt = new float[abilities.Count];
            onCooldown = new bool[abilities.Count];
            for (int i = 0; i < abilities.Count; i++) abilities[i].Bind(this);
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            if (current != null) EndCast(false);
        }

        public CompanionAbility GetAbility(int slot) => InRange(slot) ? abilities[slot] : null;
        public bool IsReady(int slot) => InRange(slot) && !onCooldown[slot];

        public float CooldownRemaining(int slot) => InRange(slot) && onCooldown[slot] ? Mathf.Max(0f, readyAt[slot] - Time.time) : 0f;

        public float CooldownNormalized(int slot)
        {
            if (!InRange(slot) || !onCooldown[slot]) return 0f;
            float total = Mathf.Max(0.01f, abilities[slot].BaseData.cooldown);
            return Mathf.Clamp01(CooldownRemaining(slot) / total);
        }

        /// <summary>Se puede empezar un casteo ahora: no está caído, aturdido ni casteando otra cosa.</summary>
        public bool CanAct => current == null && !brain.IsDown && (status == null || !status.IsStunned);

        public bool TryUse(int slot, Vector3 aimPoint)
        {
            if (!InRange(slot) || !IsReady(slot) || !CanAct) return false;
            CompanionAbility ability = abilities[slot];
            if (!ability.CanStart(aimPoint)) return false;

            current = ability;
            currentIndex = slot;
            aim = aimPoint;
            castElapsed = 0f;
            castDuration = ability.BaseData.castTime;

            if (ability.BaseData.rootsCaster && !lockHeld)
            {
                brain.AddMoveLock();
                lockHeld = true;
            }

            anim.SetFloat(CastSpeedHash, CastSpeedMultiplier); // la canción acelera el casteo también en la animación
            if (!string.IsNullOrEmpty(ability.BaseData.animTrigger))
                anim.SetTrigger(Animator.StringToHash(ability.BaseData.animTrigger));

            FaceAim(true);
            ability.StartCast(aim);
            CastStarted?.Invoke(ability);

            if (castDuration <= 0f) FinishCast();
            return true;
        }

        /// <summary>Mueve el punto de puntería durante el casteo (por ejemplo, si el blanco camina).</summary>
        public void UpdateAim(Vector3 aimPoint) => aim = aimPoint;

        private void Update()
        {
            if (current != null)
            {
                if (status != null && status.IsStunned)
                {
                    EndCast(true);
                    return;
                }

                FaceAim(false);
                castElapsed += Time.deltaTime * Mathf.Max(0.1f, CastSpeedMultiplier);
                if (castElapsed >= castDuration) FinishCast();
            }

            for (int i = 0; i < onCooldown.Length; i++)
            {
                if (!onCooldown[i] || Time.time < readyAt[i]) continue;
                onCooldown[i] = false;
                CooldownFinished?.Invoke(i);
            }
        }

        private void FinishCast()
        {
            CompanionAbility ability = current;
            int index = currentIndex;
            Vector3 point = aim;
            StartCooldown(index, ability.BaseData.cooldown);
            EndCast(false);
            if (!string.IsNullOrEmpty(ability.BaseData.releaseAnimTrigger))
                anim.SetTrigger(Animator.StringToHash(ability.BaseData.releaseAnimTrigger));
            ability.Release(point);
            Released?.Invoke(ability);
        }

        /// <summary>Deja todas las habilidades listas (reinicio del nivel o de una prueba).</summary>
        public void ResetCooldowns()
        {
            if (current != null) EndCast(true);
            for (int i = 0; i < onCooldown.Length; i++)
            {
                if (onCooldown[i]) CooldownFinished?.Invoke(i);
                onCooldown[i] = false;
            }
        }

        /// <summary>Corta el casteo en curso (golpe, aturdimiento, muerte o una orden de arriba).</summary>
        public void Cancel() => EndCast(true);

        private void EndCast(bool cancelled)
        {
            CompanionAbility ability = current;
            int index = currentIndex;
            current = null;
            currentIndex = -1;
            if (lockHeld)
            {
                lockHeld = false;
                brain.RemoveMoveLock();
            }

            if (!cancelled || ability == null) return;
            ability.CancelCast();
            StartCooldown(index, ability.BaseData.cancelCooldown);
            // Los controllers sin trigger propio de casteo cortado (el de Brasa) lo cortan con la reacción al golpe.
            anim.SetTrigger(anim.Has(CastInterruptedHash) ? CastInterruptedHash : HitHash);
            Cancelled?.Invoke(ability);
        }

        private void StartCooldown(int slot, float seconds)
        {
            if (seconds <= 0f) return;
            // Una recarga que ya corre no se acorta por una cancelación.
            float end = Time.time + seconds;
            if (onCooldown[slot] && readyAt[slot] > end) return;
            readyAt[slot] = end;
            onCooldown[slot] = true;
            CooldownStarted?.Invoke(slot, seconds);
        }

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (current == null || !info.Interrupts || !current.BaseData.cancelledByHit) return;
            if (source.IsDead) return;
            EndCast(true);
        }

        private void OnDied(Health source, DamageInfo info)
        {
            if (current != null) EndCast(true);
        }

        private void FaceAim(bool instant)
        {
            Vector3 direction = aim - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            Quaternion target = Quaternion.LookRotation(direction);
            transform.rotation = instant ? target : Quaternion.RotateTowards(transform.rotation, target, 720f * Time.deltaTime);
        }

        private bool InRange(int slot) => slot >= 0 && slot < abilities.Count;
    }
}
