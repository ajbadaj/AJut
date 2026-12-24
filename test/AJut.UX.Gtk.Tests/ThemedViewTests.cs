namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>ThemedView with something in it: the size it takes, and that what is in it still works</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ThemedViewTests
    {
        private const string kGradientKey = "AJut_Brush_PopOutControlBackground";

        private ErrorLog m_errors;
        private TestWindow m_window;

        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();
            GtkTestThread.Run(() => ThemedColors.SetUnthemedDefault(kGradientKey, new ColorArgb(0xFF, 1, 2, 3), new ColorArgb(0xFF, 4, 5, 6)));
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ThemedColors.UnloadTheme();
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed, one color")]
        [DataRow(true, DisplayName = "Themed, a gradient")]
        public void ThemedView_ButtonInIt_GetsItsMarginsAndItsClicks (bool isThemed)
        {
            const int kMargin = 10;
            int clicks = 0;
            AJutButton button = GtkTestThread.Run(AJutButton.New);
            ThemedView panel = GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                Assert.AreEqual(isThemed, ThemedColors.TryGetThemedGradient(kGradientKey, out IReadOnlyList<AJutGradientStop> _));
                button.Title = "In a panel";
                button.SetMarginStart(kMargin);
                button.SetMarginEnd(kMargin);
                button.Clicked += (sender, e) => ++clicks;

                ThemedView panel = MakePanel(button);
                m_window = new TestWindow(panel);
                return panel;
            });

            HiddenPointer.Click(button);
            GtkTestThread.WaitUntil(() => clicks == 1, "the button in the panel clicked");
            Assert.AreEqual(GtkTestThread.Run(button.GetWidth) + (2 * kMargin), GtkTestThread.Run(panel.GetWidth));
        }

        [TestMethod]
        public void Child_Replaced_LetsGoOfTheFirst () => GtkTestThread.Run(() =>
        {
            Gtk.Label first = Gtk.Label.New("First");
            Gtk.Label second = Gtk.Label.New("Second");
            ThemedView panel = MakePanel(first);
            panel.Child = second;

            Assert.IsNull(first.GetParent());
            Assert.AreSame(panel, second.GetParent());
            panel.Child = null;
            Assert.IsNull(second.GetParent());
        });

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Background_ColorThenGradientThenNull_EachIsDrawnAndItGoesBackToTheKey (bool isThemed)
        {
            var color = new ColorArgb(0xFF, 10, 20, 30);
            var top = new ColorArgb(0xFF, 40, 50, 60);
            var bottom = new ColorArgb(0xFF, 70, 80, 90);
            const string kSolidKey = "ButtonBackground";
            ThemedView panel = GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                ThemedView panel = ThemedView.New();
                panel.BackgroundColorKey = kSolidKey;
                panel.Child = Gtk.Label.New("In a panel");
                m_window = new TestWindow(panel);
                return panel;
            });
            string keyColor = GtkTestThread.Run(() => DrawnNodes.ColorText(ThemedColors.Get(kSolidKey)));
            _WaitFor("the key", keyColor);

            _Set(() => panel.BackgroundColor = color);
            _WaitFor("the color", DrawnNodes.ColorText(color));
            _Set(() => panel.BackgroundGradient = [new AJutGradientStop(0.0, top), new AJutGradientStop(1.0, bottom)]);
            _WaitFor("the gradient", "linear-gradient", DrawnNodes.ColorText(top), DrawnNodes.ColorText(bottom));
            Assert.IsNull(GtkTestThread.Run(() => panel.BackgroundColor), "The gradient took its place");
            _Set(() => panel.BackgroundGradient = null);
            _WaitFor("the key again", keyColor);

            _Set(() => panel.BackgroundGradient = [new AJutGradientStop(0.0, top), new AJutGradientStop(1.0, bottom)]);
            _Set(() => panel.BackgroundColor = color);
            Assert.IsNull(GtkTestThread.Run(() => panel.BackgroundGradient), "The color took its place");
            _Set(() => panel.BackgroundColor = null);
            _WaitFor("the key once more", keyColor);
            Assert.AreEqual(kSolidKey, GtkTestThread.Run(() => panel.BackgroundColorKey));

            void _Set (Action change) => GtkTestThread.Run(change);
            void _WaitFor (string what, params string[] drawn)
            {
                GtkTestThread.WaitUntil(() => drawn.All(text => DrawnNodes.Read(panel).Contains(text, StringComparison.Ordinal)), $"the panel was drawn in {what}");
            }
        }

        [TestMethod]
        public void BorderColor_SetThenNull_GoesBackToTheKey ()
        {
            var color = new ColorArgb(0xFF, 10, 20, 30);
            ThemedView panel = GtkTestThread.Run(() =>
            {
                ThemedView panel = MakePanel(Gtk.Label.New("In a panel"));
                panel.BorderColor = color;
                m_window = new TestWindow(panel);
                return panel;
            });
            GtkTestThread.WaitUntil(() => _IsDrawn(color), "the border was drawn in the color");
            GtkTestThread.Run(() => panel.BorderColor = null);
            GtkTestThread.WaitUntil(() => !_IsDrawn(color) && _IsDrawn(ThemedColors.Get("ButtonBorderBrush")), "the border was drawn in the key's color");

            bool _IsDrawn (ColorArgb expected) => DrawnNodes.Read(panel).Contains(DrawnNodes.ColorText(expected), StringComparison.Ordinal);
        }

        [TestMethod]
        public void BackgroundGradient_InAnyOrderOrOneStop_IsMadeDrawable () => GtkTestThread.Run(() =>
        {
            var first = new AJutGradientStop(0.5, new ColorArgb(0xFF, 1, 1, 1));
            var second = new AJutGradientStop(0.5, new ColorArgb(0xFF, 2, 2, 2));
            var top = new AJutGradientStop(0.0, new ColorArgb(0xFF, 3, 3, 3));
            ThemedView panel = ThemedView.New();

            var stops = new List<AJutGradientStop> { first, second, top };
            panel.BackgroundGradient = stops;
            stops.Clear();
            CollectionAssert.AreEqual(new[] { top, first, second }, panel.BackgroundGradient.ToArray(), "In order, and two in one place as they were given");

            panel.BackgroundGradient = [first];
            CollectionAssert.AreEqual(new[] { first, first }, panel.BackgroundGradient.ToArray());
        });

        [TestMethod]
        public void BackgroundGradient_BadStops_AreReportedAndTheRestAreDrawn ()
        {
            var color = new ColorArgb(0xFF, 1, 2, 3);
            var otherColor = new ColorArgb(0xFF, 4, 5, 6);
            var errors = new ErrorLog();
            ThemedView panel = GtkTestThread.Run(() =>
            {
                ThemedView panel = MakePanel(Gtk.Label.New("In a panel"));
                panel.BackgroundGradient = [new AJutGradientStop(Double.NaN, color), new AJutGradientStop(-3.0, color), new AJutGradientStop(Double.PositiveInfinity, otherColor)];
                m_window = new TestWindow(panel);
                return panel;
            });
            CollectionAssert.AreEqual(new[] { 0.0, 1.0 }, GtkTestThread.Run(() => panel.BackgroundGradient.Select(stop => stop.Offset).ToArray()));
            GtkTestThread.WaitUntil(() => DrawnNodes.Read(panel).Contains("linear-gradient", StringComparison.Ordinal), "what is left was drawn");

            GtkTestThread.Run(() =>
            {
                panel.BackgroundGradient = [];
                Assert.IsNull(panel.BackgroundGradient);
                panel.BackgroundGradient = [new AJutGradientStop(Double.NaN, color)];
                Assert.IsNull(panel.BackgroundGradient);
            });
            string logged = errors.Read();
            StringAssert.Contains(logged, "no number for its offset");
            StringAssert.Contains(logged, "outside 0 to 1");
            StringAssert.Contains(logged, "no stops to draw");

            // Those were meant to be there
            m_errors = new ErrorLog();
        }

        [TestMethod]
        public void ThemedView_OutOfItsWindow_IsLetGo () => CollectionCheck.IsLetGo(() => MakePanel(AJutButton.New()));

        // ===========[ Helper Methods ]===================================
        private static ThemedView MakePanel (Gtk.Widget child)
        {
            ThemedView panel = ThemedView.New();
            panel.BackgroundColorKey = kGradientKey;
            panel.BorderColorKey = "ButtonBorderBrush";
            panel.BorderThickness = 1.0;
            panel.CornerRadius = 6.0;
            panel.Child = child;
            return panel;
        }
    }
}
