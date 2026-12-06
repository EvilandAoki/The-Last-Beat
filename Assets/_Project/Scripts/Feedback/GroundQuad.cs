using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Lo que repiten los efectos de Varkas con sus quads tumbados en el suelo (avisos, ondas, grietas): encenderlos,
    /// colocarlos, darles tamaño, orientarlos y teñirlos sin crear materiales nuevos.
    /// </summary>
    internal static class GroundQuad
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock block;

        /// <summary>Enciende el quad, lo deja en ese punto con ese tamaño (conserva su giro) y le pone color.</summary>
        public static void Place(Renderer quad, Vector3 position, float size, Color color, float alpha)
        {
            if (quad == null) return;
            if (!quad.gameObject.activeSelf) quad.gameObject.SetActive(true);
            Transform target = quad.transform;
            target.position = position;
            target.localScale = new Vector3(size, size, 1f);
            Tint(quad, color, alpha);
        }

        /// <summary>Como Place, y además lo tumba con la parte de arriba de su textura mirando hacia forward.</summary>
        public static void Place(Renderer quad, Vector3 position, Vector3 forward, float size, Color color, float alpha)
        {
            if (quad == null) return;
            quad.transform.rotation = Quaternion.LookRotation(Flat(forward), Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            Place(quad, position, size, color, alpha);
        }

        public static void Tint(Renderer target, Color color, float alpha)
        {
            if (target == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            color.a *= alpha;
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            target.SetPropertyBlock(block);
        }

        public static void Hide(Renderer quad)
        {
            if (quad != null && quad.gameObject.activeSelf) quad.gameObject.SetActive(false);
        }

        /// <summary>La dirección sin su parte vertical. Si no queda nada, hacia delante del mundo.</summary>
        public static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        }

        /// <summary>El punto, a la altura del suelo en el que pisa el dueño.</summary>
        public static Vector3 OnGround(Vector3 point, Transform owner)
        {
            return new Vector3(point.x, owner.position.y, point.z);
        }
    }
}
