using UnityEngine;

namespace Akik
{
    /// <summary>The way into Gua Akik. Daylight fades with every step past the mouth.</summary>
    public class Cave : MonoBehaviour
    {
        /// <summary>Half the width of the hill and its height, measured from the mouth.</summary>
        public Vector3 reach = new(78, 14, 46);

        const float Twilight = 17;

        /// <summary>0 in the open, 1 where no daylight comes.</summary>
        public static float Dark { get; private set; }

        void OnDisable() => Dark = 0;

        void LateUpdate()
        {
            // The mouth faces east, so depth is the distance walked west of it.
            var from = Camera.main.transform.position - transform.position;
            bool under = from.x < 0 && from.x > -reach.x && Mathf.Abs(from.z) < reach.z && from.y < reach.y;
            Dark = under ? Mathf.SmoothStep(0, 1, -from.x / Twilight) : 0;
        }
    }
}
