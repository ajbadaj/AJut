namespace AJut.UX.Tests
{
    using System;
    using System.Globalization;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class NumericEditorViewModelTests
    {
        // ===[ Value is always clamped, regardless of response mode ]===

        [TestMethod]
        public void NEVM_AboveMaxText_ClampsSourceValueImmediately ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Maximum = 10.0 }, 0.0f);

            vm.Text = "5500";
            Assert.AreEqual(10.0f, vm.SourceValue, "Source value should be capped to the max as text is entered");
            Assert.AreEqual("5500", vm.Text, "The entered text lingers until the edit is committed");
        }

        // ===[ ErrorAndToolTip (default) ]===

        [TestMethod]
        public void NEVM_ErrorAndToolTip_ShowsErrorAndLeavesTextOnCommit ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.ErrorAndToolTip }, 0.0f);

            vm.Text = "5500";
            Assert.IsTrue(vm.IsTextInErrorState);
            Assert.IsTrue(vm.ShouldShowError, "ErrorAndToolTip should surface the error while out of bounds");

            vm.CommitEdit();
            Assert.AreEqual("5500", vm.Text, "ErrorAndToolTip must leave the out of bounds text in place on commit");
            Assert.IsTrue(vm.ShouldShowError, "The error should persist after commit until the user corrects it");
            Assert.AreEqual(10.0f, vm.SourceValue);
        }

        // ===[ FixOnCommit ]===

        [TestMethod]
        public void NEVM_FixOnCommit_SuppressesErrorAndSnapsTextOnCommit ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit }, 0.0f);

            vm.Text = "5500";
            Assert.IsTrue(vm.IsTextInErrorState, "The raw error state is still tracked internally");
            Assert.IsFalse(vm.ShouldShowError, "FixOnCommit should not surface the error to the user");

            vm.CommitEdit();
            Assert.AreEqual("10", vm.Text, "FixOnCommit should snap the text to the clamped value on commit");
            Assert.AreEqual(10.0f, vm.SourceValue);
            Assert.IsFalse(vm.ShouldShowError);
            Assert.IsFalse(vm.IsTextInErrorState, "Once the text matches the clamped value the error clears");
        }

        [TestMethod]
        public void NEVM_FixOnCommit_SnapsBelowMinTextOnCommit ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Minimum = 5.0, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit }, 20.0f);

            vm.Text = "2";
            Assert.AreEqual(5.0f, vm.SourceValue);

            vm.CommitEdit();
            Assert.AreEqual("5", vm.Text);
            Assert.IsFalse(vm.IsTextInErrorState);
        }

        // ===[ In range entries are untouched in either mode ]===

        [TestMethod]
        public void NEVM_InRangeValue_NoErrorAndUnchangedOnCommit ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Minimum = 0.0, Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit }, 0.0f);

            vm.Text = "7";
            Assert.AreEqual(7.0f, vm.SourceValue);
            Assert.IsFalse(vm.ShouldShowError);

            vm.CommitEdit();
            Assert.AreEqual("7", vm.Text, "An in range value should not be altered by commit");
            Assert.AreEqual(7.0f, vm.SourceValue);
        }

        // ===[ ResyncTextToSourceValue primitive ]===

        [TestMethod]
        public void NEVM_ResyncTextToSourceValue_SnapsTextRegardlessOfMode ()
        {
            // The primitive always reconciles - the mode only governs whether CommitEdit calls it.
            var vm = new NumericEditorViewModel(new TestSettings { Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.ErrorAndToolTip }, 0.0f);

            vm.Text = "5500";
            vm.ResyncTextToSourceValue();
            Assert.AreEqual("10", vm.Text);
            Assert.IsFalse(vm.IsTextInErrorState);
        }

        // ===[ Nudging an integer type ]===

        [TestMethod]
        public void NEVM_IntegerNudge_FractionalStepRoundsAwayFromZero_NeverBelowOne ()
        {
            // The default SmallNudge is 0.5, so on an integer editor a Shift-nudge has to move by a whole step
            var vm = new NumericEditorViewModel(new TestSettings(), 5);

            vm.Nudge(positive: true, 0.5);
            Assert.AreEqual(6, vm.SourceValue, "A 0.5 nudge up on an int must step by 1, not round to a zero step");

            vm.Nudge(positive: false, 0.5);
            Assert.AreEqual(5, vm.SourceValue, "A 0.5 nudge down on an int must step by 1");

            vm.Nudge(positive: true, 0.2);
            Assert.AreEqual(6, vm.SourceValue, "A step that rounds to nothing still moves an int by 1");

            vm.Nudge(positive: true, 2.5);
            Assert.AreEqual(9, vm.SourceValue, "2.5 rounds away from zero to a step of 3, not to even (2)");
        }

        [TestMethod]
        public void NEVM_FloatNudge_FractionalStepIsKept ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), 5.0f);

            vm.Nudge(positive: true, 0.5);

            Assert.AreEqual(5.5f, vm.SourceValue);
        }

        // ===[ Nudging at the limits of the value's own type ]===

        [TestMethod]
        [DataRow(sbyte.MaxValue)]
        [DataRow(byte.MaxValue)]
        [DataRow(short.MaxValue)]
        [DataRow(ushort.MaxValue)]
        [DataRow(int.MaxValue)]
        [DataRow(uint.MaxValue)]
        [DataRow(long.MaxValue)]
        [DataRow(ulong.MaxValue)]
        public void NEVM_IntegerNudgeUp_AtTheTypesMaximum_StaysThere (object maximum)
        {
            var vm = new NumericEditorViewModel(new TestSettings(), maximum);

            vm.Nudge(positive: true, 1.0);

            Assert.AreEqual(maximum, vm.SourceValue);
            Assert.AreEqual(maximum.ToString(), vm.Text);
            Assert.IsTrue(vm.IsAtMaximum);
        }

        [TestMethod]
        [DataRow(sbyte.MinValue)]
        [DataRow(byte.MinValue)]
        [DataRow(short.MinValue)]
        [DataRow(ushort.MinValue)]
        [DataRow(int.MinValue)]
        [DataRow(uint.MinValue)]
        [DataRow(long.MinValue)]
        [DataRow(ulong.MinValue)]
        public void NEVM_IntegerNudgeDown_AtTheTypesMinimum_StaysThere (object minimum)
        {
            var vm = new NumericEditorViewModel(new TestSettings(), minimum);

            vm.Nudge(positive: false, 1.0);

            Assert.AreEqual(minimum, vm.SourceValue);
            Assert.AreEqual(minimum.ToString(), vm.Text);
            Assert.IsTrue(vm.IsAtMinimum);
        }

        [TestMethod]
        [DataRow(int.MaxValue - 2, true, 5.0, int.MaxValue, DisplayName = "int, up past its maximum")]
        [DataRow(int.MinValue + 2, false, 5.0, int.MinValue, DisplayName = "int, down past its minimum")]
        [DataRow(uint.MaxValue - 2u, true, 5.0, uint.MaxValue, DisplayName = "uint, up past its maximum")]
        [DataRow(2u, false, 5.0, 0u, DisplayName = "uint, down past zero")]
        [DataRow(long.MaxValue - 2L, true, 5.0, long.MaxValue, DisplayName = "long, up past its maximum")]
        [DataRow(long.MinValue + 2L, false, 5.0, long.MinValue, DisplayName = "long, down past its minimum")]
        [DataRow(ulong.MaxValue - 2ul, true, 5.0, ulong.MaxValue, DisplayName = "ulong, up past its maximum")]
        [DataRow(2ul, false, 5.0, 0ul, DisplayName = "ulong, down past zero")]
        [DataRow(5, true, double.PositiveInfinity, int.MaxValue, DisplayName = "int, up by infinity")]
        public void NEVM_IntegerNudge_JumpingPastTheTypesLimit_StopsAtIt (object value, bool positive, double nudge, object expectedLimit)
        {
            var vm = new NumericEditorViewModel(new TestSettings(), value);

            vm.Nudge(positive, nudge);

            Assert.AreEqual(expectedLimit, vm.SourceValue);
            Assert.AreEqual(expectedLimit.ToString(), vm.Text);
        }

        [TestMethod]
        [DataRow((sbyte)-100, 200.0, (sbyte)100, DisplayName = "sbyte")]
        [DataRow(-2_000_000_000, 3_000_000_000.0, 1_000_000_000, DisplayName = "int")]
        public void NEVM_IntegerNudge_AStepLargerThanTheTypesMaximum_IsTakenWhole (object value, double nudge, object expectedValue)
        {
            var vm = new NumericEditorViewModel(new TestSettings(), value);

            vm.Nudge(positive: true, nudge);

            Assert.AreEqual(expectedValue, vm.SourceValue);
        }

        [TestMethod]
        public void NEVM_LongNudge_PastWhatADoubleHoldsExactly_KeepsEveryDigit ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), 9_007_199_254_740_993L);

            vm.Nudge(positive: true, 9_007_199_254_740_992.0);

            Assert.AreEqual(18_014_398_509_481_985L, vm.SourceValue);
        }

        [TestMethod]
        public void NEVM_DecimalNudge_AtTheTypesLimits_StaysThere ()
        {
            var atMaximum = new NumericEditorViewModel(new TestSettings(), decimal.MaxValue);
            atMaximum.Nudge(positive: true, 1.0);
            Assert.AreEqual(decimal.MaxValue, atMaximum.SourceValue);
            Assert.IsTrue(atMaximum.IsAtMaximum);

            var atMinimum = new NumericEditorViewModel(new TestSettings(), decimal.MinValue);
            atMinimum.Nudge(positive: false, 1.0);
            Assert.AreEqual(decimal.MinValue, atMinimum.SourceValue);
            Assert.IsTrue(atMinimum.IsAtMinimum);
        }

        // ===[ Types and bounds, pinned ahead of the move off dynamic ]===

        [TestMethod]
        public void NEVM_Decimal_KeepsItsType_ThroughTextAndNudge ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Minimum = 0.0, Maximum = 10.0 }, 2.5m);

            vm.Nudge(positive: true, 0.25);
            Assert.AreEqual(2.75m, vm.SourceValue);

            vm.Text = "12.5";
            Assert.AreEqual(10m, vm.SourceValue, "Capped to the maximum, still a decimal");
            Assert.IsTrue(vm.IsAtMaximum);
            Assert.IsNotNull(vm.TextErrorMessage);
        }

        [TestMethod]
        public void NEVM_Byte_NudgePastItsOwnRange_CapsAtTheTypeBound ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), (byte)250);

            vm.Nudge(positive: true, 10.0);
            Assert.AreEqual((byte)255, vm.SourceValue);
            Assert.IsTrue(vm.IsAtMaximum);

            // The 300 step is itself cast to a byte (255) before it is applied, so 255 - 255 lands exactly on 0 without
            // needing a cap, and IsAtMinimum (which means "was capped at the minimum") stays false
            vm.Nudge(positive: false, 300.0);
            Assert.AreEqual((byte)0, vm.SourceValue);
            Assert.IsFalse(vm.IsAtMinimum);
        }

        [TestMethod]
        public void NEVM_Long_TextBelowMinimum_ReportsTheError ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { Minimum = -5.0 }, 0L);

            vm.Text = "-20";

            Assert.AreEqual(-5L, vm.SourceValue);
            Assert.IsTrue(vm.IsAtMinimum);
            Assert.IsNotNull(vm.TextErrorMessage);
        }

        [TestMethod]
        public void NEVM_StringValue_IsParsedAsFloat ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), "3.5");

            Assert.AreEqual(3.5f, vm.SourceValue);
            Assert.AreEqual(typeof(float), vm.ValueType);
        }

        [TestMethod]
        public void NEVM_EnforcedType_WinsOverTheValuesType ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), 4, typeof(double));

            vm.Text = "4.25";

            Assert.AreEqual(4.25, vm.SourceValue);
            Assert.AreEqual(typeof(double), vm.ValueType);
        }

        [TestMethod]
        public void NEVM_Short_NudgesBelowZero ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), (short)0);

            vm.Nudge(positive: false, 1.0);

            Assert.AreEqual((short)-1, vm.SourceValue, "A short is signed, so a step down from zero goes negative");
            Assert.IsFalse(vm.IsAtMinimum);
        }

        // ===[ Fractional text on an integer type ]===

        [TestMethod]
        public void NEVM_Integer_FractionalText_IsRefusedLoudly ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), -43);

            vm.Text = "-43.5";

            Assert.AreEqual("-43.5", vm.Text, "The typed text stays, so the user sees what was refused");
            Assert.IsTrue(vm.IsTextInErrorState);
            Assert.AreEqual(-43, vm.SourceValue, "The real value does not take the text's whole part");
        }

        [TestMethod]
        public void NEVM_Integer_FractionalText_EndingTheEditPutsBackTheRealValue ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), -43);
            vm.Text = "-43.5";

            vm.CommitEdit();

            Assert.AreEqual("-43", vm.Text);
            Assert.IsFalse(vm.IsTextInErrorState);
            Assert.AreEqual(-43, vm.SourceValue);
        }

        [TestMethod]
        public void NEVM_Integer_FractionalText_ANudgeStepsTheRealValueAndClearsTheError ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), -43);
            vm.Text = "-43.5";

            vm.Nudge(positive: true, 1.0);

            Assert.AreEqual(-42, vm.SourceValue);
            Assert.AreEqual("-42", vm.Text);
            Assert.IsFalse(vm.IsTextInErrorState);
        }

        [TestMethod]
        public void NEVM_Integer_FractionalText_ANudgeDownStepsTheRealValueToo ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), -43);
            vm.Text = "-43.5";

            vm.Nudge(positive: false, 1.0);

            Assert.AreEqual(-44, vm.SourceValue);
            Assert.AreEqual("-44", vm.Text);
            Assert.IsFalse(vm.IsTextInErrorState);
        }

        [TestMethod]
        public void NEVM_Integer_FractionalText_ANudgeThatCannotMoveStillPutsBackTheRealValue ()
        {
            // At the maximum, a nudge up leaves the value where it is, and the refused text still has to go
            var vm = new NumericEditorViewModel(new TestSettings { Maximum = 10.0 }, 10);
            vm.Text = "9.5";

            vm.Nudge(positive: true, 1.0);

            Assert.AreEqual(10, vm.SourceValue);
            Assert.AreEqual("10", vm.Text);
            Assert.IsFalse(vm.IsTextInErrorState);
        }

        // ===[ Numbers whose text is not plain digits and a period ]===

        [TestMethod]
        [DataRow("", -1, 0.0, 0.00001, 0.00001, DisplayName = "A number that shows with an exponent")]
        [DataRow("de-DE", -1, 0.5, 0.25, 0.75, DisplayName = "A comma for the decimal point")]
        [DataRow("", 2, 0.5, 0.125, 0.62, DisplayName = "Past the allowed places, which are still cut")]
        public void NEVM_Nudge_LandsOnTheNumberItSteppedTo (string cultureName, int decimalPlacesAllowed, double value, double nudge, double expectedValue)
        {
            RunInCulture(cultureName, () =>
            {
                var vm = new NumericEditorViewModel(new TestSettings { DecimalPlacesAllowed = decimalPlacesAllowed }, value);

                vm.Nudge(positive: true, nudge);

                Assert.AreEqual(expectedValue, vm.SourceValue);
                Assert.AreEqual(expectedValue.ToString(), vm.Text);
            });
        }

        [TestMethod]
        [DataRow("", -1, 0.00001, 0.00001, DisplayName = "No places limit, a number that shows with an exponent")]
        [DataRow("de-DE", -1, 0.75, 0.75, DisplayName = "No places limit, a comma for the decimal point")]
        [DataRow("de-DE", 1, 0.75, 0.7, DisplayName = "Cut, a comma for the decimal point")]
        public void NEVM_TryCapTextToMaxDecimalPlaces_CutsTheNumberTheTextShows (string cultureName, int decimalPlacesAllowed, double value, double expectedValue)
        {
            RunInCulture(cultureName, () =>
            {
                var vm = new NumericEditorViewModel(new TestSettings { DecimalPlacesAllowed = decimalPlacesAllowed }, value);

                Assert.IsTrue(vm.TryCapTextToMaxDecimalPlaces());

                Assert.AreEqual(expectedValue, vm.SourceValue);
                Assert.AreEqual(expectedValue.ToString(), vm.Text);
            });
        }

        [TestMethod]
        public void NEVM_TryCapTextToMaxDecimalPlaces_TypedWithNoLeadingZero_CutsTheSame ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { DecimalPlacesAllowed = 2 }, 5.0);
            vm.Text = ".567";

            Assert.IsTrue(vm.TryCapTextToMaxDecimalPlaces());

            Assert.AreEqual(0.56, vm.SourceValue);
            Assert.AreEqual(0.56.ToString(), vm.Text);
        }

        [TestMethod]
        public void NEVM_TryCapTextToMaxDecimalPlaces_TextWithNoNumberInIt_IsLeftAlone ()
        {
            var vm = new NumericEditorViewModel(new TestSettings { DecimalPlacesAllowed = 2 }, 5.0);
            vm.Text = "abc";

            Assert.IsFalse(vm.TryCapTextToMaxDecimalPlaces());

            Assert.AreEqual("abc", vm.Text);
            Assert.AreEqual(5.0, vm.SourceValue);
        }

        // ===[ Nudging a float or double by a step that has no exact binary form ]===

        [TestMethod]
        [DataRow(true, 2, DisplayName = "Up, 2 places allowed")]
        [DataRow(false, 2, DisplayName = "Down, 2 places allowed")]
        [DataRow(true, -1, DisplayName = "Up, no places limit")]
        [DataRow(false, -1, DisplayName = "Down, no places limit")]
        public void NEVM_Nudge_ADoubleRepeatedly_LandsOnEveryStep (bool positive, int decimalPlacesAllowed)
        {
            const int kStepsAcrossTheRange = 20;
            var settings = new TestSettings { DecimalPlacesAllowed = decimalPlacesAllowed, Minimum = 0.0, Maximum = 1.0 };
            var vm = new NumericEditorViewModel(settings, positive ? 0.0 : 1.0);

            for (int step = 1; step <= kStepsAcrossTheRange; ++step)
            {
                vm.Nudge(positive, 0.05);

                int stepsUpFromZero = positive ? step : kStepsAcrossTheRange - step;
                double expectedValue = (double)(0.05m * stepsUpFromZero);
                Assert.AreEqual(expectedValue, vm.SourceValue, $"Step {step}");
                Assert.AreEqual(expectedValue.ToString(), vm.Text, $"Step {step}");
            }
        }

        [TestMethod]
        public void NEVM_Nudge_AFloatRepeatedly_LandsOnTheLastStep ()
        {
            var vm = new NumericEditorViewModel(new TestSettings(), 0.0f);

            for (int step = 0; step < 10; ++step)
            {
                vm.Nudge(positive: true, 0.1);
            }

            Assert.AreEqual(1.0f, vm.SourceValue);
            Assert.AreEqual("1", vm.Text);
        }

        [TestMethod]
        [DataRow(1E+30, 1E+29, 1E+30 + 1E+29, DisplayName = "Too large for a decimal")]
        [DataRow(6E+28, 6E+28, 6E+28 + 6E+28, DisplayName = "A sum too large for a decimal")]
        [DataRow(1E-30, 1E-30, 1E-30 + 1E-30, DisplayName = "Too small for a decimal")]
        [DataRow(1.2345678901234567E-20, 1E-20, 1.2345678901234567E-20 + 1E-20, DisplayName = "More digits than a decimal keeps this far down")]
        [DataRow(double.PositiveInfinity, 1.0, double.MaxValue, DisplayName = "Infinity, which caps at the largest double")]
        [DataRow(double.NaN, 1.0, double.NaN, DisplayName = "Not a number")]
        [DataRow(-0.1, 0.1, 0.0, DisplayName = "Up to zero, which has no sign")]
        public void NEVM_Nudge_ADoublePastWhatADecimalHolds_KeepsWorking (double value, double nudge, double expectedValue)
        {
            var vm = new NumericEditorViewModel(new TestSettings(), value);

            vm.Nudge(positive: true, nudge);

            Assert.AreEqual(expectedValue, vm.SourceValue);
            Assert.AreEqual(expectedValue.ToString(), vm.Text);
        }

        // ===[ Helpers ]==========================================================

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

        // ===[ Test settings ]====================================================

        private class TestSettings : INumericEditorSettings
        {
            public int DecimalPlacesAllowed { get; set; } = -1;
            public object Minimum { get; set; }
            public object Maximum { get; set; }
            public eOutOfBoundsResponse OutOfBoundsResponse { get; set; } = eOutOfBoundsResponse.ErrorAndToolTip;
        }
    }
}
