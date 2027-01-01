namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Numerics;
    using AJut;
    using AJut.Storage;
    using AJut.TypeManagement;

    // ===========[ INumericEditorSettings ]=====================================
    // Contract between NumericEditorViewModel and the host control.
    // Both the WPF NumericEditor and the WinUI3 NumericEditor implement this
    // so the shared view model has no dependency on either UI framework.

    public interface INumericEditorSettings
    {
        /// <summary>Number of decimal places allowed. -1 = unconstrained.</summary>
        int DecimalPlacesAllowed { get; }

        /// <summary>Minimum bound as a boxed numeric, or null for unconstrained.</summary>
        object Minimum { get; }

        /// <summary>Maximum bound as a boxed numeric, or null for unconstrained.</summary>
        object Maximum { get; }

        /// <summary>How the editor should respond when entered text is outside the min/max bounds.</summary>
        eOutOfBoundsResponse OutOfBoundsResponse { get; }
    }

    // ===========[ NumericEditorViewModel ]=====================================
    // Platform-agnostic view model for a numeric editor control. Handles:
    //  - type detection from the initial value
    //  - text <--> value round-trip (used by WPF NumericEditor TextBox)
    //  - min/max capping (type-safe via NumericConversion)
    //  - nudge logic for increment/decrement actions
    //  - decimal-places enforcement
    //
    // Extracted from WPF TextEditNumberViewModel so WinUI3 NumericEditor can share
    // the same type-detection and round-trip logic without duplicating it.

    public class NumericEditorViewModel : NotifyPropertyChanged
    {
        private readonly INumericEditorSettings m_settings;
        private bool m_isTypeForced;
        private Type m_valueType;

        // Whether typed text is what set the value. Only then does a commit cut it to the allowed decimal places: a value
        //  the host gave with more places than that is not the user's edit, and focus passing through must not change it.
        private bool m_isValueFromTypedText;

        // =====================[ Construction ]==========================
        public NumericEditorViewModel (INumericEditorSettings settings, object value, Type enforcedType = null)
        {
            m_settings = settings;

            if (enforcedType != null)
            {
                m_isTypeForced = true;
                m_valueType = enforcedType;
            }

            if (value is string stringValue)
            {
                // Text that doesn't parse as the enforced type ("2.5" for an int) converts the number it says instead. Text
                //  that is no number at all is treated as no value.
                if (NumericConversion.TryParseString(stringValue, enforcedType ?? typeof(float), out object castedValue)
                    || ((enforcedType != null) && NumericConversion.TryParseString(stringValue, typeof(double), out castedValue)))
                {
                    value = castedValue;
                }
                else
                {
                    value = null;
                }
            }

            bool wasGivenANumber = (value != null);

            if (value == null)
            {
                // Converted rather than made with Activator.CreateInstance, which would have the trimmer keep the type's
                //  constructor through every property and field the type passes through on its way here. On a UIKit or AppKit
                //  view the platform's registrar reaches those by reflection, and each one is then a trim warning in the app.
                value = enforcedType != null
                    ? NumericConversion.PerformSafeNumericCastToTarget(0, enforcedType, out bool _, out bool _)
                    : 0.0f;
            }

            if (this.ValueType == null)
            {
                this.ValueType = value.GetType();
            }

            if (wasGivenANumber)
            {
                this.GivenValue = NumericConversion.PerformSafeNumericCastToTarget(value, this.ValueType, out bool _, out bool _);
            }

            this.SetSourceValueOneWay(value);
            this.SetTextOneWay();
        }

        // =====================[ Events ]================================
        public event EventHandler<EventArgs<object>> ValueChanged;

        // =====================[ Properties ]============================
        private string m_text;
        public string Text
        {
            get => m_text;
            set
            {
                if (this.SetAndRaiseIfChanged(ref m_text, value))
                {
                    this.ApplyTextChange(updateSourceValue: true);
                }
            }
        }

        private object m_sourceValue;
        public object SourceValue
        {
            get => m_sourceValue;
            set
            {
                if (this.SetSourceValueOneWay(value))
                {
                    this.CutSourceValueToAllowedDecimalPlaces();
                    this.SetTextOneWay();
                }
            }
        }

        /// <summary>
        /// The number this view model was made from, in its <see cref="ValueType"/>, before the minimum and maximum capped it
        /// into <see cref="SourceValue"/>. Null when it was made from no value, or from text that is not a number.
        /// </summary>
        internal object GivenValue { get; }

        private bool m_isAtMinimum;
        public bool IsAtMinimum
        {
            get => m_isAtMinimum;
            set => this.SetAndRaiseIfChanged(ref m_isAtMinimum, value);
        }

        private bool m_isAtMaximum;
        public bool IsAtMaximum
        {
            get => m_isAtMaximum;
            set => this.SetAndRaiseIfChanged(ref m_isAtMaximum, value);
        }

        private string m_textErrorMessage;
        public string TextErrorMessage
        {
            get => m_textErrorMessage;
            set => this.SetAndRaiseIfChanged(ref m_textErrorMessage, value, nameof(TextErrorMessage), nameof(IsTextInErrorState), nameof(ShouldShowError));
        }

        public bool IsTextInErrorState => m_textErrorMessage != null;

        /// <summary>
        /// Whether the error visuals (border, glyph, tooltip) should be shown - true only when the text
        /// is out of bounds AND the configured response is <see cref="eOutOfBoundsResponse.ErrorAndToolTip"/>.
        /// </summary>
        public bool ShouldShowError => this.IsTextInErrorState && m_settings.OutOfBoundsResponse == eOutOfBoundsResponse.ErrorAndToolTip;

        public Type ValueType
        {
            get => m_valueType;
            private set
            {
                if (!m_isTypeForced)
                {
                    m_valueType = value;
                }
            }
        }

        // =====================[ Methods ]==============================

        /// <summary>
        /// Cuts the value to the allowed decimal places, toward zero, whether it was typed or set from code, and rewrites the
        /// text from it. Call it when the allowed places change; ending an edit is <see cref="CommitEdit"/>. Out of bounds text
        /// is left as typed under <see cref="eOutOfBoundsResponse.ErrorAndToolTip"/>, still flagged.
        /// </summary>
        /// <returns>False when the text is not a number of this editor's type, which leaves the text and value alone</returns>
        public bool TryCapTextToMaxDecimalPlaces ()
        {
            if (!this.TryParseString(m_text, out object _))
            {
                return false;
            }

            if (!this.ShouldShowError)
            {
                this.CutSourceValueToAllowedDecimalPlaces();
                this.SetTextOneWay();
            }

            return true;
        }

        public void Nudge (bool positive, object nudgeValue)
        {
            this.SourceValue = kNudgers[this.ValueType].Invoke(positive, this.SourceValue, nudgeValue);

            // A nudge steps from the real value, so it also replaces text that was refused, even when the value lands
            // where it was (a nudge up at the maximum)
            this.SetTextOneWay();
        }

        public void ReevaluateCap ()
        {
            this.SourceValue = this.SourceValue;
        }

        /// <summary>
        /// Pushes the committed (already capped) source value back into the display text so an out of
        /// range entry - e.g. typing 5500 against a max of 10 - snaps to the clamped value instead of
        /// lingering as text that no longer matches the real value.
        /// </summary>
        public void ResyncTextToSourceValue ()
        {
            this.SetTextOneWay();
        }

        /// <summary>
        /// Finalizes an edit session (lost focus, Enter), and leaves the text showing what the value holds: a typed value is
        /// cut to the allowed decimal places, and the text is rewritten from the value, so digits past those places, or past
        /// what the type can hold, do not linger. Out of bounds text snaps to the clamped value under
        /// <see cref="eOutOfBoundsResponse.FixOnCommit"/>, and stays as typed under
        /// <see cref="eOutOfBoundsResponse.ErrorAndToolTip"/>, still flagged. Text that is not a number of this editor's type
        /// at all (a fraction on an integer type, letters) never became the value, so it is always put back to the real value.
        /// </summary>
        public void CommitEdit ()
        {
            if (this.ShouldShowError && this.TryParseString(m_text, out object _))
            {
                return;
            }

            if (m_isValueFromTypedText)
            {
                this.CutSourceValueToAllowedDecimalPlaces();
            }

            this.ResyncTextToSourceValue();
        }

        /// <summary>
        /// Re-raises <see cref="ShouldShowError"/> - call when the out of bounds response changes so
        /// bound error visuals re-evaluate without the text itself changing.
        /// </summary>
        public void RefreshErrorDisplay ()
        {
            this.RaisePropertyChanged(nameof(ShouldShowError));
        }

        public void ForceType (Type newValue)
        {
            m_valueType = newValue;
            m_isTypeForced = true;
        }

        /// <summary>Parses <paramref name="value"/> as this editor's <see cref="ValueType"/>, boxed in that type.</summary>
        public bool TryParseString (string value, out object castedValue)
        {
            return NumericConversion.TryParseString(value, this.ValueType, out castedValue);
        }

        // =====================[ Private Helpers ]======================

        private object RunValueCapping (object value, out bool wasBelowMin, out bool wasAboveMax)
        {
            return kCappers[this.ValueType](value, m_settings.Minimum, m_settings.Maximum, out wasBelowMin, out wasAboveMax);
        }

        /// <summary>Cuts the value itself to the allowed decimal places. The text is left for the caller to rewrite.</summary>
        private void CutSourceValueToAllowedDecimalPlaces ()
        {
            m_isValueFromTypedText = false;
            object cutValue = this.CutToAllowedDecimalPlaces(m_sourceValue);
            if (Equals(cutValue, m_sourceValue))
            {
                // The same number, though a decimal also carries its trailing zeros (0.8500), which equality ignores and the
                //  text would show
                m_sourceValue = cutValue;
            }
            else
            {
                this.SetSourceValueOneWay(cutValue);
            }
        }

        /// <summary>
        /// Cuts <paramref name="value"/> to the allowed decimal places, toward zero, boxed in this editor's type.
        /// </summary>
        private object CutToAllowedDecimalPlaces (object value)
        {
            // Math.Round throws for more places than a decimal can hold
            const int kMostPlacesInADecimal = 28;

            int decimalPlacesAllowed = m_settings.DecimalPlacesAllowed;
            if (decimalPlacesAllowed < 0)
            {
                return value;
            }

            // The cut is made in decimal, on the digits the value shows as. A double can't be cut in its own arithmetic:
            //  0.29 * 100 is 28.999999999999996, so truncating that and dividing again turns an untouched 0.29 into 0.28.
            //  Cutting the typed text instead would have to understand everything that parses (".567", "1E-05", a comma
            //  for the decimal point).
            //
            // A number too large for a decimal, past about 7.9E+28, has no decimal places to cut.
            if (!decimal.TryParse(value.ToString(), NumberStyles.Float, NumberFormatInfo.CurrentInfo, out decimal exactValue))
            {
                return value;
            }

            decimal cutValue = Math.Round(exactValue, Math.Min(decimalPlacesAllowed, kMostPlacesInADecimal), MidpointRounding.ToZero);
            if (cutValue == decimal.Zero)
            {
                // A negative cut to nothing keeps its sign, and would show as "-0"
                cutValue = decimal.Zero;
            }

            // Back through text, as typing the cut number would go, which lands on the nearest value the type has
            return this.TryParseString(cutValue.ToString(), out object castedValue) ? castedValue : value;
        }

        /// <summary>Set Text without triggering a source-value update.</summary>
        private void SetTextOneWay ()
        {
            this.SetAndRaiseIfChanged(ref m_text, this.SourceValue.ToString(), nameof(Text));
            this.ApplyTextChange(updateSourceValue: false);
        }

        private void ApplyTextChange (bool updateSourceValue)
        {
            if (this.TryParseString(m_text, out object sourceValue))
            {
                if (updateSourceValue)
                {
                    m_isValueFromTypedText = true;
                    this.SetSourceValueOneWay(sourceValue);
                }

                object min = m_settings.Minimum == null
                    ? NumericConversion.MinFor(this.ValueType)
                    : NumericConversion.PerformSafeNumericCastToTarget(m_settings.Minimum, this.ValueType, out bool _, out bool _);
                object max = m_settings.Maximum == null
                    ? NumericConversion.MaxFor(this.ValueType)
                    : NumericConversion.PerformSafeNumericCastToTarget(m_settings.Maximum, this.ValueType, out bool _, out bool _);

                NumericValueComparer compare = kComparers[this.ValueType];
                if (compare(sourceValue, max) > 0)
                {
                    this.TextErrorMessage = $"Value exceeds the max and was capped to {m_settings.Maximum}";
                }
                else if (compare(sourceValue, min) < 0)
                {
                    this.TextErrorMessage = $"Value is below the min and was capped to {m_settings.Minimum}";
                }
                else
                {
                    this.TextErrorMessage = null;
                }
            }
            else
            {
                this.TextErrorMessage = $"Value is invalid: {this.ValueType.Name} could not be determined from input";
            }
        }

        /// <summary>Set SourceValue without triggering a text update.</summary>
        private bool SetSourceValueOneWay (object value)
        {
            var cappedValue = this.RunValueCapping(value, out bool wasBelowMin, out bool wasAboveMax);
            this.IsAtMinimum = wasBelowMin;
            this.IsAtMaximum = wasAboveMax;

            if (this.SetAndRaiseIfChanged(ref m_sourceValue, cappedValue, nameof(SourceValue)))
            {
                this.ValueChanged?.Invoke(this, new EventArgs<object>(m_sourceValue));
                return true;
            }

            return false;
        }

        // =====================[ Static nudge / cap tables ]============
        internal delegate object NumericValueNudger (bool positive, object original, object nudge);
        internal delegate object NumericValueCapper (object value, object min, object max, out bool hadToCapAtMin, out bool hadToCapAtMax);
        internal delegate int NumericValueComparer (object first, object second);

        // An integer adds in Int128, which holds the sum of any two integer values, so a step past the end of the type is
        // capped there rather than wrapping round to the other end (see RunIntegerNudge). Float and double add in decimal,
        // so a step does not drift (see RunFloatingPointNudge).
        private static readonly Dictionary<Type, NumericValueNudger> kNudgers = new Dictionary<Type, NumericValueNudger>
        {
            { typeof(byte),    RunIntegerNudge<byte> },
            { typeof(short),   RunIntegerNudge<short> },
            { typeof(int),     RunIntegerNudge<int> },
            { typeof(long),    RunIntegerNudge<long> },
            { typeof(float),   RunFloatingPointNudge<float> },
            { typeof(double),  RunFloatingPointNudge<double> },
            { typeof(decimal), RunDecimalNudge },
            { typeof(sbyte),   RunIntegerNudge<sbyte> },
            { typeof(uint),    RunIntegerNudge<uint> },
            { typeof(ushort),  RunIntegerNudge<ushort> },
            { typeof(ulong),   RunIntegerNudge<ulong> },
        };

        // Compares two values boxed in the same numeric type, in that type's own arithmetic (a NaN is neither above
        // nor below anything, as with C#'s comparison operators)
        private static readonly Dictionary<Type, NumericValueComparer> kComparers = new Dictionary<Type, NumericValueComparer>
        {
            { typeof(byte),    CompareIn<byte> },
            { typeof(short),   CompareIn<short> },
            { typeof(int),     CompareIn<int> },
            { typeof(long),    CompareIn<long> },
            { typeof(float),   CompareIn<float> },
            { typeof(double),  CompareIn<double> },
            { typeof(decimal), CompareIn<decimal> },
            { typeof(sbyte),   CompareIn<sbyte> },
            { typeof(uint),    CompareIn<uint> },
            { typeof(ushort),  CompareIn<ushort> },
            { typeof(ulong),   CompareIn<ulong> },
        };

        private static readonly Dictionary<Type, NumericValueCapper> kCappers = new Dictionary<Type, NumericValueCapper>
        {
            { typeof(byte),    RunCapper<byte> },
            { typeof(short),   RunCapper<short> },
            { typeof(int),     RunCapper<int> },
            { typeof(long),    RunCapper<long> },
            { typeof(float),   RunCapper<float> },
            { typeof(double),  RunCapper<double> },
            { typeof(decimal), RunCapper<decimal> },
            { typeof(sbyte),   RunCapper<sbyte> },
            { typeof(uint),    RunCapper<uint> },
            { typeof(ushort),  RunCapper<ushort> },
            { typeof(ulong),   RunCapper<ulong> },
        };

        private static object RunCapper<T> (object value, object min, object max, out bool hadToCapAtMin, out bool hadToCapAtMax)
            where T : INumber<T>
        {
            return NumericConversion.PerformNumericTypeSafeCapping<T>(value, min, max, out hadToCapAtMin, out hadToCapAtMax);
        }

        /// <summary>
        /// Nudges an integer by a whole step. The result can be past either end of <typeparamref name="T"/>, and is handed to
        /// the capper that way, which stops it at the type's limit and flags it.
        /// </summary>
        private static object RunIntegerNudge<T> (bool positive, object original, object nudge)
            where T : INumber<T>
        {
            Int128 castedOriginal = Int128.CreateChecked((T)NumericConversion.PerformSafeNumericCastToTarget(original, typeof(T), out _, out _));
            Int128 minimum = Int128.CreateChecked(NumericConversion.MinFor<T>());
            Int128 maximum = Int128.CreateChecked(NumericConversion.MaxFor<T>());

            // A step as long as the type's whole range reaches the far limit from anywhere, so a longer one is cut to that.
            //  Cutting it to the type's maximum would be too short for a signed type: an sbyte at -100 nudged up by 200 is 100.
            Int128 step = Int128.Clamp(Int128.CreateSaturating(ToWholeStep(nudge)), minimum, maximum - minimum);
            Int128 sum = positive ? castedOriginal + step : castedOriginal - step;

            // The capper converts with Convert, which can't take an Int128. A decimal holds any of these sums exactly.
            return (decimal)sum;
        }

        /// <summary>Nudges a decimal, which throws if it is added past its own limits, so the limit is checked for first.</summary>
        private static object RunDecimalNudge (bool positive, object original, object nudge)
        {
            decimal castedOriginal = (decimal)NumericConversion.PerformSafeNumericCastToTarget(original, typeof(decimal), out _, out _);
            decimal castedNudge = (decimal)NumericConversion.PerformSafeNumericCastToTarget(nudge, typeof(decimal), out _, out _);
            decimal change = positive ? castedNudge : -castedNudge;

            // No decimal is past the limit, so an infinity says so, and the capper stops it at the limit and flags it
            if ((change > 0) && (castedOriginal > decimal.MaxValue - change))
            {
                return double.PositiveInfinity;
            }

            if ((change < 0) && (castedOriginal < decimal.MinValue - change))
            {
                return double.NegativeInfinity;
            }

            return castedOriginal + change;
        }

        /// <summary>
        /// Nudges a float or double by adding the digits it and the step show as, so 0.35 up by 0.05 is 0.4. A number a decimal
        /// can't hold steps in the type's own arithmetic instead.
        /// </summary>
        private static object RunFloatingPointNudge<T> (bool positive, object original, object nudge)
            where T : INumber<T>
        {
            // A step such as 0.05 has no exact binary form, so adding it in binary drifts: 0.35 + 0.05 is 0.39999999999999997.
            //  Cut to 2 decimal places that is 0.39, a hundredth short, and the next nudge starts from there. A decimal holds
            //  the digits exactly as they show, so the sum is made there and brought back to the nearest value the type has.
            T castedOriginal = (T)NumericConversion.PerformSafeNumericCastToTarget(original, typeof(T), out _, out _);
            T castedNudge = (T)NumericConversion.PerformSafeNumericCastToTarget(nudge, typeof(T), out _, out _);
            if (!TryGetShownDigits(castedOriginal, out decimal exactOriginal)
                || !TryGetShownDigits(castedNudge, out decimal exactNudge))
            {
                return positive ? castedOriginal + castedNudge : castedOriginal - castedNudge;
            }

            decimal sum = positive ? exactOriginal + exactNudge : exactOriginal - exactNudge;

            if (sum == decimal.Zero)
            {
                // A decimal zero can carry a minus sign, which would show as "-0"
                return T.Zero;
            }

            return T.Parse(sum.ToString(CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the number <paramref name="value"/> shows as, exactly. False when a decimal can't hold it: NaN, an infinity, a
        /// number too large, or one so small that a decimal drops some of its digits.
        /// </summary>
        private static bool TryGetShownDigits<T> (T value, out decimal exactValue)
            where T : INumber<T>
        {
            // Under half of the most a decimal holds (about 7.9E+28), so two of these always add up to something it can hold
            const decimal kLargestMagnitude = 1E+28m;

            return decimal.TryParse(value.ToString(null, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out exactValue)
                && (Math.Abs(exactValue) <= kLargestMagnitude)
                && (T.Parse(exactValue.ToString(CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture) == value);
        }

        private static int CompareIn<T> (object first, object second) where T : INumber<T>
        {
            T a = (T)first;
            T b = (T)second;
            if (a < b)
            {
                return -1;
            }

            return a > b ? 1 : 0;
        }

        /// <summary>
        /// Turns a fractional step into a whole one, for an integer type: rounded away from zero, and never smaller than 1
        /// (a zero step stays zero).
        /// </summary>
        private static double ToWholeStep (object nudge)
        {
            // Converting a double to an integer type with Convert rounds half to even (banker's rounding): 0.5 becomes 0,
            // 1.5 becomes 2, 2.5 becomes 2. See
            // https://learn.microsoft.com/dotnet/api/system.convert.toint32#system-convert-toint32(system-double).
            // That made the default SmallNudge of 0.5 a step of nothing on any integer editor, so a Shift-nudge did
            // not move the value at all.
            //
            // An integer cannot move by less than 1, and a nudge that does nothing reads as broken, so a fractional
            // step on an integer type rounds away from zero (0.5 steps by 1, 2.5 by 3, the way anybody typing the
            // number expects) and is held to at least 1. Floating point types keep the step exactly as given.
            double step = Convert.ToDouble(nudge);
            if (step == 0.0)
            {
                return step;
            }

            double wholeMagnitude = Math.Max(1.0, Math.Round(Math.Abs(step), MidpointRounding.AwayFromZero));
            return Math.Sign(step) * wholeMagnitude;
        }
    }
}
