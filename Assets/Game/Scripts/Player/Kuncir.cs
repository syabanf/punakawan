using UnityEngine;

namespace Akik
{
    /// <summary>Petruk's long tail of hair: a chain of springs that trails behind the head and falls back into its curl.</summary>
    [DefaultExecutionOrder(20)]
    public class Kuncir : MonoBehaviour
    {
        const int Links = 5;
        const float Damping = 5, Weight = 3.5f;

        readonly Transform[] bones = new Transform[Links];
        readonly Quaternion[] rest = new Quaternion[Links];
        /// <summary>The end of each link in its own space, where it is in the world, and how fast it moves.</summary>
        readonly Vector3[] ends = new Vector3[Links], tips = new Vector3[Links], speed = new Vector3[Links];
        Vector3 last;
        bool settled;

        void Start()
        {
            for (int i = 0; i < Links; i++)
            {
                bones[i] = Kain.Find(transform, "kuncung" + (i + 1));
                rest[i] = bones[i].localRotation;
                if (i > 0) ends[i - 1] = bones[i].localPosition;
            }
            ends[Links - 1] = ends[Links - 2];
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if ((transform.position - last).sqrMagnitude > 9) settled = false;
            last = transform.position;
            for (int i = 0; i < Links; i++)
            {
                var bone = bones[i];
                bone.localRotation = rest[i];
                var goal = bone.TransformPoint(ends[i]);
                if (!settled)
                {
                    tips[i] = goal;
                    speed[i] = Vector3.zero;
                }
                // The root of the tail is bound tight, the end swings freely.
                float stiff = Mathf.Lerp(260, 55, i / (Links - 1f));
                speed[i] += ((goal - tips[i]) * stiff + Vector3.down * Weight) * dt;
                speed[i] *= Mathf.Exp(-Damping * dt);
                tips[i] += speed[i] * dt;
                Vector3 way = tips[i] - bone.position, straight = goal - bone.position;
                tips[i] = bone.position + Vector3.RotateTowards(straight, way, 1.1f, 0).normalized * straight.magnitude;
                bone.rotation = Quaternion.FromToRotation(straight, tips[i] - bone.position) * bone.rotation;
            }
            settled = true;
        }
    }
}
