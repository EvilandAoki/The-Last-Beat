using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Armas provisionales de las variantes del soldado (arquero, bruto): se cuelgan de la mano del modelo humanoide para que
    /// sigan a las animaciones, y se apaga la cimitarra del soldado. El modelo definitivo de cada enemigo (#47) trae las suyas.
    /// </summary>
    internal static class EnemyProps
    {
        /// <summary>Apaga la cimitarra del soldado en la variante (va de hija de la mano derecha).</summary>
        public static void HideSoldierWeapon(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "Cimitarra") t.gameObject.SetActive(false);
        }

        /// <summary>
        /// Cuelga prop de la mano del modelo: lo pone en la palma con su eje Y en la prolongación del antebrazo (alongArm) o
        /// vertical (para el arco), y su eje Z hacia delante. Devuelve false si el modelo no es humanoide (el prop queda donde estaba).
        /// </summary>
        public static bool AttachToHand(GameObject root, Transform prop, bool right, bool alongArm, Vector3 gripOffset)
        {
            Animator animator = root.GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isHuman) return false;
            Transform hand = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform forearm = animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            if (hand == null || forearm == null) return false;

            Vector3 arm = (hand.position - forearm.position).normalized;
            Vector3 up = alongArm ? arm : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(root.transform.forward, up).normalized;
            prop.rotation = Quaternion.LookRotation(forward, up);
            prop.position = hand.position + arm * 0.06f - prop.rotation * gripOffset;
            prop.SetParent(hand, true);
            return true;
        }
    }
}
