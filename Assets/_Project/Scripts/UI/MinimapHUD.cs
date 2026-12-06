using System;
using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Minimapa del nivel: guía al jugador hacia la próxima pelea y va sumando las zonas liberadas (los checkpoints).
    /// Rediseñado en la tarea 117: círculo de 220 px arriba a la derecha y, debajo, el objetivo, las zonas y la horda.
    ///
    /// - El fondo es una foto cenital del propio nivel, tomada una sola vez al empezar (sin personajes), así que siempre
    ///   coincide con la escena aunque el mapa cambie. El norte (+z) queda arriba, como la cámara del juego. La foto solo
    ///   cubre el recorrido (los pasos y el caballero, con un margen): si entraba toda la escena, un objeto lejano o muy
    ///   grande la volvía enorme y el mapa salía borroso. Se toma con antialiasing y mipmaps para que se vea nítida.
    /// - Se ve una ventana de unos metros alrededor del caballero (flecha azul con su rumbo) y los compañeros (puntos de su
    ///   color; gris si están fuera de combate).
    /// - Objetivo actual: anillo rojo que late; si queda fuera del círculo, una flecha roja en el borde apunta hacia él.
    ///   Debajo se lee "VE A: MERCADO" y, ya en la pelea, "LIBERA: MERCADO" con la horda y los enemigos que quedan.
    /// - Cada arena terminada queda como rombo dorado en el mapa y en la fila de "Zonas liberadas 1/4".
    ///
    /// Los pasos se buscan por nombre en la escena (triggers T_*, arenas Arena_*), así que no hace falta tocar la escena:
    /// se crea solo en cualquier escena con Nivel1Director. Si se pone a mano en una escena, se pueden editar los pasos.
    /// </summary>
    public class MinimapHUD : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            [Tooltip("Lo que se lee bajo el mapa.")]
            public string label;
            [Tooltip("Objeto de la escena que marca a dónde ir: un trigger, o una raíz de puntos (se usa el centro de sus hijos).")]
            public string anchor;
            [Tooltip("Arena que hay que limpiar (cuenta como zona liberada). Vacío = basta con pasar por el punto.")]
            public string arena;

            [NonSerialized] public bool found;
            [NonSerialized] public Vector3 position;
            [NonSerialized] public ArenaEncounter encounter;
            [NonSerialized] public bool visited;
            [NonSerialized] public RectTransform marker;
            [NonSerialized] public Image image;
            [NonSerialized] public int shownState = -1;
        }

        [Header("Pasos del nivel, en orden")]
        [SerializeField] private List<Step> steps = new List<Step>
        {
            new Step { label = "Mercado", anchor = "T_Mercado", arena = "Arena_B" },
            new Step { label = "Refugio", anchor = "T_Refugio" },
            new Step { label = "Patio", anchor = "T_Patio", arena = "Arena_D" },
            new Step { label = "Plaza", anchor = "T_Plaza", arena = "Arena_F1" },
            new Step { label = "Ayuntamiento", anchor = "Spawns_F2_Teniente", arena = "Arena_F2" },
        };

        [Header("Vista")]
        [SerializeField, Min(10f)] private float windowMeters = 46f;
        [SerializeField, Min(2f)] private float pixelsPerMeter = 10f;
        [Tooltip("Diámetro del mapa en el Canvas (referencia 1920x1080).")]
        [SerializeField, Min(120f)] private float mapSize = 218f;
        [Tooltip("Metros alrededor del recorrido (pasos y caballero) que entran en la foto del mapa.")]
        [SerializeField, Min(5f)] private float areaMargin = 24f;

        [Header("Textos")]
        [SerializeField] private string goText = "Ve a: {0}";
        [SerializeField] private string fightText = "Libera: {0}";
        [SerializeField] private string doneText = "¡Pueblo liberado!";
        [SerializeField] private string counterText = "Zonas liberadas {0}/{1}";
        [SerializeField] private string hordeText = "Horda {0}/{1} · {2} enemigos";

        [Header("Colores")]
        [SerializeField] private Color knightColor = new Color(0.45f, 0.75f, 1f);
        [SerializeField] private Color bardColor = new Color(0.78f, 0.42f, 0.9f);
        [SerializeField] private Color rangedColor = new Color(1f, 0.55f, 0.15f);
        [SerializeField] private Color tankColor = new Color(0.82f, 0.62f, 0.3f);
        [SerializeField] private Color objectiveColor = new Color(1f, 0.27f, 0.2f);
        [SerializeField] private Color pendingColor = new Color(0.85f, 0.85f, 0.85f, 0.7f);
        [SerializeField] private Color hordeColor = new Color(1f, 0.85f, 0.63f);

        private static Sprite disc, ring, arrow;

        private bool built;
        private Transform knight;
        private BardCompanion bard;
        private LevelFlow flow;
        private WaveSpawner spawner;
        private Rect worldRect;
        private RenderTexture mapTexture;
        private GameObject root;
        private RawImage map;
        private RectTransform view, player, pulse, edgeArrow;
        private RectTransform chip;
        private Text objectiveText, counter, horde;
        private readonly List<Image> pips = new List<Image>();
        private readonly Dictionary<CompanionBrain, Image> allyDots = new Dictionary<CompanionBrain, Image>();
        private readonly List<CompanionBrain> staleDots = new List<CompanionBrain>();

        // Lo último que se escribió (los textos solo se rehacen cuando cambian: nada de basura para el GC cada frame).
        private int shownObjective = int.MinValue, shownCleared = -1, shownTotal = -1;
        private bool shownFighting;
        private int shownWave = int.MinValue, shownWaves = -1, shownAlive = -1;

        // ---------------------------------------------------------------- Arranque automático

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindFirstObjectByType<Nivel1Director>() == null || FindFirstObjectByType<MinimapHUD>() != null) return;
            new GameObject("Minimapa").AddComponent<MinimapHUD>();
        }

        private void Start() => Initialize();

        /// <summary>Busca los pasos, toma la foto del nivel y arma la interfaz. Público para las fotos de prueba del editor.</summary>
        public void Initialize()
        {
            if (built) return;
            built = true;
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            knight = pc != null ? pc.transform : null;
            bard = FindFirstObjectByType<BardCompanion>();
            flow = FindFirstObjectByType<LevelFlow>();
            ResolveSteps();
            RenderMap();
            Build();
            if (flow != null)
            {
                flow.StateChanged += OnStateChanged;
                flow.SpawnerChanged += OnSpawnerChanged;
                spawner = flow.Spawner;
                OnStateChanged(flow.State);
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (flow != null)
            {
                flow.StateChanged -= OnStateChanged;
                flow.SpawnerChanged -= OnSpawnerChanged;
            }

            if (mapTexture != null)
            {
                mapTexture.Release();
                Kill(mapTexture);
            }
        }

        private void OnStateChanged(GameState state)
        {
            if (root != null) root.SetActive(state == GameState.Exploring || state == GameState.Combat);
        }

        private void OnSpawnerChanged(WaveSpawner next) => spawner = next;

        private void LateUpdate()
        {
            if (built) Refresh();
        }

        // ---------------------------------------------------------------- Pasos

        private void ResolveSteps()
        {
            foreach (Step s in steps)
            {
                GameObject anchor = string.IsNullOrEmpty(s.anchor) ? null : GameObject.Find(s.anchor);
                s.found = anchor != null;
                if (!s.found)
                {
                    Debug.LogWarning($"[Minimapa] No está «{s.anchor}» en la escena: se salta el paso {s.label}.");
                    continue;
                }
                s.position = Center(anchor.transform);
                GameObject arena = string.IsNullOrEmpty(s.arena) ? null : GameObject.Find(s.arena);
                s.encounter = arena != null ? arena.GetComponent<ArenaEncounter>() : null;
                var trigger = anchor.GetComponent<ZoneTrigger>();
                if (trigger != null)
                {
                    Step captured = s;
                    trigger.OnPlayerEnter.AddListener(() => captured.visited = true);
                }
            }
        }

        private static Vector3 Center(Transform t)
        {
            if (t.childCount == 0) return t.position;
            Vector3 sum = Vector3.zero;
            foreach (Transform child in t) sum += child.position;
            return sum / t.childCount;
        }

        private bool IsDone(int i)
        {
            Step s = steps[i];
            if (!s.found) return true;
            if (s.encounter != null) return s.encounter.IsCleared;
            if (s.visited) return true;
            // Un punto de paso deja de pedirse en cuanto empieza una pelea posterior (el jugador ya siguió de largo).
            for (int j = i + 1; j < steps.Count; j++)
                if (steps[j].encounter != null && steps[j].encounter.IsStarted) return true;
            return false;
        }

        // ---------------------------------------------------------------- Foto del nivel

        /// <summary>
        /// Zona que entra en la foto: los pasos, el caballero y la bardo, con areaMargin metros alrededor. Sin ninguno de
        /// ellos devuelve false y la foto cubre todo lo que se vea en la escena (como antes).
        /// </summary>
        private bool AreaOfInterest(out Rect area)
        {
            bool any = false;
            float minX = 0f, maxX = 0f, minZ = 0f, maxZ = 0f;
            void Add(Vector3 p)
            {
                if (!any) { minX = maxX = p.x; minZ = maxZ = p.z; any = true; return; }
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }

            if (knight != null) Add(knight.position);
            if (bard != null) Add(bard.transform.position);
            foreach (Step s in steps) if (s.found) Add(s.position);
            area = any ? Rect.MinMaxRect(minX - areaMargin, minZ - areaMargin, maxX + areaMargin, maxZ + areaMargin) : default;
            return any;
        }

        private void RenderMap()
        {
            bool limited = AreaOfInterest(out Rect area);
            var hidden = new List<Renderer>();
            Bounds bounds = default;
            bool any = false;
            int ui = LayerMask.NameToLayer("UI");
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (ui >= 0 && r.gameObject.layer == ui) continue;
                // Personajes y enemigos se mueven: no van en la foto.
                if (r.GetComponentInParent<Animator>() != null || r.GetComponentInParent<Health>() != null)
                {
                    r.enabled = false;
                    hidden.Add(r);
                    continue;
                }

                Bounds b = r.bounds;
                if (limited && (b.max.x < area.xMin || b.min.x > area.xMax || b.max.z < area.yMin || b.min.z > area.yMax)) continue;
                if (any) bounds.Encapsulate(b);
                else { bounds = b; any = true; }
            }

            if (!any) bounds = new Bounds(limited ? new Vector3(area.center.x, 0f, area.center.y) : Vector3.zero, new Vector3(50f, 1f, 50f));
            float x0 = bounds.min.x, x1 = bounds.max.x, z0 = bounds.min.z, z1 = bounds.max.z;
            if (limited)
            {
                // Lo que sobresale de la zona (un suelo gigante, un plano de fondo) no agranda la foto.
                x0 = Mathf.Max(x0, area.xMin); x1 = Mathf.Min(x1, area.xMax);
                z0 = Mathf.Max(z0, area.yMin); z1 = Mathf.Min(z1, area.yMax);
                if (x1 - x0 < 10f || z1 - z0 < 10f) { x0 = area.xMin; x1 = area.xMax; z0 = area.yMin; z1 = area.yMax; }
            }

            worldRect = new Rect(x0, z0, x1 - x0, z1 - z0);
            float ppm = Mathf.Min(pixelsPerMeter, 2048f / Mathf.Max(worldRect.width, worldRect.height));
            int width = Mathf.Max(64, Mathf.RoundToInt(worldRect.width * ppm));
            int height = Mathf.Max(64, Mathf.RoundToInt(worldRect.height * ppm));

            // Se dibuja con antialiasing 4x y se copia a una textura con mipmaps (el mapa se ve más chico que la foto).
            var msaa = new RenderTexture(width, height, 24) { name = "MinimapaMsaa", antiAliasing = 4 };
            mapTexture = new RenderTexture(width, height, 0)
            {
                name = "Minimapa",
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            mapTexture.Create();

            var camGo = new GameObject("MinimapaCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = worldRect.height / 2f;
            cam.transform.SetPositionAndRotation(new Vector3(worldRect.center.x, bounds.max.y + 20f, worldRect.center.y),
                Quaternion.Euler(90f, 0f, 0f));
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = bounds.size.y + 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            UiTheme theme = UiTheme.Current;
            cam.backgroundColor = theme != null ? theme.darkWood : Color.black;
            if (ui >= 0) cam.cullingMask &= ~(1 << ui);
            cam.targetTexture = msaa;
            cam.aspect = worldRect.width / worldRect.height;
            cam.Render();
            cam.targetTexture = null;
            Graphics.Blit(msaa, mapTexture);
            msaa.Release();
            Kill(msaa);
            Kill(camGo);
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        }

        // ---------------------------------------------------------------- Interfaz

        /// <summary>
        /// Aro oscuro de 232 px en (-22, -18) desde la esquina superior derecha; dentro, el mapa circular (218 px) con un
        /// filete dorado de 220 y la "N" arriba. Debajo, la placa del objetivo (236 x 62, 84 con la horda) en (-20, -262).
        /// </summary>
        private void Build()
        {
            EnsureSprites();

            Canvas canvas = UiKit.CreateCanvas(transform, "MinimapaCanvas", 5, false);
            RectTransform panel = HudKit.Stretch(canvas.transform, "Minimapa");
            root = panel.gameObject;

            RectTransform back = HudKit.At(panel, "Aro", HudKit.TopRight, new Vector2(-22f, -18f), new Vector2(232f, 232f));
            Image backImage = HudKit.Picture(back, HudSprites.Circle, HudKit.DarkWood);
            HudKit.DropShadow(backImage, 4f, 0.35f);

            view = HudKit.At(back, "Vista", HudKit.Center, Vector2.zero, new Vector2(mapSize, mapSize));
            HudKit.Picture(view, HudSprites.Circle, Color.white);
            view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            map = HudKit.Stretch(view, "Mapa").gameObject.AddComponent<RawImage>();
            map.texture = mapTexture;
            map.raycastTarget = false;

            foreach (Step s in steps)
            {
                if (!s.found) continue;
                s.image = Marker(view, "Paso_" + s.label, disc, 10f, pendingColor);
                s.marker = s.image.rectTransform;
            }
            pulse = Ring(view, "Objetivo", 26f, objectiveColor);
            player = Marker(view, "Caballero", arrow, 24f, knightColor).rectTransform;
            edgeArrow = Marker(view, "HaciaObjetivo", arrow, 24f, objectiveColor).rectTransform;

            // El filete dorado va encima del borde de la máscara (la máscara por stencil no suaviza el borde).
            HudKit.Picture(HudKit.At(back, "Filete", HudKit.Center, Vector2.zero, new Vector2(mapSize + 3f, mapSize + 3f)), HudSprites.ThinRing, HudKit.Gold);
            RectTransform north = HudKit.At(back, "Norte", HudKit.TopCenter, new Vector2(0f, 10f), new Vector2(22f, 22f));
            HudKit.Picture(north, HudSprites.Circle, HudKit.Gold);
            HudKit.Label(HudKit.Stretch(north, "N"), "N", 12, TextAnchor.MiddleCenter, HudKit.DarkWood, UiFont.Title, 0f);

            // Objetivo, zonas y horda.
            chip = HudKit.At(panel, "Objetivo", HudKit.TopRight, new Vector2(-20f, -262f), new Vector2(236f, 62f));
            HudKit.Plate(chip);
            objectiveText = HudKit.Label(HudKit.At(chip, "Texto", HudKit.TopCenter, new Vector2(0f, -5f), new Vector2(228f, 28f)),
                string.Empty, 20, TextAnchor.UpperCenter, HudKit.Gold, UiFont.Title);

            RectTransform row = HudKit.At(chip, "Zonas", HudKit.TopCenter, new Vector2(0f, -36f), new Vector2(228f, 18f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            int arenas = 0;
            foreach (Step s in steps) if (s.found && s.encounter != null) arenas++;
            for (int i = 0; i < arenas; i++)
            {
                RectTransform pip = UiKit.Rect(row, "Zona" + (i + 1), HudKit.Center, HudKit.Center, HudKit.Center, Vector2.zero, new Vector2(10f, 10f));
                pip.gameObject.AddComponent<LayoutElement>().preferredWidth = 10f;
                pips.Add(HudKit.Diamond(pip, false, HudKit.Gold));
            }
            if (arenas > 0)
                UiKit.Rect(row, "Espacio", HudKit.Center, HudKit.Center, HudKit.Center, Vector2.zero, Vector2.zero)
                    .gameObject.AddComponent<LayoutElement>().preferredWidth = 2f;
            counter = HudKit.Label(UiKit.Rect(row, "Contador", HudKit.Center, HudKit.Center, HudKit.Center, Vector2.zero, new Vector2(10f, 18f)),
                string.Empty, 13, TextAnchor.MiddleLeft, HudKit.Ink, UiFont.Body, 1f);

            horde = HudKit.Label(HudKit.At(chip, "Horda", HudKit.TopCenter, new Vector2(0f, -58f), new Vector2(228f, 18f)),
                string.Empty, 13, TextAnchor.UpperCenter, hordeColor, UiFont.Number, 1f);
            horde.gameObject.SetActive(false);
        }

        private static Image Marker(RectTransform parent, string name, Sprite sprite, float size, Color color)
        {
            RectTransform rect = HudKit.At(parent, name, HudKit.Center, Vector2.zero, new Vector2(size, size));
            Image image = HudKit.Picture(rect, sprite, color);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0.07f, 0.03f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return image;
        }

        private static RectTransform Ring(RectTransform parent, string name, float size, Color color)
        {
            RectTransform rect = HudKit.At(parent, name, HudKit.Center, Vector2.zero, new Vector2(size, size));
            HudKit.Picture(rect, ring, color);
            return rect;
        }

        /// <summary>Pone al día la ventana, los marcadores y los textos. Público para las fotos de prueba del editor.</summary>
        public void Refresh()
        {
            if (map == null || knight == null) return;

            float ww = Mathf.Min(1f, windowMeters / worldRect.width), wh = Mathf.Min(1f, windowMeters / worldRect.height);
            Vector2 p = WorldToUv(knight.position);
            var window = new Rect(Mathf.Clamp(p.x - ww / 2f, 0f, 1f - ww), Mathf.Clamp(p.y - wh / 2f, 0f, 1f - wh), ww, wh);
            map.uvRect = window;
            float radius = mapSize / 2f;

            player.anchoredPosition = ToLocal(knight.position, window);
            player.localEulerAngles = new Vector3(0f, 0f, -knight.eulerAngles.y);
            RefreshAllies(window, radius);

            int current = -1, total = 0, cleared = 0;
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                if (!s.found) continue;
                bool done = IsDone(i);
                if (s.encounter != null)
                {
                    total++;
                    if (done) cleared++;
                }
                if (!done && current < 0) current = i;
                Vector2 local = ToLocal(s.position, window);
                // Hechos: las arenas quedan como rombo dorado; los puntos de paso desaparecen.
                bool visible = !(done && s.encounter == null) && Inside(local, radius - 4f);
                if (s.marker.gameObject.activeSelf != visible) s.marker.gameObject.SetActive(visible);
                s.marker.anchoredPosition = local;
                int state = done ? 2 : current == i ? 1 : 0;
                if (state != s.shownState)
                {
                    s.shownState = state;
                    s.image.sprite = state == 2 ? HudSprites.Diamond : disc;
                    s.marker.sizeDelta = Vector2.one * (state == 2 ? 13f : state == 1 ? 12f : 10f);
                    s.image.color = state == 2 ? HudKit.Gold : state == 1 ? Color.white : pendingColor;
                }
            }

            bool hasObjective = current >= 0;
            Vector2 target = hasObjective ? ToLocal(steps[current].position, window) : Vector2.zero;
            bool inside = hasObjective && Inside(target, radius - 12f);
            if (pulse.gameObject.activeSelf != inside) pulse.gameObject.SetActive(inside);
            if (inside)
            {
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                pulse.anchoredPosition = target;
                pulse.sizeDelta = Vector2.one * Mathf.Lerp(22f, 34f, beat);
            }

            bool showEdge = hasObjective && !inside;
            if (edgeArrow.gameObject.activeSelf != showEdge) edgeArrow.gameObject.SetActive(showEdge);
            if (showEdge)
            {
                // Del caballero hacia el objetivo, hasta chocar con el borde del círculo.
                Vector2 from = player.anchoredPosition;
                Vector2 dir = (target - from).normalized;
                float limit = radius - 14f;
                float b = Vector2.Dot(from, dir);
                float c = from.sqrMagnitude - limit * limit;
                float disc2 = b * b - c;
                float t = disc2 > 0f ? -b + Mathf.Sqrt(disc2) : 0f;
                edgeArrow.anchoredPosition = from + dir * Mathf.Max(0f, t);
                edgeArrow.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            }

            RefreshTexts(current, cleared, total);
        }

        private void RefreshAllies(Rect window, float radius)
        {
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (brain == null || brain.Role == null) continue;
                if (!allyDots.TryGetValue(brain, out Image dot) || dot == null)
                {
                    dot = Marker(view, "Aliado_" + brain.name, disc, 11f, Color.white);
                    dot.rectTransform.SetSiblingIndex(player.GetSiblingIndex()); // debajo de la flecha del caballero
                    allyDots[brain] = dot;
                }

                bool shown = brain.isActiveAndEnabled;
                Vector2 local = ToLocal(brain.transform.position, window);
                shown &= Inside(local, radius - 4f);
                if (dot.gameObject.activeSelf != shown) dot.gameObject.SetActive(shown);
                if (!shown) continue;
                dot.rectTransform.anchoredPosition = local;
                Color color = brain.IsDown ? new Color(0.43f, 0.42f, 0.4f) : ColorFor(brain.Role.behavior);
                if (dot.color != color) dot.color = color;
            }

            // Compañeros que ya no están (cambio de escena, destruidos): se quita su punto.
            staleDots.Clear();
            foreach (var pair in allyDots) if (pair.Key == null) staleDots.Add(pair.Key);
            foreach (CompanionBrain gone in staleDots)
            {
                if (allyDots[gone] != null) Destroy(allyDots[gone].gameObject);
                allyDots.Remove(gone);
            }
        }

        private Color ColorFor(CompanionRole.Behavior behavior)
        {
            switch (behavior)
            {
                case CompanionRole.Behavior.Ranged: return rangedColor;
                case CompanionRole.Behavior.Tank: return tankColor;
                default: return bardColor;
            }
        }

        private void RefreshTexts(int current, int cleared, int total)
        {
            bool fighting = current >= 0 && steps[current].encounter != null && steps[current].encounter.IsStarted;
            if (current != shownObjective || fighting != shownFighting)
            {
                shownObjective = current;
                shownFighting = fighting;
                objectiveText.text = current < 0 ? doneText.ToUpperInvariant()
                    : string.Format(fighting ? fightText : goText, steps[current].label).ToUpperInvariant();
            }

            if (cleared != shownCleared || total != shownTotal)
            {
                shownCleared = cleared;
                shownTotal = total;
                counter.text = string.Format(counterText, cleared, total); // la fila se reacomoda sola (HorizontalLayoutGroup)
                for (int i = 0; i < pips.Count; i++)
                {
                    bool filled = i < cleared;
                    pips[i].sprite = filled ? HudSprites.Diamond : HudSprites.DiamondOutline;
                }
            }

            // Horda: solo mientras hay un generador corriendo.
            bool running = spawner != null && spawner.IsRunning && spawner.CurrentWave >= 0;
            int wave = running ? spawner.CurrentWave + 1 : -1, waves = running ? spawner.WaveCount : -1, alive = running ? spawner.AliveCount : -1;
            if (wave != shownWave || waves != shownWaves || alive != shownAlive)
            {
                shownWave = wave;
                shownWaves = waves;
                shownAlive = alive;
                if (horde.gameObject.activeSelf != running) horde.gameObject.SetActive(running);
                chip.sizeDelta = new Vector2(236f, running ? 84f : 62f);
                if (running) horde.text = string.Format(hordeText, wave, waves, alive);
            }
        }

        private Vector2 WorldToUv(Vector3 world) =>
            new Vector2((world.x - worldRect.x) / worldRect.width, (world.z - worldRect.y) / worldRect.height);

        private Vector2 ToLocal(Vector3 world, Rect window)
        {
            Vector2 uv = WorldToUv(world);
            return new Vector2((uv.x - window.x) / window.width - 0.5f, (uv.y - window.y) / window.height - 0.5f) * mapSize;
        }

        private static bool Inside(Vector2 local, float radius) => local.sqrMagnitude <= radius * radius;

        private static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- Iconos (dibujados por código, sin assets)

        private static void EnsureSprites()
        {
            if (disc != null) return;
            disc = Draw("Punto", (x, y) => Mathf.Sqrt(x * x + y * y) <= 0.92f);
            ring = Draw("Anillo", (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return r <= 0.95f && r >= 0.72f; });
            // Punta de flecha hacia arriba, con muesca atrás.
            Vector2[] head = { new Vector2(0f, 0.95f), new Vector2(0.72f, -0.8f), new Vector2(0f, -0.38f), new Vector2(-0.72f, -0.8f) };
            arrow = Draw("Flecha", (x, y) => InPolygon(head, x, y));
        }

        private static Sprite Draw(string name, Func<float, float, bool> inside)
        {
            const int size = 64, ss = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Minimapa_" + name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x + (sx + 0.5f) / ss) / size * 2f - 1f, v = (y + (sy + 0.5f) / ss) / size * 2f - 1f;
                            if (inside(u, v)) hits++;
                        }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static bool InPolygon(Vector2[] poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > y) != (poly[j].y > y) &&
                    x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }
    }
}
