using System;
using UnityEngine;

namespace TheLastBeat.Companions
{
    /// <summary>
    /// Lo que el director del nivel necesita del compañero que se rescata (el demonio tanque): unirse al grupo, caminar a un punto en
    /// el final, colocarse a la fuerza y avisar si cae. Lo cumplen TankPlaceholder (el provisional) y GrommCompanion (el definitivo),
    /// así que el director funciona con cualquiera de los dos.
    /// </summary>
    public interface IRescuedCompanion
    {
        bool IsJoined { get; }
        bool HasArrived { get; }
        void Join(Transform leader);
        void MoveTo(Vector3 point);
        void Warp(Vector3 point);

        /// <summary>Cayó después de unirse al grupo (el nivel sigue, sin derrota).</summary>
        event Action Fell;
    }
}
