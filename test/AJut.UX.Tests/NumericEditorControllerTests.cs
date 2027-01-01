#nullable enable

namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class NumericEditorControllerTests
    {
        // ===[ Value changes ]===

        [TestMethod]
        public void NEC_ValueChanged_ShowsItsText_AndKeepsItsType ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.OnValueChanged(42);

            Assert.AreEqual("42", host.LastText);
            Assert.IsInstanceOfType(controller.Value, typeof(int));
            Assert.IsNull(host.LastError);
            Assert.AreEqual(0, host.Values.Count, "A Value change from the host is not written back to it");
        }

        [TestMethod]
        public void NEC_ValueChanged_Null_IsTreatedAsZero ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.OnValueChanged(null);

            Assert.AreEqual(0.0, controller.Value);
            Assert.AreEqual("0", host.LastText);
        }

        [TestMethod]
        public void NEC_ValueChanged_ANewType_IsDetectedAgain ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(1.5f);

            controller.OnValueChanged((short)7);

            Assert.IsInstanceOfType(controller.Value, typeof(short));
        }

        [TestMethod]
        public void NEC_ValueChanged_AsText_IsWrittenBackAsTheNumberItParsedTo ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.OnValueChanged("3.5");

            Assert.AreEqual(3.5f, host.LastValue, "Text with no enforced type parses as a float");
            Assert.AreEqual("3.5", host.LastText);
        }

        // ===[ Enforced type ]===

        [TestMethod]
        public void NEC_EnforcedType_ValueAsText_ParsesAsIt_AndIsWrittenBack ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnEnforcedTypeChanged(typeof(int));

            controller.OnValueChanged("42");

            Assert.AreEqual(42, controller.Value);
            Assert.AreEqual(42, host.LastValue);
        }

        [TestMethod]
        public void NEC_EnforcedType_SetAfterTheValue_ConvertsIt_AndWritesItBack ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged("42");

            controller.OnEnforcedTypeChanged(typeof(int));

            Assert.AreEqual(42, controller.Value);
            Assert.AreEqual(42, host.LastValue);
            Assert.AreEqual("42", host.LastText);
        }

        // A XAML literal such as Value="2.71828" written before the type arrives as text first. Text with no enforced type
        //  parses as a float, which holds 2.71828 only to about 7 digits.
        [TestMethod]
        public void NEC_EnforcedType_SetAfterAValueAsText_ParsesTheTextAsIt ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged("2.71828");

            controller.OnEnforcedTypeChanged(typeof(double));

            Assert.AreEqual(2.71828, controller.Value, "The text is parsed as a double, not parsed as a float and then converted");
            Assert.AreEqual(2.71828, host.LastValue);
            Assert.AreEqual("2.71828", host.LastText);
        }

        [TestMethod]
        public void NEC_EnforcedType_ANumberOfAnotherType_IsKeptInIt_ThroughEdits ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnEnforcedTypeChanged(typeof(double));
            controller.OnValueChanged(1);

            Assert.AreEqual(1.0, controller.Value);
            Assert.AreEqual(1.0, host.LastValue, "The converted value is written back to the host at once");

            controller.OnTextEdited("2.5");
            Assert.AreEqual(2.5, host.LastValue);

            controller.Nudge(positive: true, amount: 1.0);
            Assert.AreEqual(3.5, host.LastValue);
        }

        [TestMethod]
        public void NEC_EnforcedType_Cleared_DetectsTheTypeAgain ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnEnforcedTypeChanged(typeof(int));
            controller.OnValueChanged(5);

            controller.OnEnforcedTypeChanged(null);
            controller.OnValueChanged(1.5f);

            Assert.AreEqual(1.5f, controller.Value);
        }

        // ===[ Text edits ]===

        [TestMethod]
        public void NEC_TextEdited_InRange_WritesTheTypedValue ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(1);

            controller.OnTextEdited("12");

            Assert.AreEqual(12, host.LastValue);
            Assert.IsNull(host.LastError);
        }

        [TestMethod]
        public void NEC_TextEdited_BeforeAnyValue_StartsFromADouble ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.OnTextEdited("2.5");

            Assert.AreEqual(2.5, host.LastValue);
        }

        [TestMethod]
        public void NEC_TextEdited_AboveMax_CapsTheValue_AndShowsTheError ()
        {
            var host = new TestHost { Maximum = 10.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);

            controller.OnTextEdited("5500");

            Assert.AreEqual(10, host.LastValue);
            Assert.IsNotNull(host.LastError);
        }

        [TestMethod]
        public void NEC_TextEdited_AboveMax_FixOnCommit_ShowsNoError ()
        {
            var host = new TestHost { Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);

            controller.OnTextEdited("5500");

            Assert.AreEqual(10, host.LastValue);
            Assert.IsNull(host.LastError);
        }

        // ===[ Commit ]===

        [TestMethod]
        public void NEC_Commit_FixOnCommit_SnapsTheTextToTheClampedValue ()
        {
            var host = new TestHost { Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);
            controller.OnTextEdited("5500");

            controller.Commit();

            Assert.AreEqual("10", host.LastText);
            Assert.AreEqual(10, host.LastValue);
        }

        [TestMethod]
        public void NEC_Commit_ErrorAndToolTip_LeavesTheTextFlagged ()
        {
            var host = new TestHost { Maximum = 10.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);
            controller.OnTextEdited("5500");

            controller.Commit();

            Assert.AreEqual("5500", host.LastText);
            Assert.AreEqual(10, host.LastValue);
            Assert.IsNotNull(host.LastError);
        }

        [TestMethod]
        public void NEC_Commit_Twice_IsHarmless ()
        {
            var host = new TestHost { Maximum = 10.0, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);
            controller.OnTextEdited("5500");

            controller.Commit();
            controller.Commit();

            Assert.AreEqual("10", host.LastText);
            Assert.AreEqual(10, host.LastValue);
            Assert.IsNull(host.LastError);
        }

        [TestMethod]
        public void NEC_Commit_BeforeAnyValue_DoesNothing ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.Commit();

            Assert.AreEqual(0, host.Texts.Count);
            Assert.AreEqual(0, host.Values.Count);
            Assert.AreEqual(0, host.Errors.Count);
        }

        [TestMethod]
        public void NEC_Commit_FixOnCommit_CutsTypedTextToTheAllowedPlaces ()
        {
            var host = new TestHost { Minimum = 0.0, Maximum = 1.0, DecimalPlacesAllowed = 2, OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(0.85);
            controller.OnTextEdited("0.8565");

            controller.Commit();

            Assert.AreEqual(0.85, host.LastValue);
            Assert.AreEqual("0.85", host.LastText);
        }

        [TestMethod]
        [DataRow("21.556", 21.55, "21.55", DisplayName = "Cut, not rounded")]
        [DataRow("-1.567", -1.56, "-1.56", DisplayName = "A negative is cut toward zero")]
        [DataRow(".567", 0.56, "0.56", DisplayName = "No leading zero")]
        [DataRow("-0.001", 0.0, "0", DisplayName = "A negative cut to nothing is a plain zero")]
        public void NEC_Commit_ErrorAndToolTip_CutsTypedTextInRangeToTheAllowedPlaces (string typed, double expectedValue, string expectedText)
        {
            var host = new TestHost { DecimalPlacesAllowed = 2 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5.0);
            controller.OnTextEdited(typed);

            controller.Commit();

            Assert.AreEqual(expectedValue, host.LastValue);
            Assert.AreEqual(expectedText, host.LastText);
            Assert.IsNull(host.LastError);
        }

        [TestMethod]
        public void NEC_Commit_AFloatsText_ShowsOnlyWhatTheFloatHolds ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(21.5f);
            controller.OnTextEdited("21.556677889");

            controller.Commit();

            Assert.AreEqual(21.556677889f, host.LastValue);
            Assert.AreEqual(21.556677889f.ToString(), host.LastText);
        }

        [TestMethod]
        public void NEC_Commit_TextWithMoreThanTheNumber_ShowsTheNumberAlone ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);
            controller.OnTextEdited("12 px");

            controller.Commit();

            Assert.AreEqual(12, host.LastValue);
            Assert.AreEqual("12", host.LastText);
        }

        [TestMethod]
        [DataRow("0.29", 2, 0.29, DisplayName = "Already at the allowed places, where binary math would land on 0.28")]
        [DataRow("0.00001", 6, 0.00001, DisplayName = "A small number that shows with an exponent")]
        [DataRow("1E+30", 2, 1E+30, DisplayName = "Past what a decimal holds")]
        public void NEC_Commit_TypedTextWithinTheAllowedPlaces_KeepsItsValue (string typed, int decimalPlacesAllowed, double expectedValue)
        {
            var host = new TestHost { DecimalPlacesAllowed = decimalPlacesAllowed };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5.0);
            controller.OnTextEdited(typed);

            controller.Commit();

            Assert.AreEqual(expectedValue, host.LastValue);
            Assert.AreEqual(expectedValue.ToString(), host.LastText);
        }

        [TestMethod]
        public void NEC_Commit_WithNothingTyped_LeavesTheHostsValueAlone ()
        {
            // Focus passing through an editor is not an edit, so it must not cut digits off the host's data
            var host = new TestHost { DecimalPlacesAllowed = 2 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(0.123456);

            controller.Commit();

            Assert.AreEqual(0.123456, host.LastValue);
            Assert.AreEqual("0.123456", host.LastText);
        }

        [TestMethod]
        public void NEC_Commit_ADecimalsTrailingZeros_AreCutToo ()
        {
            var host = new TestHost { DecimalPlacesAllowed = 2 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5m);
            controller.OnTextEdited("0.8500");

            controller.Commit();

            Assert.AreEqual(0.85m, host.LastValue);
            Assert.AreEqual("0.85", host.LastText);
        }

        [TestMethod]
        public void NEC_Commit_ACutThatWouldPassTheMinimum_StopsAtIt ()
        {
            var host = new TestHost { Minimum = 0.255, DecimalPlacesAllowed = 2 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(1.0);
            controller.OnTextEdited("0.2567");

            controller.Commit();

            Assert.AreEqual(0.255, host.LastValue);
            Assert.AreEqual("0.255", host.LastText);
            Assert.IsNull(host.LastError);
        }

        [TestMethod]
        public void NEC_Commit_ErrorAndToolTip_OutOfBoundsTextKeepsItsPlaces_StillFlagged ()
        {
            var host = new TestHost { Maximum = 1.0, DecimalPlacesAllowed = 2 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(0.5);
            controller.OnTextEdited("5.678");

            controller.Commit();

            Assert.AreEqual("5.678", host.LastText);
            Assert.AreEqual(1.0, host.LastValue);
            Assert.IsNotNull(host.LastError);
        }

        [TestMethod]
        public void NEC_Commit_RefusedText_PutsBackTheRealValue ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(43);
            controller.OnTextEdited("43.5");

            controller.Commit();

            Assert.AreEqual("43", host.LastText);
            Assert.AreEqual(43, host.LastValue);
            Assert.IsNull(host.LastError);
        }

        [TestMethod]
        public void NEC_Commit_WithACommaForTheDecimalPoint_CutsTheSame ()
        {
            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            try
            {
                var host = new TestHost { DecimalPlacesAllowed = 2 };
                var controller = new NumericEditorController(host);
                controller.OnValueChanged(5.0);
                controller.OnTextEdited("0,8565");

                controller.Commit();

                Assert.AreEqual(0.85, host.LastValue);
                Assert.AreEqual("0,85", host.LastText);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        // ===[ Nudge ]===

        [TestMethod]
        public void NEC_Nudge_StepsTheValue_AndShowsIt ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(1.0f);

            controller.Nudge(positive: true, 1.0);

            Assert.AreEqual(2.0f, host.LastValue);
            Assert.AreEqual("2", host.LastText);
        }

        [TestMethod]
        public void NEC_Nudge_Down_IsCappedAtTheMinimum ()
        {
            var host = new TestHost { Minimum = 0.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(2);

            controller.Nudge(positive: false, 5.0);

            Assert.AreEqual(0, host.LastValue);
        }

        [TestMethod]
        public void NEC_Nudge_BeforeAnyValue_StartsFromZero ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.Nudge(positive: true, 1.0);

            Assert.AreEqual(1.0, host.LastValue);
        }

        // ===[ Re-entrancy ]===

        [TestMethod]
        public void NEC_HostEchoes_WhileThePushIsInFlight_AreIgnored ()
        {
            // A WinUI3 host's Value DP raises its change handler for the controller's own write, and an Android host's
            // text field raises TextChanged for a programmatic set. Both route straight back into the controller.
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            host.OnShowText = controller.OnTextEdited;
            host.OnShowValue = controller.OnValueChanged;
            controller.OnValueChanged(3);
            host.Values.Clear();

            controller.Nudge(positive: true, 1.0);

            Assert.AreEqual(1, host.Values.Count, "The echoed text edit must not write the value a second time");
            Assert.IsInstanceOfType(controller.Value, typeof(int), "The echoed Value change must not rebuild the view model");
            Assert.IsFalse(controller.IsPushing);
        }

        // ===[ Bounds that change, and late echoes ]===

        // WinUI3 raises TextChanged after the text write that caused it has returned, so the echo arrives as if it was typed
        [TestMethod]
        public void NEC_LateTextEcho_WithTheValuePastTheMaximum_WritesNothing ()
        {
            var host = new TestHost { Maximum = 100.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(500.0);

            controller.OnTextEdited(host.LastText);

            Assert.AreEqual(0, host.Values.Count, "Showing a value is not an edit of it");
        }

        // An inspector moves from one object to the next, and the new object's Value arrives before its Maximum
        [TestMethod]
        public void NEC_LateTextEcho_AfterTheMaximumRises_WritesNothing ()
        {
            var host = new TestHost { Maximum = 100.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(500.0);

            host.Maximum = 1000.0;
            controller.OnTextEdited(host.LastText);

            Assert.AreEqual(0, host.Values.Count);
        }

        [TestMethod]
        public void NEC_LateTextEcho_OfAnUnsetValue_LeavesItUnset ()
        {
            var host = new TestHost { Minimum = 5.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(null);

            controller.OnTextEdited(host.LastText);
            controller.Commit();

            Assert.AreEqual(0, host.Values.Count);
        }

        [TestMethod]
        public void NEC_Commit_WithNothingTyped_LeavesAValuePastTheMaximumAlone ()
        {
            var host = new TestHost { Maximum = 100.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(500.0);

            controller.Commit();

            Assert.AreEqual(0, host.Values.Count, "Focus passing through is not an edit");
        }

        [TestMethod]
        public void NEC_AnEdit_OfAValuePastTheMaximum_IsStillWritten ()
        {
            var host = new TestHost { Maximum = 100.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(500.0);

            controller.OnTextEdited("90");
            controller.OnTextEdited("100");
            controller.Commit();

            Assert.AreEqual(100.0, host.LastValue);
        }

        [TestMethod]
        public void NEC_EnforcedType_AValuePastTheMaximum_IsConvertedButNotCapped ()
        {
            var host = new TestHost { Maximum = 100.0 };
            var controller = new NumericEditorController(host);
            controller.OnEnforcedTypeChanged(typeof(int));

            controller.OnValueChanged(500.0);

            Assert.AreEqual("100", host.LastText);
            Assert.AreEqual(500, host.LastValue, "Only an edit writes the cap over the host's own number");
        }

        // The host gives its Value again when a bound changes. That must not lose the text the value arrived as.
        [TestMethod]
        public void NEC_EnforcedType_SetAfterAValueAsText_AndABoundChange_ParsesTheTextAsIt ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged("2.71828");

            host.Maximum = 10.0;
            controller.OnValueChanged(host.LastValue);
            controller.OnEnforcedTypeChanged(typeof(double));

            Assert.AreEqual(2.71828, host.LastValue);
        }

        // ===[ Text that is not one plain number ]===

        [TestMethod]
        public void NEC_TextEdited_GroupedDigits_AreOneNumber ()
        {
            RunInCulture("en-US", () =>
            {
                var host = new TestHost();
                var controller = new NumericEditorController(host);
                controller.OnValueChanged(5);

                controller.OnTextEdited("12,500");
                controller.Commit();

                Assert.AreEqual(12500, host.LastValue);
                Assert.AreEqual("12500", host.LastText);
            });
        }

        [TestMethod]
        [DataRow(false, DisplayName = "No enforced type")]
        [DataRow(true, DisplayName = "An enforced int")]
        public void NEC_ValueChanged_AsTextThatIsNotOneNumber_IsNotWrittenOver (bool enforceInt)
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnEnforcedTypeChanged(enforceInt ? typeof(int) : null);

            controller.OnValueChanged("12/25");
            controller.Commit();

            Assert.AreEqual("0", host.LastText);
            Assert.AreEqual(0, host.Values.Count, "The host keeps the text it had");
        }

        // ===[ Display refresh ]===

        [TestMethod]
        public void NEC_RefreshDisplay_BeforeAnyValue_ShowsNoText ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);

            controller.RefreshDisplay();

            Assert.AreEqual(0, host.Texts.Count);
            Assert.AreEqual(1, host.Errors.Count);
            Assert.IsNull(host.LastError);
        }

        [TestMethod]
        public void NEC_RefreshDisplay_AfterAValue_ShowsItsTextAgain ()
        {
            var host = new TestHost();
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(8);
            host.Texts.Clear();

            controller.RefreshDisplay();

            CollectionAssert.AreEqual(new[] { "8" }, host.Texts);
        }

        [TestMethod]
        public void NEC_RefreshErrorState_FollowsAChangedResponse ()
        {
            var host = new TestHost { Maximum = 10.0 };
            var controller = new NumericEditorController(host);
            controller.OnValueChanged(5);
            controller.OnTextEdited("5500");
            Assert.IsNotNull(host.LastError);

            host.OutOfBoundsResponse = eOutOfBoundsResponse.FixOnCommit;
            controller.RefreshErrorState();

            Assert.IsNull(host.LastError);
        }

        // ===[ Static helpers ]===

        [TestMethod]
        public void NEC_Bounds_OnlyTheirOwnSidesInfinityIsUnconstrained ()
        {
            // The same mapping WinUI3's NumericEditor always had: -inf is an open Minimum and +inf an open Maximum, and
            // the opposite infinity on either side is passed through as a value
            Assert.IsNull(NumericEditorController.ToMinimumBound(double.NegativeInfinity));
            Assert.AreEqual(double.PositiveInfinity, NumericEditorController.ToMinimumBound(double.PositiveInfinity));
            Assert.AreEqual(3.5, NumericEditorController.ToMinimumBound(3.5));

            Assert.IsNull(NumericEditorController.ToMaximumBound(double.PositiveInfinity));
            Assert.AreEqual(double.NegativeInfinity, NumericEditorController.ToMaximumBound(double.NegativeInfinity));
            Assert.AreEqual(3.5, NumericEditorController.ToMaximumBound(3.5));
        }

        [TestMethod]
        public void NEC_PickNudgeAmount_BigWinsOverSmall ()
        {
            Assert.AreEqual(1.0, NumericEditorController.PickNudgeAmount(false, false, 1.0, 5.0, 0.5));
            Assert.AreEqual(5.0, NumericEditorController.PickNudgeAmount(true, false, 1.0, 5.0, 0.5));
            Assert.AreEqual(0.5, NumericEditorController.PickNudgeAmount(false, true, 1.0, 5.0, 0.5));
            Assert.AreEqual(5.0, NumericEditorController.PickNudgeAmount(true, true, 1.0, 5.0, 0.5));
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

        // ===========[ Subclasses/structs ]===================================
        private sealed class TestHost : INumericEditorHost
        {
            public double Minimum { get; set; } = double.NegativeInfinity;
            public double Maximum { get; set; } = double.PositiveInfinity;
            public int DecimalPlacesAllowed { get; set; } = -1;
            public eOutOfBoundsResponse OutOfBoundsResponse { get; set; } = eOutOfBoundsResponse.ErrorAndToolTip;

            public List<string?> Texts { get; } = new List<string?>();
            public List<object> Values { get; } = new List<object>();
            public List<string?> Errors { get; } = new List<string?>();

            public string? LastText => this.Texts.Count == 0 ? null : this.Texts[this.Texts.Count - 1];
            public object? LastValue => this.Values.Count == 0 ? null : this.Values[this.Values.Count - 1];
            public string? LastError => this.Errors.Count == 0 ? null : this.Errors[this.Errors.Count - 1];

            /// <summary>Runs after each ShowText or ShowValue, the way a host's own change event would.</summary>
            public Action<string?>? OnShowText { get; set; }
            public Action<object?>? OnShowValue { get; set; }

            int INumericEditorSettings.DecimalPlacesAllowed => this.DecimalPlacesAllowed;
            // INumericEditorSettings has no nullable annotations, and null is its "unconstrained"
#nullable disable
            object INumericEditorSettings.Minimum => NumericEditorController.ToMinimumBound(this.Minimum);
            object INumericEditorSettings.Maximum => NumericEditorController.ToMaximumBound(this.Maximum);
#nullable enable

            public void ShowText (string? text)
            {
                this.Texts.Add(text);
                this.OnShowText?.Invoke(text);
            }

            public void ShowValue (object value)
            {
                this.Values.Add(value);
                this.OnShowValue?.Invoke(value);
            }

            public void ShowError (string? errorMessage)
            {
                this.Errors.Add(errorMessage);
            }
        }
    }
}
