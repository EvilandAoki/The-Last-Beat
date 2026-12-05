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
    ///
    /// - El fondo es una foto cenital del propio nivel, tomada una sola vez al empezar (sin personajes), así que siempre
    ///   coincide con la escena aunque el mapa cambie. El norte (+z) queda arriba, como la cámara del juego.
    /// - Se ve una ventana de unos metros alrededor del caballero (flecha azul con su rumbo) y la bardo (punto morado).
    /// - Objetivo actual: anillo rojo que late; si queda fuera de la ventana, una flecha roja en el borde apunta hacia él.
    ///   Abajo se lee "Ve a: Mercado" y, ya en la pelea, "Libera: Mercado".
    /// - Cada arena terminada queda como checkpoint dorado y suma en "Zonas liberadas 1/4".
    ///
    /// Los pasos se buscan por nombre en la escena (triggers T_*, arenas Arena_*), así que no hace falta tocar la escena:
    /// se crea solo en cualquier escena con Nivel1Director. Si se pone a mano en una escena, se pueden editar los pasos.
    /// Construye su propio Canvas por código con el tema de la interfaz (UiTheme), como el resto del HUD.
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
        [SerializeField, Min(2f)] private float pixelsPerMeter = 8f;
        [SerializeField, Min(120f)] private float mapSize = 290f;

        [Header("Textos")]
        [SerializeField] private string goText = "Ve a: {0}";
        [SerializeField] private string fightText = "Libera: {0}";
        [SerializeField] private string doneText = "¡Pueblo liberado!";
        [SerializeField] private string counterText = "Zonas liberadas {0}/{1}";

        [Header("Colores")]
        [SerializeField] private Color knightColor = new Color(0.45f, 0.75f, 1f);
        [SerializeField] private Color bardColor = new Color(0.78f, 0.42f, 0.9f);
        [SerializeField] private Color objectiveColor = new Color(1f, 0.27f, 0.2f);
        [SerializeField] private Color pendingColor = new Color(0.85f, 0.85f, 0.85f, 0.7f);

        private static Sprite disc, ring, arrow;

        private bool built;
        private Transform knight;
        private BardCompanion bard;
        private LevelFlow flow;
        private Rect worldRect;
        private RenderTexture mapTexture;
        private GameObject root;
        private RawImage map;
        private RectTransform player, bardDot, pulse, edgeArrow;
        private Text objectiveText, counter;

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
                OnStateChanged(flow.State);
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (flow != null) flow.StateChanged -= OnStateChanged;
            if (mapTexture != null) mapTexture.Release();
        }

        private void OnStateChanged(GameState state)
        {
            if (root != null) root.SetActive(state == GameState.Exploring || state == GameState.Combat);
        }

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

        private void RenderMap()
        {
            var hidden = new List<Renderer>();
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                // Personajes y enemigos se mueven: no van en la foto.
                if (r.GetComponentInParent<Animator>() != null || r.GetComponentInParent<Health>() != null)
                {
                    r.enabled = false;
                    hidden.Add(r);
                    continue;
                }
                if (any) bounds.Encapsulate(r.bounds);
                else { bounds = r.bounds; any = true; }
            }
            if (!any) bounds = new Bounds(Vector3.zero, new Vector3(50f, 1f, 50f));
            worldRect = new Rect(bounds.min.x, bounds.min.z, bounds.size.x, bounds.size.z);

            float ppm = Mathf.Min(pixelsPerMeter, 2048f / Mathf.Max(bounds.size.x, bounds.size.z));
            mapTexture = new RenderTexture(Mathf.Max(64, Mathf.RoundToInt(bounds.size.x * ppm)),
                Mathf.Max(64, Mathf.RoundToInt(bounds.size.z * ppm)), 24) { name = "Minimapa" };

            var camGo = new GameObject("MinimapaCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = bounds.size.z / 2f;
            cam.transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.max.y + 20f, bounds.center.z),
                Quaternion.Euler(90f, 0f, 0f));
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = bounds.size.y + 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            UiTheme theme = UiTheme.Current;
            cam.backgroundColor = theme != null ? theme.darkWood : Color.black;
            int ui = LayerMask.NameToLayer("UI");
            if (ui >= 0) cam.cullingMask &= ~(1 << ui);
            cam.targetTexture = mapTexture;
            cam.aspect = bounds.size.x / bounds.size.z;
            cam.Render();
            cam.targetTexture = null;
            Kill(camGo);
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        }

        // ---------------------------------------------------------------- Interfaz

        private void Build()
        {
            UiTheme theme = UiTheme.Current;
            Color gold = theme != null ? theme.gold : new Color(0.906f, 0.757f, 0.294f);
            EnsureSprites();

            Canvas canvas = UiKit.CreateCanvas(transform, "MinimapaCanvas", 5, false);
            // Columna derecha, debajo del panel de hordas (460 x 150 arriba a la derecha). El mapa entra 28 px: el marco del
            // panel (borde de 40 px, esquinas redondeadas y remaches) queda entero alrededor.
            RectTransform panel = UiKit.Rect(canvas.transform, "Minimapa", Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-32f, -198f), new Vector2(mapSize + 56f, mapSize + 122f));
            UiKit.Panel(panel);
            root = panel.gameObject;

            RectTransform border = UiKit.Rect(panel, "Filete", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -25f), new Vector2(mapSize + 6f, mapSize + 6f));
            UiKit.Fill(border, gold);
            RectTransform view = UiKit.Rect(panel, "Vista", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -28f), new Vector2(mapSize, mapSize));
            view.gameObject.AddComponent<RectMask2D>();
            map = view.gameObject.AddComponent<RawImage>();
            map.texture = mapTexture;
            map.raycastTarget = false;

            foreach (Step s in steps)
            {
                if (!s.found) continue;
                s.image = Marker(view, "Paso_" + s.label, disc, 14f, pendingColor);
                s.marker = s.image.rectTransform;
            }
            pulse = Marker(view, "Objetivo", ring, 30f, objectiveColor).rectTransform;
            bardDot = Marker(view, "Bardo", disc, 14f, bardColor).rectTransform;
            player = Marker(view, "Caballero", arrow, 26f, knightColor).rectTransform;
            edgeArrow = Marker(view, "HaciaObjetivo", arrow, 26f, objectiveColor).rectTransform;

            objectiveText = UiKit.Label(UiKit.Rect(panel, "Objetivo", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 50f), new Vector2(-36f, 40f)), string.Empty, 30, TextAnchor.MiddleCenter, gold, UiFont.Title);
            counter = UiKit.Label(UiKit.Rect(panel, "Zonas", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(-36f, 32f)), string.Empty, 22, TextAnchor.MiddleCenter, Color.white);
        }

        private static Image Marker(RectTransform parent, string name, Sprite sprite, float size, Color color)
        {
            RectTransform rect = UiKit.Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(size, size));
            Image image = UiKit.Fill(rect, color);
            image.sprite = sprite;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return image;
        }

        /// <summary>Pone al día la ventana, los marcadores y los textos. Público para las fotos de prueba del editor.</summary>
        public void Refresh()
        {
            if (map == null || knight == null) return;
            UiTheme theme = UiTheme.Current;
            Color gold = theme != null ? theme.gold : new Color(0.906f, 0.757f, 0.294f);

            float ww = Mathf.Min(1f, windowMeters / worldRect.width), wh = Mathf.Min(1f, windowMeters / worldRect.height);
            Vector2 p = WorldToUv(knight.position);
            var window = new Rect(Mathf.Clamp(p.x - ww / 2f, 0f, 1f - ww), Mathf.Clamp(p.y - wh / 2f, 0f, 1f - wh), ww, wh);
            map.uvRect = window;
            float half = mapSize / 2f;

            player.anchoredPosition = ToLocal(knight.position, window);
            player.localEulerAngles = new Vector3(0f, 0f, -knight.eulerAngles.y);
            bool bardShown = bard != null && bard.isActiveAndEnabled;
            bardDot.gameObject.SetActive(bardShown);
            if (bardShown) bardDot.anchoredPosition = ToLocal(bard.transform.position, window);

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
                bool isCurrent = current == i;
                // Hechos: solo las arenas quedan como checkpoint dorado; los puntos de paso desaparecen.
                s.marker.gameObject.SetActive(!(done && s.encounter == null) && Inside(local, half));
                s.marker.anchoredPosition = local;
                s.marker.sizeDelta = Vector2.one * (done ? 18f : 12f);
                s.image.color = done ? gold : isCurrent ? Color.white : pendingColor;
            }

            bool hasObjective = current >= 0;
            Vector2 target = hasObjective ? ToLocal(steps[current].position, window) : Vector2.zero;
            bool inside = hasObjective && Inside(target, half);
            pulse.gameObject.SetActive(inside);
            if (inside)
            {
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                pulse.anchoredPosition = target;
                pulse.sizeDelta = Vector2.one * Mathf.Lerp(26f, 40f, beat);
            }
            edgeArrow.gameObject.SetActive(hasObjective && !inside);
            if (hasObjective && !inside)
            {
                Vector2 from = player.anchoredPosition;
                Vector2 dir = (target - from).normalized;
                float limit = half - 16f;
                // Del caballero hacia el objetivo, hasta chocar con el borde de la ventana.
                float tx = Mathf.Abs(dir.x) > 1e-4f ? ((dir.x > 0 ? limit : -limit) - from.x) / dir.x : float.MaxValue;
                float ty = Mathf.Abs(dir.y) > 1e-4f ? ((dir.y > 0 ? limit : -limit) - from.y) / dir.y : float.MaxValue;
                edgeArrow.anchoredPosition = from + dir * Mathf.Max(0f, Mathf.Min(tx, ty));
                edgeArrow.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            }

            if (!hasObjective) objectiveText.text = doneText;
            else
            {
                Step s = steps[current];
                bool fighting = s.encounter != null && s.encounter.IsStarted;
                objectiveText.text = string.Format(fighting ? fightText : goText, s.label);
            }
            counter.text = string.Format(counterText, cleared, total);
        }

        private Vector2 WorldToUv(Vector3 world) =>
            new Vector2((world.x - worldRect.x) / worldRect.width, (world.z - worldRect.y) / worldRect.height);

        private Vector2 ToLocal(Vector3 world, Rect window)
        {
            Vector2 uv = WorldToUv(world);
            return new Vector2((uv.x - window.x) / window.width - 0.5f, (uv.y - window.y) / window.height - 0.5f) * mapSize;
        }

        private static bool Inside(Vector2 local, float half) => Mathf.Abs(local.x) <= half && Mathf.Abs(local.y) <= half;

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
            ring = Draw("Anillo", (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return r <= 0.95f && r >= 0.7f; });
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
