namespace AJut.UX.Tests
{
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What the managed brush buttons draw for a visual state, through <see cref="ManagedButtonRules"/></summary>
    [TestClass]
    public class ManagedButtonRulesTests
    {
        [TestMethod]
        public void TryParseVisualState_ButtonStates_ReadUnchecked ()
        {
            _AssertParses("Normal", eManagedButtonState.Normal, false);
            _AssertParses("PointerOver", eManagedButtonState.PointerOver, false);
            _AssertParses("Pressed", eManagedButtonState.Pressed, false);
            _AssertParses("Disabled", eManagedButtonState.Disabled, false);
        }

        [TestMethod]
        public void TryParseVisualState_ToggleCheckedStates_ReadCheckedWithTheirInteraction ()
        {
            _AssertParses("Checked", eManagedButtonState.Normal, true);
            _AssertParses("CheckedPointerOver", eManagedButtonState.PointerOver, true);
            _AssertParses("CheckedPressed", eManagedButtonState.Pressed, true);
            _AssertParses("CheckedDisabled", eManagedButtonState.Disabled, true);
        }

        [TestMethod]
        public void TryParseVisualState_IndeterminateStates_DrawAsUnchecked ()
        {
            _AssertParses("Indeterminate", eManagedButtonState.Normal, false);
            _AssertParses("IndeterminatePointerOver", eManagedButtonState.PointerOver, false);
            _AssertParses("IndeterminatePressed", eManagedButtonState.Pressed, false);
            _AssertParses("IndeterminateDisabled", eManagedButtonState.Disabled, false);
        }

        [TestMethod]
        public void TryParseVisualState_NameFromAnotherGroup_IsNotAState ()
        {
            Assert.IsFalse(ManagedButtonRules.TryParseVisualState("Focused", out _, out _));
            Assert.IsFalse(ManagedButtonRules.TryParseVisualState("CheckedFocused", out _, out _), "A checked prefix on a name that is no state is still no state");
            Assert.IsFalse(ManagedButtonRules.TryParseVisualState(null, out _, out _));
            Assert.IsFalse(ManagedButtonRules.TryParseVisualState("", out _, out _));
        }

        [TestMethod]
        public void TryParseSplitButtonVisualState_OneHalfPointedAtOrPressed_LightsOnlyThatHalf ()
        {
            _AssertSplitParses("PrimaryPointerOver", eManagedButtonState.PointerOver, eManagedButtonState.Normal, false);
            _AssertSplitParses("PrimaryPressed", eManagedButtonState.Pressed, eManagedButtonState.Normal, false);
            _AssertSplitParses("SecondaryPointerOver", eManagedButtonState.Normal, eManagedButtonState.PointerOver, false);
            _AssertSplitParses("SecondaryPressed", eManagedButtonState.Normal, eManagedButtonState.Pressed, false);
        }

        [TestMethod]
        public void TryParseSplitButtonVisualState_FlyoutOpenOrTouchPressed_HoldsBothHalvesDown ()
        {
            _AssertSplitParses("FlyoutOpen", eManagedButtonState.Pressed, eManagedButtonState.Pressed, false);
            _AssertSplitParses("TouchPressed", eManagedButtonState.Pressed, eManagedButtonState.Pressed, false);
        }

        [TestMethod]
        public void TryParseSplitButtonVisualState_RestAndDisabled_ApplyToBothHalves ()
        {
            _AssertSplitParses("Normal", eManagedButtonState.Normal, eManagedButtonState.Normal, false);
            _AssertSplitParses("Disabled", eManagedButtonState.Disabled, eManagedButtonState.Disabled, false);
        }

        [TestMethod]
        public void TryParseSplitButtonVisualState_CheckedStates_KeepTheirHalvesAndReadChecked ()
        {
            _AssertSplitParses("Checked", eManagedButtonState.Normal, eManagedButtonState.Normal, true);
            _AssertSplitParses("CheckedSecondaryPressed", eManagedButtonState.Normal, eManagedButtonState.Pressed, true);
            _AssertSplitParses("CheckedFlyoutOpen", eManagedButtonState.Pressed, eManagedButtonState.Pressed, true);
        }

        [TestMethod]
        public void TryParseSplitButtonVisualState_ButtonOnlyStateName_IsNotASplitState ()
        {
            Assert.IsFalse(ManagedButtonRules.TryParseSplitButtonVisualState("PointerOver", out _), "A split button names which half is pointed at");
            Assert.IsFalse(ManagedButtonRules.TryParseSplitButtonVisualState(null, out _));
        }

        [TestMethod]
        public void DrawsSurface_NotGhosted_AlwaysDraws ()
        {
            foreach (eManagedButtonState state in System.Enum.GetValues<eManagedButtonState>())
            {
                Assert.IsTrue(ManagedButtonRules.DrawsSurface(state, isChecked: false, isGhost: false), $"{state} unchecked");
                Assert.IsTrue(ManagedButtonRules.DrawsSurface(state, isChecked: true, isGhost: false), $"{state} checked");
            }
        }

        [TestMethod]
        public void DrawsSurface_GhostedAtRest_DrawsNothing ()
        {
            Assert.IsFalse(ManagedButtonRules.DrawsSurface(eManagedButtonState.Normal, isChecked: false, isGhost: true));
            Assert.IsFalse(ManagedButtonRules.DrawsSurface(eManagedButtonState.Disabled, isChecked: false, isGhost: true));
        }

        [TestMethod]
        public void DrawsSurface_GhostedAndInteracted_Draws ()
        {
            Assert.IsTrue(ManagedButtonRules.DrawsSurface(eManagedButtonState.PointerOver, isChecked: false, isGhost: true));
            Assert.IsTrue(ManagedButtonRules.DrawsSurface(eManagedButtonState.Pressed, isChecked: false, isGhost: true));
        }

        [TestMethod]
        public void DrawsSurface_GhostedAndChecked_DrawsEvenAtRest ()
        {
            Assert.IsTrue(ManagedButtonRules.DrawsSurface(eManagedButtonState.Normal, isChecked: true, isGhost: true), "A checked ghost toggle has to show it is checked");
            Assert.IsTrue(ManagedButtonRules.DrawsSurface(eManagedButtonState.Disabled, isChecked: true, isGhost: true));
        }

        [TestMethod]
        public void GhostRestForeground_Normal_IsTheForegroundGiven ()
        {
            var foreground = new ColorArgb(0xFF, 0x20, 0x30, 0x40);
            Assert.AreEqual(foreground, ManagedButtonRules.GhostRestForeground(foreground, eManagedButtonState.Normal));
        }

        [TestMethod]
        public void GhostRestForeground_Disabled_FadesByTheDisabledAlpha ()
        {
            var opaque = new ColorArgb(0xFF, 0x20, 0x30, 0x40);
            Assert.AreEqual(opaque.WithAlpha(InteractiveSurfaceColors.kDisabledForegroundAlpha), ManagedButtonRules.GhostRestForeground(opaque, eManagedButtonState.Disabled));

            var halfAlpha = new ColorArgb(0x80, 0x20, 0x30, 0x40);
            Assert.AreEqual(0x40, ManagedButtonRules.GhostRestForeground(halfAlpha, eManagedButtonState.Disabled).A, "A foreground that is already see-through fades from where it is");
        }

        [TestMethod]
        public void PickSlotSource_SetByHand_WinsOverAccentAndTheme ()
        {
            foreach (bool isToggle in new[] { false, true })
            {
                Assert.AreEqual(ManagedButtonRules.eSlotSource.HandSet, ManagedButtonRules.PickSlotSource(true, true, isToggle, false, false), $"toggle={isToggle} unchecked");
                Assert.AreEqual(ManagedButtonRules.eSlotSource.HandSet, ManagedButtonRules.PickSlotSource(true, true, isToggle, true, false), $"toggle={isToggle} checked");
                Assert.AreEqual(ManagedButtonRules.eSlotSource.HandSet, ManagedButtonRules.PickSlotSource(true, true, isToggle, false, true), $"toggle={isToggle} ghost rest text");
            }
        }

        [TestMethod]
        public void PickSlotSource_NoAccent_TakesTheTheme ()
        {
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Theme, ManagedButtonRules.PickSlotSource(false, false, false, false, false));
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Theme, ManagedButtonRules.PickSlotSource(false, false, true, true, false));
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Theme, ManagedButtonRules.PickSlotSource(false, false, false, false, true), "A ghost with no accent rests in the theme text");
        }

        [TestMethod]
        public void PickSlotSource_ButtonWithAccent_AccentDrivesTheUncheckedSet ()
        {
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Accent, ManagedButtonRules.PickSlotSource(false, true, false, false, false));
        }

        [TestMethod]
        public void PickSlotSource_ToggleWithAccent_AccentDrivesOnlyTheCheckedSet ()
        {
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Accent, ManagedButtonRules.PickSlotSource(false, true, true, true, false));
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Theme, ManagedButtonRules.PickSlotSource(false, true, true, false, false), "An unchecked toggle in full accent could not be told from a checked one");
        }

        [TestMethod]
        public void PickSlotSource_GhostRestTextWithAccent_TakesItsOwnForeground ()
        {
            Assert.AreEqual(ManagedButtonRules.eSlotSource.OwnForeground, ManagedButtonRules.PickSlotSource(false, true, false, false, true), "Text picked to read on the accent has no accent behind it");
            Assert.AreEqual(ManagedButtonRules.eSlotSource.Theme, ManagedButtonRules.PickSlotSource(false, true, true, false, true), "An unchecked toggle's text is not the accent's to drive at all");
        }

        [TestMethod]
        public void IsCheckedSet_OnlyChecked_IndeterminateDrawsUnchecked ()
        {
            Assert.IsTrue(ManagedButtonRules.IsCheckedSet(true));
            Assert.IsFalse(ManagedButtonRules.IsCheckedSet(false));
            Assert.IsFalse(ManagedButtonRules.IsCheckedSet(null));
        }

        [TestMethod]
        public void SlotIndex_EverySlot_HasItsOwnPlaceInTheToggleTable ()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (bool isCheckedSet in new[] { false, true })
            {
                foreach (eManagedButtonState state in System.Enum.GetValues<eManagedButtonState>())
                {
                    foreach (ManagedButtonRules.eButtonSlotRole role in System.Enum.GetValues<ManagedButtonRules.eButtonSlotRole>())
                    {
                        int index = ManagedButtonRules.SlotIndex(state, isCheckedSet, role);
                        Assert.IsTrue(index >= 0 && index < ManagedButtonRules.kToggleSlotCount, $"{state} {role} checked={isCheckedSet} is {index}");
                        Assert.IsTrue(seen.Add(index), $"{state} {role} checked={isCheckedSet} shares {index}");
                        Assert.AreEqual(isCheckedSet, index >= ManagedButtonRules.kSlotsPerSet, "The unchecked set comes first, so a button that never checks needs only that many");
                    }
                }
            }
        }

        [TestMethod]
        public void PickHitArea_DesktopShape_TakesHitsOnlyInsideIt ()
        {
            Assert.AreEqual(ManagedButtonRules.eHitArea.ShapeOnly, ManagedButtonRules.PickHitArea(true));
            Assert.AreEqual(ManagedButtonRules.eHitArea.WholeBox, ManagedButtonRules.PickHitArea(false));
        }

        [TestMethod]
        public void PickTouchHitArea_ShapeTooSmallForAFinger_TakesTheWholeBox ()
        {
            Assert.AreEqual(ManagedButtonRules.eHitArea.ShapeOnly, ManagedButtonRules.PickTouchHitArea(true, true));
            Assert.AreEqual(ManagedButtonRules.eHitArea.WholeBox, ManagedButtonRules.PickTouchHitArea(true, false));
            Assert.AreEqual(ManagedButtonRules.eHitArea.WholeBox, ManagedButtonRules.PickTouchHitArea(false, false), "No shape is a plain box");
        }

        [TestMethod]
        public void CenteredMinimumHitRect_CentersTheSquareOnTheShape ()
        {
            PathBounds rect = ManagedButtonRules.CenteredMinimumHitRect(new PathBounds(10, 20, 100, 60), 48);
            Assert.AreEqual(new PathBounds(36, 26, 48, 48), rect);
        }

        [TestMethod]
        public void CenteredMinimumHitRect_ShapeSmallerThanTheSquare_OverhangsIt ()
        {
            PathBounds rect = ManagedButtonRules.CenteredMinimumHitRect(new PathBounds(0, 0, 20, 10), 44);
            Assert.AreEqual(new PathBounds(-12, -17, 44, 44), rect, "The square overhangs a small shape, so it cannot fit inside it and the box takes the hits");
        }

        [TestMethod]
        public void CenteredMinimumHitRect_EmptyShape_IsEmpty ()
        {
            Assert.IsTrue(ManagedButtonRules.CenteredMinimumHitRect(PathBounds.Empty, 48).IsEmpty);
        }

        [TestMethod]
        public void NaturalSize_Stretched_IsTheBoundsOwnSize ()
        {
            var bounds = new PathBounds(100, 50, 40, 30);
            foreach (ePathStretch stretch in new[] { ePathStretch.Fill, ePathStretch.Uniform, ePathStretch.UniformToFill })
            {
                Assert.AreEqual(new PathSize(40, 30), PathFit.NaturalSize(bounds, stretch), stretch.ToString());
            }
        }

        [TestMethod]
        public void NaturalSize_Unstretched_ReachesTheFarEdge ()
        {
            Assert.AreEqual(new PathSize(140, 80), PathFit.NaturalSize(new PathBounds(100, 50, 40, 30), ePathStretch.None), "An unstretched shape draws at its own coordinates");
        }

        [TestMethod]
        public void NaturalSize_EmptyShape_AsksForNothing ()
        {
            Assert.AreEqual(new PathSize(0, 0), PathFit.NaturalSize(PathBounds.Empty, ePathStretch.UniformToFill));
            Assert.AreEqual(new PathSize(0, 0), PathFit.NaturalSize(PathBounds.Empty, ePathStretch.None));
        }

        [TestMethod]
        public void HasAccent_OnlyAColorWithAlpha ()
        {
            Assert.IsFalse(ManagedButtonRules.HasAccent(new ColorArgb(0x00, 0x20, 0x30, 0x40)), "The default color, no alpha, stands for no accent");
            Assert.IsTrue(ManagedButtonRules.HasAccent(new ColorArgb(0x01, 0x20, 0x30, 0x40)));
        }

        // ===========[ Helper Methods ]===================================
        private static void _AssertParses (string stateName, eManagedButtonState expectedState, bool expectedChecked)
        {
            Assert.IsTrue(ManagedButtonRules.TryParseVisualState(stateName, out eManagedButtonState state, out bool isChecked), stateName);
            Assert.AreEqual(expectedState, state, stateName);
            Assert.AreEqual(expectedChecked, isChecked, stateName);
        }

        private static void _AssertSplitParses (string stateName, eManagedButtonState primary, eManagedButtonState secondary, bool isChecked)
        {
            Assert.IsTrue(ManagedButtonRules.TryParseSplitButtonVisualState(stateName, out ManagedButtonRules.SplitHalves halves), stateName);
            Assert.AreEqual(new ManagedButtonRules.SplitHalves(primary, secondary, isChecked), halves, stateName);
        }
    }
}
