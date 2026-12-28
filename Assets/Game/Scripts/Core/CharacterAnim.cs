using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>Plays clips by state name. Gaits run at the speed that keeps the planted foot still on the ground.</summary>
    public class CharacterAnim : MonoBehaviour
    {
        /// <summary>Ground speed of each gait at clip speed 1, measured from the planted foot by BlenderSource tools.</summary>
        static readonly Dictionary<string, float> Strides = new()
        {
            ["Walk"] = 1.11f, ["Stroll"] = 0.67f, ["WalkF"] = 0.84f, ["Carry"] = 0.53f, ["Haunt"] = 0.71f,
            ["CrouchWalk"] = 1.89f, ["AimWalk"] = 0.67f, ["Run"] = 6.56f, ["Sprint"] = 7.03f,
        };
        static readonly Dictionary<string, float> lengths = new();

        /// <summary>Length of a step compared with a person's, for bodies that walk on other legs.</summary>
        public float stride = 1;

        Animator animator;
        string current = "";
        Quaternion upright;
        Vector3 rest;

        public Animator Animator => animator;
        /// <summary>The clip on screen.</summary>
        public string Current => current;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            upright = animator.transform.localRotation;
            rest = animator.transform.localPosition;
            if (lengths.Count > 0) return;
            foreach (var clip in animator.runtimeAnimatorController.animationClips) lengths[clip.name] = clip.length;
        }

        public static float Stride(string gait) => Strides[gait];

        public void Play(string clip, float fade = 0.12f, float speed = 1, bool restart = false)
        {
            animator.speed = speed;
            if (clip == current && !restart) return;
            // Between gaits the legs carry on from the same point of the step.
            bool stepping = Strides.ContainsKey(clip) && Strides.ContainsKey(current);
            float phase = stepping ? Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1) : 0;
            current = clip;
            animator.CrossFadeInFixedTime(clip, fade, 0, phase * lengths[clip]);
        }

        /// <summary>Plays a gait at a ground speed in metres per second.</summary>
        public void Step(string gait, float speed, float fade = 0.18f, float slowest = 0.6f, float fastest = 1.9f) =>
            Play(gait, fade, Mathf.Clamp(speed / (Strides[gait] * stride), slowest, fastest));

        /// <summary>Tips the body: forward when it speeds up, sideways into a turn. Degrees, about a point this many metres above the feet.</summary>
        public void Lean(float forward, float side, float pivot = 0)
        {
            var tip = Quaternion.Euler(forward, 0, side);
            var centre = Vector3.up * pivot;
            animator.transform.SetLocalPositionAndRotation(rest + centre - tip * centre, tip * upright);
        }

        /// <summary>Moves the current loop to a random point, so that a crowd does not breathe in step.</summary>
        public void Scatter() => animator.Update(Random.Range(0, 6f));
    }
}
