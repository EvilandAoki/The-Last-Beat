using System;
using UnityEngine;

namespace TheLastBeat.Combat
{
    /// <summary>
    /// Avisos globales de combate que no tienen otro dueño. Por ahora, las curaciones: así los números verdes, los
    /// destellos y el sonido se enteran sin que la habilidad que cura los conozca.
    /// </summary>
    public static class CombatEvents
    {
        /// <summary>Alguien recuperó vida: a quién y cuánto (lo que devolvió Health.Heal).</summary>
        public static event Action<Health, float> Healed;

        public static void RaiseHeal(Health target, float amount) => Healed?.Invoke(target, amount);

        // Si se desactiva "Domain Reload" en Play Mode, los eventos estáticos sobreviven entre
        // partidas y se acumulan suscriptores. Esto los limpia al iniciar cada Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Healed = null;
    }
}
