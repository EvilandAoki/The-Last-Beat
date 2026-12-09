using System;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Brasa;
using UnityEngine;

namespace TheLastBeat.Audio
{
    /// <summary>
    /// Sonidos de las habilidades de un compañero (tarea 65): el fuego de Brasa y la tierra de Gromm. Va en su prefab y escucha
    /// a su CompanionAbilityCaster (CastStarted y Released, sin tocar las habilidades); suena por SfxPlayer como los demás efectos. Cada habilidad tiene su aviso (al empezar a cargarla:
    /// es lo que deja verla venir) y su golpe (al soltarla); se busca por el nombre de la clase de la habilidad. La bola de fuego
    /// suena además al estallar. Un campo vacío no suena.
    /// Se arma con The Last Beat > Audio > Sonidos de Brasa y Gromm.
    /// </summary>
    public class CompanionSounds : MonoBehaviour
    {
        [Serializable]
        public class AbilitySounds
        {
            [Tooltip("Clase de la habilidad: FireballAbility, SparkAbility, FlameCurtainAbility, QuakeAbility o RockWallAbility.")]
            public string ability;
            [Tooltip("Al empezar a cargarla.")]
            public SfxCue windup = new SfxCue();
            [Tooltip("Al soltarla.")]
            public SfxCue release = new SfxCue();
        }

        public AbilitySounds[] abilities = new AbilitySounds[0];
        [Tooltip("Al estallar la bola de fuego (solo Brasa).")]
        public SfxCue fireballImpact = new SfxCue();

        private CompanionAbilityCaster caster;

        /// <summary>Habilidades lanzadas y soltadas con sonido desde que empezó la escena (para las pruebas).</summary>
        public int PlayedCount { get; private set; }

        private void Awake()
        {
            caster = GetComponentInChildren<CompanionAbilityCaster>(true);
            foreach (AbilitySounds s in abilities)
            {
                s.windup.Preload();
                s.release.Preload();
            }

            fireballImpact.Preload();
        }

        private void OnEnable()
        {
            if (caster != null)
            {
                caster.CastStarted += HandleCast;
                caster.Released += HandleRelease;
            }

            if (!fireballImpact.IsEmpty) FireballProjectile.AnyExploded += HandleFireball;
        }

        private void OnDisable()
        {
            if (caster != null)
            {
                caster.CastStarted -= HandleCast;
                caster.Released -= HandleRelease;
            }

            FireballProjectile.AnyExploded -= HandleFireball;
        }

        private void HandleCast(CompanionAbility ability) => Play(Find(ability)?.windup);
        private void HandleRelease(CompanionAbility ability) => Play(Find(ability)?.release);
        private void HandleFireball(Vector3 position) => Play(fireballImpact);

        private AbilitySounds Find(CompanionAbility ability)
        {
            string name = ability.GetType().Name;
            foreach (AbilitySounds s in abilities)
                if (s.ability == name) return s;
            return null;
        }

        private void Play(SfxCue cue)
        {
            if (cue == null || cue.IsEmpty) return;
            SfxPlayer.Play(cue);
            PlayedCount++;
        }
    }
}
