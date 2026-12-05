using System;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Companions
{
    /// <summary>
    /// La bardo en el grupo (tareas 16 y 52). Desde la fase 2 se mueve con la misma base de IA que Brasa y Gromm: CompanionBrain con
    /// el rol de apoyo (Rol_Apoyo). Este componente conserva la API que usan el nivel, el HUD, la IA de combate y las habilidades
    /// (State, StateChanged, Died, AddMoveLock, AimAt, Revive, DangerRadius, IsStunned...) y se encarga de lo que es solo suyo:
    ///  - Mirar hacia donde apunta mientras lanza una habilidad (AimAt).
    ///  - Avisar de su caída: perderla es una derrota (el rol de apoyo lo marca), a diferencia de Brasa y Gromm.
    ///  - Reiniciar sus habilidades y su canción al revivir.
    ///
    /// Lo que hace el cerebro por ella: seguir al caballero a su espalda sin estorbarle ni amontonarse con Gromm y Brasa, huir de los
    /// enemigos con histéresis, buscar refugio detrás de Gromm cuando está en el grupo, recolocarse si se atasca y respetar el
    /// aturdimiento y la ralentización. El canto y la potenciación son de SongBuff, que va en el mismo objeto.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health), typeof(CompanionBrain))]
    public class BardCompanion : MonoBehaviour
    {
        public enum CompanionState { Following, Fleeing, Dead }

        [Header("Líder")]
        [Tooltip("A quién sigue. Vacío = el PlayerController de la escena.")]
        [SerializeField] private Transform leader;

        [Header("Apuntar")]
        [Tooltip("Grados por segundo a los que gira hacia su objetivo al disparar.")]
        [SerializeField, Min(0f)] private float aimTurnSpeed = 720f;

        private NavMeshAgent agent;
        private Health health;
        private CompanionBrain brain;
        private Vector3 aimPoint;
        private float aimTimer;
        private CompanionState lastState = CompanionState.Following;

        /// <summary>El cerebro que la mueve (rol de apoyo).</summary>
        public CompanionBrain Brain => brain;
        public Health Health => health;

        public CompanionState State => Map(brain.State);
        public bool IsDead => brain.IsDown;
        public bool IsMoveLocked => brain.IsMoveLocked;

        /// <summary>true mientras está aturdida (StatusEffects): no se mueve ni usa habilidades.</summary>
        public bool IsStunned => brain.IsStunned;

        /// <summary>Radio en el que considera que un enemigo es peligro y huye. La IA de combate usa el mismo.</summary>
        public float DangerRadius => brain.Role != null ? brain.Role.dangerRadius : 5f;

        /// <summary>
        /// La deja clavada en el sitio (mientras dura una habilidad): suelta la ruta y no decide a dónde ir.
        /// Cada AddMoveLock necesita su RemoveMoveLock.
        /// </summary>
        public void AddMoveLock() => brain.AddMoveLock();

        public void RemoveMoveLock() => brain.RemoveMoveLock();

        /// <summary>
        /// Gira hacia ese punto durante esos segundos, aunque esté caminando hacia otro lado (la Nota). Al acabar,
        /// el NavMeshAgent vuelve a girarla hacia donde camina.
        /// </summary>
        public void AimAt(Vector3 point, float seconds)
        {
            aimPoint = point;
            aimTimer = Mathf.Max(aimTimer, seconds);
        }

        /// <summary>Se lanza al cambiar de estado (por ejemplo para animación o interfaz).</summary>
        public event Action<CompanionState> StateChanged;

        /// <summary>Se lanza una vez cuando la bardo muere: derrota.</summary>
        public event Action Died;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            brain = GetComponent<CompanionBrain>();
            if (brain.Role == null) brain.SetRole(CompanionRole.CreateSupport()); // el prefab sin rol asignado sigue funcionando
            if (leader != null) brain.SetLeader(leader);
        }

        private void OnEnable()
        {
            brain.StateChanged += OnBrainState;
            brain.Defeated += OnDefeated;
        }

        private void OnDisable()
        {
            brain.StateChanged -= OnBrainState;
            brain.Defeated -= OnDefeated;
        }

        private void Update()
        {
            if (IsDead) return;
            UpdateAim(Time.deltaTime);
        }

        private void UpdateAim(float dt)
        {
            if (!agent.enabled) return;
            if (aimTimer <= 0f)
            {
                agent.updateRotation = true;
                return;
            }

            aimTimer -= dt;
            agent.updateRotation = false; // mientras apunta, el giro es suyo y no del NavMeshAgent
            Vector3 direction = aimPoint - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), aimTurnSpeed * dt);
        }

        private void ResetActions()
        {
            aimTimer = 0f;
            if (agent.enabled) agent.updateRotation = true;
        }

        /// <summary>
        /// Reinicio del nivel sin recargar la escena (tarea 35): la bardo vuelve a la vida en una posición,
        /// con la vida llena y cantando.
        /// </summary>
        public void Revive(Vector3 position)
        {
            agent.enabled = true;
            GetComponent<Abilities.BardAbilityCaster>()?.ResetForRestart();
            ResetActions();
            brain.Revive(position); // vida, estados, posición y a seguir al caballero
            lastState = CompanionState.Following;
            StateChanged?.Invoke(CompanionState.Following);
            GetComponent<SongBuff>()?.ResetSong();
        }

        // ---------------------------------------------------------------- Estado y muerte

        private static CompanionState Map(CompanionBrain.BrainState state)
        {
            switch (state)
            {
                case CompanionBrain.BrainState.Fleeing: return CompanionState.Fleeing;
                case CompanionBrain.BrainState.Down: return CompanionState.Dead;
                default: return CompanionState.Following;
            }
        }

        private void OnBrainState(CompanionBrain.BrainState state)
        {
            CompanionState mapped = Map(state);
            if (mapped == lastState) return; // Following y Engaging son lo mismo para quien la escucha
            lastState = mapped;
            if (mapped == CompanionState.Dead) ResetActions();
            StateChanged?.Invoke(mapped);
        }

        private void OnDefeated(CompanionBrain b)
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
            Debug.Log("[BardCompanion] La bardo cayó: derrota.", this);
            Died?.Invoke();
        }

        private void OnDrawGizmosSelected()
        {
            if (brain == null || brain.Role == null) return; // los radios los dibuja el CompanionBrain
        }
    }
}
