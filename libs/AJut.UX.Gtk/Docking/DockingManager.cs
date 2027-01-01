namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Linq;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX.Controls;

    // ===========[ DockingManager ]=============================================
    // The GTK docking manager. Everything that never touches a window (the display factory, the root zone registry, tearoff
    // bookkeeping and every tearoff close path, hidden panel state, the layout file and its load and save) is AJut.UX's
    // DockingManagerBase, shared with every stack. This supplies what is GTK's: tearoff windows, where a window is, closing and raising
    // one, the DockZoneView tree, and running a drag.
    //
    // How dragging differs. On Windows and the Mac what is dragged is torn off into a window straight away, and that window follows
    // the pointer. On Wayland an app can neither move its windows nor know where they or the pointer are, so here a drag is GTK's own
    // drag and drop, on X11 too: what is dragged stays where it is, faded, a small picture of it follows the pointer, and it moves
    // once it is let go. That is into a zone when it is let go on one of the zone's insertion widgets, and into a window of its own
    // when it is let go anywhere else. Escape leaves it where it was.
    //
    // The title bar of a tearoff moves its window and can't dock it, since the desktop does the moving. Drag its panel's header, or a
    // tab, to dock it.
    //
    // Two kinds of bounds pass through the base:
    //  - Placement bounds say where a whole window is. GetWindowBounds gives them, layout files keep them, and a hidden panel's
    //    tearoff state holds them. They are in the layout file's units, which are WinUI3's: physical pixels, from the top left of the
    //    screen. So a layout file is one format on every stack.
    //  - Creation bounds are what CreateAndStockTearoffWindow takes: the same position, and the zone's own size in the units zones
    //    are laid out in.
    //
    // On Wayland a tearoff opens where the desktop puts it, and what a layout keeps is the position it was asked to open at, so a layout
    // loaded and saved again keeps the positions it came with.
    //
    // Tearoffs belong to the root window as owned windows do on Windows: they stay above it, minimize with it, and close with it. The
    // first two are the WindowManager's, and closing them is done here.
    public class DockingManager : DockingManagerBase<Gtk.Window, DockZoneView>
    {
        // Every open tearoff, and the last place it was known to be: where it was opened, or where it was as it was last hidden
        private readonly Dictionary<Gtk.Window, DockPoint> m_tearoffWindows = new Dictionary<Gtk.Window, DockPoint>();
        private readonly Dictionary<Gtk.Window, DockingWindowWatch> m_windowWatches = new Dictionary<Gtk.Window, DockingWindowWatch>();
        private readonly GObject.SignalHandler<Gtk.Widget> m_rootWindowClosed;
        private eTearoffWindowTitleStyle m_tearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary;
        private string m_fixedTearoffWindowTitle = String.Empty;
        private int m_tearoffWindowTitleSummaryLimit = DockTearoffWindowTitle.kDefaultSummaryLimit;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>
        /// Sets up docking for <paramref name="rootWindow"/>. With no <paramref name="persistentStorageFilePath"/>, the layout is kept
        /// under the app data root, in Layouts, named for <paramref name="uniqueId"/>: run
        /// <see cref="ApplicationUtilities.RunOnetimeSetup"/> first, since that is what sets the root.
        /// </summary>
        public DockingManager (Gtk.Window rootWindow, string uniqueId, string persistentStorageFilePath = null, eDockingAutoSaveMethod autoSaveMethod = eDockingAutoSaveMethod.None)
            : base(rootWindow, uniqueId, persistentStorageFilePath, autoSaveMethod)
        {
            this.Windows = new WindowManager(rootWindow)
            {
                CloseChildrenWithRoot = false,
                ShowHideChildrenWhen = eChildWindowDisplayCoordinationStyle.RootMinimizationRestoration,
                WindowHidden = this.OnWindowHidden,
            };

            // A window gives up its surface when it closes, and not when it is only hidden
            m_rootWindowClosed = WeakRelay.For<DockingManager, Gtk.Widget>(this, OnRootWindowClosed);
            rootWindow.OnUnrealize += m_rootWindowClosed;
        }

        protected override void OnDisposing ()
        {
            // Let go of alone it would go on by itself, holding this and the zones, until the button came up
            this.LiveDrag?.CallOff();
            this.LiveDrag = null;
            this.Windows.WindowHidden = null;
            this.Windows.Dispose();
            this.RootWindow.OnUnrealize -= m_rootWindowClosed;
            foreach (DockingWindowWatch watch in m_windowWatches.Values)
            {
                watch.Dispose();
            }

            m_windowWatches.Clear();
            this.CreateNewTearoffWindowHandler = null;
        }

        protected override void OnRootZoneDisposing (DockZoneView zone) => zone.Teardown();

        // ===========[ Events ]================================================
        // Force closes every tearoff, skipping the panels' close veto, so none outlives the window the app was built around. A drag still
        //  going would open another once it was let go.
        //
        // The tearoffs close on the main loop's next pass, after everything else that hears of this close. So an app that saves its
        //  layout as its window closes saves its tearoffs too, whichever of the two hears first. An app that ends with its root window
        //  never gets to that pass, and its shutdown finds them open still. A tearoff the app gave to its Gtk.Application would keep it
        //  going until the tearoff closed, so it is taken back out first.
        private static void OnRootWindowClosed (DockingManager self, Gtk.Widget sender)
        {
            self.LiveDrag?.CallOff();
            self.MarkRootWindowClosing();
            foreach (Gtk.Window tearoff in self.m_tearoffWindows.Keys.ToList())
            {
                tearoff.SetApplication(null);
            }

            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, _CloseTearoffs);

            bool _CloseTearoffs ()
            {
                // An exception let out of an idle callback ends the app
                try
                {
                    self.CloseTearoffsForRootWindowClosed();
                }
                catch (Exception exc)
                {
                    Logger.LogError("DockingManager: Could not close every tearoff with the root window", exc);
                }

                return GLib.Constants.SOURCE_REMOVE;
            }
        }

        // A tearoff's close button comes here once the app has agreed to it, and the base runs the whole close, a panel's veto included.
        //  A yes lets GTK close it.
        private void OnTearoffWindowClosingAgreed (object sender, CancelEventArgs e)
        {
            if (!this.DoTearoffWindowClose((Gtk.Window)sender))
            {
                e.Cancel = true;
            }
        }

        // A tearoff closed some way none of this manager's own paths ran for, such as the app calling Destroy on it. Those paths all let
        //  go of the window first, so they are never heard here. It is let go of now, and once it is no longer tracked the base
        //  forgets it, closing its panels, without closing the window again.
        private void OnTearoffWindowClosed (object sender, EventArgs e)
        {
            var window = (Gtk.Window)sender;
            this.StopTrackingWindow(window);
            this.DetachTearoffSubscriptions(window);
            this.SilentlyForceCloseTearoffWindow(window);
        }

        // The window manager hid a window. X11 forgets where a hidden window is, and a layout can be saved while one is.
        private void OnWindowHidden (Gtk.Window window, DockPoint place)
        {
            if (m_tearoffWindows.ContainsKey(window))
            {
                m_tearoffWindows[window] = place;
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// Makes the window a tearoff is shown in. Null, the default, makes a plain ThemedWindow. The manager sets the window's
        /// contents, title and size, so leave those unset.
        /// </summary>
        public Func<ThemedWindow> CreateNewTearoffWindowHandler { get; set; }

        /// <summary>The window manager tracking the root window and its tearoffs, which keeps the tearoffs above the root and has them minimize with it</summary>
        public WindowManager Windows { get; }

        /// <summary>
        /// How each tearoff window's title is chosen (see <see cref="eTearoffWindowTitleStyle"/>). Default:
        /// <see cref="eTearoffWindowTitleStyle.Summary"/>.
        /// </summary>
        public eTearoffWindowTitleStyle TearoffWindowTitleStyle
        {
            get => m_tearoffWindowTitleStyle;
            set
            {
                m_tearoffWindowTitleStyle = value;
                this.RefreshTearoffWindowTitles();
            }
        }

        /// <summary>
        /// Under <see cref="eTearoffWindowTitleStyle.Summary"/>, the most panel titles a tearoff's title lists by name; a tearoff holding
        /// more is titled by its first panel and how many more ("Panel A +2"). Below 1 counts as 1. Default:
        /// <see cref="DockTearoffWindowTitle.kDefaultSummaryLimit"/> (2).
        /// </summary>
        public int TearoffWindowTitleSummaryLimit
        {
            get => m_tearoffWindowTitleSummaryLimit;
            set
            {
                m_tearoffWindowTitleSummaryLimit = value;
                this.RefreshTearoffWindowTitles();
            }
        }

        /// <summary>
        /// The title every tearoff window takes under <see cref="eTearoffWindowTitleStyle.Fixed"/>, and any tearoff with no panel titled
        /// in text takes under the other styles. Empty, the default, uses the root window's title.
        /// </summary>
        public string FixedTearoffWindowTitle
        {
            get => m_fixedTearoffWindowTitle;
            set
            {
                m_fixedTearoffWindowTitle = value;
                this.RefreshTearoffWindowTitles();
            }
        }

        /// <summary>When true, the default, the tab of each closable panel shows an X that closes it</summary>
        public bool ShowTabHeaderClose { get; set; } = true;

        /// <summary>When true, the default, a middle click on a tab closes that panel if it can be closed</summary>
        public bool AllowMiddleMouseClose { get; set; } = true;

        /// <summary>How far, in pixels, a press on a panel header or a tab moves before it starts a drag</summary>
        public double DragThreshold { get; set; } = DockDragRules.kDefaultDragThreshold;

        /// <summary>The docking drag going on now, or null</summary>
        internal DockDrag LiveDrag { get; private set; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Registers root zones that live in the root window</summary>
        public void RegisterRootDockZones (params DockZoneView[] dockZones) => this.RegisterRootDockZones(this.RootWindow, dockZones);

        /// <summary>
        /// Registers root zones hosted by <paramref name="window"/>. Each zone's view model must have been made for this manager; a zone
        /// with a <see cref="DockZoneView.GroupId"/> is what a layout and a panel's default group find it by.
        /// </summary>
        public void RegisterRootDockZones (Gtk.Window window, params DockZoneView[] dockZones)
        {
            foreach (DockZoneView zone in dockZones)
            {
                if (zone.ViewModel.Manager != this)
                {
                    // A zone's whole tree points at its manager, so it can only be registered with the one it was made for
                    Logger.LogError($"DockingManager: root zone '{zone.GroupId ?? "<no group>"}' was made for a different manager, and was not registered");
                    continue;
                }

                if (!m_windowWatches.ContainsKey(window))
                {
                    m_windowWatches[window] = new DockingWindowWatch(this, window);
                }

                this.RecordRootZone(window, zone);
            }
        }

        /// <summary>
        /// Makes a root zone for the root window, with a view model for this manager, and registers it. Put the returned view wherever
        /// the root window's docking area goes.
        /// </summary>
        public DockZoneView CreateRootDockZone (string groupId = null)
        {
            DockZoneView zone = DockZoneView.New(new DockZoneViewModel(this));
            zone.GroupId = groupId;
            this.RegisterRootDockZones(zone);
            return zone;
        }

        /// <summary>
        /// Tears a panel off into its own window, as big as the zone it leaves. The position is the window's top left corner in the
        /// screen's pixels, and only counts where an app may place its windows (X11).
        /// </summary>
        public Result<Gtk.Window> DoTearoff (IDockableDisplayElement element, double x, double y)
        {
            DockZoneSize size = element.DockingAdapter.Location?.UI?.RenderSize ?? DockZoneSize.Empty;
            return this.DoTearoff(element, x, y, size.Width, size.Height);
        }

        /// <summary>Tears a panel off into its own window, with room for a zone of the given size</summary>
        public Result<Gtk.Window> DoTearoff (IDockableDisplayElement element, double x, double y, double width, double height)
            => this.DoTearoffCore(element, new DockWindowBounds(x, y, width, height));

        /// <summary>
        /// Moves a whole zone into its own window, as big as the zone is now. The position is the window's top left corner in the screen's
        /// pixels, and only counts where an app may place its windows (X11).
        /// </summary>
        public Result<Gtk.Window> DoGroupTearoff (DockZoneViewModel sourceZone, double x, double y)
        {
            DockZoneSize size = sourceZone.UI?.RenderSize ?? DockZoneSize.Empty;
            return this.DoGroupTearoff(sourceZone, x, y, size.Width, size.Height);
        }

        /// <summary>Moves a whole zone into its own window, with room for a zone of the given size</summary>
        public Result<Gtk.Window> DoGroupTearoff (DockZoneViewModel sourceZone, double x, double y, double width, double height)
            => this.DoGroupTearoffCore(sourceZone, new DockWindowBounds(x, y, width, height));

        /// <summary>Tears a panel off into a window under the pointer, as the panel menu's Tear Off Panel does. Does nothing for a panel that can't tear off.</summary>
        internal void TearOffPanel (DockingContentAdapterModel panel)
        {
            if (panel.CanTearoff && (panel.Display != null))
            {
                DockPoint? pointer = WindowPlacement.Current.TryGetPointer(out DockPoint at) ? at : null;
                this.TearOff(panel, panel.Location, pointer, null);
            }
        }

        /// <summary>A tab dragged out of its strip. <paramref name="tab"/> is what to fade while it is.</summary>
        internal void DragPanel (DockZoneView zoneView, DockingContentAdapterModel panel, Gtk.Widget tab, Gtk.GestureDrag gesture)
        {
            if (panel.CanTearoff && (panel.Display != null))
            {
                Gtk.Window window = this.GetWindowForZone(zoneView);
                this.BeginDrag(new DockDrag.Subject(zoneView.ViewModel, panel, window, false, null, DockZoneView.ReadTitle(panel)), tab, gesture);
            }
        }

        /// <summary>
        /// A header dragged past the threshold. The zone it is on moves, or the whole tearoff when that zone is all there is in one.
        /// </summary>
        /// <param name="zoneView">The zone whose header was pressed</param>
        /// <param name="gesture">The drag of its header</param>
        /// <param name="pressInZone">Where the press was in the zone</param>
        internal void DragFromHeader (DockZoneView zoneView, Gtk.GestureDrag gesture, DockPoint pressInZone)
        {
            DockZoneViewModel zone = zoneView.ViewModel;
            Gtk.Window window = this.GetWindowForZone(zoneView);
            bool isInTearoff = (window != null) && m_tearoffWindows.ContainsKey(window);
            DockZoneViewModel tearoffRoot = isInTearoff ? this.GetRootZoneForWindow(window)?.ViewModel : null;

            // The shared rule leaves a tearoff's own root zone to its title bar, which can't dock it here, so its header has to
            bool isWholeTearoff = isInTearoff
                && ((tearoffRoot == zone) || (DockDragRules.ChooseHeaderDragSubject(zone, isInTearoff, tearoffRoot) == eHeaderDragSubject.TearoffRoot));
            if (isWholeTearoff || (DockDragRules.ChooseHeaderDragSubject(zone, isInTearoff, tearoffRoot) == eHeaderDragSubject.ThisZone))
            {
                this.BeginDrag(new DockDrag.Subject(isWholeTearoff ? tearoffRoot : zone, null, window, isWholeTearoff, pressInZone, zoneView.Leaf?.Header.Title), zoneView, gesture);
            }
        }

        // ===========[ DockingManagerBase Implementations ]====================
        protected override DockZoneViewModel GetZoneViewModel (DockZoneView zone) => zone.ViewModel;
        protected override string GetZoneGroupId (DockZoneView zone) => zone.GroupId;

        protected override IEnumerable<DockZoneView> EnumerateZoneTree (DockZoneView rootZone)
        {
            yield return rootZone;
            foreach (DockZoneView child in rootZone.ChildZoneViews)
            {
                foreach (DockZoneView descendant in this.EnumerateZoneTree(child))
                {
                    yield return descendant;
                }
            }
        }

        // A window with no zones left takes no more drops, and is not kept. A tearoff's is let go of with the rest of the tearoff.
        protected override void OnRootZoneDeregistered (DockZoneView zone)
        {
            foreach (Gtk.Window window in m_windowWatches.Keys.Where(w => !m_tearoffWindows.ContainsKey(w)).ToList())
            {
                // The zone is still in its window's list as this is called
                if (this.TryGetZonesForWindow(window, out IReadOnlyList<DockZoneView> zones) && zones.All(z => z == zone)
                    && m_windowWatches.Remove(window, out DockingWindowWatch watch))
                {
                    watch.Dispose();
                }
            }
        }

        // Placement bounds: the whole window, in the screen's pixels; see the class comment
        protected override DockWindowBounds GetWindowBounds (Gtk.Window window)
        {
            if (!WindowPlacement.Current.TryGetPosition(window, out DockPoint position))
            {
                m_tearoffWindows.TryGetValue(window, out position);
            }

            // GTK keeps a window's default size up to date as the window is resized, and as what to restore while it is maximized. The size it
            //  is laid out at leaves out the border some desktops need drawn, so a tearoff opened at that would shrink with every load.
            window.GetDefaultSize(out int width, out int height);
            if ((width <= 0) || (height <= 0))
            {
                width = window.GetWidth();
                height = window.GetHeight();
            }

            int scale = window.GetScaleFactor();
            return new DockWindowBounds(position.X, position.Y, width * scale, height * scale);
        }

        // Placement to creation: the size down from pixels, and less the title bar
        protected override DockWindowBounds ToTearoffCreationBounds (DockWindowBounds placementBounds)
        {
            int scale = this.RootWindow.GetScaleFactor();
            double height = Math.Max(0.0, (placementBounds.Height / scale) - MeasureTearoffTitleBar());
            return new DockWindowBounds(placementBounds.X, placementBounds.Y, placementBounds.Width / scale, height);
        }

        protected override bool IsWindowTracked (Gtk.Window window) => (window == this.RootWindow) || m_tearoffWindows.ContainsKey(window);

        protected override void StopTrackingWindow (Gtk.Window window)
        {
            m_tearoffWindows.Remove(window);
            this.Windows.StopTracking(window);
        }

        // Once the main loop has got past what is already queued, laying out included, so a burst of changes saves once
        protected override void RunAfterLayoutChangesSettle (Action save)
        {
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, _Save);

            bool _Save ()
            {
                // An exception let out of an idle callback ends the app
                try
                {
                    save();
                }
                catch (Exception exc)
                {
                    Logger.LogError("DockingManager: Could not save the layout", exc);
                }

                return GLib.Constants.SOURCE_REMOVE;
            }
        }

        // A zone's size is part of what a layout saves, so DockZoneView reports each new size it is laid out at, and an auto-saving
        //  manager saves once the change settles
        internal void OnZoneSizeChanged () => this.TriggerLayoutAutoSave();

        // Destroy, unlike Close, does not ask the window, so a close the base has already run does not run again
        protected override void CloseWindow (Gtk.Window window) => window.Destroy();

        // Through the window manager, so the activation order it keeps follows it
        protected override void ActivateWindow (Gtk.Window window) => this.Windows.BringToFront(window);

        protected override Result<Gtk.Window> CreateAndStockTearoffWindow (DockZoneViewModel rootZone, DockWindowBounds bounds)
        {
            ThemedWindow window = null;
            DockZoneView zoneView = null;
            try
            {
                window = this.CreateNewTearoffWindowHandler?.Invoke() ?? ThemedWindow.New();
                zoneView = DockZoneView.New(rootZone);
                window.WindowContents = zoneView;
                window.SetDefaultSize((int)Math.Round(bounds.Width), (int)Math.Round(bounds.Height) + MeasureTearoffTitleBar());
                window.ClosingAgreed += this.OnTearoffWindowClosingAgreed;
                window.Closed += this.OnTearoffWindowClosed;

                var position = new DockPoint(bounds.X, bounds.Y);
                m_tearoffWindows[window] = position;
                this.RecordTearoffRootZone(window, rootZone);
                this.RegisterRootDockZones(window, zoneView);

                // Tracking it shows it, in front of the root, and only a window that is showing can be moved
                this.Windows.Track(window);
                WindowPlacement.Current.Move(window, position);
                rootZone.ClearPassAlongUISize();
                return Result<Gtk.Window>.Success(window);
            }
            catch (Exception exc)
            {
                // The zone control lets go of the zone and of the panel it shows, so the zone can go back where it was and a new control
                //  there can show the same panel
                zoneView?.Teardown();
                if (window != null)
                {
                    this.StopTrackingWindow(window);
                    this.DetachTearoffSubscriptions(window);
                    window.Destroy();
                }

                Logger.LogError("Window tearoff creation failed!", exc);
                return Result<Gtk.Window>.Error("DockingManager: Window tearoff failed");
            }
        }

        // Recording a tearoff titles it, so this runs before it is first shown
        protected override void ApplyTearoffWindowTitle (Gtk.Window window, IReadOnlyList<DockingContentAdapterModel> panels)
        {
            window.SetTitle(DockTearoffWindowTitle.Pick(
                this.TearoffWindowTitleStyle,
                panels,
                this.FixedTearoffWindowTitle,
                this.RootWindow.GetTitle(),
                this.TearoffWindowTitleSummaryLimit
            ));
        }

        protected override void DetachTearoffSubscriptions (Gtk.Window window)
        {
            if (m_windowWatches.Remove(window, out DockingWindowWatch watch))
            {
                watch.Dispose();
            }

            if (window is ThemedWindow themedWindow)
            {
                themedWindow.ClosingAgreed -= this.OnTearoffWindowClosingAgreed;
                themedWindow.Closed -= this.OnTearoffWindowClosed;
                (themedWindow.WindowContents as DockZoneView)?.Teardown();

                // GTK leaves a closed window at the root of what was in it, and either would then keep the other
                themedWindow.WindowContents = null;
            }
        }

        // For the layout file. A window this manager no longer tracks is already closing, and is left out of it.
        protected override bool TryCaptureWindowLayoutState (Gtk.Window window, out DockWindowLayoutState state)
        {
            if (!m_tearoffWindows.ContainsKey(window))
            {
                state = default;
                return false;
            }

            state = new DockWindowLayoutState(this.GetWindowBounds(window), window.IsMaximized(), window.IsFullscreen());
            return true;
        }

        protected override void ApplyWindowLayoutState (Gtk.Window window, DockWindowLayoutState state)
        {
            if (state.IsFullscreen)
            {
                window.Fullscreen();
            }
            else if (state.IsMaximized)
            {
                window.Maximize();
            }
        }

        // ===========[ Helper Methods ]========================================
        private void BeginDrag (DockDrag.Subject subject, Gtk.Widget dimmed, Gtk.GestureDrag gesture)
        {
            this.LiveDrag?.CallOff();
            if (subject.SourceWindow == null)
            {
                return;
            }

            var drag = new DockDrag(subject, dimmed, this.OnDragOver);
            this.LiveDrag = drag;
            this.IsZoneDragDropUnderway = true;
            if (!drag.Begin(gesture))
            {
                this.LiveDrag = null;
                this.IsZoneDragDropUnderway = false;
            }
        }

        private void OnDragOver (DockDrag drag)
        {
            // One that was called off by the start of another has nothing left to do, and must not end the other
            if (this.LiveDrag != drag)
            {
                return;
            }

            this.LiveDrag = null;
            try
            {
                // What is dragged stays docked until now, so the app can have closed it, or moved it to another zone, in the meantime
                DockZoneViewModel source = (drag.Dragged.Panel != null) ? drag.Dragged.Panel.Location : drag.Dragged.Zone;
                if ((source == null) || !this.IsInAnyTree(source))
                {
                    Logger.LogInfo("DockingManager: What was dragged closed before it was let go, so there is nothing to move");
                    return;
                }

                switch (drag.Outcome)
                {
                    case eDockDragOutcome.Dock:
                        this.Dock(drag, source);
                        break;

                    case eDockDragOutcome.TearOff when drag.Dragged.IsWholeTearoff:
                        this.MoveTearoff(drag);
                        break;

                    case eDockDragOutcome.TearOff:
                        this.TearOff(drag.Dragged.Panel, source, drag.ReleasedAt, drag.Dragged.PressInZone);
                        break;
                }
            }
            finally
            {
                this.IsZoneDragDropUnderway = false;
            }
        }

        // Tears a panel off, or with none the whole zone, into a window at the pointer
        private void TearOff (DockingContentAdapterModel panel, DockZoneViewModel zone, DockPoint? pointer, DockPoint? pressInZone)
        {
            // The header is the top of the zone, which sits under the new window's title bar
            DockPoint? cursorOffset = pressInZone.HasValue ? new DockPoint(pressInZone.Value.X, pressInZone.Value.Y + MeasureTearoffTitleBar()) : null;
            DockZoneSize size = zone.UI?.RenderSize ?? DockDragRules.kFallbackPanelSize;
            DockTearoffPlacement placement = DockDragRules.PlaceTearoff(size, pointer ?? default, cursorOffset, this.RootWindow.GetScaleFactor());
            var bounds = new DockWindowBounds(placement.Origin.X, placement.Origin.Y, placement.Width, placement.Height);
            if (panel != null)
            {
                this.DoTearoffCore(panel.Display, bounds);
            }
            else
            {
                this.DoGroupTearoffCore(zone, bounds);
            }
        }

        // A tearoff let go away from every zone is already a window of its own, so it only goes to where it was let go
        private void MoveTearoff (DockDrag drag)
        {
            Gtk.Window window = drag.Dragged.SourceWindow;
            if (drag.ReleasedAt.HasValue && drag.Dragged.PressInZone.HasValue)
            {
                int scale = window.GetScaleFactor();
                DockPoint press = drag.Dragged.PressInZone.Value;
                var topLeft = new DockPoint(drag.ReleasedAt.Value.X - (press.X * scale), drag.ReleasedAt.Value.Y - ((press.Y + MeasureTitleBar(window)) * scale));
                WindowPlacement.Current.Move(window, topLeft);
            }
        }

        // The other stacks tear what is dragged off as the drag starts, so by the drop it is the root zone of a window, and the drop puts
        //  that zone into the target and closes the window. Here it is still in its zone. It is taken out into a zone of its own first,
        //  with no window, and goes the same way from there.
        private void Dock (DockDrag drag, DockZoneViewModel source)
        {
            DockZoneViewModel target = drag.DropZone;
            if (drag.Dragged.IsWholeTearoff)
            {
                // Onto itself is nowhere new
                if (drag.DropWindow != drag.Dragged.SourceWindow)
                {
                    this.CommitDrop(target, source, drag.DropDirection, drag.Dragged.SourceWindow, drag.DropWindow);
                }

                return;
            }

            // 1. A zone, or the only panel in one, dropped on that same zone is where it already is
            DockingContentAdapterModel panel = drag.Dragged.Panel;
            if ((target == source) && ((panel == null) || (source.DockedContent.Count == 1)))
            {
                return;
            }

            // 2. A zone leaving a split of two folds that split away. What is left of it, the other half, takes the split's place. In the
            //     root of a window it is the other way around: that zone stays, and takes in what the other half held. A drop on whichever
            //     of the two goes is one on the other.
            DockZoneViewModel split = ((panel == null) || (source.DockedContent.Count == 1)) ? source.Parent : null;
            DockZoneViewModel otherHalf = (split?.Children.Count == 2) ? split.Children.First(z => z != source) : null;
            DockDragOrigin origin = (panel != null) ? DockDragOrigin.ForPanel(panel) : DockDragOrigin.ForZone(source);
            DockZoneViewModel lifted = this.Lift(source, panel);
            if (lifted == null)
            {
                return;
            }

            if ((otherHalf != null) && !this.IsInAnyTree(target))
            {
                target = (target == otherHalf) ? split
                    : (target == split) ? otherHalf
                    : target;
            }

            // 3. The window it was dragged from still has whatever else was in it, so there is none to close: the root window stands for
            //     none, since a drop never closes that
            if (this.IsInAnyTree(target))
            {
                this.CommitDrop(target, lifted, drag.DropDirection, this.RootWindow, drag.DropWindow);
            }
            else
            {
                Logger.LogError("DockingManager: The zone a panel was dropped on is gone, so the panel goes back where it was");
                this.ReturnCanceledDrag(origin, lifted, this.RootWindow);
            }
        }

        // Takes a panel, or with none the whole zone, out of the tree, into a zone in no window
        private DockZoneViewModel Lift (DockZoneViewModel zone, DockingContentAdapterModel panel)
        {
            if (panel != null)
            {
                if (!zone.RemoveDockedContent(panel))
                {
                    Logger.LogError("DockingManager: A dragged panel could not be taken out of its zone, and stays there");
                    return null;
                }

                var lifted = new DockZoneViewModel(this);
                lifted.AddDockedContent(panel);
                return lifted;
            }

            if (zone.Parent != null)
            {
                zone.UnparentAndDistributeSibling();
                return zone;
            }

            // A root zone stays for its window, and is left empty
            return zone.DuplicateAndClear();
        }

        private bool IsInAnyTree (DockZoneViewModel zone)
        {
            return this.RootZones.Any(root => TreeTraversal<DockZoneViewModel>.All(root.ViewModel).Contains(zone));
        }

        // The height a tearoff's title bar is taken to have, both to work out the size of the zone under it and to add it back on. It comes
        //  from the desktop's theme as well as what is asked for, so a new window's is measured. An app's own kind of tearoff window can
        //  have a taller one, which makes its zone a little shorter than asked, and never changes the window's size over a save and load.
        private static int MeasureTearoffTitleBar ()
        {
            ThemedWindow sample = ThemedWindow.New();
            int height = MeasureTitleBar(sample);
            sample.Destroy();
            return height;
        }

        private static int MeasureTitleBar (Gtk.Window window)
        {
            int height = 0;
            window.GetTitlebar()?.Measure(Gtk.Orientation.Vertical, -1, out height, out int _, out int _, out int _);
            return height;
        }
    }
}
