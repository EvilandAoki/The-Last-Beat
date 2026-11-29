using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Teclas de prueba para la bardo, solo en el editor y en builds de desarrollo. En Play: 7 = Nota, 8 = Golpe de
    /// bajo, 9 = Pista de baile. Usan el ataque y las habilidades de verdad, con las mismas reglas que la IA. Para que
    /// la IA no las use por su cuenta mientras tanto, apaga Auto Cast en BardCombatAI.
    /// </summary>
    public class BardAbilityTester : MonoBehaviour
    {
        private BardBasicAttack attack;
        private BardAbilityCaster caster;

        private void Awake()
        {
            attack = GetComponent<BardBasicAttack>();
            caster = GetComponent<BardAbilityCaster>();
            if (!UnityEngine.Debug.isDebugBuild) enabled = false;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.digit7Key.wasPressedThisFrame && attack != null) attack.TryAttackNearest();
            if (keyboard.digit8Key.wasPressedThisFrame && caster != null) caster.TryUse(0);
            if (keyboard.digit9Key.wasPressedThisFrame && caster != null) caster.TryUse(1);
        }
    }
}
