using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>A sheet of standing or flowing water.</summary>
    public class Waters : MonoBehaviour
    {
        /// <summary>World rectangle: x and z of the sheet.</summary>
        public Rect area;

        static readonly List<Waters> all = new();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>How far a point lies below the surface; 0 or less when it is dry.</summary>
        public static float Depth(Vector3 at)
        {
            foreach (var w in all)
                if (w.area.Contains(new Vector2(at.x, at.z)))
                    return w.transform.position.y - at.y;
            return 0;
        }

        /// <summary>The height of the surface at a place, or null on dry land.</summary>
        public static float? Surface(float x, float z)
        {
            foreach (var w in all)
                if (w.area.Contains(new Vector2(x, z)) && Physics.Raycast(new Vector3(x, w.transform.position.y + 0.5f, z), Vector3.down, out var bed, 6, Layers.World)
                    && bed.point.y < w.transform.position.y - 0.25f)
                    return w.transform.position.y;
            return null;
        }
    }
}
