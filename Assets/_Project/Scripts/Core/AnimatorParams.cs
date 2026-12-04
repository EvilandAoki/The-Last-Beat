using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.Core
{
    /// <summary>
    /// Escribe parámetros de un Animator solo si su controller los tiene. Así un modelo nuevo (o el provisional, sin
    /// Animator) funciona aunque todavía no traiga todos los parámetros, sin llenar la consola de avisos.
    /// </summary>
    public sealed class AnimatorParams
    {
        private readonly Animator animator;
        private readonly HashSet<int> names = new HashSet<int>();

        public bool IsValid => animator != null && animator.runtimeAnimatorController != null;

        public AnimatorParams(Animator animator)
        {
            this.animator = animator;
            if (!IsValid) return;
            foreach (AnimatorControllerParameter p in animator.parameters) names.Add(p.nameHash);
        }

        public void SetFloat(int hash, float value, float damp = 0f, float dt = 0f)
        {
            if (!IsValid || !names.Contains(hash)) return;
            if (damp > 0f) animator.SetFloat(hash, value, damp, dt);
            else animator.SetFloat(hash, value);
        }

        public void SetBool(int hash, bool value)
        {
            if (IsValid && names.Contains(hash)) animator.SetBool(hash, value);
        }

        public void SetTrigger(int hash)
        {
            if (IsValid && names.Contains(hash)) animator.SetTrigger(hash);
        }

        public bool Has(int hash) => IsValid && names.Contains(hash);
    }
}
