using UnityEngine;

namespace Akik
{
    /// <summary>A lamp that flickers, and goes out when the player is too far away to see its light.</summary>
    [RequireComponent(typeof(Light))]
    public class Flame : MonoBehaviour
    {
        public float strength = 10, restless = 0.25f;

        const float Seen = 48;
        Light lamp;
        float phase;

        void Awake()
        {
            lamp = GetComponent<Light>();
            phase = transform.position.x * 3.7f + transform.position.z;
        }

        void Update()
        {
            lamp.enabled = (Camera.main.transform.position - transform.position).sqrMagnitude < Seen * Seen;
            lamp.intensity = strength * (1 + restless * (Mathf.PerlinNoise(phase, Time.time * 5) * 2 - 1));
        }
    }
}
