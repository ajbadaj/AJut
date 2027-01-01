namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Runtime.CompilerServices;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AJutShowRoomGtk;
    using AJutShowRoomGtk.UI;

    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The GTK showroom, opened for real: a page that can't be built, drawn or left again fails here</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ShowroomTests
    {
        private ErrorLog m_errors;
        private ShowroomWindow m_window;
        private string m_appDataRoot;

        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();

            // The app sets this up as it starts. The docking page keeps its layout under it.
            m_appDataRoot = Directory.CreateTempSubdirectory("ajut-gtk-tests-").FullName;
            AppStorage.SetAppDataRoot(m_appDataRoot);
            m_window = GtkTestThread.Run(() =>
            {
                ShowroomApp.StartTheming();
                ShowroomWindow window = ShowroomWindow.New();
                window.Present();
                return window;
            });
            GtkTestThread.WaitUntil(() => m_window.GetMapped() && (m_window.GetWidth() > 0), "the showroom is showing");
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window.Destroy();
                ShowroomApp.StopTheming();
                ThemedColors.UnloadTheme();
                ThemedColors.UsesTouchVariant = false;
                ThemedColors.ChosenIsDark = null;
            });
            Directory.Delete(m_appDataRoot, true);
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, DisplayName = "Themed, light")]
        [DataRow(true, true, DisplayName = "Themed, dark")]
        public void Showroom_EveryPage_OpensAndDraws (bool isThemed, bool isDark)
        {
            GtkTestThread.Run(() =>
            {
                ShowroomApp.UseThemes = isThemed;
                ShowroomApp.ThemeManager.ThemeConfiguration = isDark ? eAppThemeConfiguration.Dark : eAppThemeConfiguration.Light;
            });

            for (int area = 0; area < ShowroomAreas.All.Count; ++area)
            {
                GtkTestThread.Run(() => m_window.OpenArea(area));
                for (int page = 0; page < ShowroomAreas.All[area].Pages.Count; ++page)
                {
                    GtkTestThread.Run(() => m_window.OpenPage(area, page));
                    this.WaitForFrame(ShowroomAreas.All[area].Pages[page].Title);
                }
            }
        }

        [TestMethod]
        public void ThemeBar_StripAndCheckBoxesClicked_ChangeTheLook ()
        {
            Assert.IsTrue(GtkTestThread.Run(() => ThemedColors.IsThemeLoaded), "It starts out themed");

            HiddenPointer.Click(this.Find<ToggleStripItemButton>(item => item.Text == "Dark"));
            GtkTestThread.WaitUntil(() => ThemedColors.IsDark, "the Dark item made it dark");

            HiddenPointer.Click(this.Find<Gtk.CheckButton>(check => check.GetLabel() == "Touch"));
            GtkTestThread.WaitUntil(() => ThemedColors.UsesTouchVariant, "the Touch box turned touch on");

            HiddenPointer.Click(this.Find<Gtk.CheckButton>(check => check.GetLabel() == "AJut theme"));
            GtkTestThread.WaitUntil(() => !ThemedColors.IsThemeLoaded, "the AJut theme box turned the theme off");
            Assert.IsTrue(GtkTestThread.Run(() => ThemedColors.IsDark), "Unthemed, it is still dark");
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void AppThemingPage_EveryButtonClicked_DoesWhatItSays_AndLeavingUndoesIt (bool isThemed)
        {
            const string kHighlight = "AJut_Color_PrimaryHighlight";
            var orange = new ColorArgb(0xFF, 0xC4, 0x56, 0x0A);
            GtkTestThread.Run(() =>
            {
                ShowroomApp.UseThemes = isThemed;
                ShowroomApp.ThemeManager.ThemeConfiguration = eAppThemeConfiguration.Light;
            });
            this.OpenPage("App Theming");
            this.WaitForFrame("the page");

            // 1. The app's color, on a stock widget
            Gtk.Switch stockSwitch = this.Find<Gtk.Switch>(_ => true);
            this.ClickInPage(this.FindButton("Orange"));
            if (isThemed)
            {
                GtkTestThread.WaitUntil(() => ThemedColors.Get(kHighlight) == orange, "the highlight turned orange");
                GtkTestThread.WaitUntil(() => _Draws(stockSwitch, DrawnNodes.ColorText(orange)), "the switch turned orange");
            }

            // 2. The style rules: applied, a bad one, and taken away
            Gtk.Label word = this.Find<Gtk.Label>(label => label.HasCssClass("showroom-word"));
            ColorArgb before = GtkTestThread.Run(() => ReadColor(word));
            this.ClickInPage(this.FindButton("Apply"));
            this.WaitForText("In effect");
            Assert.AreEqual(GtkTestThread.Run(() => ThemedColors.Get("AJut_Brush_PrimaryHighlight")), GtkTestThread.Run(() => ReadColor(word)));
            GtkTestThread.Run(() => this.Find<Gtk.TextView>(view => view.GetEditable()).GetBuffer().SetText("label.showroom-word { colr: red; }", -1));
            this.ClickInPage(this.FindButton("Apply"));
            GtkTestThread.WaitUntil(() => m_errors.Read().Contains("colr", StringComparison.Ordinal), "the bad rule was reported");

            // That was meant to be there
            m_errors = new ErrorLog();
            this.ClickInPage(this.FindButton("Take away"));
            this.WaitForText("Not in effect");
            Assert.AreEqual(before, GtkTestThread.Run(() => ReadColor(word)));

            // 3. The panel
            ThemedView panel = this.Find<ThemedView>(view => view.BackgroundColorKey == "AJut_Brush_ControlBackground");
            this.ClickInPage(this.FindButton("Color"));
            GtkTestThread.WaitUntil(() => panel.BackgroundColor != null && _Draws(panel, DrawnNodes.ColorText(panel.BackgroundColor.Value)), "the panel took the color");
            this.ClickInPage(this.FindButton("Gradient"));
            GtkTestThread.WaitUntil(() => _Draws(panel, "linear-gradient"), "the panel took the gradient");
            this.ClickInPage(this.FindButton("Its key"));
            GtkTestThread.WaitUntil(() => _Draws(panel, DrawnNodes.ColorText(ThemedColors.Get(panel.BackgroundColorKey))), "the panel went back to its key");

            // 4. The handler through WeakRelay
            this.ClickInPage(this.Find<Gtk.Button>(button => button.GetLabel() == "Click to count"));
            this.WaitForText("Clicked: 1");

            GtkTestThread.Run(() => m_window.OpenArea(0));
            Assert.AreNotEqual(orange, GtkTestThread.Run(() => ThemedColors.Get("SystemAccentColor")), "Leaving put AJut's colors back");

            bool _Draws (Gtk.Widget widget, string text) => DrawnNodes.Read(widget).Contains(text, StringComparison.Ordinal);
        }

        [TestMethod]
        public void AppThemingPage_LeftWithItsRulesAndColorsOn_IsLetGo ()
        {
            WaitUntilCollected(_UseAndLeaveThePage());

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference _UseAndLeaveThePage ()
            {
                this.OpenPage("App Theming");
                this.WaitForFrame("the page");
                this.ClickInPage(this.FindButton("Orange"));
                this.ClickInPage(this.FindButton("Apply"));
                this.WaitForText("In effect");
                WeakReference page = GtkTestThread.Run(() => new WeakReference(this.FindButton("Apply")));
                GtkTestThread.Run(() => m_window.OpenArea(0));
                return page;
            }
        }

        [TestMethod]
        public void Showroom_PageLeft_IsLetGo ()
        {
            WaitUntilCollected(_OpenAndLeaveAPage());

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference _OpenAndLeaveAPage ()
            {
                GtkTestThread.Run(() => m_window.OpenPage(0, 0));
                this.WaitForFrame("the page");
                WeakReference page = GtkTestThread.Run(() => new WeakReference(this.Find<AJutButton>(button => button.Title == "Themed defaults")));
                GtkTestThread.Run(() => m_window.OpenArea(1));
                return page;
            }
        }

        // ===========[ Helper Methods ]===================================
        private static void WaitUntilCollected (WeakReference page)
        {
            GtkTestThread.WaitUntil(
                () =>
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    return !page.IsAlive;
                },
                "the page was collected once it was navigated away from"
            );
        }

        // Every widget is drawn in the frame after it is put in, so one whole frame is enough
        private void WaitForFrame (string what)
        {
            long before = GtkTestThread.Run(_CountFrames);
            GtkTestThread.Run(m_window.QueueDraw);
            GtkTestThread.WaitUntil(() => _CountFrames() > before + 1, $"{what} was drawn");

            long _CountFrames ()
            {
                m_window.QueueDraw();
                return m_window.GetFrameClock().GetFrameCounter();
            }
        }

        private void OpenPage (string title)
        {
            for (int area = 0; area < ShowroomAreas.All.Count; ++area)
            {
                for (int page = 0; page < ShowroomAreas.All[area].Pages.Count; ++page)
                {
                    if (ShowroomAreas.All[area].Pages[page].Title == title)
                    {
                        GtkTestThread.Run(() => m_window.OpenPage(area, page));
                        return;
                    }
                }
            }

            throw new InvalidOperationException($"The showroom has no page called {title}");
        }

        /// <summary>Scrolls the page to a widget, then clicks it</summary>
        private void ClickInPage (Gtk.Widget widget)
        {
            GtkTestThread.Run(() =>
            {
                var scroll = (Gtk.ScrolledWindow)widget.GetAncestor(Gtk.ScrolledWindow.GetGType());
                Gtk.Widget document = scroll.GetChild();
                using (var top = new Graphene.Point { X = 0f, Y = 0f })
                {
                    widget.ComputePoint(document, top, out Graphene.Point inDocument);
                    double middle = inDocument.Y + scroll.GetVadjustment().GetValue() - (scroll.GetHeight() / 2.0);
                    scroll.GetVadjustment().SetValue(middle);
                }
            });
            this.WaitForFrame("the page where it was scrolled to");
            HiddenPointer.Click(widget);
        }

        private AJutButton FindButton (string title) => this.Find<AJutButton>(button => button.Title == title);

        private void WaitForText (string text) => GtkTestThread.WaitUntil(() => FindIn<Gtk.Label>(m_window, label => label.GetText() == text) != null, $"a label says '{text}'");

        private static ColorArgb ReadColor (Gtk.Widget widget)
        {
            widget.GetColor(out Gdk.RGBA color);
            using (color)
            {
                return color.ToColorArgb();
            }
        }

        private T Find<T> (Predicate<T> isMatch)
            where T : Gtk.Widget
        {
            return GtkTestThread.Run(() => FindIn(m_window, isMatch)) ?? throw new InvalidOperationException($"No {typeof(T).Name} like that is in the showroom");
        }

        private static T FindIn<T> (Gtk.Widget widget, Predicate<T> isMatch)
            where T : Gtk.Widget
        {
            if (widget is T match && isMatch(match))
            {
                return match;
            }

            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (FindIn(child, isMatch) is T found)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
