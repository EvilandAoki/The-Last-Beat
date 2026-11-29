using TheLastBeat.Companions;
using TheLastBeat.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Saltos de prueba del Nivel 1 v2 (solo en el editor y en development builds): F1 = inicio (A), F2 = mercado (B),
    /// F3 = patio (D), F4 = rescate del tanque (F1) y F5 = teniente (F2, con el tanque ya unido). Las arenas anteriores
    /// quedan superadas. Sirve para probar rápido hacia adelante; para repetir un tramo, recarga la escena.
    /// </summary>
    public class Nivel1DebugJump : MonoBehaviour
    {
        [SerializeField] private Nivel1Director director;
        [SerializeField] private PlayerController knight;
        [SerializeField] private BardCompanion bard;
        [Tooltip("Dónde aparece el caballero en cada salto: A, B, D, F1 y F2 (dentro de cada trigger para que arranque la arena).")]
        [SerializeField] private Vector3[] points =
        {
            new Vector3(-1f, 0f, -78f), new Vector3(0f, 0f, -42f), new Vector3(0f, 0f, -4f),
            new Vector3(0f, 0f, 31f), new Vector3(0f, 0f, 40f),
        };

        private static readonly Key[] Keys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5 };

        private void Awake()
        {
            if (director == null) director = FindFirstObjectByType<Nivel1Director>();
            if (knight == null) knight = FindFirstObjectByType<PlayerController>();
            if (bard == null) bard = FindFirstObjectByType<BardCompanion>();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            for (int i = 0; i < Keys.Length && i < points.Length; i++)
                if (keyboard[Keys[i]].wasPressedThisFrame) Jump(i);
        }
#endif

        public void Jump(int step)
        {
            if (director == null || knight == null) return;
            director.DebugPrepare(step);

            Vector3 target = points[step];
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 6f, NavMesh.AllAreas)) target = hit.position;

            var controller = knight.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            knight.transform.position = target;
            if (controller != null) controller.enabled = true;

            if (bard != null && !bard.IsDead) bard.Revive(target + new Vector3(1.5f, 0f, -1.5f));
            if (director.Tank != null && director.Tank.IsJoined) director.Tank.Warp(target + new Vector3(-3f, 0f, -2f));
            if (step == 4) director.DebugStartLieutenant();
            Debug.Log($"[Nivel1DebugJump] Salto {step + 1}: {target}");
        }
    }
}
