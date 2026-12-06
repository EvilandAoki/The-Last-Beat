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
    /// La parte del HUD de los compañeros y del jefe (tarea 64, rediseñada en la tarea 117):
    ///  · Marcos de aliados debajo del marco del caballero (GameHud): uno por cada CompanionBrain de la escena, en orden
    ///    bardo, Brasa y Gromm (por rol: apoyo, distancia y tanque). Cada uno lleva retrato circular, nombre, vida y sus dos
    ///    habilidades en pequeño (36 px) con la recarga. Los ataques básicos no salen (recargas cortas: solo parpadearían).
    ///    Un compañero caído queda gris con «FUERA DE COMBATE». Se rehace si entra o sale alguno.
    ///  · La canción de la bardo es una insignia sobre su retrato: verde con aura = canta; roja con X y temporizador =
    ///    interrumpida; ámbar con temporizador = recuperándose; violeta con X = silenciada por un enemigo; gris = apagada.
    ///  · Barra de jefe de Varkas arriba al centro, con la marca del cambio de fase (a media vida) y el aviso «FASE 2».
    /// Los íconos salen de CompanionAbilityData.icon y BardAbilityData.icon; los retratos, de Resources/Hud.
    /// Construye su Canvas por código. Va en Prefabs/UI/Hud.prefab junto a GameHud.
    /// </summary>
    public class PartyHud : MonoBehaviour
    {
        [Header("Colores por rol")]
        [SerializeField] private Color rangedColor = new Color(1f, 0.55f, 0.15f);
        [SerializeField] private Color tankColor = new Color(0.82f, 0.62f, 0.3f);
        [SerializeField] private Color supportColor = new Color(0.75f, 0.35f, 0.85f);
        [SerializeField] private Color bossColor = new Color(0.85f, 0.15f, 0.15f);
        [SerializeField] private Color downColor = new Color(0.35f, 0.35f, 0.38f);

        [Header("Nombres (si el compañero no trae uno)")]
        [SerializeField] private string supportName = "BARDO";
        [SerializeField] private string rangedName = "BRASA";
        [SerializeField] private string tankName = "GROMM";

        [Header("Habilidades de los aliados")]
        [Tooltip("Las habilidades con recarga menor que esto son ataques básicos: no salen en el HUD.")]
        [SerializeField, Min(0f)] private float basicCooldownMax = 2f;
        [Tooltip("Cuántas habilidades se muestran por aliado.")]
        [SerializeField, Range(1, 4)] private int maxSlots = 2;

        [Header("Canción de la bardo")]
        [SerializeField] private Color singingColor = new Color(0.3f, 0.9f, 0.45f);
        [SerializeField] private Color interruptedColor = new Color(0.95f, 0.2f, 0.2f);
        [SerializeField] private Color recoveringColor = new Color(1f, 0.7f, 0.2f);
        [Tooltip("Canción apagada (el pueblo en silencio, antes del combate).")]
        [SerializeField] private Color silentColor = new Color(0.45f, 0.47f, 0.52f);
        [Tooltip("La insignia cuando un enemigo la silencia (la Orden de silencio de Varkas).")]
        [SerializeField] private Color silencedColor = new Color(0.61f, 0.36f, 0.88f);

        [Header("Ritmo")]
        [Tooltip("Cada cuántos segundos revisa si entró o salió algún compañero.")]
        [SerializeField, Min(0.1f)] private float rosterInterval = 0.5f;
        [Tooltip("Segundos que sigue visible la barra de Varkas después de caer.")]
        [SerializeField, Min(0f)] private float bossLingerSeconds = 2f;

        private const float RowTop = 136f;     // primer marco de aliado (el del caballero va de 20 a 124)
        private const float RowStep = 72f;     // 64 de alto + 8 de separación
        private const float PopDuration = 0.35f;

        private struct SlotRef
        {
            public HudSlot view;
            public int index;
        }

        private class SongBadge
        {
            public SongBuff song;
            public RectTransform root;
            public Image aura, ring, picture, tint, timer, crossA, crossB;
            public Sprite normal, grey;
            public int shownKey = -1;
            public float popUntil;
            public System.Action<bool> onInterrupted;
        }

        private class Row
        {
            public CompanionBrain brain;
            public Health health;
            public CompanionAbilityCaster caster;
            public BardAbilityCaster bardCaster;
            public Color color;
            public RectTransform root;
            public HudPortrait portrait;
            public Text name, value, downLabel;
            public HudBar bar;
            public readonly List<SlotRef> slots = new List<SlotRef>(2);
            public SongBadge badge;
            public bool shownDown;
            public bool initialized;
            public int shownHealth = -1, shownMax = -1;
        }

        private Canvas canvas;
        private RectTransform partyRoot;
        private readonly List<Row> rows = new List<Row>(4);
        private readonly List<CompanionBrain> roster = new List<CompanionBrain>(4);
        private readonly List<CompanionBrain> scratch = new List<CompanionBrain>(4);
        private float nextRosterCheck;

        // Barra de jefe
        private RectTransform bossPanel;
        private HudBar bossBar;
        private Text bossPhase;
        private RectTransform bossMark;
        private Varkas boss;
        private float bossDefeatedAt = -1f;
        private float bossPulseUntil;
        private int bossShownPhase;

        private void Start()
        {
            canvas = UiKit.CreateCanvas(transform, "PartyCanvas", 9, false);
            BuildBossBar();
            RebuildRoster();
            Varkas.AnyPhaseChanged += OnBossPhase;
        }

        private void OnDestroy()
        {
            Varkas.AnyPhaseChanged -= OnBossPhase;
            ClearRows();
        }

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

        // ---------------------------------------------------------------- Grupo

        private static bool Listed(CompanionBrain brain) => brain != null && brain.Role != null;

        /// <summary>Los compañeros listados, en orden apoyo, distancia, tanque (y, a igualdad, por orden de llegada).</summary>
        private void CollectRoster(List<CompanionBrain> into)
        {
            into.Clear();
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (!Listed(brain)) continue;
                int at = into.Count;
                while (at > 0 && (int)into[at - 1].Role.behavior > (int)brain.Role.behavior) at--;
                into.Insert(at, brain);
            }
        }

        private bool RosterChanged()
        {
            CollectRoster(scratch);
            if (scratch.Count != roster.Count) return true;
            for (int i = 0; i < scratch.Count; i++)
                if (scratch[i] != roster[i]) return true;
            return false;
        }

        private void RebuildRoster()
        {
            ClearRows();
            if (partyRoot != null) Destroy(partyRoot.gameObject);
            partyRoot = null;
            CollectRoster(roster);
            if (roster.Count == 0) return;

            partyRoot = HudKit.Stretch(canvas.transform, "Grupo");
            for (int i = 0; i < roster.Count; i++) rows.Add(BuildRow(roster[i], i));
        }

        private void ClearRows()
        {
            foreach (Row row in rows)
                if (row.badge != null && row.badge.song != null) row.badge.song.OnInterrupted -= row.badge.onInterrupted;
            rows.Clear();
        }

        private string TitleFor(CompanionBrain brain)
        {
            if (!string.IsNullOrEmpty(brain.DisplayName)) return brain.DisplayName.ToUpperInvariant();
            switch (brain.Role.behavior)
            {
                case CompanionRole.Behavior.Ranged: return rangedName;
                case CompanionRole.Behavior.Tank: return tankName;
                default: return supportName;
            }
        }

        private static string PortraitFor(CompanionRole.Behavior behavior)
        {
            switch (behavior)
            {
                case CompanionRole.Behavior.Ranged: return "retrato_brasa";
                case CompanionRole.Behavior.Tank: return "retrato_gromm";
                default: return "retrato_bardo";
            }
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

        /// <summary>
        /// Marco de aliado: placa 352 x 64 en (20, 136 + 72·i). Dentro (desde la esquina de la placa): retrato 48 en (8, 8),
        /// nombre en (68, 7), vida en número a la derecha hasta x 244, barra 176 x 12 en (68, 34) y habilidades de 36 en
        /// x 256 y 300, y 14.
        /// </summary>
        private Row BuildRow(CompanionBrain brain, int index)
        {
            var row = new Row
            {
                brain = brain,
                health = brain.Health,
                caster = brain.GetComponent<CompanionAbilityCaster>(),
                bardCaster = brain.GetComponent<BardAbilityCaster>(),
                color = ColorFor(brain.Role),
            };

            string title = TitleFor(brain);
            row.root = HudKit.At(partyRoot, "Marco_" + title, HudKit.TopLeft, new Vector2(20f, -(RowTop + index * RowStep)), new Vector2(352f, 64f));
            HudKit.Plate(row.root);
            row.portrait = new HudPortrait(row.root, "Retrato", HudKit.TopLeft, new Vector2(8f, -8f), 48f, 2f, row.color, PortraitFor(brain.Role.behavior));
            row.name = HudKit.Label(HudKit.At(row.root, "Nombre", HudKit.TopLeft, new Vector2(68f, -6f), new Vector2(150f, 22f)), title, 15,
                TextAnchor.UpperLeft, HudKit.Ink, UiFont.Title);
            row.value = HudKit.Label(HudKit.At(row.root, "Vida", HudKit.TopLeft, new Vector2(144f, -9f), new Vector2(100f, 18f)), string.Empty, 12,
                TextAnchor.UpperRight, HudKit.Ink, UiFont.Number, 1f);
            row.downLabel = HudKit.Label(HudKit.At(row.root, "FueraDeCombate", HudKit.TopLeft, new Vector2(104f, -10f), new Vector2(140f, 18f)),
                "FUERA DE COMBATE", 11, TextAnchor.UpperRight, HudKit.DownText, UiFont.Title, 1f);
            row.downLabel.gameObject.SetActive(false);
            row.bar = new HudBar(row.root, "Barra", HudKit.TopLeft, new Vector2(68f, -34f), new Vector2(176f, 12f), row.color, false, 0);

            BuildSlots(row);
            if (row.bardCaster != null || brain.Role.behavior == CompanionRole.Behavior.Support)
            {
                SongBuff song = brain.GetComponent<SongBuff>();
                if (song != null) row.badge = BuildBadge(row.root, song);
            }

            return row;
        }

        private void BuildSlots(Row row)
        {
            var picks = new List<(int index, Sprite icon)>(maxSlots);
            if (row.bardCaster != null)
            {
                for (int i = 0; i < row.bardCaster.SlotCount && picks.Count < maxSlots; i++)
                {
                    BardAbility ability = row.bardCaster.GetAbility(i);
                    if (ability == null) continue;
                    picks.Add((i, ability.Data != null ? ability.Data.icon : null));
                }
            }
            else if (row.caster != null)
            {
                for (int i = 0; i < row.caster.SlotCount && picks.Count < maxSlots; i++)
                {
                    CompanionAbility ability = row.caster.GetAbility(i);
                    CompanionAbilityData data = ability != null ? ability.BaseData : null;
                    if (data == null || data.cooldown < basicCooldownMax) continue; // ataque básico
                    picks.Add((i, data.icon));
                }
            }

            for (int k = 0; k < picks.Count; k++)
            {
                var view = new HudSlot(row.root, "Habilidad" + (k + 1), HudKit.TopLeft, new Vector2(256f + k * 44f, -14f), 36f, 7f, 15);
                view.SetIcon(picks[k].icon);
                row.slots.Add(new SlotRef { view = view, index = picks[k].index });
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
                row.portrait.SetDown(down);
                row.name.color = down ? HudKit.MutedName : HudKit.Ink;
                row.value.gameObject.SetActive(!down);
                row.downLabel.gameObject.SetActive(down);
                row.bar.SetColor(down ? downColor : row.color);
            }

            row.bar.Set(down ? 0f : row.health.CurrentHealth, row.health.MaxHealth);
            int current = Mathf.CeilToInt(row.health.CurrentHealth), max = Mathf.CeilToInt(row.health.MaxHealth);
            if (current != row.shownHealth || max != row.shownMax)
            {
                // El texto solo se arma cuando cambia la vida: una cadena nueva cada frame es basura para el GC.
                row.shownHealth = current;
                row.shownMax = max;
                row.value.text = current + "/" + max;
            }

            for (int i = 0; i < row.slots.Count; i++) UpdateSlot(row, row.slots[i], down);
            if (row.badge != null) UpdateBadge(row.badge);
        }

        private static void UpdateSlot(Row row, SlotRef slot, bool down)
        {
            if (row.bardCaster != null)
            {
                BardAbility ability = row.bardCaster.GetAbility(slot.index);
                slot.view.Apply(row.bardCaster.GetCooldownRemaining(slot.index), row.bardCaster.GetCooldown01(slot.index),
                    ability != null && ability.IsRunning, down);
                return;
            }

            CompanionAbilityCaster caster = row.caster;
            bool casting = caster.IsCasting && caster.Current == caster.GetAbility(slot.index);
            slot.view.Apply(caster.CooldownRemaining(slot.index), caster.CooldownNormalized(slot.index), casting, down);
        }

        // ---------------------------------------------------------------- Insignia de la canción

        /// <summary>Insignia de 26 px sobre la esquina inferior derecha del retrato (37, 37 desde la esquina de la placa).</summary>
        private SongBadge BuildBadge(RectTransform parent, SongBuff song)
        {
            var badge = new SongBadge { song = song, normal = HudKit.Art("cancion_insignia"), grey = HudKit.Art("cancion_insignia_gris") };
            badge.root = HudKit.At(parent, "Cancion", HudKit.TopLeft, new Vector2(37f, -37f), new Vector2(26f, 26f));
            badge.aura = HudKit.Picture(HudKit.At(badge.root, "Aura", HudKit.Center, Vector2.zero, new Vector2(48f, 48f)), HudSprites.SoftCircle, Color.clear);
            badge.ring = HudKit.Picture(HudKit.Stretch(badge.root, "Aro"), HudSprites.Circle, silentColor);
            badge.picture = HudKit.Picture(HudKit.Stretch(badge.root, "Icono", 2f), badge.normal != null ? badge.normal : HudSprites.Circle,
                badge.normal != null ? Color.white : new Color(0.45f, 0.25f, 0.6f));
            badge.tint = HudKit.Picture(HudKit.Stretch(badge.root, "Tinte", 2f), HudSprites.Circle, Color.clear);
            badge.timer = HudKit.Radial(HudKit.Stretch(badge.root, "Temporizador", 2f), HudSprites.Circle, new Color(0f, 0f, 0f, 0.6f));
            badge.crossA = Cross(badge.root, "CruzA", 45f);
            badge.crossB = Cross(badge.root, "CruzB", -45f);
            badge.onInterrupted = restarted => badge.popUntil = Time.unscaledTime + PopDuration;
            song.OnInterrupted += badge.onInterrupted;
            return badge;
        }

        private static Image Cross(RectTransform parent, string name, float angle)
        {
            RectTransform rect = HudKit.At(parent, name, HudKit.Center, Vector2.zero, new Vector2(18f, 3.5f));
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image image = HudKit.Picture(rect, HudSprites.Square, Color.white);
            image.enabled = false;
            return image;
        }

        private void UpdateBadge(SongBadge badge)
        {
            SongBuff song = badge.song;
            if (song == null) return;

            // 0 canta, 1 interrumpida, 2 recuperándose, 3 silenciada, 4 apagada.
            bool silenced = song.IsSilenced && song.State != SongState.Singing;
            bool silent = !song.isActiveAndEnabled && song.State != SongState.Interrupted;
            int key = silenced ? 3 : silent ? 4 : song.State == SongState.Singing ? 0 : song.State == SongState.Interrupted ? 1 : 2;
            if (key != badge.shownKey)
            {
                badge.shownKey = key;
                Color ring = key == 0 ? singingColor : key == 1 ? interruptedColor : key == 2 ? recoveringColor : key == 3 ? silencedColor : silentColor;
                badge.ring.color = ring;
                badge.aura.color = key == 0 ? new Color(singingColor.r, singingColor.g, singingColor.b, 0.7f) : Color.clear;
                badge.aura.enabled = key == 0;
                if (badge.normal != null) badge.picture.sprite = key == 4 && badge.grey != null ? badge.grey : badge.normal;
                badge.tint.color = key == 1 ? new Color(interruptedColor.r, interruptedColor.g, interruptedColor.b, 0.45f)
                    : key == 3 ? new Color(silencedColor.r, silencedColor.g, silencedColor.b, 0.5f) : Color.clear;
                bool cross = key == 1 || key == 3;
                badge.crossA.enabled = cross;
                badge.crossB.enabled = cross;
                badge.timer.enabled = key == 1 || key == 2 || key == 3;
            }

            if (badge.timer.enabled)
            {
                float t = key == 3
                    ? Mathf.Clamp01(song.SilenceRemaining / Mathf.Max(0.01f, song.SilenceDuration))
                    : Mathf.Clamp01(song.DowntimeRemaining / Mathf.Max(0.01f, song.TotalDowntime));
                if (!Mathf.Approximately(badge.timer.fillAmount, t)) badge.timer.fillAmount = t;
            }

            float pop = Mathf.Clamp01((badge.popUntil - Time.unscaledTime) / PopDuration);
            float scale = 1f + 0.3f * pop;
            if (!Mathf.Approximately(badge.root.localScale.x, scale)) badge.root.localScale = Vector3.one * scale;
        }

        // ---------------------------------------------------------------- Barra de Varkas

        /// <summary>Placa 700 x 66 arriba al centro (y 18): nombre, «FASE 2» a la derecha y barra 668 x 18 en (16, 38).</summary>
        private void BuildBossBar()
        {
            bossPanel = HudKit.At(canvas.transform, "BarraDeJefe", HudKit.TopCenter, new Vector2(0f, -18f), new Vector2(700f, 66f));
            HudKit.Plate(bossPanel);
            HudKit.Label(HudKit.At(bossPanel, "Nombre", HudKit.TopLeft, new Vector2(16f, -4f), new Vector2(400f, 30f)),
                "VARKAS", 22, TextAnchor.UpperLeft, HudKit.Ink, UiFont.Title);
            bossPhase = HudKit.Label(HudKit.At(bossPanel, "Fase", HudKit.TopRight, new Vector2(-16f, -8f), new Vector2(200f, 26f)),
                string.Empty, 18, TextAnchor.UpperRight, HudKit.Gold, UiFont.Title);
            bossBar = new HudBar(bossPanel, "Barra", HudKit.TopLeft, new Vector2(16f, -38f), new Vector2(668f, 18f), bossColor, true, 12);

            // La marca del cambio de fase: una línea clara a media vida (su posición se ajusta cuando aparece Varkas).
            bossMark = UiKit.Rect(bossBar.Root, "MarcaFase2", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 0f));
            HudKit.Picture(bossMark, HudSprites.Square, new Color(1f, 0.95f, 0.8f, 0.95f));
            bossPanel.gameObject.SetActive(false);
        }

        private void UpdateBoss()
        {
            if (boss == null || boss.Health == null || boss.Health.gameObject == null || (!boss.isActiveAndEnabled && !boss.Health.IsDead))
                boss = FindBoss();

            if (boss == null)
            {
                if (bossPanel.gameObject.activeSelf) bossPanel.gameObject.SetActive(false);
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

            if (!bossPanel.gameObject.activeSelf) bossPanel.gameObject.SetActive(true);
            bossBar.Set(boss.Health.CurrentHealth, boss.Health.MaxHealth);
            bossBar.Tick();

            if (!Mathf.Approximately(bossMark.anchorMin.x, boss.Phase2Threshold))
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
            float scale = 1f + 0.06f * pulse;
            if (!Mathf.Approximately(bossPanel.localScale.x, scale)) bossPanel.localScale = Vector3.one * scale;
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
