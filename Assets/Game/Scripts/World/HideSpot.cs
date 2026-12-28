using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>A patch of tall grass or fern. Crouching inside it hides the player.</summary>
    public class HideSpot : MonoBehaviour
    {
        public Vector2 size;

        static readonly List<HideSpot> all = new();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static bool Covers(Vector3 at) => all.Exists(s =>
        {
            var d = at - s.transform.position;
            return Mathf.Abs(d.x) < s.size.x / 2 && Mathf.Abs(d.z) < s.size.y / 2 && Mathf.Abs(d.y) < 1;
        });
    }
}
