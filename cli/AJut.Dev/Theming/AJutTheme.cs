namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The AJut theme: a palette for light and one for dark, what touch changes in each, and the keys that point at the palette
    /// </summary>
    public sealed class AJutTheme
    {
        public ThemeTable Light { get; init; }

        public ThemeTable Dark { get; init; }

        /// <summary>Only the keys the light touch palette states, not the ones it takes from light</summary>
        public ThemeTable LightTouchChanges { get; init; }

        /// <summary>Only the keys the dark touch palette states, not the ones it takes from dark</summary>
        public ThemeTable DarkTouchChanges { get; init; }

        /// <summary>The keys AJut's controls paint with (AJut_Control_Concept)</summary>
        public ThemeTable ControlKeys { get; init; }

        /// <summary>The window chrome's brushes, which WinUI3 states as setters of a style and not as keys</summary>
        public ThemeTable WindowChromeKeys { get; init; }

        /// <summary>WinUI's own names, which the AJut theme points at its palette</summary>
        public ThemeTable StockKeys { get; init; }

        /// <summary>
        /// What <paramref name="key"/> comes to in <paramref name="palette"/> once every key it points at has been followed: a
        /// color, a gradient, or a number, never another key. A color carries every opacity met on the way.
        /// </summary>
        /// <param name="isEnough">Picks a key to stop at when <paramref name="key"/> points at it, which then is what it comes to</param>
        public ThemeValue Resolve (ThemeTable palette, string key, Func<string, bool> isEnough = null)
        {
            HashSet<string> followed = new HashSet<string>();
            ThemeNumber opacity = ThemeNumber.One;
            string current = key;
            while (true)
            {
                if (!followed.Add(current))
                {
                    throw Problem(palette, $"{key} comes back around to {current}.");
                }

                ThemeEntry entry = this.FindOrNull(palette, current)
                    ?? throw Problem(palette, current == key ? $"nothing gives {key}." : $"{key} points at {current}, which nothing gives.");
                switch (entry.Value)
                {
                    case AliasValue alias:
                        opacity = Multiply(opacity, alias.Opacity);
                        if (isEnough?.Invoke(alias.Key) == true)
                        {
                            return new AliasValue(alias.Key, opacity);
                        }

                        current = alias.Key;
                        break;

                    case ColorValue color:
                        return color with { Opacity = Multiply(opacity, color.Opacity) };

                    default:
                        return opacity.Value == 1.0
                            ? entry.Value
                            : throw Problem(palette, $"{key} has an opacity over {current}, which isn't a solid color.");
                }
            }
        }

        /// <summary>
        /// Throws at the first key that two of the files give. The stacks with no XAML look every key up in one place, where it can
        /// only be once.
        /// </summary>
        public void ThrowIfAnyKeyIsInTwoFiles ()
        {
            foreach (ThemeTable palette in new[] { this.Light, this.Dark })
            {
                Dictionary<string, string> fileByKey = new Dictionary<string, string>();
                foreach (ThemeTable table in new[] { palette, this.ControlKeys, this.WindowChromeKeys, this.StockKeys })
                {
                    foreach (string key in table.Entries.Select(entry => entry.Key))
                    {
                        if (!fileByKey.TryAdd(key, table.Name))
                        {
                            throw new AJutDevException(eExitCode.Failed, $"{key} is in both {fileByKey[key]} and {table.Name}. It can only be in one.");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Follows every key in light, dark and both touch palettes, and throws at the first that leads nowhere. A mistyped
        /// name in the XAML would otherwise be copied onto every stack.
        /// </summary>
        public void ThrowIfAnyKeyLeadsNowhere ()
        {
            foreach (ThemeTable palette in new[] { this.Light, this.Dark, this.Light.LayOver(this.LightTouchChanges), this.Dark.LayOver(this.DarkTouchChanges) })
            {
                foreach (ThemeEntry entry in new[] { palette, this.ControlKeys, this.WindowChromeKeys, this.StockKeys }.SelectMany(table => table.Entries))
                {
                    if (this.Resolve(palette, entry.Key) is not GradientValue gradient)
                    {
                        continue;
                    }

                    foreach (string colorKey in gradient.Stops.Select(stop => stop.ColorKey).Where(colorKey => colorKey != null))
                    {
                        if (this.Resolve(palette, colorKey) is not ColorValue)
                        {
                            throw Problem(palette, $"{entry.Key} has a stop that takes {colorKey}, which isn't a solid color.");
                        }
                    }
                }
            }
        }

        private ThemeEntry FindOrNull (ThemeTable palette, string key)
        {
            return palette.FindOrNull(key)
                ?? this.ControlKeys.FindOrNull(key)
                ?? this.WindowChromeKeys.FindOrNull(key)
                ?? this.StockKeys.FindOrNull(key);
        }

        private static ThemeNumber Multiply (ThemeNumber left, ThemeNumber right)
        {
            // Keeping the one that was typed keeps its typing too
            if (left.Value == 1.0)
            {
                return right;
            }

            return right.Value == 1.0 ? left : ThemeNumber.ParseOrNull(FormattableString.Invariant($"{left.Value * right.Value:0.####}"));
        }

        private static AJutDevException Problem (ThemeTable palette, string what) => new AJutDevException(eExitCode.Failed, $"With {palette.Name}, {what}");
    }
}
