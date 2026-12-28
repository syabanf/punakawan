using UnityEngine;

namespace Akik
{
    /// <summary>A hen that wanders around its home, pecks, and runs from the player. Its walk is a flip-book of meshes.</summary>
    public class Hen : MonoBehaviour
    {
        public Mesh[] frames;
        public MeshFilter body;

        const float StrideSeconds = 0.8f, Roam = 4;
        Vector3 home, goal;
        float actUntil, phase;
        bool walking;

        void Start()
        {
            home = goal = transform.position;
            actUntil = Time.time + Random.Range(0, 3f);
        }

        void Update()
        {
            var away = transform.position - PlayerController.I.transform.position;
            away.y = 0;
            bool scared = away.sqrMagnitude < 7;
            if (scared) goal = transform.position + away.normalized * 2;
            else if (Time.time > actUntil)
            {
                walking = !walking;
                actUntil = Time.time + Random.Range(2, 5f);
                var step = Random.insideUnitCircle * Roam;
                goal = home + new Vector3(step.x, 0, step.y);
            }
            var gap = goal - transform.position;
            gap.y = 0;
            if ((walking || scared) && gap.sqrMagnitude > 0.05f)
            {
                float pace = scared ? 2.4f : 0.35f;
                transform.rotation = Quaternion.RotateTowards(Quaternion.Euler(0, transform.eulerAngles.y, 0), Quaternion.LookRotation(gap), 260 * Time.deltaTime);
                var next = transform.position + transform.forward * (pace * Time.deltaTime);
                if (Physics.Raycast(next + Vector3.up, Vector3.down, out var ground, 2.5f, Layers.World)) next.y = ground.point.y;
                transform.position = next;
                phase += Time.deltaTime / StrideSeconds * (scared ? 3 : 1);
                body.sharedMesh = frames[(int)(phase * frames.Length) % frames.Length];
                return;
            }
            // Three quick pecks, then a look around.
            float beat = Mathf.Repeat(Time.time + home.x, 4);
            float dip = beat < 1.8f ? Mathf.Abs(Mathf.Sin(beat / 0.6f * Mathf.PI)) * 48 : 0;
            transform.rotation = Quaternion.Euler(dip, transform.eulerAngles.y, 0);
        }
    }
}
