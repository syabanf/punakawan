using System;
using System.Collections;
using UnityEngine;

namespace Akik
{
    public static class Ease
    {
        public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        public static float InOut(float t) => t * t * (3 - 2 * t);

        public static float OutBack(float t)
        {
            const float c = 1.70158f;
            return 1 + (c + 1) * Mathf.Pow(t - 1, 3) + c * Mathf.Pow(t - 1, 2);
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
        {
            for (float t = 0; t < 1; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(1);
        }
    }
}
