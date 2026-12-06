using TheLastBeat.Abilities;
using TheLastBeat.Buffs;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>
    /// Efectos propios del caballero (tarea 33): media luna azul mientras dura el Giro, anillo y chispas cuando lo remata
    /// clavando el espadón, polvo y estela en la punta del espadón durante la Embestida, y un anillo dorado a sus pies
    /// mientras la canción lo potencia.
    /// Solo escucha (AbilityCaster.Cast y BuffReceiver.BuffChanged); no toca las habilidades. Va en la raíz de Knight.prefab
    /// y sus objetos los crea el menú The Last Beat > Arte > Caballero: montar solo los efectos.
    /// </summary>
    public class KnightAbilityVfx : MonoBehaviour
    {
        [Tooltip("Media luna hija del modelo: gira con él durante el Giro.")]
        [SerializeField] private GameObject spinArc;
        [SerializeField] private ParticleSystem chargeDust;
        [SerializeField] private TrailRenderer chargeStreak;
        [SerializeField] private GameObject buffRing;

        [Header("Remate del Giro")]
        [Tooltip("Anillo que se abre a ras de suelo hasta el radio de la explosión.")]
        [SerializeField] private Transform spinWave;
        [SerializeField] private ParticleSystem spinSparks;
        [SerializeField, Min(0.05f)] private float waveDuration = 0.4f;
        [SerializeField] private Color waveColor = new Color(0.35f, 0.75f, 1f, 1f);
        [Tooltip("Tamaño del anillo al aparecer, como fracción del radio final.")]
        [SerializeField, Range(0f, 1f)] private float waveStartScale = 0.15f;
        [SerializeField] private float groundOffset = 0.06f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private AbilityCaster caster;
        private BuffReceiver buffs;
        private Renderer waveRenderer;
        private MaterialPropertyBlock block;
        private float spinUntil;
        private bool spinning;
        private bool charging;
        private float waveAt = -1f;     // instante del remate; negativo = no hay ninguno pendiente
        private float waveStart = -1f;  // instante en que el anillo empezó a abrirse; negativo = no se está viendo
        private float waveRadius;
        private Vector3 waveCenter;

        private void Awake()
        {
            caster = GetComponent<AbilityCaster>();
            buffs = GetComponent<BuffReceiver>();
            block = new MaterialPropertyBlock();
            if (spinWave != null) waveRenderer = spinWave.GetComponent<Renderer>();
        }

        private void OnEnable()
        {
            if (caster != null) caster.Cast += OnCast;
            if (buffs != null) buffs.BuffChanged += SetRing;
            SetRing(buffs != null && buffs.IsBuffed);
            StopSpin();
            StopCharge();
            StopWave();
        }

        private void OnDisable()
        {
            if (caster != null) caster.Cast -= OnCast;
            if (buffs != null) buffs.BuffChanged -= SetRing;
            SetRing(false);
            StopSpin();
            StopCharge();
            StopWave();
        }

        private void Update()
        {
            bool casting = caster != null && caster.IsCasting;
            if (spinning && !casting) waveAt = -1f; // le cortaron el Giro (un aturdimiento, la muerte): no hay remate
            if (spinning && (!casting || Time.time >= spinUntil)) StopSpin();
            if (charging && !casting) StopCharge();

            if (waveAt >= 0f && Time.time >= waveAt)
            {
                waveAt = -1f;
                if (casting) StartWave();
            }

            if (waveStart >= 0f) UpdateWave();
        }

        private void OnCast(int slot, AbilityData ability)
        {
            if (ability is SpinAbilityData spin)
            {
                spinning = true;
                spinUntil = Time.time + spin.spinDuration;
                // El remate cae cuando la habilidad aplica la explosión, con su mismo radio.
                waveAt = spinUntil + spin.explosionDelay;
                float area = buffs != null ? buffs.AreaMultiplier : 1f;
                waveRadius = spin.GetRadius(caster.GetLevel(slot)) * area * spin.explosionRadiusMultiplier;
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

        private void StartWave()
        {
            waveCenter = transform.position + Vector3.up * groundOffset;
            if (spinWave != null)
            {
                waveStart = Time.time;
                spinWave.gameObject.SetActive(true);
                UpdateWave();
            }

            if (spinSparks != null)
            {
                spinSparks.transform.position = waveCenter + Vector3.up * 0.25f;
                ParticleSystem.MainModule main = spinSparks.main;
                float speed = waveRadius / 0.4f; // llegan al borde del anillo más o menos cuando se apagan
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed * 1.1f);
                spinSparks.Play(true);
            }
        }

        /// <summary>El anillo crece hasta el radio de la explosión y se desvanece. Se queda donde estalló aunque el caballero se mueva.</summary>
        private void UpdateWave()
        {
            float t = Mathf.Clamp01((Time.time - waveStart) / waveDuration);
            float eased = 1f - (1f - t) * (1f - t);
            float diameter = Mathf.Lerp(waveStartScale, 1f, eased) * waveRadius * 2f;
            spinWave.position = waveCenter;
            spinWave.localScale = new Vector3(diameter, diameter, 1f);
            if (waveRenderer != null)
            {
                Color color = waveColor;
                color.a *= 1f - t;
                block.SetColor(BaseColorId, color);
                waveRenderer.SetPropertyBlock(block);
            }

            if (t >= 1f) StopWave();
        }

        private void StopWave()
        {
            waveStart = -1f;
            if (spinWave != null) spinWave.gameObject.SetActive(false);
        }

        private void SetRing(bool visible)
        {
            if (buffRing != null) buffRing.SetActive(visible);
        }
    }
}
