using System;
using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Characters
{
    /// <summary>
    /// Dispara triggers del Animator cuando una habilidad de la bardo empieza y, si hace falta, cuando termina.
    /// Escucha los eventos BardAbility.Started y BardAbility.Finished, así que las habilidades no necesitan
    /// conocer el Animator. Va en el mismo objeto que el BardAbilityCaster. Una fila por habilidad animada:
    ///  - BassDropAbility: trigger "BassDrop" (Golpe de bajo).
    ///  - DanceFloorAbility: trigger "DanceFloor" (Pista de baile).
    /// La animación termina sola. BardActionMoments lee el estado del Animator y avisa del instante del efecto.
    /// </summary>
    public class AbilityAnimationBridge : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public BardAbility ability;
            [Tooltip("Trigger del Animator que se dispara al lanzar la habilidad.")]
            public string trigger = "BassDrop";
            [Tooltip("Opcional. Trigger que se dispara cuando la habilidad termina o se cancela. Vacío = ninguno.")]
            public string finishedTrigger = "";
        }

        [Tooltip("Si se deja vacío, usa el primer Animator de los hijos.")]
        [SerializeField] private Animator animator;
        [SerializeField] private Entry[] entries = new Entry[0];

        private int[] startHashes;
        private int[] finishHashes;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            startHashes = new int[entries.Length];
            finishHashes = new int[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] == null) continue;
                startHashes[i] = string.IsNullOrEmpty(entries[i].trigger) ? 0 : Animator.StringToHash(entries[i].trigger);
                finishHashes[i] = string.IsNullOrEmpty(entries[i].finishedTrigger) ? 0 : Animator.StringToHash(entries[i].finishedTrigger);
            }
        }

        private void OnEnable()
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] == null || entries[i].ability == null) continue;
                entries[i].ability.Started += OnAbilityStarted;
                entries[i].ability.Finished += OnAbilityFinished;
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] == null || entries[i].ability == null) continue;
                entries[i].ability.Started -= OnAbilityStarted;
                entries[i].ability.Finished -= OnAbilityFinished;
            }
        }

        private void OnAbilityStarted(BardAbility ability)
        {
            int index = IndexOf(ability);
            if (index < 0 || animator == null || !animator.isActiveAndEnabled) return;

            // Por si quedó pendiente de un uso anterior que se canceló.
            if (finishHashes[index] != 0) animator.ResetTrigger(finishHashes[index]);
            if (startHashes[index] != 0) animator.SetTrigger(startHashes[index]);
        }

        private void OnAbilityFinished(BardAbility ability)
        {
            int index = IndexOf(ability);
            if (index < 0 || animator == null || !animator.isActiveAndEnabled) return;

            if (startHashes[index] != 0) animator.ResetTrigger(startHashes[index]);
            if (finishHashes[index] != 0) animator.SetTrigger(finishHashes[index]);
        }

        private int IndexOf(BardAbility ability)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] != null && entries[i].ability == ability) return i;
            }

            return -1;
        }
    }
}
