using TheLastBeat.Core;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Marca circular en el suelo (tarea 54): la Bola de fuego la muestra mientras castea para que se pueda esquivar. Se reutiliza
    /// (pool). Es un disco plano provisional; el efecto definitivo es VfxKind.FireballMark (línea C). Sin collider.
    /// </summary>
    public class GroundMark : MonoBehaviour
    {
        private static readonly Stack<GroundMark> pool = new Stack<GroundMark>();
        private static Mesh cylinder;
        private MeshRenderer meshRenderer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            cylinder = null;
        }

        public static GroundMark Show(Vector3 point, float radius, Material material)
        {
            GroundMark mark = PoolUtil.PopLive(pool) ?? Create();
            mark.transform.position = new Vector3(point.x, point.y + 0.04f, point.z);
            mark.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            if (material != null) mark.meshRenderer.sharedMaterial = material;
            mark.gameObject.SetActive(true);
            return mark;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            pool.Push(this);
        }

        /// <summary>Crea de antemano hasta count marcas (apagadas).</summary>
        public static void Prewarm(int count)
        {
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                GroundMark m = Create();
                m.gameObject.SetActive(false);
                pool.Push(m);
            }
        }

        private static GroundMark Create()
        {
            var go = new GameObject("MarcaEnElSuelo");
            var mark = go.AddComponent<GroundMark>();
            if (cylinder == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cylinder = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
            }

            go.AddComponent<MeshFilter>().sharedMesh = cylinder;
            mark.meshRenderer = go.AddComponent<MeshRenderer>();
            mark.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mark;
        }
    }
}
