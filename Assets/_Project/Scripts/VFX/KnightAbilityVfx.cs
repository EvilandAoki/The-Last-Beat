using TheLastBeat.Abilities;
using TheLastBeat.Buffs;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>
    /// Efectos del caballero traídos del repositorio de Kevin (tarea 33): media luna azul mientras dura el Giro, polvo y
    /// estela en la punta del espadón durante la Embestida, y un anillo dorado a sus pies mientras la canción lo potencia.
    /// Solo escucha (AbilityCaster.Cast y BuffReceiver.BuffChanged); no toca las habilidades. Complementa a los efectos
    /// del pool (Vfx). Los objetos los crea el menú The Last Beat > Instalar extras de Kevin.
    /// </summary>
    public class KnightAbilityVfx : MonoBehaviour
    {
        [Tooltip("Media luna hija del modelo: gira con él durante el Giro.")]
        [SerializeField] private GameObject spinArc;
        [SerializeField] private ParticleSystem chargeDust;
        [SerializeField] private TrailRenderer chargeStreak;
        [SerializeField] private GameObject buffRing;

        private AbilityCaster caster;
        private BuffReceiver buffs;
        private float spinUntil;
        private bool spinning;
        private bool charging;

        private void Awake()
        {
            caster = GetComponent<AbilityCaster>();
            buffs = GetComponent<BuffReceiver>();
        }

        private void OnEnable()
        {
            if (caster != null) caster.Cast += OnCast;
            if (buffs != null) buffs.BuffChanged += SetRing;
            SetRing(buffs != null && buffs.IsBuffed);
            StopSpin();
            StopCharge();
        }

        private void OnDisable()
        {
            if (caster != null) caster.Cast -= OnCast;
            if (buffs != null) buffs.BuffChanged -= SetRing;
            SetRing(false);
            StopSpin();
            StopCharge();
        }

        private void Update()
        {
            bool casting = caster != null && caster.IsCasting;
            if (spinning && (!casting || Time.time >= spinUntil)) StopSpin();
            if (charging && !casting) StopCharge();
        }

        private void OnCast(int slot, AbilityData ability)
        {
            if (ability is SpinAbilityData spin)
            {
                spinning = true;
                spinUntil = Time.time + spin.spinDuration;
                if (spinArc != null) spinArc.SetActive(true);
            }
            else if (ability is ChargeAbilityData)
            {
                charging = true;
                if (chargeDust != null) chargeDust.Play(true);
                if (chargeStreak != null)
                {
                    chargeStreak.Clear();
                    chargeStreak.emitting = true;
                }
            }
        }

        private void StopSpin()
        {
            spinning = false;
            if (spinArc != null) spinArc.SetActive(false);
        }

        private void StopCharge()
        {
            charging = false;
            if (chargeDust != null) chargeDust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (chargeStreak != null) chargeStreak.emitting = false;
        }

        private void SetRing(bool visible)
        {
            if (buffRing != null) buffRing.SetActive(visible);
        }
    }
}
