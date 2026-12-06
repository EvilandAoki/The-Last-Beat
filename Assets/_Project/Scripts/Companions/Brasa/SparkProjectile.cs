using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Proyectil de la Chispa de Brasa (tarea 54). Se reutiliza (pool): no se crean objetos en combate. Vuela recto y se detiene
    /// contra el primer enemigo o contra un obstáculo (capa Ground: paredes y Muro de roca). El efecto visual es
    /// VfxKind.SparkTrail y SparkImpact (línea C); el modelo provisional es una esfera.
    /// </summary>
    public class SparkProjectile : MonoBehaviour
    {
        private static readonly Stack<SparkProjectile> pool = new Stack<SparkProjectile>();
        private static Mesh sphere;

        private GameObject source;
        private Vector3 direction;
        private float speed, range, radius, damage, traveled;
        private bool interrupts;
        private PooledEffect trail;
        private int mask;
        private MeshRenderer meshRenderer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            sphere = null;
        }

        public static SparkProjectile Fire(Vector3 origin, Vector3 direction, GameObject source, float damage, float range, float speed,
                                           float radius, bool interrupts, Material material, bool showVisual = true)
        {
            SparkProjectile p = PoolUtil.PopLive(pool) ?? Create();
            p.Launch(origin, direction, source, damage, range, speed, radius, interrupts, material, showVisual);
            return p;
        }

        /// <summary>Crea de antemano hasta count proyectiles (apagados) para no reservar memoria en el primer disparo del combate.</summary>
        public static void Prewarm(int count)
        {
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                SparkProjectile p = Create();
                p.gameObject.SetActive(false);
                pool.Push(p);
            }
        }

        private static SparkProjectile Create()
        {
            var go = new GameObject("Chispa") { layer = GameLayers.Projectile };
            var p = go.AddComponent<SparkProjectile>();
            var visual = new GameObject("Modelo") { layer = GameLayers.Projectile };
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * 0.3f;
            visual.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
            p.meshRenderer = visual.AddComponent<MeshRenderer>();
            p.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        private static Mesh SphereMesh()
        {
            if (sphere != null) return sphere;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return sphere;
        }

        private void Launch(Vector3 origin, Vector3 dir, GameObject src, float dmg, float rng, float spd, float rad, bool interrupt, Material material, bool showVisual)
        {
            source = src;
            direction = dir.normalized;
            damage = dmg;
            range = rng;
            speed = spd;
            radius = rad;
            interrupts = interrupt;
            traveled = 0f;
            mask = GameLayers.EnemyMask | GameLayers.ObstacleMask;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            if (meshRenderer != null && material != null) meshRenderer.sharedMaterial = material;
            if (meshRenderer != null) meshRenderer.enabled = showVisual; // con el modelo de Kevin la chispa la dibuja BrasaSparkVfx
            gameObject.SetActive(true);
            if (showVisual) trail = Vfx.Follow(VfxKind.SparkTrail, transform, Vector3.zero, 1f);
        }

        private void Update()
        {
            float step = speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, radius, direction, out RaycastHit hit, step, mask, QueryTriggerInteraction.Ignore))
            {
                Health enemy = hit.collider.GetComponentInParent<Health>();
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(DamageInfo.Create(damage, source, Team.Heroes, hit.point, direction, 1f, interrupts));
                    if (meshRenderer == null || meshRenderer.enabled) Vfx.Play(VfxKind.SparkImpact, hit.point);
                }

                Release();
                return;
            }

            transform.position += direction * step;
            traveled += step;
            if (traveled >= range) Release();
        }

        private void Release()
        {
            // La estela se suelta en el sitio y termina sola; si siguiera de hija, al apagar el proyectil nunca volvería al pool.
            if (trail != null) trail.transform.SetParent(null, true);
            Vfx.Stop(ref trail);
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDisable() => Vfx.Stop(ref trail);
    }
}
