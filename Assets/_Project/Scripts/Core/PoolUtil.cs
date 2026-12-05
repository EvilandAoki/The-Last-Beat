using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.Core
{
    /// <summary>
    /// Ayudas para los pools estáticos de objetos del juego (proyectiles, marcas, muros, avisos): los pools son estáticos y sobreviven a
    /// una recarga de escena, pero sus objetos no, así que al sacar uno hay que saltarse los que ya se destruyeron.
    /// </summary>
    public static class PoolUtil
    {
        /// <summary>Saca del pool el primer objeto que siga vivo, o null si no queda ninguno (entonces se crea uno nuevo).</summary>
        public static T PopLive<T>(Stack<T> pool) where T : Object
        {
            while (pool.Count > 0)
            {
                T item = pool.Pop();
                if (item != null) return item;
            }

            return null;
        }

        /// <summary>Cuántos objetos vivos hay en el pool (los destruidos por una recarga de escena no cuentan).</summary>
        public static int LiveCount<T>(Stack<T> pool) where T : Object
        {
            int n = 0;
            foreach (T item in pool) if (item != null) n++;
            return n;
        }
    }
}
