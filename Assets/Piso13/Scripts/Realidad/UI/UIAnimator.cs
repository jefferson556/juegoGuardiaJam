using System.Collections;
using UnityEngine;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Utilidades ligeras de animación UI usando Time.unscaledDeltaTime para funcionar también en pausa.
    /// </summary>
    public static class UIAnimator
    {
        public static readonly Color BgPrimary = new Color(0.063f, 0.086f, 0.082f, 0.90f);      // #101615
        public static readonly Color BgSecondary = new Color(0.071f, 0.106f, 0.102f, 0.88f);    // #121B1A
        public static readonly Color TextPrimary = new Color(0.929f, 0.914f, 0.875f, 1f);       // #EDE9DF
        public static readonly Color TextSecondary = new Color(0.722f, 0.769f, 0.749f, 1f);     // #B8C4BF
        public static readonly Color Mint = new Color(0.471f, 0.851f, 0.710f, 1f);              // #78D9B5
        public static readonly Color Danger = new Color(1.000f, 0.384f, 0.333f, 1f);            // #FF6255
        public static readonly Color Warning = new Color(0.890f, 0.647f, 0.294f, 1f);           // #E3A54B

        public static IEnumerator FadeTo(CanvasGroup group, float targetAlpha, float duration)
        {
            if (group == null) yield break;
            float start = group.alpha;
            if (duration <= 0.001f)
            {
                group.alpha = targetAlpha;
                yield break;
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                group.alpha = Mathf.Lerp(start, targetAlpha, t * t * (3f - 2f * t));
                yield return null;
            }
            group.alpha = targetAlpha;
        }

        public static IEnumerator SlideAndFade(CanvasGroup group, RectTransform rect, Vector2 fromPos, Vector2 toPos, float fromAlpha, float toAlpha, float duration)
        {
            if (group == null || rect == null) yield break;
            if (duration <= 0.001f)
            {
                group.alpha = toAlpha;
                rect.anchoredPosition = toPos;
                yield break;
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                group.alpha = Mathf.Lerp(fromAlpha, toAlpha, ease);
                rect.anchoredPosition = Vector2.LerpUnclamped(fromPos, toPos, ease);
                yield return null;
            }
            group.alpha = toAlpha;
            rect.anchoredPosition = toPos;
        }
    }
}
