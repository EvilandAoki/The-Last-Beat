using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// El fuego del báculo de Brasa, siguiendo los videos de referencia. Escucha a BrasaSpellVisual:
    ///  - Siempre: un resplandor naranja en el cristal y unas pocas ascuas que suben.
    ///  - Mientras castea: el resplandor crece y sale una llama del cristal, grande en la Bola de fuego y más
    ///    pequeña en la Cortina.
    ///  - Cuando sale un hechizo: un destello de rayos en el cristal.
    /// Va con los demás efectos en la raíz suelta (DetachedEffects) y sigue al cristal cuadro a cuadro. Solo dibuja.
    /// </summary>
    public class BrasaStaffVfx : MonoBehaviour
    {
        [SerializeField] private BrasaSpellVisual brasa;
        [Tooltip("Quad aditivo con el resplandor del cristal. Se gira hacia la cámara.")]
        [SerializeField] private Renderer glow;
        [Tooltip("Quad aditivo con el destello de rayos de cuando sale un hechizo.")]
        [SerializeField] private Renderer flare;
        [Tooltip("Llama del casteo. Siempre en marcha y sin emisión: la suelta este script desde el cristal.")]
        [SerializeField] private ParticleSystem flame;
        [Tooltip("Ascuas que suben del cristal. Igual que la llama.")]
        [SerializeField] private ParticleSystem embers;

        [Header("Resplandor")]
        [SerializeField, Min(0.05f)] private float idleSize = 0.55f;
        [SerializeField, Min(0.05f)] private float castSize = 1.8f;
        [SerializeField] private Color idleColor = new Color(1f, 0.52f, 0.14f, 0.7f);
        [SerializeField] private Color castColor = new Color(1f, 0.76f, 0.34f, 1f);

        [Header("Llama y ascuas (partículas por segundo)")]
        [SerializeField, Min(0f)] private float fireballFlames = 48f;
        [SerializeField, Min(0f)] private float curtainFlames = 22f;
        [SerializeField, Min(0f)] private float idleEmbers = 3f;
        [SerializeField, Min(0f)] private float castEmbers = 18f;

        [Header("Destello al salir el hechizo (tamaño en metros)")]
        [SerializeField, Min(0.1f)] private float sparkFlare = 1.5f;
        [SerializeField, Min(0.1f)] private float fireballFlare = 2.6f;
        [SerializeField, Min(0.1f)] private float curtainFlare = 2.2f;
        [SerializeField, Min(0.02f)] private float flareSeconds = 0.22f;
        [SerializeField] private Color flareColor = new Color(1f, 0.86f, 0.55f, 1f);

        private Transform view;
        private float charge;
        private float flamePending;
        private float emberPending;
        private float flareStart = -10f;
        private float flareSize;

        private void Awake()
        {
            HideAll();
        }

        private void OnEnable()
        {
            if (brasa == null) return;
            brasa.SparkFired += OnSpark;
            brasa.FireballThrown += OnFireball;
            brasa.CurtainRaised += OnCurtain;
        }

        private void OnDisable()
        {
            if (brasa != null)
            {
                brasa.SparkFired -= OnSpark;
                brasa.FireballThrown -= OnFireball;
                brasa.CurtainRaised -= OnCurtain;
            }

            charge = 0f;
            flareStart = -10f;
            HideAll();
        }

        private void OnSpark()
        {
            Flash(sparkFlare);
        }

        private void OnFireball()
        {
            Flash(fireballFlare);
        }

        private void OnCurtain()
        {
            Flash(curtainFlare);
        }

        /// <summary>Destello de rayos en el cristal, de ese tamaño en metros.</summary>
        public void Flash(float size)
        {
            flareStart = Time.time;
            flareSize = size;
        }

        private void LateUpdate()
        {
            Transform crystal = brasa != null && brasa.isActiveAndEnabled ? brasa.Crystal : null;
            if (crystal == null)
            {
                HideAll();
                return;
            }

            if (view == null)
            {
                Camera main = Camera.main;
                if (main != null) view = main.transform;
            }

            // Cuánto fuego hay en el cristal: sube con el casteo y cae en cuanto el hechizo sale o se corta.
            float wanted = 0f;
            float flames = 0f;
            float windup = brasa.Windup01;
            switch (brasa.Phase)
            {
                case BrasaPhase.FireballCast:
                case BrasaPhase.FireballThrow:
                    if (windup < 1f)
                    {
                        wanted = Mathf.Lerp(0.35f, 1f, windup);
                        flames = fireballFlames * wanted;
                    }

                    break;
                case BrasaPhase.CurtainCast:
                case BrasaPhase.CurtainRaise:
                    if (windup < 1f)
                    {
                        wanted = Mathf.Lerp(0.3f, 0.9f, windup);
                        flames = curtainFlames * wanted;
                    }

                    break;
                case BrasaPhase.Spark:
                    if (windup < 1f) wanted = 0.45f * windup;
                    break;
            }

            charge = Mathf.MoveTowards(charge, wanted, Time.deltaTime / (wanted > charge ? 0.25f : 0.15f));

            Vector3 point = crystal.position;
            float pulse = 1f + 0.07f * Mathf.Sin(Time.time * 8f) + 0.04f * Mathf.Sin(Time.time * 13.7f);
            Face(glow);
            GroundQuad.Place(glow, point, Mathf.Lerp(idleSize, castSize, charge) * pulse, Color.Lerp(idleColor, castColor, charge), 1f);

            Emit(flame, point, flames, ref flamePending);
            Emit(embers, point, Mathf.Lerp(idleEmbers, castEmbers, charge), ref emberPending);

            float t = (Time.time - flareStart) / flareSeconds;
            if (t >= 0f && t < 1f)
            {
                float open = 1f - (1f - t) * (1f - t);
                Face(flare);
                GroundQuad.Place(flare, point, flareSize * Mathf.Lerp(0.55f, 1f, open), flareColor, 1f - t * t);
            }
            else
            {
                GroundQuad.Hide(flare);
            }
        }

        /// <summary>Gira el quad hacia la cámara. Sin cámara se queda como esté: tumbado, que es como se ve desde arriba.</summary>
        private void Face(Renderer quad)
        {
            if (quad != null && view != null) quad.transform.rotation = view.rotation;
        }

        /// <summary>Lleva el sistema a ese punto y suelta las partículas que tocan en este cuadro.</summary>
        private static void Emit(ParticleSystem system, Vector3 point, float perSecond, ref float pending)
        {
            if (system == null) return;
            system.transform.position = point;

            pending += perSecond * Time.deltaTime;
            int count = Mathf.FloorToInt(pending);
            if (count <= 0) return;
            pending -= count;
            system.Emit(count);
        }

        private void HideAll()
        {
            GroundQuad.Hide(glow);
            GroundQuad.Hide(flare);
        }
    }
}
