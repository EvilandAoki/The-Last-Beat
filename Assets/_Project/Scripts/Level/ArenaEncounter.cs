using System;
using System.Collections;
using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Enemies;
using UnityEngine;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Una arena del Nivel 1 v2: una lista de WaveSpawner (cada uno con su pool, su WaveData y sus spawns, con AutoStart
    /// apagado) que se lanzan uno detrás de otro, o a la vez con Parallel. Begin cierra las barricadas de la arena;
    /// al caer todos los spawners abre las que corresponden.
    /// Las puertas internas abren una barricada justo antes de que empiece el spawner de su misma posición (los brutos).
    /// Hold (tarea 124): un spawner sale detrás de su puerta interna, que no se abre, y la arena se da por superada sin esperarlo
    /// (los aldeanos del granero trancan la puerta de los brutos); Release abre esa puerta. Solo en arenas sin Parallel.
    /// </summary>
    public class ArenaEncounter : MonoBehaviour
    {
        [Tooltip("Spawners de la arena, en el orden en que se lanzan.")]
        [SerializeField] private List<WaveSpawner> spawners = new List<WaveSpawner>();
        [Tooltip("Lanzarlos todos a la vez y terminar cuando hayan caído todos (el teniente y sus adds).")]
        [SerializeField] private bool parallel;
        [Tooltip("Se cierran al empezar la arena.")]
        [SerializeField] private Barricade[] closeOnStart = new Barricade[0];
        [Tooltip("Se abren al terminar la arena. Vacío = no se vuelven a abrir.")]
        [SerializeField] private Barricade[] openOnClear = new Barricade[0];
        [Tooltip("Una por spawner (mismo orden). Se abre antes de lanzar ese spawner. Puede haber huecos vacíos.")]
        [SerializeField] private Barricade[] innerGates = new Barricade[0];

        [Header("Reunir al grupo antes de cerrar")]
        [Tooltip("Los compañeros y la bardo tienen que estar a menos de esto del caballero para que la barricada se cierre.")]
        [SerializeField, Min(2f)] private float gatherRadius = 8f;
        [Tooltip("Lo máximo que espera a que lleguen corriendo; los que sigan fuera se llevan junto al caballero.")]
        [SerializeField, Min(0f)] private float gatherTimeout = 3.5f;

        private bool started;
        private readonly HashSet<int> held = new HashSet<int>();

        public bool IsStarted => started;
        public bool IsCleared { get; private set; }
        public WaveSpawner ActiveSpawner { get; private set; }
        public IReadOnlyList<WaveSpawner> Spawners => spawners;

        public event Action Started;
        public event Action Cleared;
        public event Action<WaveSpawner> SpawnerChanged;
        /// <summary>Se abrió una puerta interna (índice del spawner que va a salir).</summary>
        public event Action<int> InnerGateOpened;

        /// <summary>
        /// El spawner index sale detrás de su puerta interna, que se queda cerrada, y la arena termina sin esperarlo. Hay que pedirlo
        /// antes de que le toque salir. No hace nada en una arena Parallel.
        /// </summary>
        public void Hold(int index)
        {
            if (parallel || index < 0 || index >= spawners.Count) return;
            held.Add(index);
        }

        /// <summary>Abre la puerta interna del spawner trancado (InnerGateOpened avisa como siempre).</summary>
        public void Release(int index)
        {
            if (held.Remove(index)) OpenInnerGate(index);
        }

        public bool IsHeld(int index) => held.Contains(index);

        public void Begin()
        {
            if (started) return;
            started = true;
            Started?.Invoke();
            StartCoroutine(GatherCloseAndRun());
        }

        /// <summary>
        /// Antes de cerrar la barricada se reúne al grupo: si el caballero entró rodeando o corriendo, los compañeros y la bardo lo
        /// alcanzan a toda velocidad y la puerta se cierra cuando están dentro (o a los gatherTimeout segundos, llevando junto a él
        /// a quien no llegó). Cierra y lanza las oleadas sin esperar nada si ya estaban todos cerca.
        /// </summary>
        private IEnumerator GatherCloseAndRun()
        {
            Health knight = HeroTargets.Knight;
            if (knight != null && closeOnStart.Length > 0)
            {
                var all = CompanionBrain.All;
                for (int i = 0; i < all.Count; i++) if (all[i] != null && !all[i].IsDown) all[i].Regroup(gatherTimeout + 1f);

                float until = Time.time + gatherTimeout;
                while (Time.time < until && !EveryoneNear(knight.transform.position)) yield return null;

                for (int i = 0; i < all.Count; i++)
                {
                    CompanionBrain brain = all[i];
                    if (brain == null || brain.IsDown || brain.Paused) continue;
                    if (!brain.IsNear(knight.transform.position, gatherRadius)) brain.TeleportToLeader();
                }
            }

            foreach (Barricade b in closeOnStart) if (b != null) b.Close();
            yield return Run();
        }

        private bool EveryoneNear(Vector3 point)
        {
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (brain == null || brain.IsDown || brain.Paused) continue;
                if (!brain.IsNear(point, gatherRadius)) return false;
            }

            return true;
        }

        /// <summary>Da la arena por superada sin jugarla (saltos de depuración): deja las barricadas como si se hubiera jugado.</summary>
        public void MarkCleared()
        {
            if (IsCleared) return;
            started = true;
            IsCleared = true;
            foreach (Barricade b in closeOnStart) if (b != null) b.SetInstant(true);
            foreach (Barricade b in innerGates) if (b != null) b.SetInstant(false);
            foreach (Barricade b in openOnClear) if (b != null) b.SetInstant(false);
        }

        private IEnumerator Run()
        {
            if (spawners.Count == 0)
            {
                Finish();
                yield break;
            }

            if (parallel)
            {
                SetActive(spawners[0]);
                for (int i = 0; i < spawners.Count; i++)
                {
                    OpenInnerGate(i);
                    if (spawners[i] != null) spawners[i].StartWaves();
                }

                foreach (WaveSpawner s in spawners)
                    while (s != null && !s.IsFinished) yield return null;
            }
            else
            {
                for (int i = 0; i < spawners.Count; i++)
                {
                    WaveSpawner s = spawners[i];
                    if (s == null) continue;
                    bool isHeld = held.Contains(i);
                    if (!isHeld) OpenInnerGate(i);
                    SetActive(s);
                    s.StartWaves();
                    if (isHeld) continue; // sale detrás de su puerta cerrada: la arena no lo espera
                    while (!s.IsFinished) yield return null;
                }
            }

            Finish();
        }

        private void OpenInnerGate(int index)
        {
            if (innerGates == null || index >= innerGates.Length || innerGates[index] == null) return;
            innerGates[index].Open();
            InnerGateOpened?.Invoke(index);
        }

        private void SetActive(WaveSpawner spawner)
        {
            ActiveSpawner = spawner;
            SpawnerChanged?.Invoke(spawner);
        }

        private void Finish()
        {
            IsCleared = true;
            foreach (Barricade b in openOnClear) if (b != null) b.Open();
            Cleared?.Invoke();
        }
    }
}
