namespace AJut.UX.Tests
{
    using System.Windows.Media;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WPF AutoBrushBorder derives its border and its content's foreground from its Background. WPF objects need an STA
    /// thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfAutoBrushBorderTests
    {
        [TestMethod]
        public void WpfAutoBrushBorder_DarkBackground_DerivesLightTextAndAVisibleBorder ()
        {
            StaTestThread.Run(() =>
            {
                var border = new AutoBrushBorder { Background = new SolidColorBrush(Colors.DarkRed) };

                Assert.AreEqual(Colors.White, ((SolidColorBrush)border.EffectiveForeground).Color);
                Assert.AreNotEqual(Colors.DarkRed, ((SolidColorBrush)border.EffectiveBorderBrush).Color, "The border sits a step off the background so the edge shows");
            });
        }

        [TestMethod]
        public void WpfAutoBrushBorder_BackgroundChanged_Rederives ()
        {
            StaTestThread.Run(() =>
            {
                var border = new AutoBrushBorder { Background = new SolidColorBrush(Colors.DarkRed) };
                border.Background = new SolidColorBrush(Colors.Gold);

                Assert.AreEqual(Colors.Black, ((SolidColorBrush)border.EffectiveForeground).Color, "A theme swapping the background brush has to flip the text with it");
            });
        }

        [TestMethod]
        public void WpfAutoBrushBorder_SetBorderBrush_IsNotWhatItDraws ()
        {
            StaTestThread.Run(() =>
            {
                var border = new AutoBrushBorder
                {
                    Background = new SolidColorBrush(Colors.DarkRed),
                    BorderBrush = new SolidColorBrush(Colors.Lime),
                };

                Assert.AreNotEqual(Colors.Lime, ((SolidColorBrush)border.EffectiveBorderBrush).Color, "The border brush is derived, not an option");
            });
        }

        [TestMethod]
        public void WpfAutoBrushBorder_NothingToDeriveFrom_FallsBackToItsForegroundAndNoBorder ()
        {
            StaTestThread.Run(() =>
            {
                var foreground = new SolidColorBrush(Colors.Navy);
                var border = new AutoBrushBorder { Background = Brushes.Transparent, Foreground = foreground };

                Assert.AreSame(foreground, border.EffectiveForeground);
                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)border.EffectiveBorderBrush).Color);

                border.Background = null;
                Assert.AreSame(foreground, border.EffectiveForeground, "No background at all falls back the same way");
            });
        }

        [TestMethod]
        public void WpfAutoBrushBorder_GradientBackground_DerivesFromTheWholeGradient ()
        {
            StaTestThread.Run(() =>
            {
                // Mostly dark: two near black stops and one white, so the text has to be light even though one end is white
                var gradient = new LinearGradientBrush();
                gradient.GradientStops.Add(new GradientStop(Colors.Black, 0.0));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(0x10, 0x10, 0x10), 0.5));
                gradient.GradientStops.Add(new GradientStop(Colors.White, 1.0));

                var border = new AutoBrushBorder { Background = gradient };
                Assert.AreEqual(Colors.White, ((SolidColorBrush)border.EffectiveForeground).Color);
            });
        }
    }
}
