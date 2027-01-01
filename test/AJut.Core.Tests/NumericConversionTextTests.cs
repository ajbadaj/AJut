namespace AJut.Core.UnitTests
{
    using System;
    using System.Globalization;
    using AJut.TypeManagement;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Text that holds more than bare digits either parses to the number it says, or is refused. It never parses to a part
    /// of that number.
    /// </summary>
    [TestClass]
    public class NumericConversionTextTests
    {
        [TestMethod]
        [DataRow("en-US", "12,500", typeof(int), 12500)]
        [DataRow("en-US", "-1,234,567", typeof(long), -1234567)]
        [DataRow("en-US", "12,500 px", typeof(int), 12500)]
        [DataRow("en-US", "$12,500", typeof(ushort), 12500)]
        [DataRow("en-US", "12,", typeof(int), 12, DisplayName = "On the way to typing 12,500")]
        [DataRow("de-DE", "12.500", typeof(int), 12500)]
        [DataRow("fr-FR", "12 500", typeof(int), 12500, DisplayName = "A typed space where the culture groups with one that doesn't break")]
        [DataRow("hi-IN", "12,34,567", typeof(int), 1234567, DisplayName = "Groups of two past the first three digits")]
        public void NumericConversion_IntegerTypes_ReadGroupedDigitsAsOneNumber (string cultureName, string toParse, Type integerType, int expectedValue)
        {
            RunInCulture(cultureName, () =>
            {
                Assert.IsTrue(NumericConversion.TryParseString(toParse, integerType, out object value));
                Assert.AreEqual(Convert.ChangeType(expectedValue, integerType), value);
            });
        }

        [TestMethod]
        [DataRow("en-US", "1,5", DisplayName = "A decimal comma, where the comma groups")]
        [DataRow("en-US", "0,500", DisplayName = "A decimal comma that lines up with a group")]
        [DataRow("en-US", "12,34,567")]
        [DataRow("en-US", "1250,000")]
        [DataRow("en-US", "1,,000")]
        [DataRow("en-US", "12 500")]
        [DataRow("en-US", "12.500", DisplayName = "A fraction, where the period is the decimal point")]
        [DataRow("en-US", "12,500.75")]
        [DataRow("de-DE", "12,500", DisplayName = "A fraction, where the comma is the decimal point")]
        [DataRow("de-DE", ",5")]
        [DataRow("de-DE", "2.5")]
        [DataRow("en-US", "1e5")]
        [DataRow("en-US", "0x1F")]
        [DataRow("en-US", "10-20")]
        [DataRow("en-US", "12/25")]
        [DataRow("en-US", "2026-12-23")]
        [DataRow("en-US", "12\t13", DisplayName = "Two cells of a spreadsheet")]
        [DataRow("en-US", "- 5")]
        [DataRow("en-US", "\u22125", DisplayName = "A typographic minus")]
        [DataRow("en-US", "5,000,000,000", DisplayName = "Past what an int holds")]
        public void NumericConversion_IntegerTypes_RefuseTextThatIsNotOneWholeNumber (string cultureName, string toParse)
        {
            RunInCulture(cultureName, () =>
            {
                Assert.IsFalse(NumericConversion.TryParseString(toParse, typeof(int), out object value), $"It was read as {value}");
            });
        }

        [TestMethod]
        [DataRow("en-US", "12,500 px", typeof(double), 12500.0)]
        [DataRow("en-US", "$12,500.75", typeof(double), 12500.75)]
        [DataRow("en-US", "about 1.5e3", typeof(float), 1500.0)]
        [DataRow("de-DE", "2,5 px", typeof(double), 2.5)]
        [DataRow("de-DE", "12.500,75 px", typeof(decimal), 12500.75)]
        [DataRow("fr-FR", "12 500,75 px", typeof(double), 12500.75)]
        public void NumericConversion_FloatTypes_ReadTheWholeNumberAmongOtherText (string cultureName, string toParse, Type floatType, double expectedValue)
        {
            RunInCulture(cultureName, () =>
            {
                Assert.IsTrue(NumericConversion.TryParseString(toParse, floatType, out object value));
                Assert.AreEqual(Convert.ChangeType(expectedValue, floatType), value);
            });
        }

        [TestMethod]
        [DataRow("en-US", "12 500", typeof(double))]
        [DataRow("en-US", "1.2.3", typeof(double))]
        [DataRow("en-US", "1.5, 2.5", typeof(float))]
        [DataRow("en-US", "1,5 px", typeof(double))]
        [DataRow("en-US", "1e5", typeof(decimal))]
        [DataRow("en-US", "0x1F", typeof(double))]
        [DataRow("en-US", "\u22122.5", typeof(double))]
        public void NumericConversion_FloatTypes_RefuseTextThatIsNotOneNumber (string cultureName, string toParse, Type floatType)
        {
            RunInCulture(cultureName, () =>
            {
                Assert.IsFalse(NumericConversion.TryParseString(toParse, floatType, out object value), $"It was read as {value}");
            });
        }

        // An unsigned type has no minus to keep, so it reads the digits after one
        [TestMethod]
        [DataRow("-5", 5u)]
        [DataRow("-12,500", 12500u)]
        public void NumericConversion_UnsignedTypes_ReadPastAMinus (string toParse, uint expectedValue)
        {
            RunInCulture("en-US", () =>
            {
                Assert.IsTrue(NumericConversion.TryParseString(toParse, out uint value));
                Assert.AreEqual(expectedValue, value);
            });
        }

        [TestMethod]
        public void NumericConversion_CastToDecimal_KeepsEveryDigitOfAnInteger ()
        {
            Assert.AreEqual(1234567890123456789m, NumericConversion.PerformSafeNumericCastToTarget(1234567890123456789L, typeof(decimal), out _, out _));
            Assert.AreEqual(18446744073709551615m, NumericConversion.PerformSafeNumericCastToTarget(ulong.MaxValue, typeof(decimal), out _, out _));
        }

        [TestMethod]
        [DataRow(1e30)]
        [DataRow(1e30f)]
        [DataRow(double.PositiveInfinity)]
        public void NumericConversion_CastToDecimal_CapsPastItsRange (object tooLarge)
        {
            Assert.AreEqual(decimal.MaxValue, NumericConversion.PerformSafeNumericCastToTarget(tooLarge, typeof(decimal), out bool capMin, out bool capMax));
            Assert.IsFalse(capMin);
            Assert.IsTrue(capMax);

            object tooSmall = -Convert.ToDouble(tooLarge);
            Assert.AreEqual(decimal.MinValue, NumericConversion.PerformSafeNumericCastToTarget(tooSmall, typeof(decimal), out capMin, out capMax));
            Assert.IsTrue(capMin);
            Assert.IsFalse(capMax);
        }

        // ===========[ Helper Methods ]===================================
        private static void RunInCulture (string cultureName, Action body)
        {
            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            try
            {
                body();
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }
    }
}
