using UnityEngine;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Marca una pieza provisional del Nivel 1 v2 y dice qué modelo del kit la va a reemplazar. <c>modelo</c> es el
    /// "slug" de docs/arte/kits/kit_casas.json o kit_props.json. El prompt 02 (modelado del kit) cambia solo la parte
    /// visual por el prefab modelado y deja la lógica (barricadas, triggers, puntos) donde está.
    /// </summary>
    public class KitPlaceholder : MonoBehaviour
    {
        [Tooltip("Slug del modelo en kit_casas.json o kit_props.json.")]
        public string modelo;
        [Tooltip("Variante dañada (la casa pequeña dañada usa el modelo casa_pequena con este campo en true).")]
        public bool danada;
    }
}
