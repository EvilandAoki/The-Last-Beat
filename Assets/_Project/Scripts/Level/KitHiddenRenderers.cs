using UnityEngine;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Lo pone el menú The Last Beat > Kit > 4 en cada pieza provisional que vistió con el kit: recuerda qué renderers
    /// y colliders del placeholder apagó, para que "Kit > 5. Quitar el kit del nivel" los devuelva exactamente como
    /// estaban. No tiene lógica de juego.
    /// </summary>
    public class KitHiddenRenderers : MonoBehaviour
    {
        public Renderer[] renderers;
    }
}
