namespace AJut.UX
{
    using System;
    using System.Globalization;
    using Microsoft.UI.Xaml;
    using AJut.Text.AJson;

    /// <summary>
    /// Writes a GridLength as the text xaml has for it, quoted: "120.5", "2.5*", "*" or "Auto"
    /// </summary>
    /// <remarks>
    /// Setup registers GridLength as a number (TypeXT.RegisterSpecialDouble), and AJson writes a number bare. A star or Auto
    /// written bare isn't json, and nothing read any of them back.
    /// </remarks>
    internal sealed class GridLengthJsonConverter : JsonScalarConverter
    {
        private const string kAuto = "Auto";
        private const string kStar = "*";

        // ===========================[ Setup/Construction/Teardown ]===========================
        private GridLengthJsonConverter () : base(typeof(GridLength), isUsuallyQuoted: true)
        {
        }

        // ===========================[ Public Interface Methods ]===========================
        /// <summary>
        /// Registers the converter, unless the app already has one of its own for GridLength
        /// </summary>
        public static void Register ()
        {
            if (!JsonHelper.TryGetConverterFor(typeof(GridLength), out _))
            {
                JsonHelper.RegisterConverter(new GridLengthJsonConverter());
            }
        }

        public override string ToJsonText (object instance)
        {
            GridLength length = (GridLength)instance;
            if (length.IsAuto)
            {
                return kAuto;
            }

            string number = length.Value.ToString(CultureInfo.InvariantCulture);
            return length.IsStar
                ? (length.Value == 1.0 ? kStar : number + kStar)
                : number;
        }

        public override bool TryReadJsonText (string text, Type fullTarget, JsonInterpreterSettings settings, out object value)
        {
            value = null;

            // An app may have taught its settings to read what it saved before there was a converter. A parser says it can't by
            //  throwing.
            if (settings.StringParser.CanConvert(typeof(GridLength)))
            {
                try
                {
                    value = settings.StringParser.Convert(text, typeof(GridLength));
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            string trimmed = text?.Trim();
            if (String.IsNullOrEmpty(trimmed))
            {
                return false;
            }

            if (String.Equals(trimmed, kAuto, StringComparison.OrdinalIgnoreCase))
            {
                value = GridLength.Auto;
                return true;
            }

            bool isStar = trimmed.EndsWith(kStar, StringComparison.Ordinal);
            string numberText = isStar ? trimmed.Substring(0, trimmed.Length - kStar.Length) : trimmed;
            double number = 1.0;
            if ((!isStar || numberText.Length > 0)
                && !double.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
            {
                return false;
            }

            // GridLength throws for anything else
            if (!double.IsFinite(number) || number < 0.0)
            {
                return false;
            }

            value = new GridLength(number, isStar ? GridUnitType.Star : GridUnitType.Pixel);
            return true;
        }
    }
}
