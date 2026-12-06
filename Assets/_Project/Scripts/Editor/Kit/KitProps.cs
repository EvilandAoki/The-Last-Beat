using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static TheLastBeat.EditorTools.Kit.KitJson;

namespace TheLastBeat.EditorTools.Kit
{
    /// <summary>Props del kit (kit_props.json): un prefab por prop en Prefabs/Environment/Props, pivote en el centro de la base.</summary>
    public static partial class KitBuilder
    {
        [MenuItem("The Last Beat/Kit/3. Generar prefabs de props")]
        public static void BuildProps()
        {
            Load();
            MatCache.Clear();
            var made = new List<string>();
            foreach (var p in Props())
            {
                string slug = S(p, "slug"), name = S(p, "prefab");
                switch (slug)
                {
                    case "muralla_torre": made.Add(Tower(p, name)); break;
                    case "muralla_puerta": made.Add(Gate(p, name)); break;
                    case "muralla_modulo": made.Add(WallModule(p, name)); break;
                    case "puente": made.Add(Bridge(p, name)); break;
                    case "rio": made.Add(River(p, name)); break;
                    case "tarima": made.Add(Stage(p, name)); break;
                    case "fuente": made.Add(Fountain(p, name)); break;
                    case "pozo": made.Add(Well(p, name)); break;
                    case "puesto_mercado": made.Add(Stall(p, name)); break;
                    case "puesto_volcado": made.Add(OverturnedStall(p, name)); break;
                    case "barricada": made.Add(Barricade(p, name)); break;
                    case "escombros": made.Add(RubblePile(p, name)); break;
                    case "arbol": made.AddRange(Trees(p, name)); break;
                    case "seto": made.Add(Simple(p, name, M(S(p, "material")))); break;
                    case "valla": made.Add(Fence(p, name)); break;
                    case "estandarte_rey": made.Add(Standard(p, name)); break;
                    case "antorcha": made.Add(Torch(p, name)); break;
                    default: Debug.LogWarning($"[{Tag}] Prop '{slug}' sin generador."); break;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Props: {made.Count} prefabs en {PropsPath} ({string.Join(", ", made)}).");
        }

        /// <summary>
        /// Regenera solo el prefab del puesto del mercado, sin rehacer el resto del kit (lo usa Nivel v2 > Arreglos del mapa).
        /// </summary>
        public static bool RebuildStall()
        {
            Load();
            MatCache.Clear();
            foreach (var p in Props())
            {
                if (S(p, "slug") != "puesto_mercado") continue;
                string made = Stall(p, S(p, "prefab"));
                AssetDatabase.SaveAssets();
                Debug.Log($"[{Tag}] {made}: prefab regenerado con los postes metidos en el mostrador.");
                return true;
            }

            Debug.LogWarning($"[{Tag}] {PropsJson} no trae el prop 'puesto_mercado'.");
            return false;
        }

        private static string Save(string name, Parts parts, int layer, System.Action<GameObject> extra = null) =>
            SavePrefab(PropsPath, name, parts, layer, extra).name;

        /// <summary>Almenas sobre el borde superior: una fila de cubos de 'tam' cada 'paso' metros.</summary>
        private static void Merlons(KitGeo g, Material m, Dictionary<string, object> almenas, float length, float top, float z, bool alongX = true)
        {
            Vector3 tam = V3(almenas, "tam");
            float paso = F(almenas, "paso");
            int n = Mathf.Max(1, Mathf.FloorToInt((length - tam.x) / paso) + 1);
            float start = -(n - 1) * paso / 2f;
            for (int k = 0; k < n; k++)
            {
                float a = start + k * paso;
                Vector3 c = alongX ? new Vector3(a, top + tam.y / 2f, z) : new Vector3(z, top + tam.y / 2f, a);
                g.Box(m, c, tam);
            }
        }

        private static string Tower(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            Vector3 caja = V3(p, "caja");
            Material stone = M(S(p, "material"));
            parts["Cuerpo"].BoxMinMax(stone, new Vector3(-caja.x / 2f, 0f, -caja.z / 2f), new Vector3(caja.x / 2f, caja.y, caja.z / 2f));
            var almenas = Obj(p, "almenas");
            float edge = caja.z / 2f - V3(almenas, "tam").z / 2f;
            Merlons(parts["Almenas"], stone, almenas, caja.x, caja.y, edge);
            Merlons(parts["Almenas"], stone, almenas, caja.x, caja.y, -edge);
            Merlons(parts["Almenas"], stone, almenas, caja.z - 2f * V3(almenas, "tam").z, caja.y, edge, false);
            Merlons(parts["Almenas"], stone, almenas, caja.z - 2f * V3(almenas, "tam").z, caja.y, -edge, false);
            // Estandarte en la cara que mira fuera del pueblo (-Z: la puerta está al sur), con la tela del prop estandarte_rey.
            var tela = Obj(Props().First(x => S(x, "slug") == "estandarte_rey"), "tela");
            float len = F(tela, "de_y") - F(tela, "a_y");
            float top = caja.y - 0.6f;
            Banner(parts["Estandarte"], new Vector3(0f, 0f, -caja.z / 2f - 0.02f), Vector3.left, Vector3.back, F(tela, "ancho"), top, top - len,
                F(tela, "punta_abajo"), F(Obj(tela, "franja_superior"), "alto"), true, false);
            return Save(name, parts, GroundLayer, root => AddBox(root.transform.Find("Cuerpo").gameObject, new Vector3(0f, caja.y / 2f, 0f), caja));
        }

        private static string Gate(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            float libre = F(p, "paso_libre");
            var dintel = Obj(p, "dintel");
            Vector2 y = V2(dintel, "y");
            float fondo = F(dintel, "fondo");
            parts["Cuerpo"].BoxMinMax(M(S(dintel, "material")), new Vector3(-libre / 2f, y.x, -fondo / 2f), new Vector3(libre / 2f, y.y, fondo / 2f));
            var hojas = Obj(p, "hojas");
            Vector3 tam = V3(hojas, "tam");
            Material wood = M(S(hojas, "material"));
            // Abiertas hacia dentro del pueblo (+Z): cada hoja pegada al lado de su bisagra, a lo largo de +Z.
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (libre / 2f - tam.z / 2f);
                parts["Hojas"].BoxMinMax(wood, new Vector3(x - tam.z / 2f, 0f, fondo / 2f), new Vector3(x + tam.z / 2f, tam.y, fondo / 2f + tam.x));
            }
            return Save(name, parts, GroundLayer);
        }

        private static string WallModule(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            Vector3 caja = V3(p, "caja");
            Material stone = M(S(p, "material"));
            parts["Cuerpo"].BoxMinMax(stone, new Vector3(-caja.x / 2f, 0f, -caja.z / 2f), new Vector3(caja.x / 2f, caja.y, caja.z / 2f));
            Merlons(parts["Almenas"], stone, Obj(p, "almenas"), caja.x, caja.y, 0f); // Interpretación: una fila centrada
            return Save(name, parts, GroundLayer, root => AddBox(root.transform.Find("Cuerpo").gameObject, new Vector3(0f, caja.y / 2f, 0f), caja));
        }

        private static string Bridge(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var tablero = Obj(p, "tablero");
            Vector3 tam = V3(tablero, "tam");
            float top = F(tablero, "y_arriba");
            Material wood = M(S(tablero, "material"));
            parts["Tablero"].BoxMinMax(wood, new Vector3(-tam.x / 2f, top - tam.y, -tam.z / 2f), new Vector3(tam.x / 2f, top, tam.z / 2f));
            // Rampas de 0,6 m en cada extremo, de y 0 a y_arriba.
            const float ramp = 0.6f;
            foreach (float s in new[] { 1f, -1f })
            {
                float z0 = s * tam.z / 2f, z1 = s * (tam.z / 2f + ramp);
                Vector3 a = new Vector3(-tam.x / 2f, top, z0), b = new Vector3(tam.x / 2f, top, z0);
                Vector3 c = new Vector3(tam.x / 2f, 0f, z1), d = new Vector3(-tam.x / 2f, 0f, z1);
                if (s > 0) parts["Tablero"].Quad(wood, d, c, b, a);
                else parts["Tablero"].Quad(wood, a, b, c, d);
                parts["Tablero"].Tri(wood, s > 0 ? b : a, s > 0 ? c : d, s > 0 ? new Vector3(tam.x / 2f, 0f, z0) : new Vector3(-tam.x / 2f, 0f, z0));
                parts["Tablero"].Tri(wood, s > 0 ? new Vector3(-tam.x / 2f, 0f, z0) : new Vector3(tam.x / 2f, 0f, z0), s > 0 ? d : c, s > 0 ? a : b);
            }
            var bar = Obj(p, "barandas");
            Vector3 poste = V3(bar, "poste");
            int n = (int)F(bar, "postes_por_lado");
            Material viga = M(S(bar, "material"));
            float rail = F(bar, "pasamanos_y");
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (tam.x / 2f - poste.x / 2f);
                for (int k = 0; k < n; k++)
                {
                    float z = Mathf.Lerp(-tam.z / 2f + poste.z / 2f, tam.z / 2f - poste.z / 2f, k / (float)(n - 1));
                    parts["Barandas"].Box(viga, new Vector3(x, top + poste.y / 2f, z), poste);
                }
                parts["Barandas"].BoxMinMax(viga, new Vector3(x - 0.06f, rail - 0.06f, -tam.z / 2f), new Vector3(x + 0.06f, rail + 0.06f, tam.z / 2f));
            }
            return Save(name, parts, GroundLayer);
        }

        /// <summary>Interpretación: el JSON da el ancho (4 m) pero no el largo del tramo; se hace de 10 m a lo largo de X.</summary>
        private static string River(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var lamina = Obj(p, "lamina");
            float ancho = F(lamina, "ancho"), y = F(lamina, "y");
            const float largo = 10f, orilla = 0.3f;
            parts["Agua"].Quad(M(S(lamina, "material")), new Vector3(-largo / 2f, y, ancho / 2f), new Vector3(largo / 2f, y, ancho / 2f),
                new Vector3(largo / 2f, y, -ancho / 2f), new Vector3(-largo / 2f, y, -ancho / 2f));
            foreach (float s in new[] { 1f, -1f })
                parts["Orillas"].BoxMinMax(M("muro_piedra"), new Vector3(-largo / 2f, y - 0.2f, s > 0 ? ancho / 2f : -ancho / 2f - orilla),
                    new Vector3(largo / 2f, 0f, s > 0 ? ancho / 2f + orilla : -ancho / 2f));
            return Save(name, parts, 0);
        }

        private static string Stage(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var plataforma = Obj(p, "plataforma");
            Vector3 tam = V3(plataforma, "tam");
            Material wood = M(S(plataforma, "material"));
            parts["Plataforma"].BoxMinMax(wood, new Vector3(-tam.x / 2f, 0f, -tam.z / 2f), new Vector3(tam.x / 2f, tam.y, tam.z / 2f));
            float z = tam.z / 2f;
            foreach (var step in List(p, "escalones").Cast<Dictionary<string, object>>())
            {
                Vector3 s = V3(step, "tam");
                parts["Plataforma"].BoxMinMax(wood, new Vector3(-s.x / 2f, 0f, z), new Vector3(s.x / 2f, s.y, z + s.z));
                z += s.z;
            }
            var marco = Obj(p, "marco_trasero");
            float grosor = F(marco, "grosor"), alto = F(marco, "alto"), trav = F(marco, "travesano_y");
            Material viga = M(S(marco, "material"));
            List<object> xs = List(marco, "x");
            float zb = -tam.z / 2f + grosor / 2f;
            foreach (object x in xs)
                parts["Marco"].Box(viga, new Vector3((float)(double)x, alto / 2f, zb), new Vector3(grosor, alto, grosor));
            float xl = At(xs, 0), xr = At(xs, 1);
            parts["Marco"].BoxMinMax(viga, new Vector3(xl, trav - grosor / 2f, zb - grosor / 2f), new Vector3(xr, trav + grosor / 2f, zb + grosor / 2f));

            // Banderines en catenaria bajo el travesaño, con los 4 colores de los héroes, visibles por las dos caras.
            var ban = Obj(p, "banderines");
            int count = (int)F(ban, "cantidad");
            Vector2 tri = V2(ban, "tam_triangulo");
            const float sag = 0.35f;
            var colors = List(ban, "colores").Cast<string>().ToList();
            float yLine = trav - grosor / 2f - 0.05f;
            for (int k = 0; k < count; k++)
            {
                float t0 = (k + 0.1f) / count, t1 = (k + 0.9f) / count, tm = (k + 0.5f) / count;
                float Y(float t) => yLine - sag * 4f * t * (1f - t);
                Vector3 a = new Vector3(Mathf.Lerp(xl, xr, t0), Y(t0), zb), b = new Vector3(Mathf.Lerp(xl, xr, t1), Y(t1), zb);
                Vector3 c = new Vector3(Mathf.Lerp(xl, xr, tm), Y(tm) - tri.y, zb);
                Material m = M(colors[k % colors.Count]);
                parts["Banderines"].Tri(m, b, a, c);
                parts["Banderines"].Tri(m, a, b, c);
            }

            var farol = Obj(p, "faroles");
            return Save(name, parts, 0, root =>
            {
                var punto = new GameObject("PuntoBardo");
                punto.transform.SetParent(root.transform, false);
                var hijos = Obj(p, "hijos_obligatorios");
                punto.transform.localPosition = V3(hijos, "PuntoBardo");
                if (Has(hijos, "MarcaBardo"))
                {
                    // "anillo morado de 1 m en el piso": disco morado de 1 m de diámetro sobre la tarima.
                    var g = new KitGeo();
                    g.Cylinder(M("heroe_morado"), Vector3.zero, 0.5f, 0.02f, 16);
                    var marca = new GameObject("MarcaBardo");
                    marca.transform.SetParent(punto.transform, false);
                    marca.AddComponent<MeshFilter>().sharedMesh = SaveMesh(g.ToMesh($"{name}_MarcaBardo"), $"{MeshPath}/{name}_MarcaBardo.asset");
                    marca.AddComponent<MeshRenderer>().sharedMaterials = g.Materials.ToArray();
                }
                Color warm = Hex("#FFB060");
                int idx = 0;
                foreach (object x in xs)
                {
                    var lamp = new KitGeo();
                    Vector3 top = new Vector3((float)(double)x, alto, zb);
                    lamp.BoxMinMax(M("viga"), top + new Vector3(-0.12f, 0f, -0.12f), top + new Vector3(0.12f, 0.05f, 0.12f));
                    lamp.Box(M("llama"), top + Vector3.up * 0.2f, new Vector3(0.16f, 0.25f, 0.16f));
                    lamp.Pyramid(M("viga"), top + Vector3.up * 0.33f, 0.28f, 0.18f);
                    var go = new GameObject($"Farol_{++idx}");
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(lamp.ToMesh($"{name}_Farol_{idx}"), $"{MeshPath}/{name}_Farol_{idx}.asset");
                    go.AddComponent<MeshRenderer>().sharedMaterials = lamp.Materials.ToArray();
                    AddPointLight(go.transform, top + Vector3.up * 0.2f, warm, 6f); // "point light cálida, baked, rango 6"
                }
            });
        }

        private static void AddPointLight(Transform parent, Vector3 localPos, Color color, float range)
        {
            var go = new GameObject("Luz");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos - parent.localPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 2f;
            light.lightmapBakeType = LightmapBakeType.Baked;
            light.shadows = LightShadows.None;
        }

        private static string Fountain(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var pileta = Obj(p, "pileta");
            Material stone = M(S(pileta, "material"));
            var agua = Obj(p, "agua");
            // Pileta hueca: el agua (radio del agua, a su altura) queda dentro del borde de piedra.
            parts["Pileta"].Tube(stone, Vector3.zero, F(pileta, "radio"), F(agua, "radio"), F(pileta, "alto"), 20);
            parts["Agua"].Cylinder(M(S(agua, "material")), new Vector3(0f, F(agua, "y") - 0.01f, 0f), F(agua, "radio"), 0.03f, 16);
            var col = Obj(p, "columna");
            Vector2 cy = V2(col, "y");
            parts["Pileta"].Cylinder(stone, new Vector3(0f, cy.x, 0f), F(col, "radio"), cy.y - cy.x, 12);
            var taza = Obj(p, "taza");
            Vector2 ty = V2(taza, "y");
            parts["Pileta"].Cylinder(stone, new Vector3(0f, ty.x, 0f), F(taza, "radio"), ty.y - ty.x, 14);
            return Save(name, parts, GroundLayer, root =>
            {
                var col2 = root.transform.Find("Pileta").gameObject.AddComponent<MeshCollider>();
                col2.convex = true;
            });
        }

        private static string Well(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var brocal = Obj(p, "brocal");
            float alto = F(brocal, "alto");
            parts["Brocal"].Cylinder(M(S(brocal, "material")), Vector3.zero, F(brocal, "radio"), alto, 14);
            parts["Brocal"].Cylinder(M("hueco"), new Vector3(0f, alto - 0.005f, 0f), F(brocal, "interior"), 0.01f, 14);
            var postes = Obj(p, "postes");
            Material viga = M(S(postes, "material"));
            List<object> xs = List(postes, "x");
            float ph = F(postes, "alto");
            foreach (object x in xs) parts["Estructura"].Box(viga, new Vector3((float)(double)x, ph / 2f, 0f), new Vector3(0.15f, ph, 0.15f));
            float trav = F(p, "travesano_y");
            parts["Estructura"].BoxMinMax(viga, new Vector3(At(xs, 0), trav - 0.06f, -0.06f), new Vector3(At(xs, 1), trav + 0.06f, 0.06f));
            var techo = Obj(p, "techito");
            float largo = F(techo, "largo"), vuelo = F(techo, "vuelo_z"), cumbre = F(techo, "cumbrera_y"), alero = F(techo, "alero_y");
            Material tejas = M(S(techo, "material"));
            Slope(parts["Techito"], tejas, largo / 2f, vuelo, alero, cumbre, 0.08f, 1);
            Slope(parts["Techito"], tejas, largo / 2f, vuelo, alero, cumbre, 0.08f, -1);
            var balde = Obj(p, "balde");
            Vector3 tam = V3(balde, "tam");
            float hasta = F(balde, "hasta"), cuelga = F(balde, "cuelga_de");
            parts["Estructura"].BoxMinMax(viga, new Vector3(-0.015f, hasta + tam.y, -0.015f), new Vector3(0.015f, cuelga, 0.015f));
            parts["Estructura"].Box(M("madera_tablones"), new Vector3(0f, hasta + tam.y / 2f, 0f), tam);
            return Save(name, parts, GroundLayer);
        }

        private static string Stall(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var mostrador = Obj(p, "mostrador");
            Vector3 tam = V3(mostrador, "tam");
            parts["Mostrador"].BoxMinMax(M(S(mostrador, "material")), new Vector3(-tam.x / 2f, 0f, -tam.z / 2f), new Vector3(tam.x / 2f, tam.y, tam.z / 2f));
            // Toldo a franjas: de y_atras (en -Z) a y_frente (en +Z), con vuelo [atrás, delante]; caras arriba y abajo.
            var toldo = Obj(p, "toldo");
            int franjas = (int)F(toldo, "franjas");
            var colores = List(toldo, "colores").Cast<string>().ToList();
            Vector2 vuelo = V2(toldo, "vuelo");
            float yb = F(toldo, "y_atras"), yf = F(toldo, "y_frente");
            float zb = -tam.z / 2f - vuelo.x, zf = tam.z / 2f + vuelo.y, w = tam.x / franjas;
            // Interpretación: "hasta_y" (2,4 m) no cuadra con el toldo inclinado (2,6 atrás, 2,1 delante): los postes de
            // delante lo atravesaban y los de atrás no llegaban. Cada poste sube hasta el toldo que tiene encima.
            var postes = Obj(p, "postes");
            Material viga = M(S(postes, "material"));
            // Los postes (0,1 m) van 12 mm metidos en el mostrador: a ras de él, sus caras y las del mostrador (otro material)
            // quedaban en el mismo plano y el puesto parpadeaba.
            const float eje = 0.05f + 0.012f; // del borde del mostrador al eje del poste
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    float z = sz * (tam.z / 2f - eje);
                    float alto = Mathf.Lerp(yb, yf, (z + 0.05f - zb) / (zf - zb)) - 0.01f; // el lado más bajo del poste
                    parts["Postes"].Box(viga, new Vector3(sx * (tam.x / 2f - eje), alto / 2f, z), new Vector3(0.1f, alto, 0.1f));
                }
            for (int k = 0; k < franjas; k++)
            {
                float x0 = -tam.x / 2f + w * k, x1 = x0 + w;
                Material m = M(colores[k % colores.Count]);
                Vector3 a = new Vector3(x0, yf, zf), b = new Vector3(x1, yf, zf), c = new Vector3(x1, yb, zb), d = new Vector3(x0, yb, zb);
                parts["Toldo"].Quad(m, a, b, c, d);
                parts["Toldo"].Quad(m, d, c, b, a);
            }
            // "3 esferas de 0,3 m (naranja, verde, rojo)": oro, follaje y rojo_rey son los materiales del JSON más cercanos.
            string[] fruta = { "oro", "follaje", "rojo_rey" };
            for (int k = 0; k < 3; k++)
                parts["Fruta"].Sphere(M(fruta[k]), new Vector3(-0.6f + 0.6f * k, tam.y + 0.15f, 0.1f), Vector3.one * 0.15f);
            return Save(name, parts, 0);
        }

        private static string OverturnedStall(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var mesa = Obj(p, "mesa_de_lado");
            Vector3 tam = V3(mesa, "tam");
            Material wood = M(S(mesa, "material"));
            parts["Mesa"].BoxMinMax(wood, new Vector3(-tam.x / 2f, 0f, -tam.z / 2f), new Vector3(tam.x / 2f, tam.y, tam.z / 2f));
            int patas = (int)F(p, "patas_al_aire");
            for (int k = 0; k < patas; k++)
            {
                float x = Mathf.Lerp(-tam.x / 2f + 0.15f, tam.x / 2f - 0.15f, patas == 1 ? 0.5f : k / (float)(patas - 1));
                parts["Mesa"].BoxMinMax(M("viga"), new Vector3(x - 0.05f, tam.y - 0.25f, -tam.z / 2f - 0.8f), new Vector3(x + 0.05f, tam.y - 0.15f, -tam.z / 2f));
            }
            var tela = Obj(p, "tela_en_suelo");
            Vector2 tt = V2(tela, "tam");
            // Un poco sobre los adoquines y sin sombra: una lámina tan fina pegada al suelo se ensuciaba de sombra (borde dentado).
            parts["Tela"].BoxMinMax(M(S(tela, "material")), new Vector3(-tt.x / 2f, 0.015f, tam.z / 2f + 0.1f), new Vector3(tt.x / 2f, 0.04f, tam.z / 2f + 0.1f + tt.y));
            var rng = new System.Random(77);
            string[] fruta = { "oro", "follaje", "rojo_rey" };
            for (int k = 0; k < (int)F(p, "fruta_regada"); k++)
                parts["Fruta"].Sphere(M(fruta[k % 3]), new Vector3((float)rng.NextDouble() * tt.x - tt.x / 2f, 0.17f, tam.z / 2f + 0.3f + (float)rng.NextDouble() * tt.y), Vector3.one * 0.15f);
            return Save(name, parts, 0, root =>
            {
                Transform cloth = root.transform.Find("Tela");
                if (cloth != null) cloth.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            });
        }

        private static string Barricade(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            float largo = F(p, "largo");
            var tronco = Obj(p, "tronco");
            float ty = F(tronco, "y"), tr = F(tronco, "radio");
            Material viga = M(S(tronco, "material"));
            parts["Tronco"].Log(viga, new Vector3(-largo / 2f, ty, 0f), new Vector3(largo / 2f, ty, 0f), tr, 10);
            var cruces = Obj(p, "cruces");
            var estaca = Obj(cruces, "estaca");
            float el = F(estaca, "largo"), er = F(estaca, "radio");
            int n = (int)F(cruces, "cantidad");
            float paso = F(cruces, "paso");
            const float tip = 0.25f; // "cono claro de 0,25 m"
            for (int k = 0; k < n; k++)
            {
                float x = -(n - 1) * paso / 2f + k * paso;
                foreach (float s in new[] { 1f, -1f })
                {
                    // Cruz en X vista de lado: estacas a 45° en el plano YZ, cruzando el tronco.
                    Vector3 dir = new Vector3(0f, 0.7071f, 0.7071f * s);
                    Vector3 a = new Vector3(x, ty, 0f) - dir * (el / 2f), b = new Vector3(x, ty, 0f) + dir * (el / 2f);
                    parts["Estacas"].Log(viga, a, b, er, 8);
                    parts["Puntas"].Cylinder(M("tela_crema"), Matrix4x4.TRS(b, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one), er, 0f, tip, 8);
                }
            }
            return Save(name, parts, 0);
        }

        private static string RubblePile(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            Vector2 area = V2(p, "area");
            float altoMax = F(p, "alto_max");
            var piedras = Obj(p, "piedras");
            Vector2 tam = V2(piedras, "tam");
            var mats = List(piedras, "materiales").Cast<string>().Select(M).ToArray();
            var rng = new System.Random(17);
            float R() => (float)rng.NextDouble();
            for (int k = 0; k < (int)F(piedras, "cantidad"); k++)
            {
                float s = Mathf.Lerp(tam.x, tam.y, R());
                float x = (R() - 0.5f) * area.x, z = (R() - 0.5f) * area.y;
                float mound = 1f - Mathf.Clamp01(new Vector2(x / (area.x / 2f), z / (area.y / 2f)).magnitude);
                float y = Mathf.Min(altoMax - s / 2f, s * 0.35f + mound * (altoMax - s) * R());
                parts["Piedras"].Box(mats[k % mats.Length], Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(R() * 50f, R() * 360f, R() * 50f), Vector3.one),
                    new Vector3(s, s * 0.7f, s * 0.85f));
            }
            for (int k = 0; k < (int)F(p, "vigas"); k++)
            {
                var a = new Vector3((R() - 0.5f) * area.x * 0.8f, 0.1f, (R() - 0.5f) * area.y * 0.8f);
                var b = a + Quaternion.Euler(0f, R() * 360f, 0f) * new Vector3(2f, 0.4f, 0f);
                parts["Vigas"].Beam(M("viga"), a, b, 0.18f, 0.18f);
            }
            var barril = Obj(p, "barril");
            parts["Barril"].Cylinder(M(S(barril, "material")), new Vector3(area.x * 0.3f, 0f, -area.y * 0.2f), F(barril, "radio"), F(barril, "alto"), 12);
            return Save(name, parts, 0);
        }

        /// <summary>Árbol en 3 variantes (Arbol, Arbol_B, Arbol_C) con escala 0,8–1,1 y copas distintas; sin collider.</summary>
        private static IEnumerable<string> Trees(Dictionary<string, object> p, string name)
        {
            var tronco = Obj(p, "tronco");
            var copa = Obj(p, "copa");
            Vector2 radios = V2(copa, "radio");
            float cy = F(copa, "centro_y");
            int esferas = (int)F(copa, "esferas");
            float[] scales = { 1f, 0.85f, 1.1f };
            string[] names = { name, $"{name}_B", $"{name}_C" };
            for (int v = 0; v < 3; v++)
            {
                var rng = new System.Random(300 + v);
                float R() => (float)rng.NextDouble();
                float s = scales[v];
                var parts = new Parts();
                parts["Tronco"].Cylinder(M(S(tronco, "material")), Vector3.zero, F(tronco, "radio") * s, F(tronco, "alto") * s + 0.4f, 8);
                for (int k = 0; k < esferas; k++)
                {
                    float r = Mathf.Lerp(radios.x, radios.y, k == 0 ? 1f : R()) * s;
                    Vector3 off = k == 0 ? Vector3.zero : Quaternion.Euler(0f, R() * 360f, 0f) * new Vector3(r * 0.7f, (R() - 0.3f) * r * 0.6f, 0f);
                    parts["Copa"].Sphere(M(S(copa, "material")), new Vector3(0f, cy * s, 0f) + off, new Vector3(r, r * 0.85f, r), 9, 6);
                }
                yield return Save(names[v], parts, 0);
            }
        }

        private static string Simple(Dictionary<string, object> p, string name, Material m)
        {
            var parts = new Parts();
            Vector3 caja = V3(p, "caja");
            parts["Cuerpo"].BoxMinMax(m, new Vector3(-caja.x / 2f, 0f, -caja.z / 2f), new Vector3(caja.x / 2f, caja.y, caja.z / 2f));
            return Save(name, parts, 0);
        }

        private static string Fence(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            float largo = F(p, "largo");
            var postes = Obj(p, "postes");
            int n = (int)F(postes, "cantidad");
            float alto = F(postes, "alto"), g = F(postes, "grosor");
            Material viga = M(S(p, "material"));
            for (int k = 0; k < n; k++)
                parts["Valla"].Box(viga, new Vector3(Mathf.Lerp(-largo / 2f + g / 2f, largo / 2f - g / 2f, k / (float)(n - 1)), alto / 2f, 0f), new Vector3(g, alto, g));
            foreach (object y in List(p, "travesanos_y"))
                parts["Valla"].BoxMinMax(viga, new Vector3(-largo / 2f, (float)(double)y - 0.05f, -0.04f), new Vector3(largo / 2f, (float)(double)y + 0.05f, 0.04f));
            return Save(name, parts, 0);
        }

        private static string Standard(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            var poste = Obj(p, "poste");
            float alto = F(poste, "alto");
            Material viga = M(S(poste, "material"));
            parts["Poste"].Box(viga, new Vector3(0f, alto / 2f, 0f), new Vector3(0.12f, alto, 0.12f));
            var tela = Obj(p, "tela");
            float top = F(tela, "de_y"), bottom = F(tela, "a_y"), ancho = F(tela, "ancho");
            parts["Poste"].BoxMinMax(viga, new Vector3(-ancho / 2f - 0.05f, top, 0.03f), new Vector3(ancho / 2f + 0.05f, top + 0.08f, 0.11f));
            Banner(parts["Tela"], new Vector3(0f, 0f, 0.07f), Vector3.right, Vector3.forward, ancho, top, bottom,
                F(tela, "punta_abajo"), F(Obj(tela, "franja_superior"), "alto"), S(tela, "corona") != null, true);
            return Save(name, parts, 0);
        }

        private static string Torch(Dictionary<string, object> p, string name)
        {
            var parts = new Parts();
            float alto = F(Obj(p, "poste"), "alto");
            Material viga = M(S(Obj(p, "poste"), "material"));
            parts["Poste"].Box(viga, new Vector3(0f, alto / 2f, 0f), new Vector3(0.12f, alto, 0.12f));
            parts["Poste"].Cylinder(viga, Matrix4x4.Translate(new Vector3(0f, alto, 0f)), 0.08f, 0.14f, 0.15f, 8);
            var llama = Obj(p, "llama");
            float ly = F(llama, "y");
            parts["Llama"].Cylinder(M(S(llama, "material")), Matrix4x4.Translate(new Vector3(0f, alto + 0.1f, 0f)), 0.1f, 0f, (ly - alto) * 2f, 8);
            return Save(name, parts, 0, root =>
            {
                AddPointLight(root.transform, new Vector3(0f, ly, 0f), Hex("#FFB060"), 6f); // "#FFB060, rango 6, baked"
                AddFlame(root.transform, new Vector3(0f, ly, 0f));
            });
        }

        /// <summary>Llama de partículas pequeña con el material aditivo de los VFX del juego.</summary>
        private static void AddFlame(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Llama_FX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.45f;
            main.startSpeed = 0.5f;
            main.startSize = 0.22f;
            main.maxParticles = 20;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.45f, 0.1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 18f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.04f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/VFX/Materials/VFX_Aditivo.mat");
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }
    }
}
