using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// La Cortina de fuego de Brasa (tarea 54): una línea de fuego que dura unos segundos. No bloquea el paso: ralentiza y quema a
    /// los enemigos que la cruzan (y la quemadura sigue unos segundos después de salir). Se reutiliza (pool). Efecto de la línea C:
    /// VfxKind.FireCurtain; el provisional es una franja plana.
    /// </summary>
    public class FlameCurtain : MonoBehaviour
    {
        private static readonly Stack<FlameCurtain> pool = new Stack<FlameCurtain>();
        private static readonly List<FlameCurtain> active = new List<FlameCurtain>();
        private static readonly Collider[] hits = new Collider[48];
        private static Mesh cube;

        private FlameCurtainAbilityData data;
        private GameObject source;
        private Vector3 halfExtents;
        private float timer, tickTimer;
        private float damageMultiplier = 1f;
        private float length;
        private Transform visual;
        private MeshRenderer visualRenderer;

        /// <summary>Las cortinas encendidas ahora (la IA no pone otra encima de una que ya arde).</summary>
        public static IReadOnlyList<FlameCurtain> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            active.Clear();
            cube = null;
        }

        public static FlameCurtain Ignite(Vector3 center, Vector3 facing, float length, FlameCurtainAbilityData data, GameObject source, float damageMultiplier, bool showVisual = true)
        {
            FlameCurtain c = PoolUtil.PopLive(pool) ?? Create();
            c.Setup(center, facing, length, data, source, damageMultiplier, showVisual);
            active.Add(c);
            return c;
        }

        /// <summary>Crea de antemano hasta count cortinas (apagadas).</summary>
        public static void Prewarm(int count)
        {
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                FlameCurtain c = Create();
                c.gameObject.SetActive(false);
                pool.Push(c);
            }
        }

        private static FlameCurtain Create()
        {
            var go = new GameObject("CortinaDeFuego");
            var c = go.AddComponent<FlameCurtain>();
            var v = new GameObject("Modelo");
            v.transform.SetParent(go.transform, false);
            if (cube == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
            }

            v.AddComponent<MeshFilter>().sharedMesh = cube;
            c.visualRenderer = v.AddComponent<MeshRenderer>();
            c.visualRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.visual = v.transform;
            return c;
        }

        private void Setup(Vector3 center, Vector3 facing, float len, FlameCurtainAbilityData d, GameObject src, float multiplier, bool showVisual)
        {
            data = d;
            source = src;
            length = len;
            damageMultiplier = multiplier;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            // El largo va en X local, perpendicular a "facing" (de los aliados hacia los enemigos).
            transform.SetPositionAndRotation(center, Quaternion.LookRotation(facing.normalized));
            halfExtents = new Vector3(len * 0.5f, 1f, d.width * 0.5f);
            visual.localScale = new Vector3(len, 0.08f, d.width);
            visual.localPosition = new Vector3(0f, 0.06f, 0f);
            if (d.material != null) visualRenderer.sharedMaterial = d.material;
            visualRenderer.enabled = showVisual; // con el modelo de Kevin el muro de llamas lo dibuja BrasaFireCurtainVfx
            timer = 0f;
            tickTimer = 0f;
            gameObject.SetActive(true);
            if (showVisual) Vfx.Play(VfxKind.FireCurtain, center, Mathf.Max(len, 1f));
        }

        private void Update()
        {
            timer += Time.deltaTime;
            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0f)
            {
                tickTimer = data.tickInterval;
                Burn();
            }

            if (timer >= data.duration) Release();
        }

        private void Burn()
        {
            int count = Physics.OverlapBoxNonAlloc(transform.position + Vector3.up, halfExtents, hits, transform.rotation,
                GameLayers.EnemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health enemy = hits[i].GetComponentInParent<Health>();
                if (enemy == null || enemy.IsDead) continue;
                StatusEffects effects = enemy.GetComponent<StatusEffects>();
                if (effects == null) continue;
                effects.Slow(data.slowFraction, data.slowSeconds);
                effects.Burn(data.burnDps * damageMultiplier, data.burnSeconds, source, Team.Heroes);
            }
        }

        private void Release()
        {
            active.Remove(this);
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDisable() => active.Remove(this);
    }
}
