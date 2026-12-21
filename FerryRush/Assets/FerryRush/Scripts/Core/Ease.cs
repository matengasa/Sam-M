using System;
using System.Collections;
using UnityEngine;

namespace FerryRush
{
    // Easing curves plus one coroutine tween. Tweens run on unscaled time by default so UI and
    // shell motion keep moving while paused; gameplay tweens pass unscaled: false.
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        public static float InCubic(float t) => t * t * t;

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            t -= 1f;
            return 1f + c3 * t * t * t + c1 * t * t;
        }

        public static float OutElastic(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = 2f * Mathf.PI / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
        {
            if (duration <= 0f) { apply(1f); yield break; }
            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }

        // 1 -> peak -> 1 scale pop around a baseline scale.
        public static IEnumerator Pop(Transform target, Vector3 baseline, float peak, float duration, bool unscaled = false)
        {
            float half = duration * 0.4f;
            yield return Tween(half, k => { if (target) target.localScale = Vector3.LerpUnclamped(baseline, baseline * peak, k); }, OutCubic, unscaled);
            yield return Tween(duration - half, k => { if (target) target.localScale = Vector3.LerpUnclamped(baseline * peak, baseline, k); }, OutBack, unscaled);
        }
    }
}
