using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Enemies.Boss;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// La parte del HUD de la fase 2 (tarea 64): lo que GameHud no tiene.
    ///  · Panel del grupo: vida de cada compañero de la IA (Brasa y Gromm) y las recargas de sus habilidades, debajo del panel del
    ///    caballero y la bardo. Se arma solo con los CompanionBrain que haya en la escena (los que no son de apoyo: Lira ya está en
    ///    GameHud), y se rehace si entra o sale alguno. Un compañero caído queda en gris con «FUERA DE COMBATE».
    ///  · Barra de jefe de Varkas arriba al centro, con la marca del cambio de fase (a media vida) y el aviso «FASE 2».
    /// Los íconos de las habilidades salen de CompanionAbilityData.icon; sin ícono se ve un recuadro de color con la inicial.
    /// Construye su Canvas por código (como GameHud) y no necesita assets. Va en Prefabs/UI/Hud.prefab junto a GameHud.
    /// </summary>
    public class PartyHud : MonoBehaviour
    {
        [SerializeField] private Color rangedColor = new Color(1f, 0.55f, 0.15f);
        [SerializeField] private Color tankColor = new Color(0.82f, 0.62f, 0.3f);
        [SerializeField] private Color supportColor = new Color(0.75f, 0.35f, 0.85f);
        [SerializeField] private Color readyColor = new Color(0.4f, 0.95f, 0.5f);
        [SerializeField] private Color coolingColor = new Color(0.55f, 0.55f, 0.55f);
        [SerializeField] private Color bossColor = new Color(0.85f, 0.15f, 0.15f);
        [SerializeField] private Color downColor = new Color(0.35f, 0.35f, 0.38f);
        [Tooltip("Cada cuántos segundos revisa si entró o salió algún compañero.")]
        [SerializeField, Min(0.1f)] private float rosterInterval = 0.5f;
        [Tooltip("Segundos que sigue visible la barra de Varkas después de caer.")]
        [SerializeField, Min(0f)] private float bossLingerSeconds = 2f;

        private class SlotView
        {
            public Image border, overlay, icon;
            public Text seconds;
            public int shownSeconds = -1;
        }

        private class Row
        {
            public CompanionBrain brain;
            public Health health;
            public CompanionAbilityCaster caster;
            public Image fill, bar;
            public Text value;
            public GameObject downLabel;
            public Color color;
            public SlotView[] slots;
            public int shownHealth = -1;
            public bool shownDown;
            public bool initialized;
        }

        private Canvas canvas;
        private RectTransform partyPanel;
        private readonly List<Row> rows = new List<Row>(4);
        private readonly List<CompanionBrain> roster = new List<CompanionBrain>(4);
        private float nextRosterCheck;

        // Barra de jefe
        private RectTransform bossPanel;
        private Image bossFill;
        private Text bossName, bossPhase, bossValue;
        private Varkas boss;
        private float bossDefeatedAt = -1f;
        private float bossPulseUntil;
        private int bossShownPhase;
        private int bossShownHealth = -1;

        private const float RowHeight = 112f;
        private const float BarWidth = 360f;

        private void Start()
        {
            canvas = UiKit.CreateCanvas(transform, "PartyCanvas", 9, false);
            BuildBossBar();
            RebuildRoster();
            Varkas.AnyPhaseChanged += OnBossPhase;
        }

        private void OnDestroy() => Varkas.AnyPhaseChanged -= OnBossPhase;

        private void Update()
        {
            if (Time.unscaledTime >= nextRosterCheck)
            {
                nextRosterCheck = Time.unscaledTime + rosterInterval;
                if (RosterChanged()) RebuildRoster();
            }

            for (int i = 0; i < rows.Count; i++) UpdateRow(rows[i]);
            UpdateBoss();
        }

        // ---------------------------------------------------------------- Panel del grupo

        private bool RosterChanged()
        {
            int n = 0;
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (!Listed(all[i])) continue;
                if (n >= roster.Count || roster[n] != all[i]) return true;
                n++;
            }

            return n != roster.Count;
        }

        private static bool Listed(CompanionBrain brain) =>
            brain != null && brain.Role != null && brain.Role.behavior != CompanionRole.Behavior.Support;

        private void RebuildRoster()
        {
            if (partyPanel != null) Destroy(partyPanel.gameObject);
            partyPanel = null;
            rows.Clear();
            roster.Clear();
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++) if (Listed(all[i])) roster.Add(all[i]);
            if (roster.Count == 0) return;

            float height = roster.Count * RowHeight + 8f;
            partyPanel = UiKit.Rect(canvas.transform, "PanelGrupo", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(62f, -270f), new Vector2(700f, height));
            RectTransform background = UiKit.Rect(partyPanel, "Fondo", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            background.offsetMin = new Vector2(-34f, -34f);
            background.offsetMax = new Vector2(34f, 34f);
            UiKit.Panel(background);

            for (int i = 0; i < roster.Count; i++) rows.Add(BuildRow(roster[i], i));
        }

        private Row BuildRow(CompanionBrain brain, int index)
        {
            var row = new Row { brain = brain, health = brain.Health, caster = brain.GetComponent<CompanionAbilityCaster>(), color = ColorFor(brain.Role) };
            float y = -index * RowHeight - 4f;

            string title = string.IsNullOrEmpty(brain.DisplayName) ? brain.name : brain.DisplayName;
            Text name = UiKit.Label(UiKit.Rect(partyPanel, "Nombre", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, y), new Vector2(340f, 32f)), title.ToUpperInvariant(), 26, TextAnchor.UpperLeft, Color.white, UiFont.Title);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;

            RectTransform bar = UiKit.Rect(partyPanel, "Barra", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, y - 40f), new Vector2(BarWidth, 30f));
            row.bar = UiKit.Fill(bar, new Color(0.12f, 0.12f, 0.14f, 0.95f));
            RectTransform fillRect = UiKit.Rect(bar, "Relleno", new Vector2(0.006f, 0.1f), new Vector2(0.994f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            row.fill = UiKit.Fill(fillRect, row.color);
            row.fill.sprite = HudSprites.Square;
            row.fill.type = Image.Type.Filled;
            row.fill.fillMethod = Image.FillMethod.Horizontal;
            row.fill.fillAmount = 1f;
            Text value = UiKit.Label(UiKit.Rect(bar, "Valor", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero),
                string.Empty, 22, TextAnchor.MiddleCenter, Color.white, UiFont.Number);
            value.horizontalOverflow = HorizontalWrapMode.Overflow;
            row.value = value;

            Text down = UiKit.Label(UiKit.Rect(bar, "FueraDeCombate", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero),
                "FUERA DE COMBATE", 20, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.85f), UiFont.Title);
            down.horizontalOverflow = HorizontalWrapMode.Overflow;
            row.downLabel = down.gameObject;
            row.downLabel.SetActive(false);

            int count = row.caster != null ? row.caster.SlotCount : 0;
            row.slots = new SlotView[count];
            for (int i = 0; i < count; i++) row.slots[i] = BuildSlot(row, i, y);
            return row;
        }

        private SlotView BuildSlot(Row row, int index, float y)
        {
            var view = new SlotView();
            CompanionAbilityData data = row.caster.GetAbility(index).BaseData;
            RectTransform slot = UiKit.Rect(partyPanel, "Habilidad" + (index + 1), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarWidth + 44f + index * 76f, y - 4f), new Vector2(68f, 68f));
            view.border = UiKit.Fill(slot, readyColor);
            view.border.sprite = HudSprites.Square;
            RectTransform back = UiKit.Rect(slot, "Fondo", new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            back.offsetMin = Vector2.zero;
            back.offsetMax = Vector2.zero;
            UiKit.Fill(back, new Color(0.08f, 0.09f, 0.12f, 0.95f)).sprite = HudSprites.Square;

            RectTransform iconRect = UiKit.Rect(slot, "Icono", new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;
            view.icon = UiKit.Fill(iconRect, data != null && data.icon != null ? Color.white : row.color * 0.55f);
            view.icon.sprite = data != null && data.icon != null ? data.icon : HudSprites.Square;
            if (data == null || data.icon == null)
            {
                string initial = data != null && !string.IsNullOrEmpty(data.displayName) ? data.displayName.Substring(0, 1) : "?";
                Text letter = UiKit.Label(UiKit.Rect(iconRect, "Inicial", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero),
                    initial, 34, TextAnchor.MiddleCenter, Color.white, UiFont.Title);
                letter.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            RectTransform overlayRect = UiKit.Rect(slot, "Recarga", new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            view.overlay = UiKit.Fill(overlayRect, new Color(0f, 0f, 0f, 0.7f));
            view.overlay.sprite = HudSprites.Square;
            view.overlay.type = Image.Type.Filled;
            view.overlay.fillMethod = Image.FillMethod.Radial360;
            view.overlay.fillOrigin = 2;
            view.overlay.fillClockwise = true;
            view.overlay.fillAmount = 0f;

            view.seconds = UiKit.Label(UiKit.Rect(slot, "Segundos", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero),
                string.Empty, 30, TextAnchor.MiddleCenter, Color.white, UiFont.Number);
            view.seconds.horizontalOverflow = HorizontalWrapMode.Overflow;
            return view;
        }

        private Color ColorFor(CompanionRole role)
        {
            switch (role.behavior)
            {
                case CompanionRole.Behavior.Ranged: return rangedColor;
                case CompanionRole.Behavior.Tank: return tankColor;
                default: return supportColor;
            }
        }

        private void UpdateRow(Row row)
        {
            if (row.brain == null || row.health == null) return;
            bool down = row.brain.IsDown;
            if (!row.initialized || down != row.shownDown)
            {
                // Solo cuando cambia: asignar colores y activar objetos cada frame marca el Canvas como sucio sin necesidad.
                row.initialized = true;
                row.shownDown = down;
                row.fill.color = down ? downColor : row.color;
                row.downLabel.SetActive(down);
                row.value.enabled = !down;
            }

            float fillAmount = row.health.MaxHealth > 0f ? row.health.CurrentHealth / row.health.MaxHealth : 0f;
            if (!Mathf.Approximately(row.fill.fillAmount, fillAmount)) row.fill.fillAmount = fillAmount;
            int health = Mathf.CeilToInt(row.health.CurrentHealth);
            if (health != row.shownHealth)
            {
                row.shownHealth = health;
                row.value.text = $"{health} / {Mathf.CeilToInt(row.health.MaxHealth)}";
            }

            for (int i = 0; i < row.slots.Length; i++) UpdateSlot(row, i, down);
        }

        private static void UpdateSlot(Row row, int index, bool down)
        {
            SlotView view = row.slots[index];
            float remaining = row.caster.CooldownRemaining(index);
            float overlay = down ? 1f : row.caster.CooldownNormalized(index);
            if (!Mathf.Approximately(view.overlay.fillAmount, overlay)) view.overlay.fillAmount = overlay;
            Color border = down || remaining > 0f ? new Color(0.55f, 0.55f, 0.55f) : new Color(0.4f, 0.95f, 0.5f);
            if (row.caster.IsCasting && row.caster.Current == row.caster.GetAbility(index)) border = new Color(1f, 0.85f, 0.25f); // casteando
            if (view.border.color != border) view.border.color = border;
            int seconds = !down && remaining > 0f ? Mathf.CeilToInt(remaining) : -1;
            if (seconds == view.shownSeconds) return;
            view.shownSeconds = seconds;
            view.seconds.text = seconds < 0 ? string.Empty : seconds.ToString();
        }

        // ---------------------------------------------------------------- Barra de Varkas

        private void BuildBossBar()
        {
            bossPanel = UiKit.Rect(canvas.transform, "BarraDeJefe", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(900f, 84f));
            RectTransform background = UiKit.Rect(bossPanel, "Fondo", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            background.offsetMin = new Vector2(-30f, -22f);
            background.offsetMax = new Vector2(30f, 22f);
            UiKit.Panel(background);

            Text name = UiKit.Label(UiKit.Rect(bossPanel, "Nombre", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -2f), new Vector2(400f, 34f)),
                "VARKAS", 30, TextAnchor.UpperLeft, Color.white, UiFont.Title);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            bossName = name;
            bossPhase = UiKit.Label(UiKit.Rect(bossPanel, "Fase", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -4f), new Vector2(300f, 30f)),
                string.Empty, 24, TextAnchor.UpperRight, new Color(1f, 0.85f, 0.25f), UiFont.Title);
            bossPhase.horizontalOverflow = HorizontalWrapMode.Overflow;

            RectTransform bar = UiKit.Rect(bossPanel, "Barra", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-20f, 30f));
            UiKit.Fill(bar, new Color(0.12f, 0.12f, 0.14f, 0.95f));
            RectTransform fillRect = UiKit.Rect(bar, "Relleno", new Vector2(0.004f, 0.1f), new Vector2(0.996f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            bossFill = UiKit.Fill(fillRect, bossColor);
            bossFill.sprite = HudSprites.Square;
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossFill.fillAmount = 1f;
            bossValue = UiKit.Label(UiKit.Rect(bar, "Valor", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero),
                string.Empty, 20, TextAnchor.MiddleCenter, Color.white, UiFont.Number);
            bossValue.horizontalOverflow = HorizontalWrapMode.Overflow;

            // La marca del cambio de fase: una línea clara a media vida (su posición se ajusta cuando aparece Varkas).
            RectTransform mark = UiKit.Rect(bar, "MarcaFase2", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 0f));
            UiKit.Fill(mark, new Color(1f, 0.95f, 0.8f, 0.95f)).sprite = HudSprites.Square;
            bossMark = mark;
            bossPanel.gameObject.SetActive(false);
        }

        private RectTransform bossMark;

        private void UpdateBoss()
        {
            if (boss == null || boss.Health == null || boss.Health.gameObject == null || (!boss.isActiveAndEnabled && !boss.Health.IsDead))
                boss = FindBoss();

            if (boss == null)
            {
                bossPanel.gameObject.SetActive(false);
                return;
            }

            bool dead = boss.Health.IsDead;
            if (dead && bossDefeatedAt < 0f) bossDefeatedAt = Time.unscaledTime;
            if (!dead) bossDefeatedAt = -1f;
            if (dead && Time.unscaledTime - bossDefeatedAt > bossLingerSeconds)
            {
                bossPanel.gameObject.SetActive(false);
                boss = null;
                return;
            }

            bossPanel.gameObject.SetActive(true);
            float bossFillAmount = Mathf.Clamp01(boss.Normalized);
            if (!Mathf.Approximately(bossFill.fillAmount, bossFillAmount)) bossFill.fillAmount = bossFillAmount;
            int bossHealth = Mathf.CeilToInt(boss.Health.CurrentHealth);
            if (bossHealth != bossShownHealth)
            {
                // El texto solo se arma cuando cambia la vida: una cadena nueva cada frame es basura para el GC.
                bossShownHealth = bossHealth;
                bossValue.text = $"{bossHealth} / {Mathf.CeilToInt(boss.Health.MaxHealth)}";
            }
            if (bossMark.anchorMin.x != boss.Phase2Threshold)
            {
                bossMark.anchorMin = new Vector2(boss.Phase2Threshold, 0f);
                bossMark.anchorMax = new Vector2(boss.Phase2Threshold, 1f);
                bossMark.anchoredPosition = Vector2.zero;
            }

            bool markVisible = boss.Phase < 2;
            if (bossMark.gameObject.activeSelf != markVisible) bossMark.gameObject.SetActive(markVisible);

            if (boss.Phase != bossShownPhase)
            {
                bossShownPhase = boss.Phase;
                bossPhase.text = boss.Phase >= 2 ? "FASE 2" : string.Empty;
            }

            float pulse = Mathf.Clamp01((bossPulseUntil - Time.unscaledTime) / 0.5f);
            bossPanel.localScale = Vector3.one * (1f + 0.06f * pulse);
        }

        private static Varkas FindBoss()
        {
            var all = Varkas.Active;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Health != null && !all[i].Health.IsDead) return all[i];
            return null;
        }

        private void OnBossPhase(Varkas v, int phase) => bossPulseUntil = Time.unscaledTime + 0.5f;
    }
}
