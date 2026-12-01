using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.Dialogue
{
    /// <summary>
    /// Todos los diálogos del juego y sus personajes (tareas 40 y 59). No se edita a mano: lo genera el menú
    /// The Last Beat > Diálogos > Importar docs/DIALOGOS.md, que es donde se escriben las escenas.
    /// Vive en Resources para que DialogueRunner lo encuentre sin referencias.
    /// </summary>
    [CreateAssetMenu(menuName = "The Last Beat/Diálogos/Biblioteca", fileName = "DialogueLibrary")]
    public class DialogueLibrary : ScriptableObject
    {
        public const string ResourceName = "DialogueLibrary";

        [Serializable]
        public class Speaker
        {
            public string name;
            [Tooltip("Imagen del personaje (Art/UI/Personajes). Vacío = se muestra la inicial.")]
            public Texture2D portrait;
            [Tooltip("Recorte de la imagen que se ve en el retrato (cabeza y hombros), en coordenadas 0..1.")]
            public Rect portraitUv = new Rect(0f, 0f, 1f, 1f);
        }

        [Serializable]
        public class Line
        {
            public string speaker;
            [TextArea(1, 4)] public string text;
        }

        [Serializable]
        public class Scene
        {
            public string id;
            public string title;
            public List<Line> lines = new List<Line>();
        }

        public List<Speaker> speakers = new List<Speaker>();
        public List<Scene> scenes = new List<Scene>();

        public Scene Find(string id) => scenes.Find(s => s.id == id);
        public Speaker FindSpeaker(string name) => speakers.Find(s => s.name == name);

        private static DialogueLibrary cached;

        public static DialogueLibrary Load()
        {
            if (cached == null) cached = Resources.Load<DialogueLibrary>(ResourceName);
            return cached;
        }
    }
}
