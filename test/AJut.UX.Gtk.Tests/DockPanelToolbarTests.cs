namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.ContentFlows;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The panel toolbar on GTK, beside a real dock and worked with a real pointer and keyboard. Which panel types get a button, and
    /// what a click asks for, is DockPanelToolbarController's, tested in AJut.UX.Tests.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class DockPanelToolbarTests
    {
        private const int kAdd = 0;
        private const int kShowHide = 1;

        private ErrorLog m_errors;
        private Gtk.Window m_window;
        private Gtk.Box m_content;
        private DockingManager m_docking;
        private DockZoneView m_root;
        private DockPanelToolbarView m_toolbar;

        // ===========[ Setup/Construction/Teardown ]===================================
        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                m_window = Gtk.Window.New();
                m_window.SetDefaultSize(700, 500);
                m_docking = new DockingManager(m_window, "toolbar-tests", Path.Combine(Path.GetTempPath(), "ajut-toolbar-tests-unused.layout"));
                m_docking.RegisterDisplayFactory<ShowRoomPanel>(ShowRoomPanel.New);
                m_docking.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(new DockPanelRegistrationRules { SingleInstanceOnly = true }, SingleInstanceShowRoomPanel.New);
                m_root = m_docking.CreateRootDockZone();
                m_toolbar = MakeToolbar(m_docking);
                m_content = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
                m_content.Append(m_toolbar);
                m_content.Append(m_root);
                m_window.SetChild(m_content);
            });
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_docking.Dispose();
                m_window.Destroy();
                ThemedColors.UnloadTheme();
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Buttons ]===================================
        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Buttons_Clicked_AddAPanel_AndShowAndHideTheOnlyOne (bool isThemed)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }
            });
            this.Show();

            HiddenPointer.Click(this.Button(kAdd));
            HiddenPointer.Click(this.Button(kAdd));
            GtkTestThread.WaitUntil(() => this.Count<ShowRoomPanel>() == 2, "each click on the add button added a panel");
            this.AssertShowHideIs(false);

            HiddenPointer.Click(this.Button(kShowHide));
            GtkTestThread.WaitUntil(() => this.Count<SingleInstanceShowRoomPanel>() == 1, "the toggle showed its panel");
            this.AssertShowHideIs(true);

            HiddenPointer.Click(this.Button(kShowHide));
            GtkTestThread.WaitUntil(() => this.Count<SingleInstanceShowRoomPanel>() == 0, "the toggle hid its panel");
            this.AssertShowHideIs(false);
        }

        [TestMethod]
        public void ShowHideToggle_SpacePressedWithTheFocus_ShowsItsPanel ()
        {
            this.Show();
            HiddenKeyboard.Focus(this.Button(kShowHide));
            HiddenKeyboard.Tap("space");
            GtkTestThread.WaitUntil(() => this.Count<SingleInstanceShowRoomPanel>() == 1, "the panel shows");
            this.AssertShowHideIs(true);
        }

        [TestMethod]
        public void ShowHideToggle_PanelClosedByItsOwnX_TurnsOff ()
        {
            this.Show();
            HiddenPointer.Click(this.Button(kShowHide));
            GtkTestThread.WaitUntil(() => m_root.Leaf?.Header.GetMapped() == true, "the panel shows");
            HiddenPointer.Click(GtkTestThread.Run(() => m_root.Leaf.Header.GetFirstChild()));
            GtkTestThread.WaitUntil(() => this.Count<SingleInstanceShowRoomPanel>() == 0, "the panel went");
            this.AssertShowHideIs(false);
        }

        [TestMethod]
        public void ShowHideToggle_PanelRefusesToClose_StaysOn ()
        {
            const int kRefuser = 2;

            GtkTestThread.Run(() => m_docking.RegisterDisplayFactory<HiddenInfraShowRoomPanel>(new DockPanelRegistrationRules { SingleInstanceOnly = true }, HiddenInfraShowRoomPanel.New));
            this.Show();
            HiddenPointer.Click(this.Button(kRefuser));
            GtkTestThread.WaitUntil(() => this.Count<HiddenInfraShowRoomPanel>() == 1, "the panel shows");
            GtkTestThread.Run(() => m_docking.EnumerateDisplays().OfType<HiddenInfraShowRoomPanel>().Single().IsBlockingClose = true);

            // The add button after it says that the click on the toggle has been through
            HiddenPointer.Click(this.Button(kRefuser));
            HiddenPointer.Click(this.Button(kAdd));
            GtkTestThread.WaitUntil(() => this.Count<ShowRoomPanel>() == 1, "the click after it arrived");
            Assert.AreEqual(1, GtkTestThread.Run(this.Count<HiddenInfraShowRoomPanel>));
            Assert.IsTrue(GtkTestThread.Run(() => ((DockPanelShowHideToggleButton)m_toolbar.ButtonViews[kRefuser]).IsChecked));
        }

        [TestMethod]
        public void Button_WithAShortLabel_IsStillBigEnoughToHit ()
        {
            DockPanelAddButton button = GtkTestThread.Run(DockPanelAddButton.New);
            GtkTestThread.Run(() =>
            {
                button.Title = "i";
                button.Measure(Gtk.Orientation.Horizontal, -1, out int width, out int _, out int _, out int _);
                button.Measure(Gtk.Orientation.Vertical, -1, out int height, out int _, out int _, out int _);
                Assert.AreEqual(28, width);
                Assert.AreEqual(28, height);
            });
        }

        // ===========[ In and out of a window ]===================================
        [TestMethod]
        public void Toolbar_TakenOutAndPutBack_CatchesUpWithWhatWasRegistered ()
        {
            this.Show();
            Assert.AreEqual(2, GtkTestThread.Run(() => m_toolbar.ButtonViews.Count));
            GtkTestThread.Run(() =>
            {
                m_content.Remove(m_toolbar);
                m_docking.RegisterDisplayFactory<HiddenInfraShowRoomPanel>(HiddenInfraShowRoomPanel.New);
                Assert.AreEqual(2, m_toolbar.ButtonViews.Count, "Out of the window it follows nothing");
                m_content.Prepend(m_toolbar);
            });
            GtkTestThread.WaitUntil(() => m_toolbar.ButtonViews.Count == 3, "it caught up once it was back");

            HiddenPointer.Click(this.Button(2));
            GtkTestThread.WaitUntil(() => this.Count<HiddenInfraShowRoomPanel>() == 1, "the new button works");
        }

        [TestMethod]
        public void Toolbar_Dropped_IsLetGo_ThoughItsManagerLivesOn ()
        {
            CollectionCheck.IsLetGo(() => MakeToolbar(m_docking), toolbar => HiddenPointer.Click(GtkTestThread.Run(() => toolbar.ButtonViews[kShowHide])));
        }

        [TestMethod]
        public void Toolbar_NeverShown_IsLetGo_ThoughItsManagerLivesOn ()
        {
            WeakReference toolbar = GtkTestThread.Run(_MakeAndDrop);
            GtkTestThread.WaitUntil(() => _IsGone(toolbar), "the toolbar was collected");

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference _MakeAndDrop () => new WeakReference(MakeToolbar(m_docking));

            bool _IsGone (WeakReference target)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !target.IsAlive;
            }
        }

        // ===========[ Helper Methods ]===================================
        private static DockPanelToolbarView MakeToolbar (DockingManager docking)
        {
            DockPanelToolbarView toolbar = DockPanelToolbarView.New();
            toolbar.SetHalign(Gtk.Align.Start);
            toolbar.DockingManager = docking;
            return toolbar;
        }

        private void Show ()
        {
            GtkTestThread.Run(m_window.Present);
            GtkTestThread.WaitUntil(() => m_toolbar.GetMapped() && (m_toolbar.GetWidth() > 0) && (m_root.GetWidth() > 0), "the toolbar and the dock are showing");
        }

        private DockPanelToolbarButton Button (int index) => GtkTestThread.Run(() => m_toolbar.ButtonViews[index]);
        private int Count<T> () => m_docking.EnumerateDisplays().Count(d => d.GetType() == typeof(T));

        private void AssertShowHideIs (bool isOn) => GtkTestThread.Run(() =>
        {
            var toggle = (DockPanelShowHideToggleButton)m_toolbar.ButtonViews[kShowHide];
            Assert.AreEqual(isOn, toggle.IsChecked);
            Assert.IsNull(GtkAccessibleNative.CheckPressed(toggle, isOn));
        });
    }
}
