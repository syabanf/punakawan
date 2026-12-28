using UnityEngine;

namespace Akik
{
    /// <summary>
    /// A shaft of light between two points: the stone's beam, a dragon's breath, or fog pouring into the sky.
    /// Its far end trails a quick sweep like water from a hose.
    /// </summary>
    public class Shaft : MonoBehaviour
    {
        const int Joints = 40;

        LineRenderer line;
        readonly Vector3[] path = new Vector3[Joints];

        /// <summary>A sprung shaft leaves its source narrow and swells over the first few metres.</summary>
        public static Shaft Make(string name, Transform parent, Color color, float width, bool sprung = false)
        {
            var shaft = new GameObject(name).AddComponent<Shaft>();
            shaft.transform.SetParent(parent, false);
            var line = shaft.line = shaft.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = GameAssets.I.beam;
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.startColor = line.endColor = color;
            line.positionCount = Joints;
            line.enabled = false;
            if (sprung) line.widthCurve = new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.14f, 0.85f), new Keyframe(1, 1.1f));
            shaft.Width = width;
            return shaft;
        }

        public float Width { set => line.widthMultiplier = value; }

        public void Show(Vector3 from, Vector3 to)
        {
            bool fresh = !line.enabled;
            for (int i = 0; i < Joints; i++)
            {
                float t = i / (Joints - 1f);
                var goal = Vector3.Lerp(from, to, t);
                path[i] = fresh || i == 0 ? goal : Vector3.Lerp(path[i], goal, 1 - Mathf.Exp(-Mathf.Lerp(80, 20, t) * Time.deltaTime));
            }
            line.enabled = true;
            line.SetPositions(path);
        }

        public void Hide() => line.enabled = false;
    }
}
