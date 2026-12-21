using UnityEngine;

namespace FerryRush
{
    // Code-drawn textures and sprites: rounded panels, circles, a soft particle dot.
    public static class Shapes
    {
        static Sprite s_Rounded, s_Circle, s_Pill;
        static Texture2D s_Dot;

        public static Sprite Rounded => s_Rounded ? s_Rounded : s_Rounded = RoundedRect(64, 22);
        public static Sprite Circle => s_Circle ? s_Circle : s_Circle = RoundedRect(64, 32, border: 0);
        public static Sprite Pill => s_Pill ? s_Pill : s_Pill = RoundedRect(64, 31);

        public static Texture2D SoftDot
        {
            get
            {
                if (s_Dot) return s_Dot;
                const int n = 32;
                s_Dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    byte a = (byte)(Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, d)) * 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                s_Dot.SetPixels32(px);
                s_Dot.Apply();
                return s_Dot;
            }
        }

        // White rounded rectangle, anti-aliased, 9-sliced so it scales to any panel.
        static Sprite RoundedRect(int size, int radius, int border = -1)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rounded" + radius, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            int b = border < 0 ? radius : border;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
    }
}
