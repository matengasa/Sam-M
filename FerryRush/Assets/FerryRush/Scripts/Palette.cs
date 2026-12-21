using UnityEngine;

namespace FerryRush
{
    // Art bible
    // Style:   Soft-shaded toy-diorama harbor: chunky rounded vehicles on a tidy pier, bright paint over calm sea.
    // Palette: (below) every colour in the game is read from this class.
    // Mood:    Late-morning sun from the south-west, warm key over cool sea bounce; shadows lean blue, never black.
    public static class Palette
    {
        // Environment
        public static readonly Color Water      = Hex(0x2E86AB);
        public static readonly Color WaterDeep  = Hex(0x1F5F80);
        public static readonly Color Asphalt    = Hex(0x5B6770);
        public static readonly Color AsphaltDark= Hex(0x48535C);
        public static readonly Color Paint      = Hex(0xF4F1E8); // lane lines, ferry hull white, light UI text
        public static readonly Color Dock       = Hex(0xC9B79C);
        public static readonly Color DockDark   = Hex(0xA8957A);
        public static readonly Color Grass      = Hex(0x8CC084);
        public static readonly Color Shadow     = Hex(0x3D4A5C); // tyres, windows, outlines, scrims
        public static readonly Color Accent     = Hex(0xFFD23F); // highlights, title, score

        // Vehicle and ferry colours: the four match colours
        public static readonly Color Coral      = Hex(0xF25C54);
        public static readonly Color Sunflower  = Hex(0xF7B32B);
        public static readonly Color Mint       = Hex(0x3BB273);
        public static readonly Color Violet     = Hex(0x7768AE);

        public static readonly Color[] Match = { Coral, Sunflower, Mint, Violet };
        public static readonly string[] MatchNames = { "Coral", "Sunflower", "Mint", "Violet" };

        // Lighting (light-story values, derived from the bible's mood)
        public static readonly Color SunKey     = Hex(0xFFF2DC);
        public static readonly Color AmbientSky = Hex(0xB8D8EA);
        public static readonly Color AmbientEq  = Hex(0x9AA6A8);
        public static readonly Color AmbientGnd = Hex(0x6B5A48);
        public static readonly Color SkyTop     = Hex(0x7FC4E0);
        public static readonly Color SkyHorizon = Hex(0xE8F1EC);

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        public static Color Darken(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
