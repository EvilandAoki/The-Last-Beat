using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Pueblo apagado y pueblo vivo (tarea 49). El pueblo empieza desaturado (Volume "apagado" a peso 1) y, cuando cae
    /// el teniente y empieza el final (Nivel1Director.FinaleStarted), se cruza en unos segundos al Volume "vivo", a todo
    /// color. Reintentar recarga la escena, así que vuelve a empezar apagado sin lógica extra.
    /// Lo monta el menú The Last Beat > Nivel v2 > Volumen del pueblo (apagado y vivo).
    /// </summary>
    public class PuebloColor : MonoBehaviour
    {
        [SerializeField] private Volume apagado;
        [SerializeField] private Volume vivo;
        [Tooltip("Vacío = se busca en la escena.")]
        [SerializeField] private Nivel1Director director;
        [Tooltip("Duración de la transición al pueblo vivo (s).")]
        [SerializeField, Range(3f, 5f)] private float duracion = 4f;

        private Coroutine transicion;

        /// <summary>0 = apagado, 1 = vivo.</summary>
        public float Mezcla { get; private set; }

        private void Awake()
        {
            if (director == null) director = FindAnyObjectByType<Nivel1Director>();
            Aplicar(0f);
        }

        private void OnEnable()
        {
            if (director != null) director.FinaleStarted += EmpezarFinal;
        }

        private void OnDisable()
        {
            if (director != null) director.FinaleStarted -= EmpezarFinal;
        }

        /// <summary>Pasa al pueblo vivo con la transición suave (lo llama FinaleStarted; público para probarlo).</summary>
        public void EmpezarFinal()
        {
            if (transicion != null) StopCoroutine(transicion);
            transicion = StartCoroutine(Cruzar());
        }

        private IEnumerator Cruzar()
        {
            float inicio = Mezcla;
            for (float t = 0f; t < duracion; t += Time.deltaTime)
            {
                Aplicar(Mathf.Lerp(inicio, 1f, Mathf.SmoothStep(0f, 1f, t / duracion)));
                yield return null;
            }
            Aplicar(1f);
            transicion = null;
        }

        public void Aplicar(float mezcla)
        {
            Mezcla = Mathf.Clamp01(mezcla);
            if (apagado != null) apagado.weight = 1f - Mezcla;
            if (vivo != null) vivo.weight = Mezcla;
        }
    }
}
