using UnityEngine;

namespace TheLastBeat.Enemies
{
    /// <summary>
    /// El bruto, el arquero y el Teniente (Varkas) son variantes de Soldado.prefab y, en una variante, no se puede borrar el hijo heredado:
    /// el menú Fase 2 > 12 apaga «Modelo_Soldado» y añade el modelo propio como hijo «Modelo». Apagado no se dibuja, pero cada enemigo del
    /// pool sigue cargando su malla, sus huesos y su Animator (unas 6.000 triángulos y unos 60 transforms de más por enemigo).
    /// Este componente lo destruye al nacer cuando el modelo propio ya está, así la horda no paga por un cuerpo que nadie ve.
    /// </summary>
    [DisallowMultipleComponent]
    public class InheritedModelCleanup : MonoBehaviour
    {
        [SerializeField] private string inheritedName = "Modelo_Soldado";
        [SerializeField] private string ownName = "Modelo";

        // Awake y no Start: tiene que irse antes de que HitFlash, EnemySoldier o el puente de animación busquen su Animator.
        private void Awake()
        {
            Transform own = transform.Find(ownName);
            Transform inherited = transform.Find(inheritedName);
            if (own == null || inherited == null || inherited == own) return;
            if (own.GetComponentInChildren<Animator>(true) == null) return; // sin modelo propio con Animator no se toca nada

            inherited.gameObject.SetActive(false);
            Destroy(inherited.gameObject);
        }
    }
}
