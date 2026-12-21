using UnityEngine;

namespace FerryRush
{
    // Keeps the HUD and menus inside Screen.safeArea (notches, rounded corners). Scrims and the
    // fade overlay live outside this root and stay full-bleed.
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect m_Applied;
        Vector2Int m_Screen;

        void OnEnable() => ApplyIfChanged();
        void Update() => ApplyIfChanged();

        void ApplyIfChanged()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (Screen.safeArea == m_Applied && size == m_Screen) return;
            m_Screen = size;
            Apply(Screen.safeArea);
        }

        // Public so a check can feed an inset rect.
        public void Apply(Rect safe)
        {
            m_Applied = safe;
            var rt = (RectTransform)transform;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            rt.anchorMin = new Vector2(safe.xMin / w, safe.yMin / h);
            rt.anchorMax = new Vector2(safe.xMax / w, safe.yMax / h);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
