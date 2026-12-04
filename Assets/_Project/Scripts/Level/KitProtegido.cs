using UnityEngine;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Marca de un prefab del kit (casa o prop) que se mejoró a mano o con un modelo definitivo (tarea K5). Los generadores
    /// de The Last Beat > Kit > 2 y 3 se saltan los prefabs que la lleven en la raíz, para no volver a crearlos desde los
    /// JSON y borrar el trabajo. No tiene lógica de juego. Para volver a generar uno, quita el componente.
    /// </summary>
    [DisallowMultipleComponent]
    public class KitProtegido : MonoBehaviour
    {
    }
}
