using System.Collections.Generic;
using TheLastBeat.Core;
using TheLastBeat.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>
    /// Muro de roca de Gromm (tarea 53): un muro que sale del suelo, dura unos segundos y se derrumba. Está en la capa
    /// Ground, así que bloquea flechas, cargas y la línea de visión (todo lo que mira ObstacleMask), y lleva un
    /// NavMeshObstacle que corta el NavMesh para que los enemigos lo rodeen. Se reutilizan (pool) para no crear objetos
    /// en combate. El efecto visual es VfxKind.RockWallRise y RockWallCrumble (línea C); el modelo provisional es un cubo.
    /// </summary>
    public class RockWall : MonoBehaviour
    {
        private enum Phase { Rising, Standing, Crumbling }

        private static readonly Stack<RockWall> pool = new Stack<RockWall>();
        private static readonly List<RockWall> active = new List<RockWall>();
        private static Mesh cube;

        private BoxCollider box;
        private NavMeshObstacle obstacle;
        private Transform visual;
        private Phase phase;
        private float timer;
        private float standFor;
        private float riseTime;
        private float crumbleTime;
        private float height;
        private Vector3 groundPosition;

        /// <summary>Los muros que hay ahora (para que los ataques de los enemigos sepan si les tapa el paso).</summary>
        public static IReadOnlyList<RockWall> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            active.Clear();
            cube = null;
        }

        /// <summary>true si el segmento entre dos puntos atraviesa algún muro vivo.</summary>
        public static bool Blocks(Vector3 from, Vector3 to)
        {
            for (int i = 0; i < active.Count; i++)
            {
                RockWall wall = active[i];
                if (wall == null || wall.box == null) continue;
                Vector3 direction = to - from;
                float distance = direction.magnitude;
                if (distance < 0.01f) continue;
                if (wall.box.Raycast(new Ray(from, direction / distance), out RaycastHit hit, distance)) return true;
            }

            return false;
        }

        /// <summary>Levanta un muro en center, con length de largo perpendicular a la dirección dada.</summary>
        public static RockWall Raise(Vector3 center, Vector3 facing, float length, float wallHeight, float thickness,
                                     float duration, float rise, float crumble, Material material, bool showVisual = true)
        {
            RockWall wall = PoolUtil.PopLive(pool) ?? Create();
            wall.Setup(center, facing, length, wallHeight, thickness, duration, rise, crumble, material, showVisual);
            active.Add(wall);
            return wall;
        }

        /// <summary>Crea de antemano hasta count muros (apagados).</summary>
        public static void Prewarm(int count)
        {
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                RockWall w = Create();
                w.gameObject.SetActive(false);
                pool.Push(w);
            }
        }

        private bool drawn = true;

        private static RockWall Create()
        {
            var go = new GameObject("MuroDeRoca");
            go.layer = GameLayers.Ground;
            var wall = go.AddComponent<RockWall>();
            wall.box = go.AddComponent<BoxCollider>();
            wall.obstacle = go.AddComponent<NavMeshObstacle>();
            wall.obstacle.shape = NavMeshObstacleShape.Box;
            wall.obstacle.carving = true;
            wall.obstacle.carveOnlyStationary = false;

            var v = new GameObject("Modelo");
            v.layer = GameLayers.Ground;
            v.transform.SetParent(go.transform, false);
            v.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            v.AddComponent<MeshRenderer>();
            wall.visual = v.transform;
            return wall;
        }

        private static Mesh CubeMesh()
        {
            if (cube != null) return cube;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return cube;
        }

        private void Setup(Vector3 center, Vector3 facing, float length, float wallHeight, float thickness,
                           float duration, float rise, float crumble, Material material, bool showVisual)
        {
            drawn = showVisual;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            // Largo en X local; la cara mira hacia donde mira "facing".
            transform.SetPositionAndRotation(center, Quaternion.LookRotation(facing.normalized));
            groundPosition = center;
            height = wallHeight;
            standFor = duration;
            riseTime = Mathf.Max(0.01f, rise);
            crumbleTime = Mathf.Max(0.01f, crumble);

            box.size = new Vector3(length, wallHeight, thickness);
            box.center = new Vector3(0f, wallHeight * 0.5f, 0f);
            obstacle.size = new Vector3(length, wallHeight, thickness);
            obstacle.center = new Vector3(0f, wallHeight * 0.5f, 0f);

            visual.localScale = new Vector3(length, wallHeight, thickness);
            visual.localPosition = new Vector3(0f, wallHeight * 0.5f, 0f);
            if (material != null) visual.GetComponent<MeshRenderer>().sharedMaterial = material;
            visual.GetComponent<MeshRenderer>().enabled = showVisual; // con el modelo de Kevin las rocas las dibuja GrommRockWallVfx

            phase = Phase.Rising;
            timer = 0f;
            gameObject.SetActive(true);
            SetBelowGround(1f);
            if (showVisual) Vfx.Play(VfxKind.RockWallRise, center, Mathf.Max(length, 1f));
        }

        private void Update()
        {
            timer += Time.deltaTime;
            switch (phase)
            {
                case Phase.Rising:
                    SetBelowGround(1f - Mathf.Clamp01(timer / riseTime));
                    if (timer >= riseTime) { phase = Phase.Standing; timer = 0f; }
                    break;
                case Phase.Standing:
                    if (timer >= standFor)
                    {
                        phase = Phase.Crumbling;
                        timer = 0f;
                        box.enabled = false;           // deja de bloquear en cuanto empieza a caer
                        obstacle.carving = false;
                        if (drawn) Vfx.Play(VfxKind.RockWallCrumble, groundPosition, Mathf.Max(box.size.x, 1f));
                    }
                    break;
                default:
                    SetBelowGround(Mathf.Clamp01(timer / crumbleTime));
                    if (timer >= crumbleTime) Release();
                    break;
            }
        }

        // 1 = hundido bajo el suelo, 0 = de pie.
        private void SetBelowGround(float amount) => transform.position = groundPosition + Vector3.down * (height * amount);

        private void Release()
        {
            active.Remove(this);
            gameObject.SetActive(false);
            box.enabled = true;
            obstacle.carving = true;
            pool.Push(this);
        }

        private void OnDisable()
        {
            // Si se destruye o se apaga desde fuera (cambio de escena), no queda registrado.
            active.Remove(this);
        }
    }
}
