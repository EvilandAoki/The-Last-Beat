using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>
    /// Raíz de los efectos de un personaje que no deben moverse ni apagarse con él: una flecha que ya salió sigue
    /// volando aunque el arquero muera o vuelva al pool. En el prefab es un hijo del modelo; la primera vez que el
    /// personaje aparece se suelta a la raíz de la escena, en el origen, y sus scripts colocan cada efecto en el
    /// mundo. Cuando el dueño deja de existir, se destruye con él.
    /// </summary>
    public class DetachedEffects : MonoBehaviour
    {
        [Tooltip("El personaje dueño de estos efectos. Vacío: el padre que tenga al empezar.")]
        [SerializeField] private Transform owner;

        private bool detached;

        // En Start y no en Awake: Unity no deja cambiar de padre mientras el pool está activando al personaje.
        private void Start()
        {
            if (owner == null) owner = transform.parent;
            if (owner == null) return;

            transform.SetParent(null, false);
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            detached = true;
        }

        private void LateUpdate()
        {
            if (detached && owner == null) Destroy(gameObject);
        }
    }
}
