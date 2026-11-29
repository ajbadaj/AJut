namespace AJut.UX.Tests
{
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Where the WPF AJut buttons take each state's brushes from (a slot set by hand, then the accent, then the slot's style
    /// value), which slot set a toggle paints, and where a custom shape takes hits and how big it asks to be. WPF objects
    /// need an STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfAJutButtonTests
    {
        private static readonly Size kLayoutSize = new Size(600, 600);

        // A notched plate 150 x 100, and a triangle that leaves the bottom right half of its box empty
        private const string kNotchedShape = "M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z";
        private const string kTriangleShape = "M 0,0 L 100,0 L 0,100 Z";

        // ===========[ Which state and slot ]===================================
        [TestMethod]
        public void WpfAJutButton_CurrentStateOverridden_PaintsThatStatesBrushesWithNoPointer ()
        {
            StaTestThread.Run(() =>
            {
                var pressedBackground = new SolidColorBrush(Colors.Red);
                var button = new HeldAJutButton(eManagedButtonState.Pressed)
                {
                    NormalBackground = new SolidColorBrush(Colors.Blue),
                    PressedBackground = pressedBackground,
                };

                Assert.IsFalse(button.IsPressed, "Nothing presses the button");
                Assert.AreSame(pressedBackground, button.EffectiveBackground, "A button whose CurrentState answers Pressed paints its pressed brushes anyway");
            });
        }

        [TestMethod]
        public void WpfAJutButton_AtRest_PaintsItsNormalSlots ()
        {
            StaTestThread.Run(() =>
            {
                var normalBackground = new SolidColorBrush(Colors.Blue);
                var button = new AJutButton
                {
                    NormalBackground = normalBackground,
                    PressedBackground = new SolidColorBrush(Colors.Red),
                };

                Assert.AreSame(normalBackground, button.EffectiveBackground, "With no pointer and nothing overridden, a button at rest paints its normal brushes");
            });
        }

        [TestMethod]
        public void WpfAJutToggleButton_Checking_SwapsToTheCheckedSlotsAndBack ()
        {
            StaTestThread.Run(() =>
            {
                var normalBackground = new SolidColorBrush(Colors.Gray);
                var checkedBackground = new SolidColorBrush(Colors.Orange);
                var toggle = new AJutToggleButton { NormalBackground = normalBackground, CheckedBackground = checkedBackground };

                Assert.AreSame(normalBackground, toggle.EffectiveBackground, "Unchecked paints the unchecked slots");

                toggle.IsChecked = true;
                Assert.AreSame(checkedBackground, toggle.EffectiveBackground, "Checking repaints with the checked slots");

                toggle.IsChecked = null;
                Assert.AreSame(normalBackground, toggle.EffectiveBackground, "Indeterminate paints as unchecked");
            });
        }

        // ===========[ Ghost ]===================================
        [TestMethod]
        public void WpfAJutButton_GhostedAtRest_PaintsNoSurfaceAndKeepsItsForeground ()
        {
            StaTestThread.Run(() =>
            {
                var normalForeground = new SolidColorBrush(Colors.Green);
                var button = new AJutButton
                {
                    NormalBackground = new SolidColorBrush(Colors.Blue),
                    NormalBorderBrush = new SolidColorBrush(Colors.Blue),
                    NormalForeground = normalForeground,
                    IsGhost = true,
                };

                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)button.EffectiveBackground).Color, "Transparent rather than null, so the button still takes the mouse");
                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)button.EffectiveBorderBrush).Color);
                Assert.AreSame(normalForeground, button.EffectiveForeground);
            });
        }

        [TestMethod]
        public void WpfAJutButton_GhostedAndPressed_PaintsItsPressedSurface ()
        {
            StaTestThread.Run(() =>
            {
                var pressedBackground = new SolidColorBrush(Colors.Red);
                var button = new HeldAJutButton(eManagedButtonState.Pressed)
                {
                    PressedBackground = pressedBackground,
                    IsGhost = true,
                };

                Assert.AreSame(pressedBackground, button.EffectiveBackground);
            });
        }

        [TestMethod]
        public void WpfAJutButton_GhostTurnedOff_PaintsItsNormalSurfaceAgain ()
        {
            StaTestThread.Run(() =>
            {
                var normalBackground = new SolidColorBrush(Colors.Blue);
                var button = new AJutButton { NormalBackground = normalBackground, IsGhost = true };
                button.IsGhost = false;

                Assert.AreSame(normalBackground, button.EffectiveBackground);
            });
        }

        [TestMethod]
        public void WpfAJutToggleButton_GhostedAndChecked_StillPaintsItsCheckedSurfaceAtRest ()
        {
            StaTestThread.Run(() =>
            {
                var checkedBackground = new SolidColorBrush(Colors.Orange);
                var toggle = new AJutToggleButton
                {
                    NormalBackground = new SolidColorBrush(Colors.Gray),
                    CheckedBackground = checkedBackground,
                    IsGhost = true,
                };

                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)toggle.EffectiveBackground).Color, "A ghosted toggle rests see-through while unchecked");

                toggle.IsChecked = true;
                Assert.AreSame(checkedBackground, toggle.EffectiveBackground, "A checked ghost has to show it is checked");
            });
        }

        [TestMethod]
        public void WpfAJutRepeatButton_GhostedAtRest_PaintsNoSurface ()
        {
            StaTestThread.Run(() =>
            {
                var button = new AJutRepeatButton { NormalBackground = new SolidColorBrush(Colors.Blue), IsGhost = true };
                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)button.EffectiveBackground).Color);
            });
        }

        // ===========[ Accent ]===================================
        [TestMethod]
        public void WpfAJutButton_AccentSet_DrivesEverySlotNotSetByHand ()
        {
            StaTestThread.Run(() =>
            {
                var accented = new AJutButton { PropagatedAccentColor = Colors.DarkRed };
                Assert.AreEqual(Colors.DarkRed, ((SolidColorBrush)accented.EffectiveBackground).Color, "At rest, the fill is the accent itself");

                var handSet = new SolidColorBrush(Colors.Gray);
                var mixed = new AJutButton { PropagatedAccentColor = Colors.DarkRed, NormalBackground = handSet, NormalForeground = new SolidColorBrush(Colors.Pink) };
                Assert.AreSame(handSet, mixed.EffectiveBackground, "A slot set by hand wins over the accent");
                Assert.AreSame(mixed.NormalForeground, mixed.EffectiveForeground, "and so does every other slot set by hand");
                Assert.AreEqual(DarkRedRestBorder(), ((SolidColorBrush)mixed.EffectiveBorderBrush).Color.ToColorArgb(), "while the slots left alone still take the accent");
            });
        }

        [TestMethod]
        public void WpfAJutButton_AccentAndAStyle_TheAccentWinsOverTheStyleAndHandSetWinsOverBoth ()
        {
            StaTestThread.Run(() =>
            {
                var styleBackground = new SolidColorBrush(Colors.Teal);
                var style = new Style(typeof(AJutButton));
                style.Setters.Add(new Setter(AJutButton.NormalBackgroundProperty, styleBackground));

                var styled = new AJutButton { Style = style };
                Assert.AreSame(styleBackground, styled.EffectiveBackground, "With no accent, a Style's slot is the default the button paints");

                styled.PropagatedAccentColor = Colors.DarkRed;
                Assert.AreEqual(Colors.DarkRed, ((SolidColorBrush)styled.EffectiveBackground).Color, "A Style counts as a default, so the accent wins over it");

                var handSet = new SolidColorBrush(Colors.Gray);
                styled.NormalBackground = handSet;
                Assert.AreSame(handSet, styled.EffectiveBackground, "and a slot set by hand wins over both");
            });
        }

        [TestMethod]
        public void WpfAJutButton_SlotSetInTheTemplateItIsMadeIn_WinsOverTheAccentSetThere ()
        {
            StaTestThread.Run(() =>
            {
                // A button made in another control's template, with its slot and accent set there, as markup inside a
                //  ControlTemplate or DataTemplate sets them: WPF keeps those at template precedence, not local
                var templateBackground = new SolidColorBrush(Colors.Teal);
                var factory = new FrameworkElementFactory(typeof(AJutButton), "Inner");
                factory.SetValue(AJutButton.PropagatedAccentColorProperty, Colors.DarkRed);
                factory.SetValue(AJutButton.NormalBackgroundProperty, templateBackground);
                var host = new ContentControl { Template = new ControlTemplate(typeof(ContentControl)) { VisualTree = factory } };
                LayOut(host);

                var button = (AJutButton)host.Template.FindName("Inner", host);
                Assert.AreSame(templateBackground, button.EffectiveBackground, "A slot the template gave this button was given to it by hand, so it wins over the accent");
                Assert.AreEqual(DarkRedRestBorder(), ((SolidColorBrush)button.EffectiveBorderBrush).Color.ToColorArgb(), "while the accent still drives the slots the template left alone");
            });
        }

        [TestMethod]
        public void WpfAJutButton_AccentedGhostAtRest_TakesItsOwnForegroundOverTheDerivedOne ()
        {
            StaTestThread.Run(() =>
            {
                var button = new AJutButton
                {
                    PropagatedAccentColor = Colors.DarkRed,
                    Foreground = new SolidColorBrush(Colors.Black),
                    IsGhost = true,
                };

                Assert.AreEqual(Colors.Black, ((SolidColorBrush)button.EffectiveForeground).Color, "A dark accent derives white text, which a ghost at rest has nothing behind to read against");
                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)button.EffectiveBackground).Color);

                button.Foreground = new SolidColorBrush(Colors.Navy);
                Assert.AreEqual(Colors.Navy, ((SolidColorBrush)button.EffectiveForeground).Color, "A new Foreground repaints a resting ghost");
            });
        }

        [TestMethod]
        public void WpfAJutButton_AccentedGhostPointedAt_PaintsTheDerivedAccent ()
        {
            StaTestThread.Run(() =>
            {
                var button = new HeldAJutButton(eManagedButtonState.PointerOver)
                {
                    PropagatedAccentColor = Colors.DarkRed,
                    Foreground = new SolidColorBrush(Colors.Black),
                    IsGhost = true,
                };

                Assert.AreNotEqual(Colors.Transparent, ((SolidColorBrush)button.EffectiveBackground).Color);
                Assert.AreNotEqual(Colors.Black, ((SolidColorBrush)button.EffectiveForeground).Color, "Over the accent, the derived readable text is back");
            });
        }

        [TestMethod]
        public void WpfAJutToggleButton_WithAccent_AccentDrivesOnlyTheCheckedSlots ()
        {
            StaTestThread.Run(() =>
            {
                var normalBackground = new SolidColorBrush(Colors.Gray);
                var toggle = new AJutToggleButton { PropagatedAccentColor = Colors.DarkRed, NormalBackground = normalBackground };

                Assert.AreSame(normalBackground, toggle.EffectiveBackground, "Unchecked, the accent is not drawn, so it reads as off");

                toggle.IsChecked = true;
                Assert.AreEqual(Colors.DarkRed, ((SolidColorBrush)toggle.EffectiveBackground).Color, "Checked at rest, the background is the accent itself");
            });
        }

        [TestMethod]
        public void WpfAutoBrushButton_Untouched_StillDrawsInItsDefaultAccent ()
        {
            StaTestThread.Run(() =>
            {
#pragma warning disable CS0618 // AutoBrushButton is obsolete, and kept working exactly as before, which this checks
                var button = new AutoBrushButton { Content = "Kick" };
#pragma warning restore CS0618
                LayOut(button);

                Assert.IsTrue(ManagedButtonRules.HasAccent(button.PropagatedAccentColor.ToColorArgb()), "An untouched AutoBrushButton has an accent of its own");
                Assert.AreEqual(button.PropagatedAccentColor, ((SolidColorBrush)button.EffectiveBackground).Color, "and draws in it at rest, as it always has");
            });
        }

        // ===========[ Custom shape ]===================================
        [TestMethod]
        public void WpfAJutButton_CustomShapeUnsized_AsksForTheShapesSizeNotEverythingOffered ()
        {
            StaTestThread.Run(() =>
            {
                var button = new AJutButton { CustomShape = Geometry.Parse(kNotchedShape) };
                LayOut(button);

                double outline = button.EffectiveCustomShapeOutlineThickness;
                Assert.AreEqual(150 + outline, button.DesiredSize.Width, 0.5, "A stretched shape asks for its natural size plus its outline, not the whole row it was offered");
                Assert.AreEqual(100 + outline, button.DesiredSize.Height, 0.5);
            });
        }

        [TestMethod]
        public void WpfAJutButton_CustomShapeSmallerThanItsContent_AsksForTheContent ()
        {
            StaTestThread.Run(() =>
            {
                var content = new Border { Width = 300, Height = 20 };
                var button = new AJutButton { CustomShape = Geometry.Parse(kNotchedShape), Content = content };
                LayOut(button);

                Assert.IsTrue(button.DesiredSize.Width >= 300, $"The button asked for {button.DesiredSize.Width}, too narrow for its 300 wide content");
            });
        }

        [TestMethod]
        public void WpfAJutButton_CustomShape_TakesHitsOnlyInsideTheShape ()
        {
            StaTestThread.Run(() =>
            {
                var button = new AJutButton { Width = 100, Height = 100, CustomShapeStretch = Stretch.Fill, CustomShape = Geometry.Parse(kTriangleShape) };
                LayOut(button);

                Assert.IsNotNull(VisualTreeHelper.HitTest(button, new Point(20, 20)), "Inside the triangle takes the hit");
                Assert.IsNull(VisualTreeHelper.HitTest(button, new Point(85, 85)), "The corner the triangle leaves empty falls through");
            });
        }

        [TestMethod]
        public void WpfAJutButton_NoCustomShape_TakesHitsAnywhereInItsBox ()
        {
            StaTestThread.Run(() =>
            {
                var button = new AJutButton { Width = 100, Height = 100 };
                LayOut(button);

                Assert.IsNotNull(VisualTreeHelper.HitTest(button, new Point(85, 85)));
            });
        }

        [TestMethod]
        public void WpfAJutButton_GhostedCustomShape_StillTakesHitsInsideIt ()
        {
            StaTestThread.Run(() =>
            {
                var button = new AJutButton { Width = 100, Height = 100, IsGhost = true, CustomShapeStretch = Stretch.Fill, CustomShape = Geometry.Parse(kTriangleShape) };
                LayOut(button);

                Assert.IsNotNull(VisualTreeHelper.HitTest(button, new Point(20, 20)), "Only a ghost's paint is see-through; it is still a button");
            });
        }

        // ===========[ Helper Methods ]===================================
        // The border the Dark Red accent derives for a button at rest
        private static ColorArgb DarkRedRestBorder () => InteractiveSurfaceColors.BuildFromAccent(Colors.DarkRed.ToColorArgb()).Normal.Border;

        // A measure and arrange applies the default style and template
        private static void LayOut (FrameworkElement element)
        {
            var host = new StackPanel();
            host.Children.Add(element);
            host.Measure(kLayoutSize);
            host.Arrange(new Rect(kLayoutSize));
            host.UpdateLayout();
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class HeldAJutButton : AJutButton
        {
            private readonly eManagedButtonState m_heldState;

            public HeldAJutButton (eManagedButtonState heldState)
            {
                m_heldState = heldState;
            }

            protected override eManagedButtonState CurrentState => m_heldState;
        }
    }
}
