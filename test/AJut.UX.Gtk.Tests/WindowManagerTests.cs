namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// WindowManager over real windows: what GTK tells it, and what it does with them. The rules it follows are WindowManagerBase's,
    /// tested in AJut.UX.Tests.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class WindowManagerTests
    {
        private readonly List<Gtk.Window> m_windows = new List<Gtk.Window>();
        private ErrorLog m_errors;
        private WindowManager m_manager;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_manager?.Dispose();
                m_windows.ForEach(w => w.Destroy());
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        public void Order_FollowsWhicheverWindowBecomesActive ()
        {
            Gtk.Window root = this.Open("Root");
            Gtk.Window first = this.Open("First");
            Gtk.Window second = this.Open("Second");
            this.Manage(root, first, second);

            this.Activate(first);
            this.AssertOrder("First", "Second", "Root");
            this.Activate(root);
            this.AssertOrder("Root", "First", "Second");
        }

        [TestMethod]
        public void Track_MakesAChildTransientForTheRoot_AndStopTrackingPutsItBack ()
        {
            Gtk.Window root = this.Open("Root");
            Gtk.Window owner = this.Open("Owner");
            Gtk.Window child = this.Open("Child");
            GtkTestThread.Run(() => child.SetTransientFor(owner));
            this.Manage(root, child);
            Assert.AreSame(root, GtkTestThread.Run(child.GetTransientFor));

            GtkTestThread.Run(() => m_manager.StopTracking(child));
            Assert.AreSame(owner, GtkTestThread.Run(child.GetTransientFor));
        }

        [TestMethod]
        public void RootActivationDeactivation_AppLeftAndComeBackTo_HidesTheChildrenAndShowsThemWhereTheyWere ()
        {
            Gtk.Window root = this.Open("Root");
            Gtk.Window child = this.Open("Child");
            Gtk.Window elsewhere = this.Open("Another app");
            this.Manage(root, child);
            GtkTestThread.Run(() => m_manager.ShowHideChildrenWhen = eChildWindowDisplayCoordinationStyle.RootActivationDeactivation);

            // 1. From one of its windows to the other is not leaving
            this.Activate(root);
            this.Activate(child);
            var place = new DockPoint(320, 240);
            GtkTestThread.Run(() => WindowPlacement.Current.Move(child, place));
            GtkTestThread.WaitUntil(() => FindPlace(child) == place, "the child is where it was put");
            this.Activate(root);
            Assert.IsTrue(GtkTestThread.Run(child.GetVisible));

            // 2. To a window it doesn't track is
            this.Activate(elsewhere);
            GtkTestThread.WaitUntil(() => !child.GetVisible(), "the child hid with the app in the background");
            Assert.IsTrue(GtkTestThread.Run(root.GetVisible));

            this.Activate(root);
            GtkTestThread.WaitUntil(child.GetMapped, "the child is back");
            GtkTestThread.WaitUntil(() => FindPlace(child) == place, "the child is back where it was");
        }

        [TestMethod]
        [DataRow(true, DisplayName = "The children close with it")]
        [DataRow(false, DisplayName = "The children are somebody else's to close")]
        public void RootClosed_LetsGoOfEverything (bool closesChildren)
        {
            Gtk.Window root = this.Open("Root");
            Gtk.Window child = this.Open("Child");
            this.Manage(root, child);
            GtkTestThread.Run(() => m_manager.CloseChildrenWithRoot = closesChildren);

            GtkTestThread.Run(root.Close);
            GtkTestThread.WaitUntil(() => m_manager.Root == null, "the manager let go of the root");
            Assert.AreEqual(!closesChildren, GtkTestThread.Run(child.GetRealized));
            Assert.AreEqual(0, GtkTestThread.Run(() => m_manager.Count));
        }

        [TestMethod]
        public void ChildClosed_IsNoLongerTracked ()
        {
            Gtk.Window root = this.Open("Root");
            Gtk.Window child = this.Open("Child");
            this.Manage(root, child);

            GtkTestThread.Run(child.Close);
            GtkTestThread.WaitUntil(() => m_manager.Count == 1, "only the root is left");
            Assert.AreSame(root, GtkTestThread.Run(() => m_manager[0]));
        }

        [TestMethod]
        public void WindowManager_DisposedWithItsWindowsStillOpen_IsLetGo ()
        {
            Gtk.Window root = this.Open("Root");
            Gtk.Window child = this.Open("Child");
            WeakReference manager = GtkTestThread.Run(() => MakeAndDispose(root, child));
            GtkTestThread.WaitUntil(() => _IsGone(manager), "the manager was collected while its windows are open");

            bool _IsGone (WeakReference target)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !target.IsAlive;
            }
        }

        // ===========[ Helper Methods ]===================================
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeAndDispose (Gtk.Window root, Gtk.Window child)
        {
            var manager = new WindowManager(root);
            manager.Track(child);
            manager.Dispose();
            return new WeakReference(manager);
        }

        private Gtk.Window Open (string title)
        {
            Gtk.Window window = GtkTestThread.Run(() =>
            {
                Gtk.Window made = Gtk.Window.New();
                made.SetTitle(title);
                made.SetDefaultSize(200, 120);
                made.Present();
                m_windows.Add(made);
                return made;
            });
            GtkTestThread.WaitUntil(window.GetMapped, $"{title} is showing");
            return window;
        }

        private void Manage (Gtk.Window root, params Gtk.Window[] children) => GtkTestThread.Run(() =>
        {
            m_manager = new WindowManager(root);
            foreach (Gtk.Window child in children)
            {
                Assert.IsTrue(m_manager.Track(child));
            }
        });

        // No window manager runs on the hidden display, so the X server is asked to make a window the active one
        private void Activate (Gtk.Window window)
        {
            ulong windowId = GtkTestThread.Run(() => GdkX11Native.GetWindowId(window.GetSurface()));
            HiddenDisplay.RunXDoTool("windowfocus", windowId.ToString());
            GtkTestThread.WaitUntil(window.GetIsActive, $"{window.GetTitle()} is the active window");
        }

        private void AssertOrder (params string[] titles)
        {
            CollectionAssert.AreEqual(titles, GtkTestThread.Run(() => m_manager.Select(w => w.GetTitle()).ToArray()));
        }

        private static DockPoint FindPlace (Gtk.Window window)
        {
            WindowPlacement.Current.TryGetPosition(window, out DockPoint place);
            return place;
        }
    }
}
