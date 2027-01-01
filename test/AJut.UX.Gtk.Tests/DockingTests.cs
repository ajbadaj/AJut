namespace AJut.UX.Tests
{
    using System;
    using System.ComponentModel;
    using System.IO;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.Tree;
    using AJut.TypeManagement;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.ContentFlows;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Docking on GTK, worked with a real pointer: tabs, closing, dragging between zones and windows, tearing off, and loading what
    /// the WinUI3 showroom saved. What the dock tree does by itself is tested in AJut.UX.Tests.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class DockingTests
    {
        private const string kRootGroup = "TestDockZone";
        private const int kWidth = 700;
        private const int kHeight = 500;

        private ErrorLog m_errors;
        private Gtk.Window m_window;
        private DockingManager m_docking;
        private DockZoneView m_root;

        // ===========[ Setup/Construction/Teardown ]===================================
        [ClassInitialize]
        public static void RegisterPanelTypes (TestContext _)
        {
            _Register<ShowRoomPanel>();
            _Register<SingleInstanceShowRoomPanel>();
            _Register<HiddenInfraShowRoomPanel>();
            _Register<ShowRoomPanelState>();

            void _Register<T> () => TypeIdRegistrar.RegisterTypeId<T>(TypeIdRegistrar.GetTypeIdFor<T>());
        }

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            // A test that failed partway through a drag leaves the button down for the next one
            HiddenPointer.Release();
            GtkTestThread.Run(() =>
            {
                m_docking?.Dispose();
                m_window?.Destroy();
                ThemedColors.UnloadTheme();
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Tabs and panels ]===================================
        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Tab_Clicked_ShowsItsPanel_AndItsXClosesIt (bool isThemed)
        {
            ShowRoomPanel[] panels = this.Open(isThemed, "One", "Two", "Three");
            HiddenPointer.Click(this.Tab(1));
            GtkTestThread.WaitUntil(() => m_root.ViewModel.SelectedIndex == 1 && panels[1].GetMapped(), "the second panel shows");
            Assert.IsFalse(GtkTestThread.Run(panels[0].GetMapped));
            Assert.AreEqual("Two", GtkTestThread.Run(() => m_root.Leaf.Header.Title));

            HiddenPointer.Click(GtkTestThread.Run(() => this.Tab(2).GetFirstChild()));
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 2, "the third panel closed");
            Assert.AreSame(panels[1], GtkTestThread.Run(() => m_root.ViewModel.DockedContent[m_root.ViewModel.SelectedIndex].Display));
        }

        [TestMethod]
        public void Tab_DraggedAlongTheStrip_Reorders ()
        {
            this.Open(false, "One", "Two", "Three");
            DockTabView first = this.Tab(0);
            HiddenPointer.MoveTo(first);
            HiddenPointer.Press();
            HiddenPointer.MoveTo(this.Tab(1));
            HiddenPointer.MoveTo(this.Tab(2));
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => this.Titles(m_root.ViewModel) == "Two,Three,One", "the first tab is last");
            Assert.AreEqual(2, GtkTestThread.Run(() => m_root.ViewModel.SelectedIndex));
        }

        [TestMethod]
        public void Tab_MiddleButtonPressedOnOneAndReleasedOnAnother_ClosesNeither ()
        {
            this.Open(false, "One", "Two", "Three");
            HiddenPointer.MoveTo(this.Tab(0));
            HiddenDisplay.RunXDoTool("mousedown", "2");
            HiddenPointer.MoveTo(this.Tab(1));
            HiddenDisplay.RunXDoTool("mouseup", "2");

            // A whole click on the last one closes it, and says that the release before it has been through
            HiddenPointer.MoveTo(this.Tab(2));
            HiddenDisplay.RunXDoTool("click", "2");
            GtkTestThread.WaitUntil(() => !this.Titles(m_root.ViewModel).Contains("Three"), "the third panel closed");
            Assert.AreEqual("One,Two", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
        }

        [TestMethod]
        public void PanelBiggerThanItsZone_TakesNoClicksWhereItIsCutOff ()
        {
            int clicks = 0;
            ShowRoomPanel[] panels = this.Open(false, "One");
            AJutButton button = GtkTestThread.Run(() =>
            {
                // Room beside the dock with nothing in it, which the panel would reach into if it were not cut off
                AJutButton wide = AJutButton.New();
                wide.Title = "Wide";
                wide.SetSizeRequest(kWidth, 60);
                wide.Clicked += (sender, e) => ++clicks;
                panels[0].Child = wide;
                m_root.SetMarginEnd(kWidth / 2);
                return wide;
            });
            GtkTestThread.WaitUntil(() => m_root.GetWidth() < kWidth && button.GetWidth() >= kWidth, "the panel is wider than its zone");

            // The part that shows takes a click, and the part that is cut off doesn't. Closing the panel says that click has been through.
            HiddenPointer.Click(button, 0.1, 0.5);
            GtkTestThread.WaitUntil(() => clicks == 1, "the part that shows was clicked");
            HiddenPointer.Click(button, 0.9, 0.5);
            HiddenPointer.Click(this.HeaderX());
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 0, "the panel closed");
            Assert.AreEqual(1, GtkTestThread.Run(() => clicks));
        }

        [TestMethod]
        public void HeaderX_ClickedAgainWithoutMoving_ClosesTheNextPanel ()
        {
            this.Open(false, "One", "Two", "Three");
            HiddenPointer.MoveTo(this.HeaderX());
            for (int left = 2; left >= 0; --left)
            {
                HiddenDisplay.RunXDoTool("click", "1");
                GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == left, $"{left} panels are left");
                GtkTestThread.WaitUntil(() => left == 0 || m_root.Leaf.Header.GetWidth() > 0, "the next one is laid out");
            }
        }

        [TestMethod]
        public void TabX_ClickedAgainWithoutMoving_ClosesTheNextTab ()
        {
            this.Open(false, "Same", "Same", "Same", "Same");
            HiddenPointer.MoveTo(GtkTestThread.Run(() => this.Tab(1).GetFirstChild()));
            HiddenDisplay.RunXDoTool("click", "1");
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 3 && this.Tab(1).GetWidth() > 0, "the second tab closed");
            HiddenDisplay.RunXDoTool("click", "1");
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 2, "the one that took its place closed");
        }

        [TestMethod]
        public void HeaderX_OnAPanelThatRefuses_LeavesItOpen ()
        {
            ShowRoomPanel[] panels = this.Open(false, "One");
            GtkTestThread.Run(() => panels[0].IsBlockingClose = true);
            HiddenPointer.Click(this.HeaderX());
            GtkTestThread.Run(() => panels[0].IsBlockingClose = false);
            Assert.AreEqual(1, GtkTestThread.Run(() => m_root.ViewModel.DockedContent.Count));
            HiddenPointer.Click(this.HeaderX());
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 0, "the panel closed once it would");
        }

        [TestMethod]
        public void PanelPressed_TakesTheFocus_AndItsHeaderShowsIt ()
        {
            this.Open(false, "One");
            HiddenKeyboard.Focus(this.EntryIn(0));
            GtkTestThread.WaitUntil(() => m_root.Leaf.Header.IsPanelFocused, "focus inside the panel shows on its header");

            GtkTestThread.Run(() => m_window.SetFocus(null));
            GtkTestThread.WaitUntil(() => !m_root.Leaf.Header.IsPanelFocused, "focus gone shows too");
            HiddenPointer.Click(m_root.Leaf.Header);
            GtkTestThread.WaitUntil(() => m_root.Leaf.Header.IsPanelFocused, "a press on the header gives its panel focus");
        }

        // ===========[ Dragging ]===================================
        [TestMethod]
        [DataRow(eDockInsertionDirection.Right, "One|Two", DisplayName = "Beside it")]
        [DataRow(eDockInsertionDirection.Top, "Two|One", DisplayName = "Above it")]
        public void Tab_DroppedOnASideOfItsOwnZone_SplitsIt (eDockInsertionDirection side, string expected)
        {
            this.Open(false, "One", "Two");
            this.DragTabOut(this.Tab(1));
            this.DropOn(m_root, side);
            GtkTestThread.WaitUntil(() => m_root.ViewModel.Children.Count == 2, "the zone split");
            Assert.AreEqual(expected, GtkTestThread.Run(() => String.Join("|", m_root.ViewModel.Children.Select(this.Titles))));
            GtkTestThread.WaitUntil(() => m_root.Split.PaneLengths.All(l => l > 100), "both halves have a fair share");
            Assert.IsFalse(GtkTestThread.Run(() => m_docking.IsZoneDragDropUnderway));
        }

        [TestMethod]
        public void OnlyPanelInAPane_DroppedOnTheOtherPane_FoldsTheSplitAndJoinsIt ()
        {
            this.OpenSplit();
            this.DragHeaderOut(GtkTestThread.Run(() => m_root.ChildZoneViews[0]));
            GtkTestThread.WaitUntil(() => m_root.ViewModel.Children.Count == 0, "the split folded away");
            this.DropOn(m_root, eDockInsertionDirection.AddToTabbedDisplay);
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 2, "the panel joined the other");
            Assert.AreEqual("Two,One", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
            GtkTestThread.WaitUntil(() => m_root.Leaf.Tabs?.Tabs.Count == 2, "both show as tabs");
        }

        [TestMethod]
        public void Zone_DroppedOnTheSideOfTheSplitBesideIt_LandsBesideTheWholeSplit ()
        {
            this.OpenSplitBeside("One", "Two", "Three");
            this.DragHeaderOut(GtkTestThread.Run(() => m_root.ChildZoneViews[0]));

            // With that gone, the split beside it is all there is
            GtkTestThread.WaitUntil(() => (m_root.ViewModel.Orientation == eDockOrientation.Vertical) && m_root.ChildZoneViews.All(z => z.GetHeight() > 0), "the split took the whole root");
            this.DropOnSplit(m_root, eDockInsertionDirection.Right);
            Assert.AreEqual(eDockOrientation.Horizontal, GtkTestThread.Run(() => m_root.ViewModel.Orientation));
            Assert.AreEqual("Two,Three|One", GtkTestThread.Run(() => String.Join("|", m_root.ViewModel.Children.Select(this.TitlesUnder))));
        }

        [TestMethod]
        public void Zone_DroppedOnTheSideOfItsOwnSplit_LandsBesideWhatIsLeftOfIt ()
        {
            this.OpenSplitBeside("One", "Two", "Three");
            this.DragHeaderOut(GtkTestThread.Run(() => m_root.ChildZoneViews[1].ChildZoneViews[0]));
            GtkTestThread.WaitUntil(() => m_root.ChildZoneViews.All(z => (z.ChildZoneViews.Count == 0) && (z.GetWidth() > 0)), "what is left of the split took its room");
            this.DropOn(GtkTestThread.Run(() => m_root.ChildZoneViews[1]), eDockInsertionDirection.Right);
            GtkTestThread.WaitUntil(() => !m_docking.IsZoneDragDropUnderway && (m_root.ViewModel.Children.Count == 3), "the drag is over");
            Assert.AreEqual("One|Three|Two", GtkTestThread.Run(() => String.Join("|", m_root.ViewModel.Children.Select(this.TitlesUnder))));
        }

        [TestMethod]
        public void Tab_ReleasedOutsideEveryWindow_TearsOffWhereItWasLetGo ()
        {
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            this.DragTabOut(this.Tab(1));
            HiddenPointer.MoveTo(m_window, 1.2, 1.2);
            HiddenPointer.Release();
            Gtk.Window tearoff = this.WaitForTearoff();
            Assert.AreEqual("One", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
            Assert.AreEqual("Two", GtkTestThread.Run(tearoff.GetTitle));
            GtkTestThread.WaitUntil(panels[1].GetMapped, "the panel shows in its new window");
            GtkTestThread.WaitUntil(() => _IsNear(tearoff), "the window is under where the pointer let go");

            bool _IsNear (Gtk.Window window)
            {
                WindowPlacement.Current.TryGetPosition(window, out DockPoint place);
                WindowPlacement.Current.TryGetPointer(out DockPoint pointer);
                return (pointer.X >= place.X) && (pointer.X <= place.X + window.GetWidth())
                    && (pointer.Y >= place.Y) && (pointer.Y <= place.Y + window.GetHeight());
            }
        }

        [TestMethod]
        public void TearoffHeader_DroppedOnTheRootWindow_DocksAndClosesTheTearoff ()
        {
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() => m_docking.DoTearoff(panels[1], kWidth + 40, 40, 300, 200));
            Gtk.Window tearoff = this.WaitForTearoff();
            DockZoneView zone = GtkTestThread.Run(() => (DockZoneView)((ThemedWindow)tearoff).WindowContents);
            this.DragHeaderOut(zone);
            this.DropOn(m_root, eDockInsertionDirection.AddToTabbedDisplay);
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 2, "the panel is back in the root window");
            GtkTestThread.WaitUntil(() => m_docking.Windows.Count == 1, "the emptied tearoff closed");
            Assert.AreEqual("One,Two", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
        }

        [TestMethod]
        public void Drag_CalledOffWithEscape_ChangesNothing ()
        {
            this.Open(false, "One", "Two");
            HiddenKeyboard.Focus(this.EntryIn(0));
            this.DragTabOut(this.Tab(1));
            HoverOver(m_root);
            GtkTestThread.WaitUntil(() => m_root.DropOverlay != null, "the zone shows where it can be dropped");
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => m_docking.LiveDrag == null, "the drag was called off");
            Assert.IsNull(GtkTestThread.Run(() => m_root.DropOverlay));
            HiddenPointer.Release();

            // A click only gets through once GTK's own drag is over too
            HiddenPointer.Click(this.Tab(1));
            GtkTestThread.WaitUntil(() => m_root.ViewModel.SelectedIndex == 1, "the tab still clicks");
            Assert.AreEqual("One,Two", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
            Assert.AreEqual(1, GtkTestThread.Run(() => m_docking.Windows.Count));
        }

        [TestMethod]
        [DataRow(0, "Two,Three", DisplayName = "The first")]
        [DataRow(1, "One,Three", DisplayName = "One in the middle")]
        [DataRow(2, "One,Two", DisplayName = "The last")]
        public void Tab_DraggedOut_LeavesItsTabsAsTheDragStarts_AndEscapePutsItBack (int index, string left)
        {
            this.Open(false, "One", "Two", "Three");
            HiddenKeyboard.Focus(this.EntryIn(0));
            int selected = GtkTestThread.Run(() => m_root.ViewModel.SelectedIndex);
            this.DragTabOut(this.Tab(index));
            GtkTestThread.WaitUntil(() => this.Titles(m_root.ViewModel) == left, "the panel left its tabs with the button still down");
            Assert.AreEqual(1, GtkTestThread.Run(() => m_docking.Windows.Count), "It has no window until it is let go");

            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => !m_docking.IsZoneDragDropUnderway, "the drag was called off");
            HiddenPointer.Release();
            Assert.AreEqual("One,Two,Three", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
            Assert.AreEqual(selected, GtkTestThread.Run(() => m_root.ViewModel.SelectedIndex));
        }

        [TestMethod]
        public void Header_DraggedOutOfASplit_FoldsItAsTheDragStarts_AndEscapePutsItBack ()
        {
            this.OpenSplit();
            HiddenKeyboard.Focus(GtkTestThread.Run(() => ((ShowRoomPanel)m_root.ViewModel.Children[1].DockedContent[0].Display).Child.GetFirstChild().GetNextSibling()));
            this.DragHeaderOut(GtkTestThread.Run(() => m_root.ChildZoneViews[0]));
            GtkTestThread.WaitUntil(() => (m_root.ViewModel.Children.Count == 0) && (this.Titles(m_root.ViewModel) == "Two"), "the other half took the room with the button still down");

            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => !m_docking.IsZoneDragDropUnderway, "the drag was called off");
            HiddenPointer.Release();
            Assert.AreEqual("One|Two", GtkTestThread.Run(() => String.Join("|", m_root.ViewModel.Children.Select(this.Titles))));
        }

        [TestMethod]
        public void Layout_AutoSavedDuringADrag_StillHasThePanelThatIsDragged () => UseLayoutFile(path =>
        {
            this.Open(false, "One", "Two");
            GtkTestThread.Run(() =>
            {
                m_docking.DockLayoutPersistentStorageFile = path;
                m_docking.AutoSaveMethod = eDockingAutoSaveMethod.AutoSaveOnAllChanges;
                // Nothing to load yet, as on a first run. Auto saving starts from here.
                Assert.IsFalse(m_docking.ReloadDockLayoutFromPersistentStorage());
                Assert.IsTrue(m_docking.SaveDockLayoutToPersistentStorage());
            });
            this.DragTabOut(this.Tab(1));
            GtkTestThread.WaitUntil(() => this.Titles(m_root.ViewModel) == "One", "the panel left its tabs");

            // Anything that was going to save has by the time the main loop has nothing better to do
            bool isIdle = false;
            GtkTestThread.Run(() => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_LOW, () =>
            {
                isIdle = true;
                return GLib.Constants.SOURCE_REMOVE;
            }));
            GtkTestThread.WaitUntil(() => isIdle, "the main loop is idle");
            StringAssert.Contains(File.ReadAllText(path), "Two");
            HiddenPointer.MoveTo(m_window, 1.2, 1.2);
            HiddenPointer.Release();
            this.WaitForTearoff();
        });

        [TestMethod]
        [DataRow(eDragEnd.Docked)]
        [DataRow(eDragEnd.TornOffInsideTheWindow)]
        [DataRow(eDragEnd.TornOffOutsideTheWindow)]
        [DataRow(eDragEnd.CalledOffWithEscape)]
        public void Drag_OnceItIsOver_IsDestroyedWithItsPicture (eDragEnd end)
        {
            this.Open(false, "One", "Two");
            HiddenKeyboard.Focus(this.EntryIn(0));
            bool wasSeen = false, isDestroyed = false;
            this.WatchDropsOnTheWindow(_See);
            this.DragTabOut(this.Tab(1));

            // Held so that a drag it still holds can't be let go by the garbage collector in the meantime
            DockDrag drag = GtkTestThread.Run(() => m_docking.LiveDrag);
            HoverOver(m_root);
            GtkTestThread.WaitUntil(() => wasSeen && m_root.DropOverlay != null, "the drag is over the zone");
            this.EndDrag(end);
            GtkTestThread.WaitUntil(() => (m_docking.LiveDrag == null) && !m_docking.IsZoneDragDropUnderway, "the drag is over");
            Assert.AreEqual(end == eDragEnd.Docked ? 2 : 0, GtkTestThread.Run(() => m_root.ViewModel.Children.Count));
            Assert.AreEqual(end is eDragEnd.TornOffInsideTheWindow or eDragEnd.TornOffOutsideTheWindow ? 2 : 1, GtkTestThread.Run(() => m_docking.Windows.Count));

            this.DragAnotherOver(end);
            GtkTestThread.WaitUntil(() => isDestroyed, "GTK's drag was destroyed, and the picture that followed the pointer with it");
            HiddenPointer.Release();
            GC.KeepAlive(drag);

            void _See (IntPtr drop, IntPtr dragged)
            {
                if (!wasSeen)
                {
                    wasSeen = true;
                    GObjectNative.NotifyWhenDestroyed(dragged, (_, _) => isDestroyed = true);
                }
            }
        }

        [TestMethod]
        public void Drag_PassingOverAToggleStrip_IsDestroyedOnceItIsOver ()
        {
            Gtk.DropControllerMotion passing = GtkTestThread.Run(Gtk.DropControllerMotion.New);
            ToggleStrip strip = GtkTestThread.Run(() =>
            {
                ToggleStrip made = ToggleStrip.New();
                made.ItemsSource = new[] { "Dark", "Light" };
                made.AddController(passing);
                return made;
            });
            this.OpenWindow(strip);
            GtkTestThread.Run(() =>
            {
                MakePanel(m_root.ViewModel, "One");
                MakePanel(m_root.ViewModel, "Two");
            });
            bool wasSeen = false, isDestroyed = false;
            this.WatchDropsOnTheWindow(_See);
            this.DragTabOut(this.Tab(1));
            HoverOver(m_root);
            GtkTestThread.WaitUntil(() => wasSeen && (m_root.DropOverlay != null), "the drag is over the zone");

            HiddenPointer.MoveTo(strip);
            GtkTestThread.WaitUntil(() => passing.ContainsPointer, "the drag is over the strip");
            HoverOver(m_root);
            this.EndDrag(eDragEnd.Docked);
            GtkTestThread.WaitUntil(() => (m_docking.LiveDrag == null) && !m_docking.IsZoneDragDropUnderway, "the drag is over");
            Assert.AreEqual(2, GtkTestThread.Run(() => m_root.ViewModel.Children.Count));

            this.DragAnotherOver(eDragEnd.Docked);
            GtkTestThread.WaitUntil(() => isDestroyed, "GTK's drag was destroyed, though the strip was told of it passing");
            HiddenPointer.Release();

            void _See (IntPtr drop, IntPtr dragged)
            {
                if (!wasSeen)
                {
                    wasSeen = true;
                    GObjectNative.NotifyWhenDestroyed(dragged, (_, _) => isDestroyed = true);
                }
            }
        }

        [TestMethod]
        [DataRow(eDragEnd.Docked)]
        [DataRow(eDragEnd.TornOffOutsideTheWindow)]
        [DataRow(eDragEnd.CalledOffWithEscape)]
        public void Drag_LeavingTheWindowAndComingBack_KeepsEveryDropUntilItIsOver (eDragEnd end)
        {
            const int kTimesOver = 3;
            this.Open(false, "One", "Two");
            HiddenKeyboard.Focus(this.EntryIn(0));
            int seen = 0, destroyed = 0;
            this.WatchDropsOnTheWindow(_See);
            this.DragTabOut(this.Tab(1));
            HoverOver(m_root);
            for (int timesOver = 1; timesOver < kTimesOver; ++timesOver)
            {
                GtkTestThread.WaitUntil(() => (seen == timesOver) && (m_root.DropOverlay != null), "the drag is over the window");
                HiddenPointer.MoveTo(m_window, 1.2, 1.2);

                // GTK makes one move of several that come close together, and would never see it leave
                GtkTestThread.WaitUntil(() => m_root.DropOverlay == null, "the drag left the window");
                HoverOver(m_root);
            }

            // Each time over the window is a drop of its own, so by now GTK is done with all but the last
            GtkTestThread.WaitUntil(() => seen == kTimesOver, "the drag is over the window for the last time");
            Assert.AreEqual(0, GtkTestThread.Run(() => destroyed), "A Wayland desktop can take the end of a drop for the end of its drag, and Weston does");
            this.EndDrag(end);
            GtkTestThread.WaitUntil(() => (m_docking.LiveDrag == null) && !m_docking.IsZoneDragDropUnderway, "the drag is over");
            Assert.AreEqual(end == eDragEnd.Docked ? 2 : 0, GtkTestThread.Run(() => m_root.ViewModel.Children.Count));
            this.DragAnotherOver(end);
            GtkTestThread.WaitUntil(() => destroyed == kTimesOver, "every drop of the drag was destroyed once it was over");
            HiddenPointer.Release();

            void _See (IntPtr drop, IntPtr dragged)
            {
                if (++seen <= kTimesOver)
                {
                    GObjectNative.NotifyWhenDestroyed(drop, (_, _) => ++destroyed);
                }
            }
        }

        [TestMethod]
        public void Drag_OfAPanelTheAppClosesMeanwhile_OpensNoWindowForIt ()
        {
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            this.DragTabOut(this.Tab(1));
            GtkTestThread.WaitUntil(() => this.Titles(m_root.ViewModel) == "One", "the panel left its tabs");
            Assert.IsTrue(GtkTestThread.Run(() => panels[1].DockingAdapter.Location.RequestCloseAndRemoveDockedContent(panels[1].DockingAdapter)));
            HiddenPointer.MoveTo(m_window, 1.2, 1.2);
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => !m_docking.IsZoneDragDropUnderway, "the drag is over");
            Assert.AreEqual("One", GtkTestThread.Run(() => this.Titles(m_root.ViewModel)));
            Assert.AreEqual(1, GtkTestThread.Run(() => m_docking.Windows.Count));
        }

        [TestMethod]
        public void Drag_WhenTheRootWindowCloses_IsCalledOff_WithItsPanelBackInTimeForTheAppToSave ()
        {
            this.Open(false, "One", "Two");
            this.DragTabOut(this.Tab(1));
            GtkTestThread.WaitUntil(() => this.Titles(m_root.ViewModel) == "One", "the panel left its tabs");
            GtkTestThread.Run(() =>
            {
                m_window.Destroy();
                Assert.AreEqual("One,Two", this.Titles(m_root.ViewModel));
            });
            GtkTestThread.WaitUntil(() => m_docking.LiveDrag == null, "the drag was called off, with the button still down");
        }

        [TestMethod]
        public void PanelMenu_RightClickedAndPicked_RunsThePanelsOwnOptionAndTearsOff ()
        {
            int runs = 0;
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() => panels[0].DockingAdapter.AdditionalContextMenuItems = [new DockPanelMenuOption { Title = "Mine", Action = _ => ++runs }]);
            this.PickFromMenu(m_root.Leaf.Header, "Mine");
            GtkTestThread.WaitUntil(() => runs == 1, "the panel's own option ran");

            this.PickFromMenu(m_root.Leaf.Header, "Tear Off Panel");
            Gtk.Window tearoff = this.WaitForTearoff();
            Assert.AreEqual("One", GtkTestThread.Run(tearoff.GetTitle));
        }

        [TestMethod]
        public void PanelMenu_Closed_LetsGoOfItsWindow ()
        {
            this.Open(false, "One");
            this.OpenPanelMenu();
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => PopoverCheck.FindPopovers(m_root).All(menu => !menu.GetMapped()), "Escape closed the menu");
            PopoverCheck.WaitUntilClosedOnesAreLetGo(m_root);
        }

        [TestMethod]
        public void PanelMenu_OptionWithAnUnderscore_ShowsIt ()
        {
            int runs = 0;
            ShowRoomPanel[] panels = this.Open(false, "One");
            GtkTestThread.Run(() => panels[0].DockingAdapter.AdditionalContextMenuItems = [new DockPanelMenuOption { Title = "Reload my_file", Action = _ => ++runs }]);
            this.PickFromMenu(m_root.Leaf.Header, "Reload my_file");
            GtkTestThread.WaitUntil(() => runs == 1, "the option ran");
        }

        [TestMethod]
        public void PanelMenu_OpenAsTheDockLeavesItsWindow_IsGoneWhenItComesBack ()
        {
            this.Open(false, "One");
            this.OpenPanelMenu();
            GtkTestThread.Run(() => m_window.SetChild(null));
            GtkTestThread.Run(() => m_window.SetChild(m_root));
            GtkTestThread.WaitUntil(() => m_root.Leaf.GetMapped(), "the dock is back");
            Assert.IsNull(GtkTestThread.Run(() => FindLabel(m_root, "Close Panel")));

            // And it opens again
            this.PickFromMenu(m_root.Leaf.Header, "Close Panel");
            GtkTestThread.WaitUntil(() => m_root.ViewModel.DockedContent.Count == 0, "the panel closed");
        }

        [TestMethod]
        [DataRow(false, DisplayName = "In its window")]
        [DataRow(true, DisplayName = "As it leaves its window")]
        public void DockingManager_DisposedAfterItsTabsWereClicked_IsLetGo (bool isDisposedOnTheWay)
        {
            this.AssertLetGoOnceDisposed(() =>
            {
                this.Open(false, "One", "Two");
                HiddenPointer.Click(this.Tab(1));
                GtkTestThread.WaitUntil(() => m_root.ViewModel.SelectedIndex == 1, "the tab clicked");
                this.Leave(isDisposedOnTheWay ? eDisposeWhen.AsItLeavesItsWindow : eDisposeWhen.InItsWindow);
            });
        }

        [TestMethod]
        [DataRow(eDisposeWhen.InItsWindow, DisplayName = "In its window")]
        [DataRow(eDisposeWhen.OutOfItsWindow, DisplayName = "Out of its window already")]
        [DataRow(eDisposeWhen.AsItLeavesItsWindow, DisplayName = "As it leaves its window")]
        public void DockingManager_DisposedWithTheKeyboardInAPanel_IsLetGo (eDisposeWhen when)
        {
            this.AssertLetGoOnceDisposed(() =>
            {
                this.Open(false, "One", "Two");
                HiddenKeyboard.Focus(this.EntryIn(0));
                this.Leave(when);
            });
        }

        [TestMethod]
        [DataRow(eDisposeWhen.InItsWindow, DisplayName = "In its window")]
        [DataRow(eDisposeWhen.OutOfItsWindow, DisplayName = "Out of its window already")]
        [DataRow(eDisposeWhen.AsItLeavesItsWindow, DisplayName = "As it leaves its window")]
        public void DockingManager_DisposedAfterAPanelMenuWasOpened_IsLetGo (eDisposeWhen when)
        {
            this.AssertLetGoOnceDisposed(() =>
            {
                this.Open(false, "One", "Two");
                this.OpenPanelMenu();
                this.Leave(when);
            });
        }

        [TestMethod]
        public void DockingManager_DisposedDuringADrag_IsLetGoWithTheButtonStillDown ()
        {
            this.AssertLetGoOnceDisposed(() =>
            {
                this.Open(false, "One", "Two");
                this.DragTabOut(this.Tab(1));
                HoverOver(m_root);
                GtkTestThread.WaitUntil(() => m_root.DropOverlay != null, "the drag is over the zone");
            });
        }

        // ===========[ Tearoffs and layouts ]===================================
        [TestMethod]
        public void TearoffWindow_ThatFailsToOpen_LeavesTheZoneWhereItWasShowingItsPanel ()
        {
            this.OpenSplit();
            GtkTestThread.Run(() =>
            {
                m_docking.CreateNewTearoffWindowHandler = () => throw new InvalidOperationException("No window for this test");
                Assert.IsTrue(m_docking.DoGroupTearoff(m_root.ViewModel.Children[0], 0, 0).HasErrors);
            });
            GtkTestThread.WaitUntil(() => m_root.ChildZoneViews.Count == 2 && m_root.ChildZoneViews.All(z => z.Leaf != null && z.Leaf.GetMapped()), "both halves show again");
            Assert.AreEqual("One|Two", GtkTestThread.Run(() => String.Join("|", m_root.ViewModel.Children.Select(this.Titles))));
            Assert.IsTrue(GtkTestThread.Run(() => ((Gtk.Widget)m_root.ViewModel.Children[0].DockedContent[0].Display).GetMapped()));
            Assert.AreEqual(1, GtkTestThread.Run(() => m_docking.Windows.Count));
        }

        [TestMethod]
        public void TearoffClosed_WithAPanelThatRefuses_StaysOpenUntilItWill ()
        {
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() =>
            {
                m_docking.DoTearoff(panels[1], kWidth + 40, 40, 300, 200);
                panels[1].IsBlockingClose = true;
            });
            var tearoff = (ThemedWindow)this.WaitForTearoff();
            GtkTestThread.Run(tearoff.RequestClose);
            Assert.IsTrue(GtkTestThread.Run(tearoff.GetMapped));

            GtkTestThread.Run(() =>
            {
                panels[1].IsBlockingClose = false;
                tearoff.RequestClose();
            });
            GtkTestThread.WaitUntil(() => m_docking.Windows.Count == 1, "the tearoff closed");
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Asked before the manager is")]
        [DataRow(true, DisplayName = "Asked after the manager is")]
        public void TearoffClosed_WhenTheAppCancelsIt_KeepsItsPanelsUntilItMay (bool isAddedOnceOpen)
        {
            bool isCanceling = true;
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() =>
            {
                m_docking.CreateNewTearoffWindowHandler = _MakeWindow;
                m_docking.DoTearoff(panels[1], kWidth + 40, 40, 300, 200);
            });
            var tearoff = (ThemedWindow)this.WaitForTearoff();
            GtkTestThread.Run(() =>
            {
                if (isAddedOnceOpen)
                {
                    tearoff.Closing += _OnClosing;
                }

                tearoff.RequestClose();
                Assert.IsNotNull(tearoff.WindowContents, "The window still shows its zone");
                Assert.IsNotNull(panels[1].DockingAdapter.Location, "The panel is still docked");
                Assert.AreEqual(2, m_docking.GetAllRoots().Count());

                isCanceling = false;
                tearoff.RequestClose();
            });
            GtkTestThread.WaitUntil(() => m_docking.Windows.Count == 1, "the tearoff closed once it could");
            Assert.AreEqual(1, GtkTestThread.Run(() => m_docking.GetAllRoots().Count()));

            ThemedWindow _MakeWindow ()
            {
                ThemedWindow made = ThemedWindow.New();
                if (!isAddedOnceOpen)
                {
                    made.Closing += _OnClosing;
                }

                return made;
            }

            void _OnClosing (object sender, CancelEventArgs e) => e.Cancel = isCanceling;
        }

        [TestMethod]
        public void Tearoff_ClosedByCode_IsForgottenAndClosesItsPanels ()
        {
            int panelsClosed = 0;
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() =>
            {
                panels[1].DockingAdapter.Closed += (sender, e) => ++panelsClosed;
                m_docking.DoTearoff(panels[1], kWidth + 40, 40, 300, 200);
            });
            this.WaitForTearoff();
            GtkTestThread.Run(() =>
            {
                m_docking.Windows.CloseAllChildWindows();
                Assert.AreEqual(1, m_docking.GetAllRoots().Count(), "Only the root window's zone is left");
                Assert.AreEqual(1, panelsClosed);
            });
        }

        [TestMethod]
        public void Tearoff_ClosedByCodeWithTheKeyboardInIt_IsLetGo ()
        {
            this.Open(false, "One");
            WeakReference[] made = this.TearOffAndDestroy();
            GtkTestThread.WaitUntil(() => AreGone(made), "the tearoff and its panel were collected");
        }

        [TestMethod]
        public void ExtraWindow_WithItsZoneDeregistered_IsLetGoOnceItCloses ()
        {
            this.Open(false, "One");
            WeakReference[] made = GtkTestThread.Run(this.UseAnExtraWindow);
            GtkTestThread.WaitUntil(() => AreGone(made), "the window and its zone were collected");
        }

        [TestMethod]
        public void Layout_SavedAsTheRootWindowCloses_KeepsItsTearoffs () => UseLayoutFile(path =>
        {
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() => m_docking.DoTearoff(panels[1], kWidth + 40, 40, 300, 200));
            Gtk.Window tearoff = this.WaitForTearoff();
            GtkTestThread.Run(() =>
            {
                // Added after the manager's own, so it runs after that one, as anything the app does at shutdown would
                m_window.OnUnrealize += (sender, e) => m_docking.SaveDockLayoutToFile(path);
                m_window.Destroy();
            });
            GtkTestThread.WaitUntil(() => !tearoff.GetMapped(), "the tearoff closed with the root window");
            GtkTestThread.Run(m_docking.Dispose);

            this.OpenWindow();
            Assert.IsTrue(GtkTestThread.Run(() => m_docking.LoadDockLayoutFromFile(path)));
            Assert.AreEqual(2, GtkTestThread.Run(() => m_docking.Windows.Count), "The root window and its tearoff");
        });

        [TestMethod]
        public void Layout_SavedWhileItsTearoffIsHidden_KeepsWhereItWasMovedTo () => UseLayoutFile(path =>
        {
            ShowRoomPanel[] panels = this.Open(false, "One", "Two");
            GtkTestThread.Run(() => m_docking.DoTearoff(panels[1], kWidth + 40, 40, 300, 200));
            this.ReadTearoffBounds();
            var moved = new DockPoint(kWidth + 90, 140);
            GtkTestThread.Run(() => WindowPlacement.Current.Move(m_docking.Windows.Single(w => w != m_window), moved));
            GtkTestThread.WaitUntil(() => _IsAt(moved), "it moved");
            GtkTestThread.Run(() =>
            {
                // What minimizing the root window does
                m_docking.Windows.HideAllWindows();
                Assert.IsTrue(m_docking.SaveDockLayoutToFile(path));
                Assert.IsTrue(m_docking.LoadDockLayoutFromFile(path));
            });
            DockWindowBounds back = this.ReadTearoffBounds();
            Assert.AreEqual(moved, new DockPoint(back.X, back.Y));

            bool _IsAt (DockPoint place) => WindowPlacement.Current.TryGetPosition(m_docking.Windows.Single(w => w != m_window), out DockPoint at) && (at == place);
        });

        [TestMethod]
        public void WinUI3Layout_Loads_WithItsZonesPanelsAndSelectedTab ()
        {
            this.OpenWindow();
            Assert.IsTrue(GtkTestThread.Run(() => m_docking.LoadDockLayoutFromFile(FixturePath("winui3-showroom-dock.layout"))));
            GtkTestThread.WaitUntil(() => m_root.ChildZoneViews.Count == 2 && m_root.ChildZoneViews[0].Leaf?.GetMapped() == true, "the zones show");

            DockZoneViewModel tabs = GtkTestThread.Run(() => m_root.ViewModel.Children[0]);
            Assert.AreEqual("Panel A,Panel B,Panel", GtkTestThread.Run(() => this.Titles(tabs)));
            Assert.IsTrue(GtkTestThread.Run(() => ((Gtk.Widget)tabs.DockedContent[0].Display).GetMapped()), "The selected tab's panel shows");
            Assert.AreEqual(2, GtkTestThread.Run(() => m_root.ChildZoneViews[1].ChildZoneViews.Count));
            Assert.IsInstanceOfType<HiddenInfraShowRoomPanel>(GtkTestThread.Run(() => m_root.ViewModel.Children[1].Children[0].DockedContent[0].Display));
            Assert.IsInstanceOfType<SingleInstanceShowRoomPanel>(GtkTestThread.Run(() => m_root.ViewModel.Children[1].Children[1].DockedContent[0].Display));
        }

        [TestMethod]
        public void WinUI3Layout_WithATearoff_OpensItsWindowWithItsPanels ()
        {
            this.OpenWindow();
            Assert.IsTrue(GtkTestThread.Run(() => m_docking.LoadDockLayoutFromFile(FixturePath("winui3-showroom-dock.rewritten.layout"))));
            var tearoff = (ThemedWindow)this.WaitForTearoff();
            // This one was written by a test in AJut.UX.Tests, so what its panels were called is in a type only that has
            Assert.AreEqual(3, GtkTestThread.Run(() => ((DockZoneView)tearoff.WindowContents).ViewModel.DockedContent.Count));
        }

        [TestMethod]
        public void Layout_SavedAndLoaded_PutsTheTearoffAndThePanesBack ()
        {
            string path = Path.Combine(Path.GetTempPath(), $"ajut-gtk-docking-{Guid.NewGuid():N}.layout");
            try
            {
                this.OpenSplit();
                GtkTestThread.Run(() => ((IDockZoneUI)m_root).SetTargetSizeAsync([200, 499]));
                GtkTestThread.WaitUntil(() => m_root.Split.PaneLengths[0] < 220, "the panes took their sizes");
                GtkTestThread.Run(() => m_docking.DoTearoff(MakePanel(m_root.ViewModel.Children[1], "Three"), kWidth + 60, 80, 320, 240));
                DockWindowBounds saved = this.ReadTearoffBounds();
                double paneBefore = GtkTestThread.Run(() => m_root.Split.PaneLengths[0]);

                Assert.IsTrue(GtkTestThread.Run(() => m_docking.SaveDockLayoutToFile(path)));
                Assert.IsTrue(GtkTestThread.Run(() => m_docking.LoadDockLayoutFromFile(path)));
                GtkTestThread.WaitUntil(() => m_root.Split != null && m_root.Split.PaneLengths.All(l => l > 0), "the panes are laid out again");
                Assert.AreEqual(paneBefore, GtkTestThread.Run(() => m_root.Split.PaneLengths[0]), 1.0);
                Assert.AreEqual(saved, this.ReadTearoffBounds(), "The tearoff is where it was, and as big");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void DockingManager_DisposedWithItsWindowStillOpen_IsLetGoWithItsZonesAndPanels ()
        {
            Gtk.Window window = GtkTestThread.Run(() =>
            {
                Gtk.Window made = Gtk.Window.New();
                made.SetDefaultSize(kWidth, kHeight);
                made.Present();
                return made;
            });
            try
            {
                WeakReference[] made = GtkTestThread.Run(() => UseAndDispose(window));
                GtkTestThread.WaitUntil(() => AreGone(made), "the manager, zone and panels were collected");
            }
            finally
            {
                GtkTestThread.Run(window.Destroy);
            }
        }

        // ===========[ Helper Methods ]===================================
        // The window stays open. Everything that opens and uses the dock is in use, so that no local of a test still holds a part of it.
        private void AssertLetGoOnceDisposed (Action use)
        {
            use();
            WeakReference[] made = GtkTestThread.Run(_DisposeAndForget);
            GtkTestThread.WaitUntil(() => AreGone(made), "the manager and its zone were collected");

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference[] _DisposeAndForget ()
            {
                WeakReference[] targets = [new WeakReference(m_docking), new WeakReference(m_root)];
                m_docking.Dispose();
                m_window.SetChild(null);
                m_docking = null;
                m_root = null;
                return targets;
            }
        }

        // The last is an app that disposes its docking when the page with the dock on it goes
        private void Leave (eDisposeWhen when) => GtkTestThread.Run(() =>
        {
            if (when == eDisposeWhen.AsItLeavesItsWindow)
            {
                m_root.OnUnrealize += (sender, e) => m_docking.Dispose();
            }

            if (when != eDisposeWhen.InItsWindow)
            {
                m_window.SetChild(null);
            }
        });

        private static bool AreGone (WeakReference[] targets)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return targets.All(t => !t.IsAlive);
        }

        private static Gtk.Widget FindLabel (Gtk.Widget from, string text)
        {
            if ((from is Gtk.Label label) && (label.GetText() == text) && label.GetMapped())
            {
                return label;
            }

            for (Gtk.Widget child = from.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (FindLabel(child, text) is Gtk.Widget found)
                {
                    return found;
                }
            }

            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference[] UseAndDispose (Gtk.Window window)
        {
            var docking = new DockingManager(window, "docking-tests-leak", Path.Combine(Path.GetTempPath(), "ajut-docking-tests-unused.layout"));
            docking.RegisterDisplayFactory<ShowRoomPanel>(ShowRoomPanel.New);
            DockZoneView root = docking.CreateRootDockZone();
            window.SetChild(root);
            var panels = new[] { docking.BuildNewDisplayElement<ShowRoomPanel>(), docking.BuildNewDisplayElement<ShowRoomPanel>() };
            root.ViewModel.AddDockedContent(panels[0]);
            root.ViewModel.AddDockedContent(panels[1]);
            Assert.IsFalse(docking.DoTearoff(panels[1], 0, 0).HasErrors);
            docking.Dispose();
            window.SetChild(null);
            return [new WeakReference(docking), new WeakReference(root), new WeakReference(panels[0]), new WeakReference(panels[1])];
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference[] TearOffAndDestroy ()
        {
            ShowRoomPanel panel = GtkTestThread.Run(() =>
            {
                ShowRoomPanel made = MakePanel(m_root.ViewModel, "Two");
                m_docking.DoTearoff(made, kWidth + 40, 40, 300, 200);
                return made;
            });
            Gtk.Window tearoff = this.WaitForTearoff();
            HiddenKeyboard.Focus(GtkTestThread.Run(() => panel.Child.GetFirstChild().GetNextSibling()));
            GtkTestThread.Run(tearoff.Destroy);
            return [new WeakReference(tearoff), new WeakReference(panel)];
        }

        // A window of the app's own with a zone in it, let go of the way an app should. The manager lives on.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference[] UseAnExtraWindow ()
        {
            Gtk.Window window = Gtk.Window.New();
            DockZoneView zone = DockZoneView.New(new DockZoneViewModel(m_docking));
            window.SetChild(zone);
            window.Present();
            m_docking.RegisterRootDockZones(window, zone);
            m_docking.DeRegisterRootDockZones(zone);
            zone.Teardown();
            window.SetChild(null);
            window.Destroy();
            return [new WeakReference(window), new WeakReference(zone)];
        }

        private static void UseLayoutFile (Action<string> use)
        {
            string path = Path.Combine(Path.GetTempPath(), $"ajut-gtk-docking-{Guid.NewGuid():N}.layout");
            try
            {
                use(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string FixturePath (string fileName) => Path.Combine(AppContext.BaseDirectory, "_TestData", fileName);

        private DockWindowBounds ReadTearoffBounds ()
        {
            Gtk.Window tearoff = this.WaitForTearoff();
            DockPoint place = default;
            GtkTestThread.WaitUntil(() => WindowPlacement.Current.TryGetPosition(tearoff, out place) && place.X > kWidth, "the tearoff was moved into place");
            return GtkTestThread.Run(() => new DockWindowBounds(place.X, place.Y, tearoff.GetWidth(), tearoff.GetHeight()));
        }

        private void PickFromMenu (Gtk.Widget widget, string title)
        {
            HiddenPointer.MoveTo(widget, 0.3, 0.5);
            HiddenDisplay.RunXDoTool("click", "3");
            GtkTestThread.WaitUntil(() => FindLabel(m_root, title) != null, $"the menu has {title}");
            HiddenPointer.Click(GtkTestThread.Run(() => FindLabel(m_root, title)));
        }

        private void OpenPanelMenu ()
        {
            HiddenPointer.MoveTo(m_root.Leaf.Header, 0.3, 0.5);
            HiddenDisplay.RunXDoTool("click", "3");
            GtkTestThread.WaitUntil(() => FindLabel(m_root, "Close Panel") != null, "the menu opened");
        }

        /// <param name="above">What the window has above the dock, or null for the dock alone</param>
        private void OpenWindow (Gtk.Widget above = null)
        {
            GtkTestThread.Run(() =>
            {
                m_window = Gtk.Window.New();
                m_window.SetTitle("Root");
                m_window.SetDefaultSize(kWidth, kHeight);
                m_docking = new DockingManager(m_window, "docking-tests", Path.Combine(Path.GetTempPath(), "ajut-docking-tests-unused.layout"));
                m_docking.RegisterDisplayFactory<ShowRoomPanel>(ShowRoomPanel.New);
                m_docking.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(SingleInstanceShowRoomPanel.New);
                m_docking.RegisterDisplayFactory<HiddenInfraShowRoomPanel>(HiddenInfraShowRoomPanel.New);
                m_root = m_docking.CreateRootDockZone(kRootGroup);
                if (above == null)
                {
                    m_window.SetChild(m_root);
                }
                else
                {
                    m_root.SetVexpand(true);
                    Gtk.Box content = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
                    content.Append(above);
                    content.Append(m_root);
                    m_window.SetChild(content);
                }

                m_window.Present();
            });
            GtkTestThread.WaitUntil(() => m_root.GetMapped() && m_root.GetWidth() > 0, "the dock is showing");
        }

        private ShowRoomPanel[] Open (bool isThemed, params string[] titles)
        {
            this.OpenWindow();
            ShowRoomPanel[] panels = GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                return titles.Select(t => MakePanel(m_root.ViewModel, t)).ToArray();
            });
            GtkTestThread.WaitUntil(() => m_root.Leaf != null && m_root.Leaf.GetWidth() > 0, "the panels are laid out");
            return panels;
        }

        // One panel in each half, side by side
        private void OpenSplit ()
        {
            this.OpenWindow();
            GtkTestThread.Run(() =>
            {
                MakePanel(m_root.ViewModel, "One");
                var second = new DockZoneViewModel(m_docking);
                MakePanel(second, "Two");
                m_root.ViewModel.DropAddSiblingIntoDock(second, eDockInsertionDirection.Right);
            });
            GtkTestThread.WaitUntil(() => m_root.ChildZoneViews.Count == 2 && m_root.ChildZoneViews.All(z => z.GetWidth() > 0), "both halves are laid out");
        }

        // One panel on the left, and two on the right with one above the other
        private void OpenSplitBeside (string left, string top, string bottom)
        {
            this.OpenWindow();
            GtkTestThread.Run(() =>
            {
                MakePanel(m_root.ViewModel, left);
                var above = new DockZoneViewModel(m_docking);
                MakePanel(above, top);
                m_root.ViewModel.DropAddSiblingIntoDock(above, eDockInsertionDirection.Right);
                var below = new DockZoneViewModel(m_docking);
                MakePanel(below, bottom);
                above.DropAddSiblingIntoDock(below, eDockInsertionDirection.Bottom);
            });
            GtkTestThread.WaitUntil(
                () => (m_root.ChildZoneViews.Count == 2)
                    && (m_root.ChildZoneViews[1].ChildZoneViews.Count == 2)
                    && m_root.ChildZoneViews[1].ChildZoneViews.All(z => (z.GetHeight() > 0) && (z.Leaf?.Header.GetWidth() > 0)),
                "the right half is split too"
            );
        }

        private ShowRoomPanel MakePanel (DockZoneViewModel zone, string title)
        {
            ShowRoomPanel panel = m_docking.BuildNewDisplayElement<ShowRoomPanel>();
            panel.Label = title;
            zone.AddDockedContent(panel);
            zone.SelectedIndex = 0;
            return panel;
        }

        private DockTabView Tab (int index)
        {
            GtkTestThread.WaitUntil(() => m_root.Leaf?.Tabs?.Tabs.Count > index, $"tab {index} is there");
            return GtkTestThread.Run(() => m_root.Leaf.Tabs.Tabs[index]);
        }

        private Gtk.Widget EntryIn (int panelIndex) => GtkTestThread.Run(() => ((ShowRoomPanel)m_root.ViewModel.DockedContent[panelIndex].Display).Child.GetFirstChild().GetNextSibling());
        private Gtk.Widget HeaderX () => GtkTestThread.Run(() => m_root.Leaf.Header.GetFirstChild());
        private string Titles (DockZoneViewModel zone) => String.Join(",", zone.DockedContent.Select(p => p.TitleContent));
        private string TitlesUnder (DockZoneViewModel zone) => String.Join(",", TreeTraversal<DockZoneViewModel>.All(zone).Where(z => z.DockedContent.Count > 0).Select(this.Titles));

        // Up out of the strip, which is what starts a docking drag rather than a reorder
        private void DragTabOut (DockTabView tab)
        {
            HiddenPointer.MoveTo(tab, 0.2, 0.5);
            HiddenPointer.Press();
            HiddenPointer.MoveTo(tab, 0.2, -1.0);
            GtkTestThread.WaitUntil(() => m_docking.LiveDrag != null, "the drag started");
        }

        private void DragHeaderOut (DockZoneView zone)
        {
            DockHeaderView header = GtkTestThread.Run(() => zone.Leaf.Header);
            HiddenPointer.MoveTo(header, 0.2, 0.5);
            HiddenPointer.Press();
            HiddenPointer.MoveTo(header, 0.3, 2.0);
            GtkTestThread.WaitUntil(() => m_docking.LiveDrag != null, "the drag started");
        }

        // From over the root zone, with its overlay showing
        private void EndDrag (eDragEnd end)
        {
            GtkTestThread.WaitUntil(() => m_root.DropOverlay != null, "the drag is over the zone");
            switch (end)
            {
                case eDragEnd.Docked:
                    ReleaseOnOverlay(m_root, eDockInsertionDirection.Right);
                    break;

                case eDragEnd.TornOffInsideTheWindow:
                    HiddenPointer.Release();
                    break;

                case eDragEnd.TornOffOutsideTheWindow:
                    HiddenPointer.MoveTo(m_window, 1.2, 1.2);
                    HiddenPointer.Release();
                    break;

                case eDragEnd.CalledOffWithEscape:
                    HiddenKeyboard.Tap("Escape");
                    GtkTestThread.WaitUntil(() => m_docking.LiveDrag == null, "the drag was called off");
                    HiddenPointer.Release();
                    break;
            }
        }

        // On X11 GDK itself keeps the last drop on one of the app's windows, and its drag, until another drag comes over one. This leaves the
        //  button down.
        private void DragAnotherOver (eDragEnd howTheLastOneEnded)
        {
            DockZoneView zone = GtkTestThread.Run(() => (howTheLastOneEnded == eDragEnd.Docked) ? m_root.ChildZoneViews[0] : m_root);
            this.DragHeaderOut(zone);
            HoverOver(m_root);
        }

        // By a drop target that takes nothing, only to be asked about each drag that comes over the window
        private void WatchDropsOnTheWindow (Action<IntPtr, IntPtr> onAsked)
        {
            GtkTestThread.Run(() =>
            {
                Gtk.DropTargetAsync target = Gtk.DropTargetAsync.New(null, Gdk.DragAction.Move);
                GObjectNative.RefuseEveryDrop(target, onAsked);
                m_window.AddController(target);
            });
        }

        // Two moves, since the first a window hears of a drag comes without a real position. A real pointer sends plenty.
        private static void HoverOver (DockZoneView zone)
        {
            HiddenPointer.MoveTo(zone, 0.5, 0.24);
            HiddenPointer.MoveTo(zone, 0.5, 0.25);
        }

        // Onto the zone, which brings up its overlay, then onto one of the overlay's widgets
        private void DropOn (DockZoneView zone, eDockInsertionDirection direction)
        {
            HoverOver(zone);
            ReleaseOnOverlay(zone, direction);
        }

        // Only the divider of a split is its own, so that is where its overlay comes up
        private void DropOnSplit (DockZoneView split, eDockInsertionDirection direction)
        {
            DockZoneView first = GtkTestThread.Run(() => split.ChildZoneViews[0]);
            double divider = GtkTestThread.Run(() => (first.GetHeight() + 1.0) / split.GetHeight());
            HiddenPointer.MoveTo(split, 0.20, divider);
            HiddenPointer.MoveTo(split, 0.21, divider);
            ReleaseOnOverlay(split, direction);
            GtkTestThread.WaitUntil(() => (m_docking.LiveDrag == null) && !m_docking.IsZoneDragDropUnderway, "the drag is over");
        }

        private static void ReleaseOnOverlay (DockZoneView zone, eDockInsertionDirection direction)
        {
            GtkTestThread.WaitUntil(() => zone.DropOverlay != null && zone.DropOverlay.GetWidth() > 0, "the zone shows where it can be dropped");
            DockPoint at = direction switch
            {
                eDockInsertionDirection.Left => new DockPoint(0.1, 0.5),
                eDockInsertionDirection.Right => new DockPoint(0.9, 0.5),
                eDockInsertionDirection.Top => new DockPoint(0.5, 0.15),
                eDockInsertionDirection.Bottom => new DockPoint(0.5, 0.85),
                _ => new DockPoint(0.5, 0.5),
            };
            HiddenPointer.MoveTo(zone.DropOverlay, at.X, at.Y);
            HiddenPointer.Release();
        }

        private Gtk.Window WaitForTearoff ()
        {
            GtkTestThread.WaitUntil(() => m_docking.Windows.Count == 2, "a tearoff opened");
            Gtk.Window tearoff = GtkTestThread.Run(() => m_docking.Windows.Single(w => w != m_window));
            GtkTestThread.WaitUntil(() => tearoff.GetMapped() && tearoff.GetWidth() > 0, "the tearoff is showing");
            return tearoff;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>How a test ends a docking drag</summary>
        public enum eDragEnd
        {
            /// <summary>Let go on a side of its zone</summary>
            Docked,

            /// <summary>Let go in the window, beside the insertion widgets</summary>
            TornOffInsideTheWindow,

            /// <summary>Let go outside every window</summary>
            TornOffOutsideTheWindow,

            /// <summary>Called off with Escape, with the button let go after</summary>
            CalledOffWithEscape,
        }

        /// <summary>When a test disposes the docking manager, for what GTK does with the dock as it goes</summary>
        public enum eDisposeWhen
        {
            /// <summary>While the dock is still in its window</summary>
            InItsWindow,

            /// <summary>After the dock has been taken out of its window</summary>
            OutOfItsWindow,

            /// <summary>While GTK is taking the dock out of its window</summary>
            AsItLeavesItsWindow,
        }
    }
}
