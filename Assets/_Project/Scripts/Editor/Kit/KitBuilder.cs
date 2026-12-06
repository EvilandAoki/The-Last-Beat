using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TheLastBeat.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static TheLastBeat.EditorTools.Kit.KitJson;

namespace TheLastBeat.EditorTools.Kit
{
    /// <summary>
    /// Kit de arte del Nivel 1 (tarea 48, prompt docs/prompts/02_kit_modelado.md): modela las casas y los props desde
    /// docs/arte/kits/kit_casas.json y kit_props.json y viste Nivel1_v2 sin tocar su lógica. Todas las medidas salen de
    /// los JSON; lo que el JSON no dice y hubo que interpretar está marcado con "Interpretación". Menús repetibles:
    /// The Last Beat > Kit > 1 a 6.
    /// </summary>
    public static partial class KitBuilder
    {
        private const string Tag = "Kit";
        private const string CasasJson = "docs/arte/kits/kit_casas.json";
        private const string PropsJson = "docs/arte/kits/kit_props.json";
        private const string MatPath = "Assets/_Project/Art/Environment/Pueblo/Materials";
        private const string KitMatPath = MatPath + "/Kit";
        private const string TexPath = "Assets/_Project/Art/Environment/Pueblo/Textures";
        private const string MeshPath = "Assets/_Project/Art/Environment/Pueblo/Meshes/Kit";
        private const string CasasPath = "Assets/_Project/Prefabs/Environment/Casas";
        private const string PropsPath = "Assets/_Project/Prefabs/Environment/Props";
        private const string ReportPath = "docs/arte/kits/INFORME_KIT.md";
        private const string DamagedWallMat = "Mat_Yeso_Danado";
        private const string SootMat = "Mat_Kit_Hollin";

        private static Dictionary<string, object> casas, props, matSpecs;

        private static void Load()
        {
            casas = (Dictionary<string, object>)Parse(File.ReadAllText(CasasJson));
            props = (Dictionary<string, object>)Parse(File.ReadAllText(PropsJson));
            matSpecs = new Dictionary<string, object>();
            foreach (var kv in Obj(casas, "materiales")) matSpecs[kv.Key] = kv.Value;
            foreach (var kv in Obj(props, "materiales") ?? new Dictionary<string, object>()) matSpecs[kv.Key] = kv.Value;
        }

        private static IEnumerable<Dictionary<string, object>> Houses() => List(casas, "casas").Cast<Dictionary<string, object>>();
        private static IEnumerable<Dictionary<string, object>> Props() => List(props, "props").Cast<Dictionary<string, object>>();

        // ================================================================== 1. Materiales
        [MenuItem("The Last Beat/Kit/1. Crear materiales del kit")]
        public static void CreateMaterials()
        {
            Load();
            SetupUtils.EnsureFolder(KitMatPath);
            int made = 0, kept = 0;
            foreach (var kv in matSpecs)
            {
                var spec = kv.Value as Dictionary<string, object>;
                string path = MatAssetPath(kv.Key);
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) { kept++; continue; }
                string note = S(spec, "material", "");
                float smooth = SmoothnessFrom(spec, note);
                if (Has(spec, "textura"))
                {
                    Color tint = Has(spec, "tinte") ? Color.Lerp(Color.white, Hex(S(spec, "tinte")), TintFrom(note)) : Color.white;
                    CreateTextured(path, S(spec, "textura"), F(spec, "tile_m"), smooth, tint);
                }
                else
                {
                    Color? emission = Has(spec, "emision") ? Hex(S(spec, "emision")) : (Color?)null;
                    CreateColor(path, Hex(S(spec, "color")), smooth, F(spec, "metallic", 0f), emission, false);
                }
                made++;
            }

            // Pared de la casa dañada: yeso con el tinte del JSON (casa_danada.tinte_muro).
            var damaged = Houses().First(h => S(h, "slug") == "casa_danada");
            string wallPath = $"{MatPath}/{DamagedWallMat}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(wallPath) == null)
            {
                var yeso = matSpecs["yeso_pared"] as Dictionary<string, object>;
                CreateTextured(wallPath, S(yeso, "textura"), F(yeso, "tile_m"), 0.1f, Hex(S(damaged, "tinte_muro")));
                made++;
            }
            else kept++;

            // Hollín del agujero del tejado: decal oscuro con transparencia (el prompt lo pide; el JSON solo dice "oscuro").
            string sootPath = $"{KitMatPath}/{SootMat}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(sootPath) == null)
            {
                Color negro = Hex(S(matSpecs["negro_rey"] as Dictionary<string, object>, "color"));
                CreateColor(sootPath, new Color(negro.r, negro.g, negro.b, 0.55f), 0f, 0f, null, true);
                made++;
            }
            else kept++;

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Materiales: {made} creados, {kept} ya existían (no se tocaron).");
        }

        private static string MatName(string key)
        {
            var spec = matSpecs[key] as Dictionary<string, object>;
            string named = S(spec, "material");
            if (!string.IsNullOrEmpty(named)) return named.Split(' ')[0];
            return "Mat_Kit_" + string.Concat(key.Split('_').Select(p => char.ToUpper(p[0]) + p.Substring(1)));
        }

        private static string MatAssetPath(string key)
        {
            var spec = matSpecs[key] as Dictionary<string, object>;
            return Has(spec, "textura") ? $"{MatPath}/{MatName(key)}.mat" : $"{KitMatPath}/{MatName(key)}.mat";
        }

        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        private static Material M(string key)
        {
            if (MatCache.TryGetValue(key, out Material cached) && cached != null) return cached;
            string path = key == DamagedWallMat ? $"{MatPath}/{DamagedWallMat}.mat"
                : key == SootMat ? $"{KitMatPath}/{SootMat}.mat"
                : MatAssetPath(key);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) throw new FileNotFoundException($"Falta el material {path}: corre Kit > 1 primero.");
            MatCache[key] = m;
            return m;
        }

        private static float SmoothnessFrom(Dictionary<string, object> spec, string note)
        {
            if (Has(spec, "smoothness")) return F(spec, "smoothness");
            Match m = Regex.Match(note, @"smoothness\s+([\d.]+)");
            return m.Success ? float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0.15f;
        }

        private static float TintFrom(string note)
        {
            Match m = Regex.Match(note, @"tinte\s+(\d+)\s*%");
            return m.Success ? int.Parse(m.Groups[1].Value) / 100f : 1f;
        }

        private static void CreateTextured(string path, string texture, float tileMeters, float smoothness, Color tint)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexPath}/{texture}.png"));
            mat.SetColor("_BaseColor", tint);
            mat.SetTextureScale("_BaseMap", Vector2.one / tileMeters);
            mat.SetFloat("_Smoothness", smoothness);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexPath}/{texture}_normal.png");
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", Vector2.one / tileMeters);
                mat.EnableKeyword("_NORMALMAP");
            }
            AssetDatabase.CreateAsset(mat, path);
        }

        private static void CreateColor(string path, Color color, float smoothness, float metallic, Color? emission, bool transparent)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value * 2f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(mat, path);
        }

        // ================================================================== prefabs: utilidades comunes
        /// <summary>Partes de un prefab: nombre del hijo -> malla en construcción.</summary>
        private class Parts
        {
            public readonly Dictionary<string, KitGeo> geo = new Dictionary<string, KitGeo>();
            public KitGeo this[string name] => geo.TryGetValue(name, out KitGeo g) ? g : (geo[name] = new KitGeo());
        }

        /// <summary>Crea el prefab: un hijo por parte con su malla (una submalla por material), Static y en la capa dada.</summary>
        private static GameObject SavePrefab(string folder, string prefabName, Parts parts, int layer,
            System.Action<GameObject> extra = null)
        {
            // Un prefab mejorado a mano lleva KitProtegido: no se vuelve a generar.
            string prefabPath = $"{folder}/{prefabName}.prefab";
            var current = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (current != null && current.GetComponent<KitProtegido>() != null)
            {
                Debug.Log($"[Kit] {prefabName}: protegido (KitProtegido), no se regenera.");
                return current;
            }

            SetupUtils.EnsureFolder(folder);
            SetupUtils.EnsureFolder(MeshPath);
            var root = new GameObject(prefabName) { layer = layer };
            try
            {
                foreach (var kv in parts.geo.Where(p => !p.Value.IsEmpty))
                {
                    var child = new GameObject(kv.Key) { layer = layer };
                    child.transform.SetParent(root.transform, false);
                    Mesh mesh = SaveMesh(kv.Value.ToMesh($"{prefabName}_{kv.Key}"), $"{MeshPath}/{prefabName}_{kv.Key}.asset");
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    child.AddComponent<MeshRenderer>().sharedMaterials = kv.Value.Materials.ToArray();
                }
                extra?.Invoke(root);
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.GetComponent<ParticleSystem>() == null && t.GetComponent<Light>() == null)
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)~0);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{prefabName}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Guarda la malla reutilizando el asset si ya existe (mismo GUID: los prefabs no pierden la referencia).</summary>
        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static int GroundLayer => Mathf.Max(0, LayerMask.NameToLayer("Ground"));

        private static void AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        // ================================================================== 2. Casas
        [MenuItem("The Last Beat/Kit/2. Generar prefabs de casas")]
        public static void BuildHouses()
        {
            Load();
            MatCache.Clear();
            var made = new List<string>();
            foreach (var h in Houses())
            {
                bool damaged = S(h, "slug") == "casa_danada";
                made.Add(BuildHouse(h, S(h, "prefab"), damaged ? h : null).name);
            }
            // Variante D·P del mapa: la casa pequeña con el tratamiento de la dañada.
            var small = Houses().First(h => S(h, "slug") == "casa_pequena");
            var damage = Houses().First(h => S(h, "slug") == "casa_danada");
            made.Add(BuildHouse(small, "Casa_Danada_Pequena", damage).name);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Casas: {made.Count} prefabs en {CasasPath} ({string.Join(", ", made)}).");
        }

        /// <summary>Una cara de la casa: esquina de origen, dirección de 'u' (a lo largo), normal y largo.</summary>
        private struct Face
        {
            public Vector3 origin, along, normal;
            public float length;
            public Vector3 P(float u, float v, float outward) => origin + along * u + Vector3.up * v + normal * outward;
        }

        private static Face Front(float W, float D) => new Face { origin = new Vector3(-W / 2f, 0f, D / 2f), along = Vector3.right, normal = Vector3.forward, length = W };
        private static Face Lateral(float W, float D) => new Face { origin = new Vector3(W / 2f, 0f, D / 2f), along = Vector3.back, normal = Vector3.right, length = D };
        private static Face Back(float W, float D) => new Face { origin = new Vector3(W / 2f, 0f, -D / 2f), along = Vector3.left, normal = Vector3.back, length = W };
        private static Face Left(float W, float D) => new Face { origin = new Vector3(-W / 2f, 0f, -D / 2f), along = Vector3.forward, normal = Vector3.left, length = D };

        /// <summary>Caja sobre una cara: de u0 a u1, de v0 a v1, centrada a 'outward' de la pared y con 'depth' de grosor.</summary>
        private static void FaceBox(KitGeo g, Material m, Face f, float u0, float u1, float v0, float v1, float outward, float depth)
        {
            Vector3 c = f.P((u0 + u1) / 2f, (v0 + v1) / 2f, outward);
            g.Box(m, Matrix4x4.TRS(c, Quaternion.LookRotation(f.normal, Vector3.up), Vector3.one), new Vector3(u1 - u0, v1 - v0, depth));
        }

        private static void FaceQuad(KitGeo g, Material m, Face f, float u0, float u1, float v0, float v1, float outward) =>
            g.Quad(m, f.P(u0, v0, outward), f.P(u1, v0, outward), f.P(u1, v1, outward), f.P(u0, v1, outward));

        private static GameObject BuildHouse(Dictionary<string, object> h, string prefabName, Dictionary<string, object> damage)
        {
            var planta = Obj(h, "planta");
            float W = F(planta, "W"), D = F(planta, "D");
            var muro = Obj(h, "muro");
            float H = F(muro, "alto");
            Material wall = damage != null && S(muro, "material") == "yeso_pared" ? M(DamagedWallMat) : M(S(muro, "material"));
            var zocalo = Obj(h, "zocalo");
            float zh = zocalo != null ? F(zocalo, "alto") : 0f;
            var tejado = Obj(h, "tejado");
            float rh = F(tejado, "alto"), alero = F(tejado, "alero"), grosor = F(tejado, "grosor");
            float R = H + rh;
            if (Has(tejado, "cumbrera") && Mathf.Abs(F(tejado, "cumbrera") - R) > 0.01f)
                Debug.LogWarning($"[{Tag}] {prefabName}: cumbrera {F(tejado, "cumbrera")} ≠ muro + tejado {R}. Uso muro + tejado.");

            var parts = new Parts();
            // Cuerpo y gabletes (triángulos en x = ±W/2, del mismo material que el muro).
            parts["Cuerpo"].BoxMinMax(wall, new Vector3(-W / 2f, 0f, -D / 2f), new Vector3(W / 2f, H, D / 2f));
            parts["Gabletes"].Tri(wall, new Vector3(W / 2f, H, D / 2f), new Vector3(W / 2f, H, -D / 2f), new Vector3(W / 2f, R, 0f));
            parts["Gabletes"].Tri(wall, new Vector3(-W / 2f, H, -D / 2f), new Vector3(-W / 2f, H, D / 2f), new Vector3(-W / 2f, R, 0f));
            if (zocalo != null)
                parts["Zocalo"].BoxMinMax(M(S(zocalo, "material")), new Vector3(-W / 2f - 0.03f, 0f, -D / 2f - 0.03f), new Vector3(W / 2f + 0.03f, zh, D / 2f + 0.03f));

            Roof(parts["Tejado"], M(S(tejado, "material")), W, D, H, R, alero, grosor);

            var chimenea = Obj(h, "chimenea");
            if (chimenea != null) Chimney(parts["Chimenea"], chimenea, W, D, H, R);

            // Aberturas. En la variante pequeña dañada, el boquete reemplaza la ventana que tapa y las laterales van tapiadas.
            var frontItems = List(h, "fachada_frontal").Cast<Dictionary<string, object>>().ToList();
            var lateralItems = List(h, "lateral").Cast<Dictionary<string, object>>().ToList();
            List<Vector2> hole = damage != null ? Polygon(Extra(damage, "boquete_muro"), "poligono_uv") : null;
            bool smallVariant = damage != null && damage != h;
            var rectsFront = new List<Rect>();
            var rectsLateral = new List<Rect>();
            foreach (var it in frontItems)
            {
                if (smallVariant && Overlaps(it, hole)) continue; // Interpretación: el boquete destruyó esa ventana
                Opening(parts["Aberturas"], Front(W, D), it, false, rectsFront, zh);
            }
            foreach (var it in lateralItems) Opening(parts["Aberturas"], Lateral(W, D), it, smallVariant, rectsLateral, zh);

            var entramado = Obj(h, "entramado");
            if (entramado != null)
            {
                Material viga = M(S(entramado, "material"));
                float t = F(entramado, "grosor");
                Framing(parts["Entramado"], viga, Front(W, D), zh, H, t, rectsFront);
                Framing(parts["Entramado"], viga, Lateral(W, D), zh, H, t, rectsLateral);
                Framing(parts["Entramado"], viga, Back(W, D), zh, H, t, new List<Rect>());
                Framing(parts["Entramado"], viga, Left(W, D), zh, H, t, new List<Rect>());
            }

            foreach (var e in List(h, "extras").Cast<Dictionary<string, object>>()) HouseExtra(parts["Extras"], e, W, D, H, R, alero);
            if (smallVariant)
                foreach (var e in List(damage, "extras").Cast<Dictionary<string, object>>()) HouseExtra(parts["Extras"], e, W, D, H, R, alero);

            return SavePrefab(CasasPath, prefabName, parts, GroundLayer, root =>
            {
                AddBox(root.transform.Find("Cuerpo").gameObject, new Vector3(0f, H / 2f, 0f), new Vector3(W, H, D));
                AddBox(root.transform.Find("Tejado").gameObject, new Vector3(0f, H + rh / 2f, 0f), new Vector3(W + 2f * alero, rh, D + 2f * alero));
            });
        }

        private static Dictionary<string, object> Extra(Dictionary<string, object> h, string tipo) =>
            List(h, "extras").Cast<Dictionary<string, object>>().FirstOrDefault(e => S(e, "tipo") == tipo);

        private static List<Vector2> Polygon(Dictionary<string, object> e, string key) =>
            e == null ? null : List(e, key).Cast<List<object>>().Select(p => new Vector2(At(p, 0), At(p, 1))).ToList();

        private static bool Overlaps(Dictionary<string, object> it, List<Vector2> poly)
        {
            if (poly == null) return false;
            float u = F(it, "u"), v = F(it, "v", 0f), w = F(it, "ancho"), ht = F(it, "alto");
            var r = new Rect(u - w / 2f, v, w, ht);
            var b = Rect.MinMaxRect(poly.Min(p => p.x), poly.Min(p => p.y), poly.Max(p => p.x), poly.Max(p => p.y));
            return r.Overlaps(b);
        }

        /// <summary>Tejado a dos aguas con alero en los 4 lados y grosor; UVs a lo largo de la pendiente (sin estirar).</summary>
        private static void Roof(KitGeo g, Material m, float W, float D, float H, float R, float alero, float grosor)
        {
            float half = D / 2f, slope = (R - H) / half;
            float X = W / 2f + alero, ze = half + alero, ye = H - alero * slope;
            Slope(g, m, X, ze, ye, R, grosor, 1);
            Slope(g, m, X, ze, ye, R, grosor, -1);
        }

        /// <summary>Un faldón: del alero (z = ±ze, y = ye) a la cumbrera (z = 0, y = R), de x = -X a X.</summary>
        private static void Slope(KitGeo g, Material m, float X, float ze, float ye, float R, float grosor, int side)
        {
            float z = ze * side;
            Vector3 a = new Vector3(-X, ye, z), b = new Vector3(X, ye, z), c = new Vector3(X, R, 0f), d = new Vector3(-X, R, 0f);
            float len = Vector2.Distance(new Vector2(ze, ye), new Vector2(0f, R));
            var uv = new[] { new Vector2(-X, 0f), new Vector2(X, 0f), new Vector2(X, len), new Vector2(-X, len) };
            Vector3 dn = Vector3.down * grosor;
            QuadSide(g, m, a, b, c, d, uv, side);
            QuadSide(g, m, d + dn, c + dn, b + dn, a + dn, null, side);
            QuadSide(g, m, a + dn, b + dn, b, a, null, side);
            QuadSide(g, m, b + dn, c + dn, c, b, null, side);
            QuadSide(g, m, d + dn, a + dn, a, d, null, side);
        }

        /// <summary>Quad del faldón delantero; para el trasero (espejado en z) se invierte el orden para que mire hacia fuera.</summary>
        private static void QuadSide(KitGeo g, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2[] uv, int side)
        {
            if (side > 0) g.Quad(m, a, b, c, d, uv);
            else g.Quad(m, a, d, c, b, uv == null ? null : new[] { uv[0], uv[3], uv[2], uv[1] });
        }

        /// <summary>
        /// Chimenea en x = -W/2 + x_desde_esquina, de desde_y a hasta_y. Interpretación: el JSON no da su z; va sobre el
        /// faldón trasero donde el tejado tiene la altura 'desde_y', y baja hasta tocar el tejado por el lado de abajo.
        /// </summary>
        private static void Chimney(KitGeo g, Dictionary<string, object> c, float W, float D, float H, float R)
        {
            float slope = (R - H) / (D / 2f);
            float x = -W / 2f + F(c, "x_desde_esquina"), ancho = F(c, "ancho"), fondo = F(c, "fondo");
            float y0 = F(c, "desde_y"), y1 = F(c, "hasta_y");
            float z = -Mathf.Clamp((R - y0) / slope, fondo / 2f, D / 2f - fondo / 2f);
            float roofLow = R - slope * (Mathf.Abs(z) + fondo / 2f);
            g.BoxMinMax(M(S(c, "material")), new Vector3(x - ancho / 2f, Mathf.Min(y0, roofLow - 0.05f), z - fondo / 2f),
                new Vector3(x + ancho / 2f, y1, z + fondo / 2f));
        }

        /// <summary>
        /// Puerta o ventana: marco que sobresale 3 cm, hoja o vidrio 2 cm por detrás del marco, parteluz en las ventanas,
        /// dos tablas cruzadas en las tapiadas y refuerzo en X en las puertas que lo piden. 'u' es el centro.
        /// Si la abertura baja hasta el zócalo (que sobresale 3 cm del muro), todo va 3,5 cm más afuera: si no, la hoja
        /// queda detrás de las piedras, la cruz por delante y el marco en el mismo plano que el zócalo (parpadea).
        /// </summary>
        private static void Opening(KitGeo g, Face f, Dictionary<string, object> it, bool boardAll, List<Rect> rects, float plinth = 0f)
        {
            string tipo = S(it, "tipo");
            bool door = tipo.StartsWith("puerta");
            float u = F(it, "u"), v = F(it, "v", 0f), w = F(it, "ancho"), ht = F(it, "alto");
            float fr = F(it, "marco", 0.12f); // Interpretación: la puerta del pajar no trae marco; se usa el de las ventanas
            Material frame = M("marco");
            float u0 = u - w / 2f, u1 = u + w / 2f;
            rects.Add(Rect.MinMaxRect(u0 - fr, door ? v : v - fr, u1 + fr, v + ht + fr));
            float o = (door ? v : v - fr) < plinth ? 0.035f : 0f;

            FaceBox(g, frame, f, u0 - fr, u0, v, v + ht + fr, 0.005f + o, 0.05f);
            FaceBox(g, frame, f, u1, u1 + fr, v, v + ht + fr, 0.005f + o, 0.05f);
            FaceBox(g, frame, f, u0 - fr, u1 + fr, v + ht, v + ht + fr, 0.005f + o, 0.05f);
            if (!door) FaceBox(g, frame, f, u0 - fr, u1 + fr, v - fr, v, 0.005f + o, 0.05f);

            bool boarded = boardAll || B(it, "tapiada");
            FaceQuad(g, door || boarded ? M("puerta") : M("vidrio"), f, u0, u1, v, v + ht, 0.01f + o);
            if (door && B(it, "doble")) FaceBox(g, frame, f, u - 0.03f, u + 0.03f, v, v + ht, 0.015f + o, 0.02f);
            if (door && B(it, "refuerzo_en_X"))
            {
                int leaves = B(it, "doble") ? 2 : 1;
                float lw = w / leaves;
                for (int k = 0; k < leaves; k++)
                {
                    float a0 = u0 + lw * k + 0.08f, a1 = u0 + lw * (k + 1) - 0.08f;
                    g.Beam(frame, f.P(a0, v + 0.08f, 0.025f + o), f.P(a1, v + ht - 0.08f, 0.025f + o), 0.14f, 0.03f, f.normal);
                    g.Beam(frame, f.P(a1, v + 0.08f, 0.025f + o), f.P(a0, v + ht - 0.08f, 0.025f + o), 0.14f, 0.03f, f.normal);
                }
            }
            if (!door && !boarded)
            {
                FaceBox(g, frame, f, u - 0.03f, u + 0.03f, v, v + ht, 0.015f + o, 0.03f);
                FaceBox(g, frame, f, u0, u1, v + ht / 2f - 0.03f, v + ht / 2f + 0.03f, 0.015f + o, 0.03f);
            }
            if (boarded)
            {
                Material tabla = M("madera_tablones");
                g.Beam(tabla, f.P(u0 - 0.05f, v + 0.1f, 0.035f + o), f.P(u1 + 0.05f, v + ht - 0.1f, 0.035f + o), 0.2f, 0.04f, f.normal);
                g.Beam(tabla, f.P(u1 + 0.05f, v + 0.1f, 0.04f + o), f.P(u0 - 0.05f, v + ht - 0.1f, 0.04f + o), 0.2f, 0.04f, f.normal);
            }
        }

        /// <summary>Entramado: marco perimetral, viga a media altura (cortada en los huecos) y diagonales en los extremos.</summary>
        private static void Framing(KitGeo g, Material m, Face f, float vBottom, float vTop, float t, List<Rect> openings)
        {
            const float outward = 0.02f, depth = 0.04f, diagonalReach = 1.2f; // Interpretación: diagonales de 1,2 m
            float L = f.length, vMid = (vBottom + vTop) / 2f;
            bool Free(Rect r) => !openings.Any(o => o.Overlaps(r));

            FaceBox(g, m, f, 0f, t, vBottom, vTop, outward, depth);
            FaceBox(g, m, f, L - t, L, vBottom, vTop, outward, depth);
            FaceBox(g, m, f, 0f, L, vTop - t, vTop, outward, depth);
            FaceBox(g, m, f, 0f, L, vBottom, vBottom + t, outward, depth);

            // Viga media: segmentos entre huecos.
            var cuts = openings.Where(o => o.yMin < vMid + t / 2f && o.yMax > vMid - t / 2f).OrderBy(o => o.xMin).ToList();
            float start = t;
            foreach (Rect o in cuts)
            {
                if (o.xMin - start > 0.2f) FaceBox(g, m, f, start, o.xMin, vMid - t / 2f, vMid + t / 2f, outward, depth);
                start = Mathf.Max(start, o.xMax);
            }
            if (L - t - start > 0.2f) FaceBox(g, m, f, start, L - t, vMid - t / 2f, vMid + t / 2f, outward, depth);

            // Diagonales en los dos extremos, si no cruzan una puerta o ventana.
            foreach (var (x0, x1) in new[] { (t, diagonalReach), (L - t, L - diagonalReach) })
            {
                var box = Rect.MinMaxRect(Mathf.Min(x0, x1), vBottom + t, Mathf.Max(x0, x1), vMid);
                if (Free(box)) g.Beam(m, f.P(x0, vBottom + t, outward), f.P(x1, vMid, outward), t, depth, f.normal);
            }
        }

        private static void HouseExtra(KitGeo g, Dictionary<string, object> e, float W, float D, float H, float R, float alero)
        {
            string tipo = S(e, "tipo");
            Face front = Front(W, D);
            switch (tipo)
            {
                case "boquete_muro":
                    g.Poly(M(S(e, "material")), Polygon(e, "poligono_uv").Select(p => front.P(p.x, p.y, 0.01f)).ToList(), Vector3.forward);
                    break;
                case "agujero_tejado":
                    RoofHole(g, e, W, D, H, R, alero);
                    break;
                case "escombros":
                    Rubble(g, e, D);
                    break;
                case "balcon":
                    Balcony(g, e, W, D);
                    break;
                case "estandarte_rey":
                    foreach (object u in List(e, "u"))
                        Banner(g, front.P((float)(double)u, 0f, 0.02f), Vector3.right, Vector3.forward, F(e, "ancho"), F(e, "de_y"), F(e, "a_y"),
                            B(e, "punta") ? 0.4f : 0f, F(e, "franja_negra"), B(e, "corona_oro"), false);
                    break;
                case "campanario":
                    BellTower(g, e, W, D);
                    break;
                default:
                    Debug.LogWarning($"[{Tag}] Extra '{tipo}' sin generador: se omite.");
                    break;
            }
        }

        /// <summary>Agujero en el faldón delantero: polígono en material hueco, hollín alrededor y vigas rotas.</summary>
        private static void RoofHole(KitGeo g, Dictionary<string, object> e, float W, float D, float H, float R, float alero)
        {
            float half = D / 2f, slope = (R - H) / half;
            float X = W / 2f + alero, ze = half + alero, ye = H - alero * slope;
            float len = Vector2.Distance(new Vector2(ze, ye), new Vector2(0f, R));
            Vector3 eave = new Vector3(-X, ye, ze);
            Vector3 up = new Vector3(0f, R - ye, -ze) / len;           // a lo largo de la pendiente
            Vector3 n = new Vector3(0f, ze, R - ye).normalized;        // normal del faldón
            Vector3 P(Vector2 p, float lift) => eave + Vector3.right * p.x + up * p.y + n * lift;

            List<Vector2> poly = Polygon(e, "poligono_uv");
            Vector2 c = poly.Aggregate(Vector2.zero, (s, p) => s + p) / poly.Count;
            // Hollín: el polígono agrandado (Interpretación: el JSON dice "radio 1 m"; se agranda 1 m hacia fuera).
            g.Poly(M(SootMat), poly.Select(p => P(c + (p - c).normalized * ((p - c).magnitude + 1f), 0.006f)).ToList(), n);
            g.Poly(M(S(e, "material") ?? "hueco"), poly.Select(p => P(p, 0.012f)).ToList(), n);
            var rng = new System.Random(48);
            int beams = (int)F(e, "vigas_rotas", 0f);
            for (int k = 0; k < beams; k++)
            {
                Vector2 a = poly[rng.Next(poly.Count)], b = poly[rng.Next(poly.Count)];
                if ((a - b).magnitude < 0.8f) b = c + (c - a) * 0.6f;
                Vector3 pa = P(a, 0.08f), pb = P(Vector2.Lerp(a, b, 0.7f), 0.25f + 0.1f * k);
                g.Beam(M("viga"), pa, pb, 0.16f, 0.16f);
            }
        }

        /// <summary>Escombros al frente de la casa dañada. La zona del JSON es texto: se leen sus números (0,6…4,4 y 0,2…1,8).</summary>
        private static void Rubble(KitGeo g, Dictionary<string, object> e, float D)
        {
            var nums = Regex.Matches(S(e, "zona"), @"\d+,\d+").Cast<Match>()
                .Select(m => float.Parse(m.Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture)).ToList();
            float x0 = nums[0], x1 = nums[1], z0 = D / 2f + nums[2], z1 = D / 2f + nums[3];
            Vector2 tam = V2(e, "tam");
            var rng = new System.Random(4848);
            float R() => (float)rng.NextDouble();
            Material[] mats = { M("muro_piedra"), M("techo_tejas"), M(DamagedWallMat) };
            for (int k = 0; k < (int)F(e, "piezas"); k++)
            {
                float s = Mathf.Lerp(tam.x, tam.y, R());
                var pos = new Vector3(Mathf.Lerp(x0, x1, R()), s * 0.4f, Mathf.Lerp(z0, z1, R()));
                g.Box(mats[k % mats.Length], Matrix4x4.TRS(pos, Quaternion.Euler(R() * 40f, R() * 360f, R() * 40f), Vector3.one),
                    new Vector3(s, s * 0.7f, s * 0.9f));
            }
            for (int k = 0; k < (int)F(e, "vigas", 0f); k++)
            {
                var a = new Vector3(Mathf.Lerp(x0, x1, R()), 0.1f, Mathf.Lerp(z0, z1, R()));
                var b = a + Quaternion.Euler(0f, R() * 360f, 0f) * new Vector3(1.6f, 0.35f, 0f);
                g.Beam(M("viga"), a, b, 0.16f, 0.16f);
            }
        }

        /// <summary>Balcón del ayuntamiento: piso de piso_y[0] a piso_y[1], vuelo hacia +Z y baranda en los 3 lados libres.</summary>
        private static void Balcony(KitGeo g, Dictionary<string, object> e, float W, float D)
        {
            Material m = M(S(e, "material"));
            float x0 = -W / 2f + F(e, "x_desde_esquina"), x1 = x0 + F(e, "ancho"), vuelo = F(e, "vuelo");
            Vector2 piso = V2(e, "piso_y");
            float rail = F(e, "baranda");
            g.BoxMinMax(m, new Vector3(x0, piso.x, D / 2f), new Vector3(x1, piso.y, D / 2f + vuelo));
            float top = piso.y + rail;
            Material post = M("viga");
            for (float x = x0 + 0.05f; x <= x1 - 0.04f; x += 0.5f)
                g.BoxMinMax(post, new Vector3(x - 0.04f, piso.y, D / 2f + vuelo - 0.1f), new Vector3(x + 0.04f, top, D / 2f + vuelo - 0.02f));
            g.BoxMinMax(post, new Vector3(x0, top - 0.08f, D / 2f + vuelo - 0.12f), new Vector3(x1, top, D / 2f + vuelo));
            g.BoxMinMax(post, new Vector3(x0, piso.y, D / 2f), new Vector3(x0 + 0.08f, top, D / 2f + vuelo));
            g.BoxMinMax(post, new Vector3(x1 - 0.08f, piso.y, D / 2f), new Vector3(x1, top, D / 2f + vuelo));
        }

        /// <summary>Campanario: torre de piedra de de_y a a_y con un vano de campana por cara y tejado en pirámide.</summary>
        private static void BellTower(KitGeo g, Dictionary<string, object> e, float W, float D)
        {
            float side = F(e, "planta");
            float cx = -W / 2f + F(e, "x_desde_esquina") + side / 2f, cz = -D / 2f + F(e, "z_desde_fondo") + side / 2f;
            float y0 = F(e, "de_y"), y1 = F(e, "a_y");
            g.BoxMinMax(M(S(e, "material")), new Vector3(cx - side / 2f, y0, cz - side / 2f), new Vector3(cx + side / 2f, y1, cz + side / 2f));
            // Interpretación: "un vano de campana por cara visible, 1,4 × 1,8 m" -> un vano en cada una de las 4 caras.
            float vw = 1.4f, vh = 1.8f, vy = y1 - 0.4f - vh;
            var faces = new[]
            {
                new Face { origin = new Vector3(cx - side / 2f, 0f, cz + side / 2f), along = Vector3.right, normal = Vector3.forward, length = side },
                new Face { origin = new Vector3(cx + side / 2f, 0f, cz + side / 2f), along = Vector3.back, normal = Vector3.right, length = side },
                new Face { origin = new Vector3(cx + side / 2f, 0f, cz - side / 2f), along = Vector3.left, normal = Vector3.back, length = side },
                new Face { origin = new Vector3(cx - side / 2f, 0f, cz - side / 2f), along = Vector3.forward, normal = Vector3.left, length = side },
            };
            foreach (Face f in faces)
                FaceQuad(g, M("hueco"), f, side / 2f - vw / 2f, side / 2f + vw / 2f, vy, vy + vh, 0.01f);
            // Interpretación: "pirámide de 2,4 m con techo_tejas" -> 2,4 m de alto, con 0,2 m de alero.
            g.Pyramid(M("techo_tejas"), new Vector3(cx, y1, cz), side + 0.4f, 2.4f);
        }

        /// <summary>
        /// Estandarte del rey: tela roja de topY a bottomY (con punta abajo), franja negra arriba y corona de oro.
        /// 'center' es el centro del borde superior a la altura 0 (se suma topY); 'right' va a lo ancho; 'normal' es la cara visible.
        /// </summary>
        private static void Banner(KitGeo g, Vector3 baseCenter, Vector3 right, Vector3 normal, float width, float topY, float bottomY,
            float point, float stripe, bool crown, bool twoSided)
        {
            Vector3 P(float x, float y, float lift) => baseCenter + right * x + Vector3.up * y + normal * lift;
            float hw = width / 2f;
            var cloth = new List<Vector3> { P(-hw, topY, 0f), P(hw, topY, 0f), P(hw, bottomY + point, 0f), P(0f, bottomY, 0f), P(-hw, bottomY + point, 0f) };
            g.Poly(M("rojo_rey"), cloth, normal);
            if (twoSided) g.Poly(M("rojo_rey"), cloth.Select(p => p - normal * 0.01f).ToList(), -normal);
            if (stripe > 0f)
            {
                g.Quad(M("negro_rey"), P(-hw, topY - stripe, 0.005f), P(hw, topY - stripe, 0.005f), P(hw, topY, 0.005f), P(-hw, topY, 0.005f));
                if (twoSided) g.Quad(M("negro_rey"), P(hw, topY - stripe, -0.015f), P(-hw, topY - stripe, -0.015f), P(-hw, topY, -0.015f), P(hw, topY, -0.015f));
            }
            if (!crown) return;
            // Corona: base y tres puntas, centrada bajo la franja (Interpretación: tamaño 0,5 × 0,35 m).
            float cy = topY - stripe - 0.55f;
            foreach (float lift in twoSided ? new[] { 0.01f, -0.02f } : new[] { 0.01f })
            {
                Vector3 nrm = lift > 0f ? normal : -normal;
                float s = lift > 0f ? 1f : -1f;
                g.Quad(M("oro"), P(-0.25f * s, cy, lift), P(0.25f * s, cy, lift), P(0.25f * s, cy + 0.12f, lift), P(-0.25f * s, cy + 0.12f, lift));
                foreach (float x in new[] { -0.2f, 0f, 0.2f })
                    g.Tri(M("oro"), P((x - 0.07f) * s, cy + 0.12f, lift), P((x + 0.07f) * s, cy + 0.12f, lift), P(x * s, cy + 0.35f, lift));
            }
        }

        // ================================================================== 4. Vestir el nivel
        [MenuItem("The Last Beat/Kit/4. Vestir Nivel1_v2 con el kit")]
        public static void DressLevel()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            Load();
            var scene = EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            var prefabs = PrefabMap();
            var placeholders = Object.FindObjectsByType<KitPlaceholder>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var towers = placeholders.Where(k => k.modelo == "muralla_torre").Select(k => k.transform.position).ToList();
            int dressed = 0, missing = 0;
            var counts = new Dictionary<string, int>();
            foreach (KitPlaceholder kit in placeholders)
            {
                Undress(kit);
                string prefabName = kit.danada && kit.modelo == "casa_pequena" ? "Casa_Danada_Pequena" : prefabs.TryGetValue(kit.modelo, out string p) ? p : null;
                if (prefabName == null) { missing++; Debug.LogWarning($"[{Tag}] '{kit.name}': no hay prefab para el modelo '{kit.modelo}'.", kit); continue; }
                bool towerBanner = kit.modelo == "estandarte_rey" && towers.Any(t => Vector2.Distance(new Vector2(t.x, t.z), new Vector2(kit.transform.position.x, kit.transform.position.z)) < 2.5f);
                Dress(kit, towerBanner ? null : prefabName);
                counts[prefabName] = counts.TryGetValue(prefabName, out int n) ? n + 1 : 1;
                dressed++;
            }
            CheckFloors();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[{Tag}] Nivel vestido: {dressed} piezas, {missing} sin prefab. " +
                      string.Join(", ", counts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} ×{kv.Value}")) +
                      ". Luego: Nivel v2 > 2. Hornear NavMesh y 3. Validar nivel.");
        }

        [MenuItem("The Last Beat/Kit/5. Quitar el kit del nivel")]
        public static void UndressLevel()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            var scene = EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            var placeholders = Object.FindObjectsByType<KitPlaceholder>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (KitPlaceholder kit in placeholders) Undress(kit);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[{Tag}] Kit quitado de {placeholders.Length} piezas: los placeholders vuelven a verse.");
        }

        private static Dictionary<string, string> PrefabMap()
        {
            var map = new Dictionary<string, string>();
            foreach (var h in Houses()) map[S(h, "slug")] = S(h, "prefab");
            foreach (var p in Props()) map[S(p, "slug")] = S(p, "prefab");
            return map;
        }

        private static void Undress(KitPlaceholder kit)
        {
            Transform old = kit.transform.Find("Visual");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (kit.TryGetComponent(out KitHiddenRenderers hidden))
            {
                foreach (Renderer r in hidden.renderers) if (r != null) r.enabled = true;
                Object.DestroyImmediate(hidden);
            }
        }

        /// <summary>
        /// Pone el prefab como hijo "Visual" apoyado en el suelo del placeholder y con su mismo giro en Y, y apaga los
        /// renderers del placeholder (su collider de gameplay se queda). Si el placeholder ya tiene collider, el del prefab
        /// se apaga para no duplicarlo. Las murallas largas se arman repitiendo el módulo de 3 m a lo largo.
        /// </summary>
        private static void Dress(KitPlaceholder kit, string prefabName)
        {
            Transform t = kit.transform;
            var ownRenderers = t.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            bool hasCollider = t.GetComponentsInChildren<Collider>(true).Any(c => c.enabled);
            (Vector3 ground, float yaw, Vector3 footprint) = GroundPivot(kit, ownRenderers);
            foreach (Renderer r in ownRenderers) r.enabled = false;
            kit.gameObject.AddComponent<KitHiddenRenderers>().renderers = ownRenderers;
            if (prefabName == null) return; // estandarte de torre: la torre del kit ya trae el suyo

            var visual = new GameObject("Visual");
            visual.transform.SetParent(t, false);
            visual.transform.SetPositionAndRotation(ground, Quaternion.Euler(0f, yaw, 0f));
            Vector3 ls = t.lossyScale;
            visual.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            visual.layer = kit.gameObject.layer;

            string folder = File.Exists($"{CasasPath}/{prefabName}.prefab") ? CasasPath : PropsPath;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{prefabName}.prefab");
            if (kit.modelo == "muralla_modulo") TileWall(visual.transform, asset, footprint);
            else
            {
                if (kit.modelo == "arbol") asset = TreeVariant(kit, asset);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, visual.transform);
                inst.transform.localRotation = Quaternion.Euler(0f, FitYaw(kit.modelo, footprint), 0f);
                if (kit.modelo == "barricada") inst.transform.localScale = new Vector3(Mathf.Max(footprint.x, footprint.z) / 6f, 1f, 1f);
            }
            if (hasCollider)
                foreach (Collider c in visual.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        /// <summary>
        /// Punto de apoyo del modelo: centro de la base del placeholder (de su malla, o de las de sus hijos si es un grupo
        /// en el origen) y su giro en Y. Así sirve igual para las casas (pivote abajo), las murallas (pivote al centro) y
        /// los grupos (puente).
        /// </summary>
        private static (Vector3 ground, float yaw, Vector3 footprint) GroundPivot(KitPlaceholder kit, Renderer[] renderers)
        {
            Transform t = kit.transform;
            float yaw = t.eulerAngles.y;
            var filter = kit.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null && kit.modelo != "puesto_volcado")
            {
                Bounds b = filter.sharedMesh.bounds;
                Vector3 bottom = t.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                return (bottom, yaw, b.size);
            }
            if (renderers.Length > 0 && t.position == Vector3.zero)
            {
                Bounds w = renderers[0].bounds;
                foreach (Renderer r in renderers) w.Encapsulate(r.bounds);
                return (new Vector3(w.center.x, w.min.y, w.center.z), yaw, w.size);
            }
            return (new Vector3(t.position.x, kit.modelo == "puesto_volcado" ? 0f : t.position.y, t.position.z), yaw, Vector3.one);
        }

        /// <summary>Barricadas y escombros: si el placeholder es más largo en z que en x, el modelo gira 90°.</summary>
        private static float FitYaw(string modelo, Vector3 footprint)
        {
            if (modelo == "barricada" && footprint.z > footprint.x) return 90f;
            if (modelo == "escombros" && footprint.z > footprint.x) return 90f;
            return 0f;
        }

        private static void TileWall(Transform visual, GameObject module, Vector3 footprint)
        {
            bool alongZ = footprint.z > footprint.x;
            float length = alongZ ? footprint.z : footprint.x;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 3f));
            float step = length / count;
            for (int k = 0; k < count; k++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(module, visual);
                float off = -length / 2f + step * (k + 0.5f);
                // Las laterales (a lo largo de z) van unos milímetros más altas: en las esquinas se cruzan con las del norte y
                // el sur y, con las tapas a la misma altura, la esquina parpadeaba.
                inst.transform.localPosition = alongZ ? new Vector3(0f, Nivel1V2Builder.SideWallLift, off) : new Vector3(off, 0f, 0f);
                inst.transform.localRotation = alongZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                inst.transform.localScale = new Vector3(step / 3f, 1f, 1f);
            }
        }

        private static GameObject TreeVariant(KitPlaceholder kit, GameObject baseTree)
        {
            Vector3 p = kit.transform.position;
            int v = Mathf.Abs(Mathf.RoundToInt(p.x * 7f + p.z * 13f)) % 3;
            return v == 0 ? baseTree : AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsPath}/Arbol_{(v == 1 ? "B" : "C")}.prefab") ?? baseTree;
        }

        /// <summary>Los suelos y el río los puso el prompt 01: se revisa que usen los materiales del pack.</summary>
        private static void CheckFloors()
        {
            string[] wanted = { "Mat_Pasto", "Mat_Tierra", "Mat_Tierra_Calle", "Mat_Empedrado", "Mat_Empedrado_Plaza", "Mat_Agua" };
            var root = GameObject.Find("Nivel1_v2");
            if (root == null) return;
            foreach (string group in new[] { "Generado/Terreno", "Generado/Suelos" })
            {
                Transform g = root.transform.Find(group);
                if (g == null) continue;
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial != null && !wanted.Contains(r.sharedMaterial.name))
                        Debug.LogWarning($"[{Tag}] Suelo '{r.name}' usa '{r.sharedMaterial.name}' (se esperaba un material del pack).", r);
            }
        }

        // ================================================================== 6. Revisión
        [MenuItem("The Last Beat/Kit/6. Revisar medidas")]
        public static void Review()
        {
            Load();
            var sb = new StringBuilder();
            sb.AppendLine("# Informe del kit del Nivel 1 (Kit > 6. Revisar medidas)");
            sb.AppendLine();
            sb.AppendLine("Tolerancia ±5 cm. Cuerpo = muros; cumbrera = punto más alto del tejado.");
            sb.AppendLine();
            sb.AppendLine("| Prefab | Medida | JSON | Prefab | |");
            sb.AppendLine("|---|---|---|---|---|");
            int ok = 0, bad = 0;
            void Row(string prefab, string what, float expected, float actual)
            {
                bool pass = Mathf.Abs(expected - actual) <= 0.05f;
                if (pass) ok++; else bad++;
                sb.AppendLine($"| {prefab} | {what} | {expected:0.00} | {actual:0.00} | {(pass ? "✅" : "❌")} |");
            }

            var houses = Houses().Select(h => (h, S(h, "prefab"))).ToList();
            houses.Add((Houses().First(h => S(h, "slug") == "casa_pequena"), "Casa_Danada_Pequena"));
            foreach (var (h, name) in houses)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{CasasPath}/{name}.prefab");
                if (go == null) { bad++; sb.AppendLine($"| {name} | prefab | existe | falta | ❌ |"); continue; }
                Bounds body = go.transform.Find("Cuerpo").GetComponent<MeshRenderer>().GetComponent<MeshFilter>().sharedMesh.bounds;
                Bounds roof = go.transform.Find("Tejado").GetComponent<MeshFilter>().sharedMesh.bounds;
                var planta = Obj(h, "planta");
                Row(name, "ancho W", F(planta, "W"), body.size.x);
                Row(name, "fondo D", F(planta, "D"), body.size.z);
                Row(name, "alto del muro", F(Obj(h, "muro"), "alto"), body.max.y);
                Row(name, "cumbrera", F(Obj(h, "muro"), "alto") + F(Obj(h, "tejado"), "alto"), roof.max.y);
            }
            foreach (var p in Props().Where(p => Has(p, "caja")))
            {
                string name = S(p, "prefab");
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsPath}/{name}.prefab");
                if (go == null) { bad++; continue; }
                Bounds b = go.transform.Find("Cuerpo").GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 caja = V3(p, "caja");
                Row(name, "caja x", caja.x, b.size.x);
                Row(name, "caja y", caja.y, b.max.y);
                Row(name, "caja z", caja.z, b.size.z);
            }

            sb.AppendLine();
            sb.AppendLine("## Materiales por prefab");
            sb.AppendLine();
            foreach (string folder in new[] { CasasPath, PropsPath })
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    int mats = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count();
                    int tris = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => f.sharedMesh.triangles.Length / 3);
                    sb.AppendLine($"- {go.name}: {mats} materiales, {tris} triángulos");
                }

            // Triángulos del nivel con el kit puesto (solo renderers encendidos).
            var scene = EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            long levelTris = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy)
                .Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null)
                .Sum(f => (long)f.sharedMesh.triangles.Length / 3);
            sb.AppendLine();
            sb.AppendLine($"## Nivel\n\nTriángulos visibles en Nivel1_v2: **{levelTris:N0}** (referencia: menos de unos 150 000).");
            sb.Insert(0, "");
            File.WriteAllText(ReportPath, sb.ToString());
            Debug.Log($"[{Tag}] Revisión: {ok} ✅, {bad} ❌; {levelTris:N0} triángulos en el nivel. Informe en {ReportPath}.");
        }

        // ================================================================== Todo
        [MenuItem("The Last Beat/Kit/Todo (1, 2, 3, 4, hornear, validar y 6)")]
        public static void All()
        {
            CreateMaterials();
            BuildHouses();
            BuildProps();
            DressLevel();
            Nivel1V2Builder.Bake();
            Nivel1V2Validator.Validate();
            Review();
        }
    }
}
