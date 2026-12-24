namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>One key of the theme, and what it gives</summary>
    public sealed record ThemeEntry (string Key, ThemeValue Value);

    /// <summary>What a key gives: a color, another key, a gradient, or a number</summary>
    public abstract record ThemeValue;

    /// <summary>A color of its own</summary>
    public sealed record ColorValue (ThemeColor Color, ThemeNumber Opacity) : ThemeValue;

    /// <summary>Whatever another key gives, with an opacity laid over it</summary>
    public sealed record AliasValue (string Key, ThemeNumber Opacity) : ThemeValue;

    /// <summary>A gradient that runs from the top edge to the bottom one</summary>
    public sealed record GradientValue (IReadOnlyList<ThemeStop> Stops) : ThemeValue;

    /// <summary>A number, such as a standard opacity</summary>
    public sealed record NumberValue (ThemeNumber Number) : ThemeValue;

    /// <summary>One stop of a gradient: a color of its own, or a palette color by its key. The other one is null.</summary>
    public sealed record ThemeStop (ThemeNumber Offset, ThemeColor Color, string ColorKey);

    /// <summary>A number, and how the XAML types it, so that another XAML file can type it the same way</summary>
    public sealed record ThemeNumber (string Text, double Value)
    {
        /// <summary>The opacity of anything that doesn't state one</summary>
        public static ThemeNumber One { get; } = new ThemeNumber("1", 1.0);

        /// <summary>The number in <paramref name="text"/>, or null when it isn't one</summary>
        public static ThemeNumber ParseOrNull (string text)
        {
            return Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? new ThemeNumber(text.Trim(), value)
                : null;
        }
    }

    /// <summary>A color, and how the XAML types it, so that another XAML file can type it the same way</summary>
    public sealed record ThemeColor (string Text, uint Argb)
    {
        private const string kTransparent = "Transparent";
        private const uint kTransparentArgb = 0x00FFFFFF;
        private const string kOpaque = "FF";

        /// <summary>
        /// The color in <paramref name="text"/> (#RGB, #ARGB, #RRGGBB, #AARRGGBB or Transparent), or null when it isn't one of those
        /// </summary>
        public static ThemeColor ParseOrNull (string text)
        {
            text = text.Trim();
            if (text == kTransparent)
            {
                return new ThemeColor(text, kTransparentArgb);
            }

            if (!text.StartsWith('#') || !text.Skip(1).All(Char.IsAsciiHexDigit))
            {
                return null;
            }

            string digits = text[1..];
            string argb = digits.Length switch
            {
                3 => kOpaque + EachTwice(digits),
                4 => EachTwice(digits),
                6 => kOpaque + digits,
                8 => digits,
                _ => null,
            };

            return argb == null ? null : new ThemeColor(text, UInt32.Parse(argb, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static string EachTwice (string digits) => String.Concat(digits.Select(digit => new string(digit, 2)));
    }
}
