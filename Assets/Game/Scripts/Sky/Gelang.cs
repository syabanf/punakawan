using UnityEngine;

namespace Akik
{
    /// <summary>A ring of light on the way to the next battle. Flying through it gives energy and a burst of speed.</summary>
    public class Gelang : MonoBehaviour
    {
        public const float Radius = 8;
        LineRenderer line;

        public static Gelang Place(Vector3 at, Vector3 ahead)
        {
            var ring = new GameObject("Gelang cahaya").AddComponent<Gelang>();
            ring.transform.SetPositionAndRotation(at, Quaternion.LookRotation(ahead));
            return ring;
        }

        void Awake()
        {
            line = gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = GameAssets.I.beam;
            line.useWorldSpace = false;
            line.loop = true;
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.startColor = line.endColor = Palette.Gold;
            var points = new Vector3[48];
            for (int i = 0; i < points.Length; i++) points[i] = Quaternion.Euler(0, 0, i * 360f / points.Length) * Vector3.right * Radius;
            line.positionCount = points.Length;
            line.SetPositions(points);
        }

        /// <summary>The next ring to fly through burns wider than the ones behind it.</summary>
        public void Light(bool next) => line.widthMultiplier = next ? 1.5f + 0.4f * Mathf.Sin(Time.time * 5) : 0.5f;

        /// <summary>1 when Petruk crossed inside the ring, -1 when he passed outside, 0 while it lies ahead.</summary>
        public int Crossed(Vector3 raka)
        {
            var from = transform.InverseTransformPoint(raka);
            return from.z < 0 ? 0 : new Vector2(from.x, from.y).magnitude < Radius + 1 ? 1 : -1;
        }

        public void Take()
        {
            Vfx.Burst(transform.position, Palette.Gold, 50, 16, 0.25f, 0.7f, 0);
            Destroy(gameObject);
        }
    }
}
