using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Una arena del Nivel 1 v2: una lista de WaveSpawner (cada uno con su pool, su WaveData y sus spawns, con AutoStart
    /// apagado) que se lanzan uno detrás de otro, o a la vez con Parallel. Begin cierra las barricadas de la arena;
    /// al caer todos los spawners abre las que corresponden.
    /// Las puertas internas abren una barricada justo antes de que empiece el spawner de su misma posición (los brutos).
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

        private bool started;

        public bool IsStarted => started;
        public bool IsCleared { get; private set; }
        public WaveSpawner ActiveSpawner { get; private set; }
        public IReadOnlyList<WaveSpawner> Spawners => spawners;

        public event Action Started;
        public event Action Cleared;
        public event Action<WaveSpawner> SpawnerChanged;
        /// <summary>Se abrió una puerta interna (índice del spawner que va a salir).</summary>
        public event Action<int> InnerGateOpened;

        public void Begin()
        {
            if (started) return;
            started = true;
            foreach (Barricade b in closeOnStart) if (b != null) b.Close();
            Started?.Invoke();
            StartCoroutine(Run());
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
                    OpenInnerGate(i);
                    SetActive(s);
                    s.StartWaves();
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
