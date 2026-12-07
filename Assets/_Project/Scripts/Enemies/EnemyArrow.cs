using System.Collections.Generic;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Enemies
{
    /// <summary>
    /// Flecha del demonio arquero (tarea 55). Fire() la lanza en línea recta: daña al primer héroe que toca y se detiene en
    /// las paredes y en el Muro de roca de Gromm (capa Ground). Drop() la deja caer en vertical, solo para verse (Lluvia de flechas).
    /// Salen de un pool: no reservan memoria en combate. Efectos de la línea C si existen en la biblioteca: ArrowTrail
    /// (estela) y ArrowImpact (impacto). El modelo es provisional: un asta con punta y plumas.
    /// </summary>
    public class EnemyArrow : MonoBehaviour
    {
        private static readonly Stack<EnemyArrow> pool = new Stack<EnemyArrow>();
        private static readonly RaycastHit[] hits = new RaycastHit[8];
        private static Material shaftMaterial, tipMaterial, featherMaterial;
        private static int heroesMask = -1, obstacleMask = -1;
        private static int live;

        private Vector3 direction, dropFrom, dropTo;
        private float speed, travelled, maxDistance, radius, damage, dropTime, timer;
        private GameObject source;
        private Team team;
        private SfxCue impact;
        private bool dropping, active, showModel = true;
        private PooledEffect trail;
        private MeshRenderer[] parts;

        /// <summary>Flechas en vuelo ahora (para pruebas).</summary>
        public static int ActiveCount => live;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            shaftMaterial = tipMaterial = featherMaterial = null;
            heroesMask = obstacleMask = -1;
            live = 0;
        }

        /// <summary>Crea de antemano hasta count flechas apagadas.</summary>
        public static void Prewarm(int count)
        {
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                EnemyArrow arrow = Create();
                arrow.gameObject.SetActive(false);
                pool.Push(arrow);
            }
        }

        /// <summary>Lanza una flecha que daña al primer héroe en su camino (radius es el grosor del disparo).</summary>
        /// <param name="showModel">Falso si otro componente dibuja la flecha (la del modelo de Kevin): esta solo daña, sin malla ni estela.</param>
        public static EnemyArrow Fire(Vector3 origin, Vector3 direction, float speed, float maxDistance, float radius, float damage,
                                      GameObject source, Team team, SfxCue impact, bool showModel = true)
        {
            EnemyArrow arrow = Take();
            arrow.showModel = showModel;
            direction.y = 0f;
            arrow.direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            arrow.speed = Mathf.Max(1f, speed);
            arrow.maxDistance = maxDistance;
            arrow.radius = Mathf.Max(0.05f, radius);
            arrow.damage = damage;
            arrow.source = source;
            arrow.team = team;
            arrow.impact = impact;
            arrow.dropping = false;
            arrow.travelled = 0f;
            arrow.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(arrow.direction));
            arrow.Activate();
            return arrow;
        }

        /// <summary>Flecha que cae en vertical de from a to en seconds, sin daño (el daño de la Lluvia lo hace el arquero).</summary>
        public static void Drop(Vector3 from, Vector3 to, float seconds)
        {
            EnemyArrow arrow = Take();
            arrow.showModel = true;
            arrow.dropping = true;
            arrow.dropFrom = from;
            arrow.dropTo = to;
            arrow.dropTime = Mathf.Max(0.05f, seconds);
            arrow.timer = 0f;
            arrow.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            arrow.Activate();
        }

        private static EnemyArrow Take()
        {
            EnsureMasks();
            return PoolUtil.PopLive(pool) ?? Create();
        }

        private static void EnsureMasks()
        {
            if (heroesMask >= 0) return;
            heroesMask = GameLayers.HeroesMask;
            obstacleMask = GameLayers.ObstacleMask;
        }

        /// <summary>
        /// Dónde acabaría un disparo recto lanzado ahora: el primer héroe enemigo del bando contrario, la pared o el Muro de roca que
        /// encuentre, o el final del alcance. Sirve para que una flecha que solo dibuja otro componente termine donde terminaría esta.
        /// </summary>
        public static Vector3 Preview(Vector3 origin, Vector3 direction, float maxDistance, float radius, Team team)
        {
            EnsureMasks();
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            int best = FindHit(origin, direction, maxDistance, Mathf.Max(0.05f, radius), team, out IDamageable _);
            if (best < 0) return origin + direction * maxDistance;
            return hits[best].distance > 0f ? hits[best].point : origin;
        }

        private void Activate()
        {
            active = true;
            live++;
            gameObject.SetActive(true);
            if (parts != null)
                foreach (MeshRenderer part in parts) part.enabled = showModel;
            if (!dropping && showModel) trail = Vfx.Follow(VfxKind.ArrowTrail, transform, Vector3.zero);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dropping)
            {
                timer += dt;
                transform.position = Vector3.Lerp(dropFrom, dropTo, Mathf.Clamp01(timer / dropTime));
                if (timer >= dropTime) Despawn();
                return;
            }

            float step = Mathf.Min(speed * dt, maxDistance - travelled);
            if (step <= 0f)
            {
                Despawn();
                return;
            }

            if (TryHit(step)) return;
            transform.position += direction * step;
            travelled += step;
            if (travelled >= maxDistance - 0.001f) Despawn();
        }

        // Lo primero que toca en este tramo: un héroe (lo daña) o una pared o el Muro de roca (se clava). Devuelve true si chocó.
        private bool TryHit(float step)
        {
            int best = FindHit(transform.position, direction, step, radius, team, out IDamageable bestHero);
            if (best < 0) return false;
            // Un choque desde dentro (distancia 0) no trae punto: se usa la posición de la flecha.
            Vector3 point = hits[best].distance > 0f ? hits[best].point : transform.position;
            if (bestHero != null)
                bestHero.TakeDamage(DamageInfo.Create(damage, source, team, point, direction, 0.5f));
            Vfx.Play(VfxKind.ArrowImpact, point);
            if (impact != null && !impact.IsEmpty) SfxPlayer.Play(impact);
            Despawn();
            return true;
        }

        // El primer choque de un tramo: un héroe del otro bando o una pared / el Muro de roca. Devuelve su índice en hits (-1 si no hay).
        private static int FindHit(Vector3 origin, Vector3 direction, float distance, float radius, Team team, out IDamageable bestHero)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance, heroesMask | obstacleMask,
                QueryTriggerInteraction.Ignore);
            int best = -1;
            bestHero = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= bestDistance) continue;
                IDamageable hero = null;
                if (((1 << hit.collider.gameObject.layer) & heroesMask) != 0)
                {
                    hero = hit.collider.GetComponentInParent<IDamageable>();
                    if (hero == null || hero.IsDead || hero.Team == team) continue;
                }

                best = i;
                bestHero = hero;
                bestDistance = hit.distance;
            }

            return best;
        }

        private void Despawn()
        {
            if (!active) return;
            active = false;
            live = Mathf.Max(0, live - 1);
            Vfx.Stop(ref trail);
            source = null;
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDisable()
        {
            // Si la escena la apaga desde fuera (recarga del nivel), que no quede contada como en vuelo.
            if (!active) return;
            active = false;
            live = Mathf.Max(0, live - 1);
        }

        // ---------------------------------------------------------------- Modelo provisional

        private static EnemyArrow Create()
        {
            var go = new GameObject("Flecha");
            go.layer = GameLayers.Projectile >= 0 ? GameLayers.Projectile : 0;
            if (shaftMaterial == null)
            {
                shaftMaterial = MakeMaterial(new Color(0.36f, 0.22f, 0.12f));
                tipMaterial = MakeMaterial(new Color(0.7f, 0.7f, 0.72f));
                featherMaterial = MakeMaterial(new Color(0.85f, 0.2f, 0.15f));
            }

            Part(go.transform, "Asta", new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.07f, 1f), shaftMaterial);
            Part(go.transform, "Punta", new Vector3(0f, 0f, 0.55f), new Vector3(0.12f, 0.12f, 0.16f), tipMaterial);
            Part(go.transform, "Plumas", new Vector3(0f, 0f, -0.42f), new Vector3(0.2f, 0.03f, 0.2f), featherMaterial);
            var arrow = go.AddComponent<EnemyArrow>();
            arrow.parts = go.GetComponentsInChildren<MeshRenderer>(true);
            return arrow;
        }

        private static void Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.layer = parent.gameObject.layer;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
