using System.Collections;
using TheLastBeat.Abilities;
using TheLastBeat.Buffs;
using TheLastBeat.Combat;
using TheLastBeat.Player;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// HUD del jugador (tarea 34, rediseñado en la tarea 117): el marco del caballero arriba a la izquierda (retrato, vida
    /// con estela de daño y el aviso "POTENCIADO" cuando la canción lo potencia) y la barra de acciones abajo al centro
    /// (ataque básico, Q y E, sin nombres: solo íconos con la tecla en una pestaña).
    ///
    /// Los compañeros (bardo con su canción, Brasa y Gromm) van en PartyHud, debajo de este marco; si la escena no tiene
    /// PartyHud, este componente lo agrega. Construye su propio Canvas por código (referencia 1920x1080: las medidas son
    /// las del diseño). Se actualiza por eventos (Health.HealthChanged, AbilityCaster.CooldownStarted/Finished,
    /// BuffReceiver.BuffChanged); una corrutina solo corre mientras hay algo que animar y se apaga sola.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        [Header("Objetivo (vacío = lo busca en la escena)")]
        [SerializeField] private PlayerController knight;

        [Header("Textos")]
        [SerializeField] private string heroName = "CABALLERO";
        [Tooltip("Tecla que se lee bajo cada habilidad (Q y E).")]
        [SerializeField] private string[] slotKeys = { "Q", "E" };
        [SerializeField] private string basicKey = "CLIC";

        [Header("Colores")]
        [SerializeField] private Color knightColor = new Color(0.3f, 0.6f, 1f);
        [Tooltip("Color del aviso POTENCIADO.")]
        [SerializeField] private Color buffColor = new Color(1f, 0.83f, 0.3f);
        [Tooltip("Aura del retrato mientras la canción lo potencia.")]
        [SerializeField] private Color buffAuraColor = new Color(0.3f, 0.9f, 0.45f, 0.55f);

        private Health knightHealth;
        private BuffReceiver knightBuffs;
        private AbilityCaster abilities;

        private HudBar bar;
        private HudPortrait portrait;
        private GameObject buffBadge;
        private HudSlot basicSlot;
        private readonly HudSlot[] slots = new HudSlot[AbilityCaster.SlotCount];
        private Coroutine ticker;

        // ---------------------------------------------------------------- Ciclo de vida

        private void Start()
        {
            if (knight == null) knight = FindFirstObjectByType<PlayerController>();
            if (knight != null)
            {
                knightHealth = knight.GetComponent<Health>();
                knightBuffs = knight.GetComponent<BuffReceiver>();
                abilities = knight.GetComponent<AbilityCaster>();
            }

            // Los compañeros van en PartyHud: si la escena no lo trae (un HUD armado antes de la fase 2), se agrega aquí.
            if (FindFirstObjectByType<PartyHud>() == null) gameObject.AddComponent<PartyHud>();

            BuildUi();
            Subscribe();
            RefreshAll();
        }

        private void OnDestroy() => Unsubscribe();

        private void Subscribe()
        {
            if (knightHealth != null) knightHealth.HealthChanged += OnKnightHealth;
            if (knightBuffs != null) knightBuffs.BuffChanged += OnKnightBuffChanged;
            if (abilities != null)
            {
                abilities.CooldownStarted += OnCooldownStarted;
                abilities.CooldownFinished += OnCooldownFinished;
            }
        }

        private void Unsubscribe()
        {
            if (knightHealth != null) knightHealth.HealthChanged -= OnKnightHealth;
            if (knightBuffs != null) knightBuffs.BuffChanged -= OnKnightBuffChanged;
            if (abilities != null)
            {
                abilities.CooldownStarted -= OnCooldownStarted;
                abilities.CooldownFinished -= OnCooldownFinished;
            }
        }

        /// <summary>Vuelve a leer todo (por ejemplo tras cambiar la habilidad de una ranura o reiniciar el nivel).</summary>
        public void RefreshAll()
        {
            if (bar == null) return;
            if (knightHealth != null) bar.Set(knightHealth.CurrentHealth, knightHealth.MaxHealth);
            OnKnightBuffChanged(knightBuffs != null && knightBuffs.IsBuffed);
            for (int i = 0; i < slots.Length; i++)
            {
                AbilityData ability = abilities != null ? abilities.GetAbility(i) : null;
                slots[i].SetIcon(ability != null ? ability.icon : null);
                TickSlot(i);
            }

            basicSlot.Apply(0f, 0f, false, knight == null);
            EnsureTicker();
        }

        // ---------------------------------------------------------------- Eventos

        private void OnKnightHealth(Health health)
        {
            bar.Set(health.CurrentHealth, health.MaxHealth);
            EnsureTicker();
        }

        private void OnKnightBuffChanged(bool buffed)
        {
            if (buffBadge != null) buffBadge.SetActive(buffed);
            if (portrait != null) portrait.SetAura(buffed ? buffAuraColor : Color.clear);
        }

        private void OnCooldownStarted(int slot, float duration) => EnsureTicker();

        private void OnCooldownFinished(int slot) => EnsureTicker();

        // ---------------------------------------------------------------- Corrutina solo mientras hay algo que animar

        private void EnsureTicker()
        {
            // Primero una pasada aquí mismo: si no queda nada que animar no se arranca la corrutina.
            if (ticker != null || !isActiveAndEnabled || bar == null) return;
            if (TickOnce()) ticker = StartCoroutine(Tick());
        }

        private void OnDisable() => ticker = null; // Unity detiene las corrutinas al desactivar el objeto

        private bool TickOnce()
        {
            bool busy = bar.Tick();
            for (int i = 0; i < slots.Length; i++) busy |= TickSlot(i);
            return busy;
        }

        private IEnumerator Tick()
        {
            do yield return null;
            while (TickOnce());
            ticker = null;
        }

        private bool TickSlot(int index)
        {
            if (abilities == null || abilities.GetAbility(index) == null) return slots[index].Apply(0f, 0f, false, true);
            return slots[index].Apply(abilities.CooldownRemaining(index), abilities.CooldownNormalized(index), false, false);
        }

        // ---------------------------------------------------------------- Construcción del Canvas

        private void BuildUi()
        {
            Transform root = UiKit.CreateCanvas(transform, "HudCanvas", 10, false).transform;
            BuildKnightFrame(root);
            BuildActionBar(root);
        }

        /// <summary>Marco del caballero: placa 352 x 104 en (20, 20), retrato de 88 y barra de 232 x 20.</summary>
        private void BuildKnightFrame(Transform root)
        {
            HudKit.Plate(HudKit.At(root, "MarcoCaballero", HudKit.TopLeft, new Vector2(20f, -20f), new Vector2(352f, 104f)));
            portrait = new HudPortrait(root, "RetratoCaballero", HudKit.TopLeft, new Vector2(28f, -28f), 88f, 3f, HudKit.Gold, "retrato_caballero");
            HudKit.Label(HudKit.At(root, "NombreCaballero", HudKit.TopLeft, new Vector2(128f, -28f), new Vector2(232f, 32f)),
                heroName, 22, TextAnchor.UpperLeft, HudKit.Ink, UiFont.Title);
            bar = new HudBar(root, "BarraCaballero", HudKit.TopLeft, new Vector2(128f, -64f), new Vector2(232f, 20f), knightColor, true, 13);

            // POTENCIADO: nota + texto, debajo de la barra.
            RectTransform badge = HudKit.At(root, "Potenciado", HudKit.TopLeft, new Vector2(128f, -90f), new Vector2(160f, 16f));
            HudKit.Picture(HudKit.At(badge, "Nota", HudKit.TopLeft, Vector2.zero, new Vector2(14f, 14f)), HudSprites.Note, buffColor);
            HudKit.Label(HudKit.At(badge, "Texto", HudKit.TopLeft, new Vector2(19f, 1f), new Vector2(140f, 16f)), "POTENCIADO", 12,
                TextAnchor.UpperLeft, buffColor, UiFont.Title, 1f);
            buffBadge = badge.gameObject;
            buffBadge.SetActive(false);
        }

        /// <summary>
        /// Barra de acciones abajo al centro: básico 60 px y Q/E de 76 px, separadas 14 px, apoyadas a 36 px del borde.
        /// Ancla y pivote abajo al centro: x es el centro de cada ranura respecto al centro de la pantalla.
        /// </summary>
        private void BuildActionBar(Transform root)
        {
            basicSlot = new HudSlot(root, "AtaqueBasico", HudKit.BottomCenter, new Vector2(-90f, 36f), 60f, 10f, 0, basicKey, 40f);
            basicSlot.SetIcon(HudKit.Art("basico_caballero"));

            float[] centers = { -8f, 82f };
            for (int i = 0; i < slots.Length; i++)
            {
                string key = slotKeys != null && i < slotKeys.Length ? slotKeys[i] : string.Empty;
                slots[i] = new HudSlot(root, "Habilidad" + (i + 1), HudKit.BottomCenter, new Vector2(i < centers.Length ? centers[i] : 82f + 90f * (i - 1), 36f),
                    76f, 12f, 28, key);
            }
        }
    }
}
