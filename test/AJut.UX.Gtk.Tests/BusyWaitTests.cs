namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// BusyWait beside what it blocks: where the spinner goes, what a click and a scroll reach while it covers a page and once it
    /// has stopped, and what it leaves behind.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class BusyWaitTests
    {
        private const string kWheelDown = "5";

        private ErrorLog m_errors;
        private TestWindow m_window;
        private BusyWait m_busy;
        private AJutButton m_covered;
        private AJutButton m_other;
        private int m_coveredClicks;
        private int m_otherClicks;
        private int m_pageClicks;
        private int m_pageScrolls;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ThemedColors.UnloadTheme();
                ThemedColors.ChosenIsDark = null;
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Inline ]===================================
        [TestMethod]
        [DataRow(eBusyWaitSpinnerDock.Left, -1, 0)]
        [DataRow(eBusyWaitSpinnerDock.Right, 1, 0)]
        [DataRow(eBusyWaitSpinnerDock.Top, 0, -1)]
        [DataRow(eBusyWaitSpinnerDock.Bottom, 0, 1)]
        public void SpinnerDock_PutsTheSpinnerOnThatSide_InTheMiddleOfTheOther (eBusyWaitSpinnerDock dock, int across, int down)
        {
            this.ShowInline(busy => busy.SpinnerDock = dock);
            GtkTestThread.Run(() =>
            {
                Place spinner = FindPlace(m_busy.Spinner);
                Place text = FindPlace(m_busy.TextLabel);
                Assert.AreEqual(MobileLook.BusyWait.SpinnerSize, spinner.Width);
                if (across != 0)
                {
                    Assert.AreEqual(MobileLook.BusyWait.SpinnerSpacing, across < 0 ? text.X - spinner.Right : spinner.X - text.Right, 1.0);
                    Assert.AreEqual(text.MiddleY, spinner.MiddleY, 1.0);
                }
                else
                {
                    Assert.AreEqual(MobileLook.BusyWait.SpinnerSpacing, down < 0 ? text.Y - spinner.Bottom : spinner.Y - text.Bottom, 1.0);
                    Assert.AreEqual(text.MiddleX, spinner.MiddleX, 1.0);
                }
            });
        }

        [TestMethod]
        public void Stopped_KeepsTheTextWhereItWas ()
        {
            this.ShowInline(busy =>
            {
                busy.SpinnerDock = eBusyWaitSpinnerDock.Left;
                busy.IsSpinning = true;
            });
            Place before = GtkTestThread.Run(() => FindPlace(m_busy.TextLabel));
            GtkTestThread.Run(() => m_busy.IsSpinning = false);
            this.WaitForLayout();
            Assert.AreEqual(before, GtkTestThread.Run(() => FindPlace(m_busy.TextLabel)));
            Assert.IsFalse(GtkTestThread.Run(m_busy.Spinner.GetSpinning));
        }

        [TestMethod]
        [DataRow(8.0, DisplayName = "Smaller than GTK's least")]
        [DataRow(60.0, DisplayName = "Large")]
        public void SpinnerSize_IsTheSizeItShowsAt (double size)
        {
            this.ShowInline(busy => busy.SpinnerSize = size);
            Assert.AreEqual(size, GtkTestThread.Run(() => FindPlace(m_busy.Spinner).Width), 0.01);
        }

        [TestMethod]
        public void TextTooLongForItsRoom_WrapsBesideTheSpinner ()
        {
            const int kRoom = 160;

            GtkTestThread.Run(() =>
            {
                m_busy = BusyWait.New();
                m_busy.IsSpinning = false;
                m_busy.Text = "Reading every file in the folder, which can take a while";
                m_window = new TestWindow(TightRoom.New(m_busy, Gtk.Orientation.Horizontal, kRoom));
            });
            GtkTestThread.WaitUntil(() => m_busy.GetMapped() && (m_busy.GetWidth() == kRoom), "it is showing in its room");
            GtkTestThread.Run(() =>
            {
                Assert.IsGreaterThan(1, m_busy.TextLabel.GetLayout().GetLineCount());
                Place text = FindPlace(m_busy.TextLabel);
                Place spinner = FindPlace(m_busy.Spinner);
                Assert.IsGreaterThanOrEqualTo(0.0, text.X);
                Assert.IsLessThanOrEqualTo((double)kRoom, spinner.Right);
                Assert.IsLessThanOrEqualTo(m_busy.GetHeight(), text.Bottom);
                Assert.AreEqual(MobileLook.BusyWait.SpinnerSpacing, spinner.X - text.Right, 1.0);
            });
        }

        // ===========[ As an overlay ]===================================
        [TestMethod]
        [DataRow(false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, DisplayName = "Themed, light")]
        [DataRow(true, true, DisplayName = "Themed, dark")]
        public void SpinningOverlay_KeepsClicksAndScrollsFromThePage_AndStoppedLetsThemThrough (bool isThemed, bool isDark)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                ThemedColors.ChosenIsDark = isDark;
            });
            this.ShowOverPage();
            HiddenPointer.Click(m_covered);
            GtkTestThread.WaitUntil(() => m_coveredClicks == 1, "stopped, the overlay let the click through");

            // Neither moves the pointer, so the overlay has to be found where the button just was
            GtkTestThread.Run(() => m_busy.IsSpinning = true);
            this.WaitForLayout();
            HiddenDisplay.RunXDoTool("click", "1");
            HiddenDisplay.RunXDoTool("click", kWheelDown);
            this.ClickTheOther();
            Assert.AreEqual(1, m_coveredClicks, "The page under it heard nothing");
            Assert.AreEqual(0, m_pageClicks, "Nor what they are both in");
            Assert.AreEqual(0, m_pageScrolls);

            HiddenPointer.MoveTo(m_covered);
            GtkTestThread.Run(() => m_busy.IsSpinning = false);
            this.WaitForLayout();
            HiddenDisplay.RunXDoTool("click", kWheelDown);
            HiddenDisplay.RunXDoTool("click", "1");
            GtkTestThread.WaitUntil(() => (m_coveredClicks == 2) && (m_pageScrolls == 1), "stopped again, it let both through");
        }

        [TestMethod]
        public void ButtonThatStartsTheWork_ClickedTwice_StartsItOnce ()
        {
            this.ShowOverPage();
            GtkTestThread.Run(() => m_covered.Clicked += (sender, e) => m_busy.IsSpinning = true);
            HiddenPointer.Click(m_covered);
            GtkTestThread.WaitUntil(() => m_busy.IsSpinning, "the work started");
            this.WaitForLayout();
            HiddenDisplay.RunXDoTool("click", "1");
            this.ClickTheOther();
            Assert.AreEqual(1, m_coveredClicks);
        }

        [TestMethod]
        public void StoppedOverlay_DrawsNothing_AndGivesBackTheBackgroundItReplaced ()
        {
            const string kOwnBackground = "AJut_Brush_PanelBackground";

            this.ShowOverPage();
            GtkTestThread.Run(() =>
            {
                m_busy.BackgroundColorKey = null;
                Assert.AreEqual(String.Empty, DrawnNodes.Read(m_busy));

                m_busy.IsOverlay = false;
                m_busy.BackgroundColorKey = kOwnBackground;
                m_busy.IsOverlay = true;
                m_busy.IsSpinning = true;
                Assert.AreNotEqual(kOwnBackground, m_busy.BackgroundColorKey);
                m_busy.IsSpinning = false;
                Assert.AreEqual(kOwnBackground, m_busy.BackgroundColorKey);
                m_busy.BackgroundColorKey = null;
            });
        }

        // ===========[ Letting go ]===================================
        [TestMethod]
        public void Control_OutOfItsWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(
                () =>
                {
                    BusyWait busy = BusyWait.New();
                    busy.Text = "Saving...";
                    busy.IsOverlay = true;
                    return busy;
                },
                busy => HiddenPointer.Click(busy)
            );
        }

        // ===========[ Helper Methods ]===================================
        // Stopped unless the test says otherwise: a turning spinner takes up more room at some angles than at others
        private void ShowInline (Action<BusyWait> style)
        {
            GtkTestThread.Run(() =>
            {
                m_busy = BusyWait.New();
                m_busy.Text = "Loading";
                m_busy.IsSpinning = false;
                style(m_busy);
                m_window = new TestWindow(m_busy);
            });
            this.WaitForLayout();
        }

        // A button on a page, in something that listens to clicks and scrolls itself, with a stopped overlay laid over it. The other button
        //  is out of the overlay's reach.
        private void ShowOverPage ()
        {
            const int kPageLength = 200;

            GtkTestThread.Run(() =>
            {
                m_covered = AJutButton.New();
                m_covered.Title = "Save";
                m_covered.Clicked += (sender, e) => ++m_coveredClicks;
                m_covered.SetHalign(Gtk.Align.Center);
                m_covered.SetValign(Gtk.Align.Center);

                m_busy = BusyWait.New();
                m_busy.Text = "Saving...";
                m_busy.IsOverlay = true;
                m_busy.IsSpinning = false;

                Gtk.Overlay page = Gtk.Overlay.New();
                page.SetSizeRequest(kPageLength, kPageLength);
                page.SetChild(m_covered);
                page.AddOverlay(m_busy);

                Gtk.GestureClick click = Gtk.GestureClick.New();
                click.OnPressed += (sender, e) => ++m_pageClicks;
                page.AddController(click);
                Gtk.EventControllerScroll scroll = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.BothAxes);
                scroll.OnScroll += (sender, e) =>
                {
                    ++m_pageScrolls;
                    return false;
                };
                page.AddController(scroll);

                m_other = AJutButton.New();
                m_other.Title = "Other";
                m_other.Clicked += (sender, e) => ++m_otherClicks;
                m_window = new TestWindow(page, m_other);
            });
            this.WaitForLayout();
        }

        // Events come in order, so once this one is in, so is everything before it
        private void ClickTheOther ()
        {
            int before = m_otherClicks;
            HiddenPointer.Click(m_other);
            GtkTestThread.WaitUntil(() => m_otherClicks == before + 1, "the button beside the page still works");
        }

        private void WaitForLayout ()
        {
            GtkTestThread.WaitUntil(() => m_busy.GetMapped() && (m_busy.GetWidth() > 0), "it is showing");
            int frames = 0;
            GtkTestThread.Run(() => m_busy.AddTickCallback((widget, clock) => ++frames < 2));
            GtkTestThread.WaitUntil(() => frames >= 2, "a frame has gone by");
        }

        private static Place FindPlace (Gtk.Widget child)
        {
            Gtk.Widget parent = child.GetParent();
            Assert.IsTrue(child.ComputeBounds(parent, out Graphene.Rect bounds));
            using (bounds)
            {
                return new Place(bounds.GetX(), bounds.GetY(), bounds.GetWidth(), bounds.GetHeight());
            }
        }

        // ===========[ Subclasses/structs ]===================================
        private readonly record struct Place (double X, double Y, double Width, double Height)
        {
            public double Right => this.X + this.Width;
            public double Bottom => this.Y + this.Height;
            public double MiddleX => this.X + (this.Width / 2.0);
            public double MiddleY => this.Y + (this.Height / 2.0);
        }
    }
}
