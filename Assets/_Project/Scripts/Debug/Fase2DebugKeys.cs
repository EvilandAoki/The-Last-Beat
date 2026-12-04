using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Enemies;
using TheLastBeat.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Teclas de prueba de la escena Test_Fase2 (solo en el editor y en development builds). Sirve para probar a mano los
    /// efectos de estado, los compañeros nuevos y el jefe sin tener que jugar el nivel. Se muestran en pantalla.
    /// Las teclas de cada tarea se añaden aquí cuando la tarea llega.
    /// </summary>
    public class Fase2DebugKeys : MonoBehaviour
    {
        [Header("Qué aparece")]
        [SerializeField] private GameObject soldierPrefab;
        [SerializeField] private GameObject brutePrefab;
        [SerializeField] private GameObject lieutenantPrefab;
        [SerializeField, Min(1)] private int spawnCount = 5;
        [SerializeField, Min(2f)] private float spawnRadius = 10f;

        [Header("Valores de prueba")]
        [SerializeField, Min(0.1f)] private float stunSeconds = 2f;
        [SerializeField, Range(0f, 1f)] private float slowFraction = 0.5f;
        [SerializeField, Min(0.1f)] private float slowSeconds = 4f;
        [SerializeField, Min(0.1f)] private float burnDps = 8f;
        [SerializeField, Min(0.1f)] private float burnSeconds = 3f;
        [SerializeField, Min(0.1f)] private float tauntSeconds = 3f;

        private PlayerController knight;
        private BardCompanion bard;
        private readonly List<EnemySoldier> enemies = new List<EnemySoldier>(64);

        private void Awake()
        {
            knight = FindFirstObjectByType<PlayerController>();
            bard = FindFirstObjectByType<BardCompanion>();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;

            if (k[Key.F1].wasPressedThisFrame) Spawn(soldierPrefab);
            if (k[Key.F2].wasPressedThisFrame) Spawn(brutePrefab);
            if (k[Key.F3].wasPressedThisFrame) ForEachEnemy(s => s.Stun(stunSeconds));
            if (k[Key.F4].wasPressedThisFrame) ForEachEnemy(s => Status(s).Slow(slowFraction, slowSeconds));
            if (k[Key.F5].wasPressedThisFrame) ForEachEnemy(s => Status(s).Burn(burnDps, burnSeconds, knight != null ? knight.gameObject : null, Team.Heroes));
            if (k[Key.F6].wasPressedThisFrame && bard != null) ForEachEnemy(s => Status(s).Taunt(bard.Health, tauntSeconds));
            if (k[Key.F7].wasPressedThisFrame && knight != null) Status(knight).Stun(stunSeconds);
            if (k[Key.F8].wasPressedThisFrame && bard != null) Status(bard).Stun(stunSeconds);
            if (k[Key.F9].wasPressedThisFrame && bard != null) Status(bard).Burn(burnDps, burnSeconds, null, Team.Demons);
            if (k[Key.F10].wasPressedThisFrame) KillAll();
            if (k[Key.F11].wasPressedThisFrame) CastTestAbility();
            if (k[Key.F12].wasPressedThisFrame) SpawnOne(lieutenantPrefab);
        }

        private void OnGUI()
        {
            const string help =
                "F1 soldados  F2 brutos  F3 aturdir  F4 ralentizar  F5 quemar  F6 provocar hacia Lira\n" +
                "F7 aturdir al caballero  F8 aturdir a Lira  F9 quemar a Lira (no debe cortar la canción)  F10 borrar enemigos\n" +
                "F11 el Aprendiz castea el golpe de prueba sobre el enemigo más cercano (un golpe lo cancela)  F12 Varkas";
            GUI.Label(new Rect(10, Screen.height - 62, 1100, 62), help);
        }
#endif

        private void CastTestAbility()
        {
            foreach (CompanionAbilityCaster caster in FindObjectsByType<CompanionAbilityCaster>(FindObjectsSortMode.None))
            {
                if (caster.SlotCount == 0) continue;
                Vector3 aim = caster.transform.position + caster.transform.forward * 5f;
                float best = float.MaxValue;
                foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
                {
                    if (e.IsDead) continue;
                    float d = (e.transform.position - caster.transform.position).sqrMagnitude;
                    if (d < best) { best = d; aim = e.transform.position; }
                }

                caster.TryUse(0, aim);
            }
        }

        private static StatusEffects Status(Component c)
        {
            StatusEffects s = c.GetComponent<StatusEffects>();
            return s != null ? s : c.gameObject.AddComponent<StatusEffects>();
        }

        private void Spawn(GameObject prefab)
        {
            if (prefab == null || knight == null) return;
            Vector3 center = knight.transform.position;
            for (int i = 0; i < spawnCount; i++)
            {
                float angle = (i / (float)spawnCount) * Mathf.PI * 2f + Random.value;
                Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnRadius;
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 6f, NavMesh.AllAreas)) continue;
                GameObject go = Instantiate(prefab, hit.position, Quaternion.identity);
                EnemySoldier soldier = go.GetComponent<EnemySoldier>();
                if (soldier != null) soldier.ResetForSpawn(hit.position, Quaternion.identity);
            }
        }

        private void SpawnOne(GameObject prefab)
        {
            if (prefab == null || knight == null) return;
            Vector3 p = knight.transform.position + knight.transform.forward * spawnRadius;
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) return;
            GameObject go = Instantiate(prefab, hit.position, Quaternion.identity);
            EnemySoldier soldier = go.GetComponent<EnemySoldier>();
            if (soldier != null) soldier.ResetForSpawn(hit.position, Quaternion.identity);
        }

        private void ForEachEnemy(System.Action<EnemySoldier> action)
        {
            enemies.Clear();
            enemies.AddRange(FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None));
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && !enemies[i].IsDead) action(enemies[i]);
        }

        private void KillAll()
        {
            ForEachEnemy(s => s.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Neutral, s.transform.position, Vector3.zero)));
        }
    }
}
