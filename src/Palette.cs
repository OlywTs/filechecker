using System;
using System.Drawing;

namespace FileArchaeologist
{
    // ── 调色板 ────────────────────────────────────────
    static class P
    {
        public static readonly Color Paper1 = Color.FromArgb(247, 241, 226);
        public static readonly Color Paper2 = Color.FromArgb(233, 223, 201);
        public static readonly Color Ink = Color.FromArgb(44, 36, 24);
        public static readonly Color InkSoft = Color.FromArgb(93, 83, 66);
        public static readonly Color InkFaint = Color.FromArgb(139, 125, 99);
        public static readonly Color Accent = Color.FromArgb(165, 80, 43);
        public static readonly Color AccentSoft = Color.FromArgb(192, 138, 74);
        public static readonly Color Line = Color.FromArgb(216, 203, 176);
        public static readonly Color Panel = Color.FromArgb(251, 246, 234);
        public static readonly Color Green = Color.FromArgb(79, 107, 58);
        public static readonly Color LayerNew = Color.FromArgb(228, 214, 184);
        public static readonly Color LayerOld = Color.FromArgb(122, 82, 48);

        public static Color Mix(Color a, Color b, double t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }
}
