namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;

    /// <summary>
    /// Draws a count's badge into the pixels of a tray icon on Windows: a pill in the bottom right corner, where the taskbar
    /// puts its own, with the count on it
    /// </summary>
    internal static class TrayBadge
    {
        /// <summary>A red that is clear of both a light taskbar and a dark one</summary>
        public static readonly ColorArgb kDefaultColor = ColorArgb.FromRgb(0xD9, 0x26, 0x2B);

        private const int kBytesPerPixel = 4;
        private const int kAlphaOffset = 3;

        // Shares of the icon's size, small enough to leave most of the icon showing
        private const double kHeightShare = 0.56;
        private const double kTextEmShare = 0.5;
        private const double kTextPaddingShare = 0.09;

        // Below this a font's strokes are a pixel and a bit wide, and come out blurred. The characters here are used instead,
        //  whose strokes are whole pixels: 7 rows tall, which a badge at 16 pixels, the smallest a tray icon is, just holds.
        private const int kSmallestIconForAFont = 24;
        private static readonly Dictionary<char, string[]> kPixelCharacters = new Dictionary<char, string[]>
        {
            ['1'] = new[] { "..##.", ".###.", "..##.", "..##.", "..##.", "..##.", ".####" },
            ['2'] = new[] { ".###.", "##.##", "...##", "..##.", ".##..", "##...", "#####" },
            ['3'] = new[] { "####.", "...##", "...##", ".###.", "...##", "...##", "####." },
            ['4'] = new[] { "...##", "..###", ".####", "##.##", "#####", "...##", "...##" },
            ['5'] = new[] { "#####", "##...", "####.", "...##", "...##", "##.##", ".###." },
            ['6'] = new[] { ".###.", "##...", "##...", "####.", "##.##", "##.##", ".###." },
            ['7'] = new[] { "#####", "...##", "...##", "..##.", "..##.", ".##..", ".##.." },
            ['8'] = new[] { ".###.", "##.##", "##.##", ".###.", "##.##", "##.##", ".###." },
            ['9'] = new[] { ".###.", "##.##", "##.##", ".####", "...##", "...##", ".###." },
            ['+'] = new[] { "...", "...", ".#.", "###", ".#.", "...", "..." },
        };

        // The icon is cleared this far around the badge, so the two stay apart whatever color the icon is, on a light
        //  taskbar and on a dark one
        private const double kGapShare = 0.0625;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>The height to draw the text's font at, in pixels, for an icon of <paramref name="iconSize"/></summary>
        public static int GetTextEmSize (int iconSize) => (int)Math.Round(iconSize * kTextEmShare);

        /// <summary>
        /// The text in whole pixels, as <see cref="Draw"/> takes it, for an icon too small for a font to be sharp on. Null for
        /// a bigger one, whose text is drawn in a font.
        /// </summary>
        public static byte[]? BuildPixelText (string text, int iconSize)
        {
            const char kSetPixel = '#';
            const int kSpacing = 1;
            if (iconSize >= kSmallestIconForAFont)
            {
                return null;
            }

            var coverage = new byte[iconSize * iconSize];
            int left = 0;
            foreach (char character in text)
            {
                string[] rows = kPixelCharacters[character];
                for (int y = 0; y < rows.Length; ++y)
                {
                    for (int x = 0; x < rows[y].Length; ++x)
                    {
                        if (rows[y][x] == kSetPixel)
                        {
                            coverage[(y * iconSize) + left + x] = Byte.MaxValue;
                        }
                    }
                }

                left += rows[0].Length + kSpacing;
            }

            return coverage;
        }

        /// <summary>Draws the badge over an icon</summary>
        /// <param name="pixels">The icon: blue, green, red and alpha, a byte each, premultiplied, rows from the top</param>
        /// <param name="iconSize">Pixels across the icon, and down</param>
        /// <param name="text">How much of each pixel the text covers, a byte each, in a square the size of the icon</param>
        /// <param name="color">The badge</param>
        /// <param name="textColor">The text on it</param>
        public static void Draw (Span<byte> pixels, int iconSize, ReadOnlySpan<byte> text, ColorArgb color, ColorArgb textColor)
        {
            // 1. Find where the text really is, since a font leaves room around its characters
            FindInk(text, iconSize, out int inkLeft, out int inkTop, out int inkWidth, out int inkHeight);

            // 2. Size the badge to it: a circle, or wider when the text needs it
            int height = (int)Math.Round(iconSize * kHeightShare);
            int padding = Math.Max(1, (int)Math.Round(iconSize * kTextPaddingShare));
            int width = Math.Clamp(inkWidth + (2 * padding), height, iconSize);
            int left = iconSize - width;
            int top = iconSize - height;
            int textLeft = left + ((width - inkWidth) / 2);
            int textTop = top + ((height - inkHeight) / 2);
            double gap = Math.Max(1.0, iconSize * kGapShare);

            // 3. Each pixel is the icon with the gap cleared from it, then the pill over that, then the text
            for (int y = 0; y < iconSize; ++y)
            {
                for (int x = 0; x < iconSize; ++x)
                {
                    double distance = DistanceToPill(x + 0.5 - left, y + 0.5 - top, width, height);
                    double cleared = Coverage(distance - gap);
                    if (cleared == 0.0)
                    {
                        continue;
                    }

                    double pill = Coverage(distance);
                    double ink = pill * ReadInk(text, iconSize, x - textLeft + inkLeft, y - textTop + inkTop);
                    Span<byte> pixel = pixels.Slice(((y * iconSize) + x) * kBytesPerPixel, kBytesPerPixel);
                    pixel[0] = _Blend(pixel[0], color.B, textColor.B);
                    pixel[1] = _Blend(pixel[1], color.G, textColor.G);
                    pixel[2] = _Blend(pixel[2], color.R, textColor.R);
                    pixel[kAlphaOffset] = _Blend(pixel[kAlphaOffset], Byte.MaxValue, Byte.MaxValue);

                    // Every channel is premultiplied, so a color with alpha counts for that much less
                    byte _Blend (byte icon, byte pillChannel, byte textChannel)
                    {
                        double ofPill = pillChannel * (pill - ink) * (color.A / (double)Byte.MaxValue);
                        double ofText = textChannel * ink * (textColor.A / (double)Byte.MaxValue);
                        return (byte)Math.Round((icon * (1.0 - cleared)) + ofPill + ofText);
                    }
                }
            }
        }

        // ===========[ Helper Methods ]========================================
        // How far a point is outside a pill's edge, or inside it as a negative
        private static double DistanceToPill (double x, double y, double width, double height)
        {
            double radius = height / 2.0;
            double nearestX = Math.Clamp(x, radius, width - radius);
            return Math.Sqrt(((x - nearestX) * (x - nearestX)) + ((y - radius) * (y - radius))) - radius;
        }

        // How much of the pixel whose middle is this far outside an edge is inside it
        private static double Coverage (double distance) => Math.Clamp(0.5 - distance, 0.0, 1.0);

        private static double ReadInk (ReadOnlySpan<byte> text, int size, int x, int y)
        {
            return ((x >= 0) && (x < size) && (y >= 0) && (y < size)) ? text[(y * size) + x] / (double)Byte.MaxValue : 0.0;
        }

        private static void FindInk (ReadOnlySpan<byte> text, int size, out int left, out int top, out int width, out int height)
        {
            // Fainter than this is only the soft edge of a character, and would push it off center
            const byte kFaintestInk = 40;

            int right = -1;
            int bottom = -1;
            left = size;
            top = size;
            for (int y = 0; y < size; ++y)
            {
                for (int x = 0; x < size; ++x)
                {
                    if (text[(y * size) + x] >= kFaintestInk)
                    {
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y);
                    }
                }
            }

            width = Math.Max(0, right - left + 1);
            height = Math.Max(0, bottom - top + 1);
        }
    }
}
