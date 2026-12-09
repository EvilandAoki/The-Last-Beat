using System;
using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// La bola de la Bola de fuego de Brasa (tarea 54): vuela en arco hasta el punto marcado y explota en área. Se reutiliza
    /// (pool). Efectos de la línea C: VfxKind.FireballFlight (sigue a la bola) y FireballExplosion.
    /// </summary>
    public class FireballProjectile : MonoBehaviour
    {
        private static readonly Stack<FireballProjectile> pool = new Stack<FireballProjectile>();
        private static readonly Collider[] hits = new Collider[48];
        private static Mesh sphere;

        private Vector3 start, target;
        private float duration, timer, arc, radius, damage;
        private bool interrupts;
        private GameObject source;
        private GroundMark mark;
        private PooledEffect flight;
        private MeshRenderer meshRenderer;

        /// <summary>Estalla una bola de fuego, en su punto de impacto (para el sonido, tarea 65).</summary>
        public static event Action<Vector3> AnyExploded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            sphere = null;
            AnyExploded = null;
        }

        public static FireballProjectile Throw(Vector3 from, Vector3 to, GameObject source, float damage, float radius, float speed,
                                               float arcHeight, bool interrupts, Material material, GroundMark mark, bool showVisual = true)
        {
            FireballProjectile p = PoolUtil.PopLive(pool) ?? Create();
            p.Launch(from, to, source, damage, radius, speed, arcHeight, interrupts, material, mark, showVisual);
            return p;
        }

        /// <summary>Crea de antemano hasta count bolas de fuego (apagadas).</summary>
        public static void Prewarm(int count)
        {
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                FireballProjectile p = Create();
                p.gameObject.SetActive(false);
                pool.Push(p);
            }
        }

        private static FireballProjectile Create()
        {
            var go = new GameObject("BolaDeFuego") { layer = GameLayers.Projectile };
            var p = go.AddComponent<FireballProjectile>();
            var visual = new GameObject("Modelo") { layer = GameLayers.Projectile };
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * 0.7f;
            if (sphere == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
            }

            visual.AddComponent<MeshFilter>().sharedMesh = sphere;
            p.meshRenderer = visual.AddComponent<MeshRenderer>();
            p.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        private void Launch(Vector3 from, Vector3 to, GameObject src, float dmg, float rad, float speed, float arcHeight, bool interrupt,
                            Material material, GroundMark groundMark, bool showVisual)
        {
            start = from;
            target = to;
            source = src;
            damage = dmg;
            radius = rad;
            arc = arcHeight;
            interrupts = interrupt;
            mark = groundMark;
            float distance = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(to.x, 0f, to.z));
            duration = Mathf.Max(0.1f, distance / Mathf.Max(1f, speed));
            timer = 0f;
            transform.position = from;
            if (meshRenderer != null && material != null) meshRenderer.sharedMaterial = material;
            if (meshRenderer != null) meshRenderer.enabled = showVisual; // con el modelo de Kevin la bola y su explosión las dibuja BrasaFireballVfx
            gameObject.SetActive(true);
            if (showVisual) flight = Vfx.Follow(VfxKind.FireballFlight, transform, Vector3.zero, 1f);
        }

        private void Update()
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            Vector3 position = Vector3.Lerp(start, target, t);
            position.y += arc * 4f * t * (1f - t);
            transform.position = position;
            if (t >= 1f) Explode();
        }

        private void Explode()
        {
            AnyExploded?.Invoke(target);
            if (meshRenderer == null || meshRenderer.enabled) Vfx.Play(VfxKind.FireballExplosion, target + Vector3.up * 0.05f, radius);
            int count = Physics.OverlapSphereNonAlloc(target, radius, hits, GameLayers.EnemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health enemy = hits[i].GetComponentInParent<Health>();
                if (enemy == null || enemy.IsDead) continue;
                Vector3 direction = enemy.transform.position - target;
                direction.y = 0f;
                enemy.TakeDamage(DamageInfo.Create(damage, source, Team.Heroes, enemy.transform.position + Vector3.up, direction, 3f,
                    interrupts, true));
            }

            Release();
        }

        private void Release()
        {
            if (mark != null) mark.Hide();
            mark = null;
            if (flight != null) flight.transform.SetParent(null, true);
            Vfx.Stop(ref flight);
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDisable() => Vfx.Stop(ref flight);
    }
}
