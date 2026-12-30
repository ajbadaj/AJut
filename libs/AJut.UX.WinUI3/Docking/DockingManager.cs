namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading.Tasks;
    using AJut;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX;
    using AJut.UX.Controls;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Windowing;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media;
    using Windows.Foundation;

    // ===========[ DockingManager ]==========================================
    // Central orchestrator for a single WinUI3 docking experience.
    //
    // The registry, the display factory, tearoff bookkeeping and every close path live in
    // DockingManagerBase in AJut.UX, shared with the other toolkits. This adds the WinUI3 parts:
    //   - Microsoft.UI.Xaml.Window for tearoff windows
    //   - AppWindow.Move / Resize instead of Window.Left / .Width etc.
    //   - AppWindow.Closing (cancelable) for tearoff close interception
    //   - Win32 GetCursorPos / GetAsyncKeyState P/Invokes for RunDragSearch
    //   - VisualTreeHelper.FindElementsInHostCoordinates for drop hit-testing
    //   - The managed MenuBarItem
    public class DockingManager : DockingManagerBase<Window, DockZone>
    {
        // ===========[ Constants ]============================================
        private const double kTearoffDragOpacity = 0.65;

        // ===========[ Fields ]===============================================
        private readonly WindowManager m_windowManager = new();
        private readonly DockTearoffScaling m_tearoffScaling;
        private MenuBarItem m_managedMenuBarItem;
        private eTearoffWindowTitleStyle m_tearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary;
        private string m_fixedTearoffWindowTitle = string.Empty;
        private int m_tearoffWindowTitleSummaryLimit = DockTearoffWindowTitle.kDefaultSummaryLimit;
        private bool m_showTearoffWindowsInTaskbar = true;
        private string m_tearoffWindowIconPath;
        private nint m_tearoffWindowIcon;
        private bool m_showTearoffWindowIconInTitleBar = true;

        // ===========[ Construction / Disposal ]=========================================
        public DockingManager(
            Window rootWindow,
            string uniqueId,
            string persistentStorageFilePath = null,
            eDockingAutoSaveMethod autoSaveMethod = eDockingAutoSaveMethod.None)
            : base(rootWindow, uniqueId, persistentStorageFilePath, autoSaveMethod)
        {
            m_tearoffScaling = new DockTearoffScaling(() => this.GetDisplayScale(this.RootWindow), DisplayScaleFuncs.GetScaleAt);
            this.CreateNewTearoffWindowHandler = () => new Window();
            this.ShowTearoffWindowHandler = w => w.Activate();

            // WindowManager tracks tearoff window lifecycle and activation order.
            // CollectionChanged fires when a window is removed (closed) so we can
            // clean up stale docking-map entries even if our own close handler
            // didn't run (belt-and-suspenders against null AppWindow crashes).
            // It leaves closing the tearoffs with the root window to this manager,
            // which closes them after the root's close is handled (OnRootWindowClosed).
            // If both closed them, each tearoff would close twice, and that crashes the app.
            m_windowManager.CloseChildrenWithRoot = false;
            m_windowManager.Setup(rootWindow);
            ((INotifyCollectionChanged)m_windowManager).CollectionChanged += this.OnWindowManagerCollectionChanged;

            // When the root window closes, force-close all tearoff windows once its close
            // is handled (bypass CanClose veto so orphaned tearoffs don't outlive the app).
            this.RootWindow.Closed += this.OnRootWindowClosed;

            // When the root window is re-activated (e.g. user clicks our taskbar entry),
            // bring all tearoff windows back to front in their relative activation order.
            this.RootWindow.Activated += this.OnRootWindowActivated;
        }

        protected override void OnDisposing ()
        {
            // Drop the menu bar subscriptions before everything else - if the menu was
            // wired up via ManageMenu, those subs are the loudest stragglers because
            // they capture the MenuBarItem (which lives on RootWindow).
            if (m_managedMenuBarItem != null)
            {
                this.UISyncVM.PanelStateChanged -= this.OnUISyncVMPanelStateChanged;
                ((INotifyCollectionChanged)this.UISyncVM.PanelTypeEntries).CollectionChanged -= this.OnUISyncVMPanelTypeEntriesChanged;

                // The MenuFlyoutItem / ToggleMenuFlyoutItem children added by RebuildMenuItems
                // each have a Click handler whose target is this manager. Drop them now or
                // they will pin this manager for as long as the MenuBarItem stays alive.
                this.DetachAndRemoveManagedMenuItems(m_managedMenuBarItem);
                m_managedMenuBarItem = null;
            }

            // Unsubscribe from root window events to break the reference chain
            // that keeps this DockingManager (and everything it references) alive
            // as long as the root window exists.
            this.RootWindow.Closed -= this.OnRootWindowClosed;
            this.RootWindow.Activated -= this.OnRootWindowActivated;
            ((INotifyCollectionChanged)m_windowManager).CollectionChanged -= this.OnWindowManagerCollectionChanged;

            // The window manager itself subscribes to RootWindow events during Setup.
            // Without this Dispose call its subs would keep RootWindow -> WindowManager ->
            // DockingManager pinned for the life of the application.
            m_windowManager.Dispose();

            this.CreateNewTearoffWindowHandler = null;
            this.ShowTearoffWindowHandler = null;
        }

        protected override void OnRootZoneDisposing (DockZone zone)
        {
            zone.Loaded -= this.MainWindowDockZone_Loaded;
            zone.Unloaded -= this.MainWindowDockZone_Unloaded;

            // The drop overlay's 5 DockDropInsertionDriverWidgets each hold InsertionZone = their
            // zone. A widget whose native peer lingers past teardown would otherwise root the whole
            // docked graph through that back-ref. Sever it on every zone in the tree, not just root.
            foreach (DockZone treeZone in TreeTraversal<DockZone>.All(zone))
            {
                treeZone.ReleaseDropOverlay();
            }
        }

        // ===========[ Properties ]===========================================

        /// <summary>Factory for creating new tearoff windows. Default creates a plain Window.</summary>
        public Func<Window> CreateNewTearoffWindowHandler { private get; set; }

        /// <summary>Action called to show a tearoff window. Default calls Window.Activate().</summary>
        public Action<Window> ShowTearoffWindowHandler { get; set; }

        /// <summary>When true, each panel header shows an X close button. Default: true.</summary>
        public bool ShowPanelClose { get; set; } = true;

        /// <summary>When true, each tab strip header shows an X close button. Default: true.</summary>
        public bool ShowTabHeaderClose { get; set; } = true;

        /// <summary>When true, middle-clicking a tab header closes that panel. Default: true.</summary>
        public bool AllowMiddleMouseClose { get; set; } = true;

        /// <summary>
        /// Pixels the pointer must travel after press before a drag is initiated
        /// (header drag, title-bar drag, or tab drag to tearoff). Default: 8.
        /// </summary>
        public double DragThresholdPixels { get; set; } = DockDragRules.kDefaultDragThreshold;

        /// <summary>
        /// The title every tearoff takes under <see cref="eTearoffWindowTitleStyle.Fixed"/>, and any tearoff with no panel
        /// titled in text takes under the other styles. Empty, the default, uses the root window's title.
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

        /// <summary>
        /// How each tearoff's title is chosen: the title Windows shows for it in the taskbar, Alt+Tab, Task View and to screen
        /// readers, and the one its own title bar draws (see <see cref="eTearoffWindowTitleStyle"/>).
        /// Default: <see cref="eTearoffWindowTitleStyle.Summary"/>.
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
        /// Under <see cref="eTearoffWindowTitleStyle.Summary"/>, the most panel titles a tearoff's title lists by name; a
        /// tearoff holding more is titled by its first panel and how many more ("Panel A +2"). Below 1 counts as 1.
        /// Default: <see cref="DockTearoffWindowTitle.kDefaultSummaryLimit"/> (2).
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
        /// Whether each tearoff window gets a taskbar entry of its own, titled by its window title (true, the default). Off,
        /// a tearoff shows in the taskbar only through the root window's entry. Applies to tearoffs already open too.
        /// </summary>
        public bool ShowTearoffWindowsInTaskbar
        {
            get => m_showTearoffWindowsInTaskbar;
            set
            {
                m_showTearoffWindowsInTaskbar = value;
                foreach (Window tearoff in this.WindowsWithZones.Where(w => w != this.RootWindow).ToList())
                {
                    this.ApplyTaskbarEntry(tearoff);
                }
            }
        }

        /// <summary>
        /// The icon every tearoff window takes: an .ico file path (relative to the app's folder when not rooted), or an
        /// ms-appx:/// path into the app's folder. Empty, the default, or a path no icon loads from, and a tearoff takes the
        /// root window's icon, or the app's own icon when the root window has none. Applies to tearoffs already open too.
        /// </summary>
        public string TearoffWindowIconPath
        {
            get => m_tearoffWindowIconPath;
            set
            {
                m_tearoffWindowIconPath = value;
                m_tearoffWindowIcon = DockTearoffWindowIcon.Load(value);
                foreach (Window tearoff in this.WindowsWithZones.Where(w => w != this.RootWindow).ToList())
                {
                    this.ApplyTearoffWindowIcon(tearoff);
                }
            }
        }

        /// <summary>
        /// Whether each tearoff window draws its icon in its title bar, beside its title (true, the default). Applies to
        /// tearoffs already open too.
        /// </summary>
        public bool ShowTearoffWindowIconInTitleBar
        {
            get => m_showTearoffWindowIconInTitleBar;
            set
            {
                m_showTearoffWindowIconInTitleBar = value;
                foreach (Window tearoff in this.WindowsWithZones.Where(w => w != this.RootWindow).ToList())
                {
                    if (tearoff.Content is DockTearoffContainerPanel drawnTitleBar)
                    {
                        drawnTitleBar.ShowIcon = value;
                    }
                }
            }
        }

        // ===========[ Menu Management ]======================================

        /// <summary>
        /// Populate a <see cref="MenuBarItem"/> with toggle/add entries for each registered
        /// panel type. The menu stays synchronized with panel state - checked items indicate
        /// visible panels; clicking a toggle item shows/hides the panel.
        /// </summary>
        public void ManageMenu (MenuBarItem menuBarItem)
        {
            // If the caller hands us a different bar than last time, drop the prior subs
            // first so the old bar isn't held hostage and we don't end up double-firing.
            if (m_managedMenuBarItem != null && m_managedMenuBarItem != menuBarItem)
            {
                this.UISyncVM.PanelStateChanged -= this.OnUISyncVMPanelStateChanged;
                ((INotifyCollectionChanged)this.UISyncVM.PanelTypeEntries).CollectionChanged -= this.OnUISyncVMPanelTypeEntriesChanged;
                this.DetachAndRemoveManagedMenuItems(m_managedMenuBarItem);
            }

            m_managedMenuBarItem = menuBarItem;
            this.RebuildMenuItems(menuBarItem);

            // Defensive -= before += so re-entry into ManageMenu (same bar) cannot double-subscribe.
            this.UISyncVM.PanelStateChanged -= this.OnUISyncVMPanelStateChanged;
            this.UISyncVM.PanelStateChanged += this.OnUISyncVMPanelStateChanged;

            var entries = (INotifyCollectionChanged)this.UISyncVM.PanelTypeEntries;
            entries.CollectionChanged -= this.OnUISyncVMPanelTypeEntriesChanged;
            entries.CollectionChanged += this.OnUISyncVMPanelTypeEntriesChanged;
        }

        private void OnUISyncVMPanelStateChanged (object sender, DockPanelAddRemoveUISync.PanelStateChangedEventArgs e)
        {
            if (m_managedMenuBarItem == null)
            {
                return;
            }

            if (e.IsStructuralChange)
            {
                this.RebuildMenuItems(m_managedMenuBarItem);
            }
            else
            {
                this.UpdateMenuCheckedStates(m_managedMenuBarItem);
            }
        }

        private void OnUISyncVMPanelTypeEntriesChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            if (m_managedMenuBarItem != null)
            {
                this.RebuildMenuItems(m_managedMenuBarItem);
            }
        }

        // Drops every menu item that RebuildMenuItems added, unsubscribing each Click
        // handler before removing the item. Without the -= step, the removed items
        // would still hold strong refs back to this manager via their handler targets
        // until GC collected them. Used by Dispose, ManageMenu (when re-targeting to
        // a different bar), and RebuildMenuItems (which wipes before rebuilding).
        private void DetachAndRemoveManagedMenuItems (MenuBarItem menuBarItem)
        {
            for (int i = menuBarItem.Items.Count - 1; i >= 0; --i)
            {
                var item = menuBarItem.Items[i];
                if (item is ToggleMenuFlyoutItem toggle)
                {
                    toggle.Click -= this.OnManagedToggleMenuItemClicked;
                }
                else if (item is MenuFlyoutItem flyout)
                {
                    flyout.Click -= this.OnManagedAddMenuItemClicked;
                }
                menuBarItem.Items.RemoveAt(i);
            }
        }

        private void RebuildMenuItems (MenuBarItem menuBarItem)
        {
            this.DetachAndRemoveManagedMenuItems(menuBarItem);

            foreach (var desc in this.UISyncVM.GenerateMenuDescriptors())
            {
                if (desc.IsToggle)
                {
                    var toggle = new ToggleMenuFlyoutItem
                    {
                        Text = desc.DisplayName,
                        Tag = desc.PanelType,
                        IsChecked = desc.IsChecked,
                    };

                    toggle.Click += this.OnManagedToggleMenuItemClicked;
                    menuBarItem.Items.Add(toggle);
                }
                else
                {
                    var item = new MenuFlyoutItem
                    {
                        Text = $"Add {desc.DisplayName}",
                        Tag = desc.PanelType,
                    };

                    item.Click += this.OnManagedAddMenuItemClicked;
                    menuBarItem.Items.Add(item);
                }
            }
        }

        private void UpdateMenuCheckedStates (MenuBarItem menuBarItem)
        {
            foreach (var item in menuBarItem.Items)
            {
                if (item is ToggleMenuFlyoutItem toggle && toggle.Tag is Type panelType)
                {
                    DockPanelTypeEntry entry = this.UISyncVM.FindEntry(panelType);
                    if (entry != null)
                    {
                        toggle.IsChecked = entry.HasActiveInstance;
                    }
                }
            }
        }

        private void OnManagedToggleMenuItemClicked (object sender, RoutedEventArgs e)
        {
            if (sender is ToggleMenuFlyoutItem toggle && toggle.Tag is Type panelType)
            {
                this.UISyncVM.RequestSetToggleState(panelType);
            }
        }

        private void OnManagedAddMenuItemClicked (object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Type panelType)
            {
                this.UISyncVM.RequestAdd(panelType);
            }
        }

        // ===========[ Zone Registration ]====================================

        public void RegisterMainWindowRootDockZones(params DockZone[] dockZones)
        {
            this.RegisterRootDockZones(this.RootWindow, dockZones);

            foreach (DockZone zone in dockZones)
            {
                zone.Loaded += this.MainWindowDockZone_Loaded;
                zone.Unloaded += this.MainWindowDockZone_Unloaded;
            }
        }

        private void MainWindowDockZone_Loaded(object sender, RoutedEventArgs e)
        {
            this.ShowAllTearoffWindows();
        }

        private void MainWindowDockZone_Unloaded(object sender, RoutedEventArgs e)
        {
            this.HideAllTearoffWindows();
        }

        public void RegisterRootDockZones(params DockZone[] dockZones)
            => this.RegisterRootDockZones(this.RootWindow, dockZones);

        public void RegisterRootDockZones(Window window, params DockZone[] dockZones)
        {
            foreach (var zone in dockZones)
            {
                // Auto-assign GroupId from the control's Name if not already set
                if (DockZone.GetGroupId(zone).IsNullOrEmpty() && zone.Name.IsNotNullOrEmpty())
                {
                    DockZone.SetGroupId(zone, zone.Name);
                }

                if (zone.IsSetup && zone.Manager != this && zone.Manager is DockingManager manager)
                {
                    manager.DeRegisterRootDockZones(zone);
                }

                zone.Manager = this;

                if (zone.ViewModel == null)
                {
                    zone.ViewModel = new DockZoneViewModel(this);
                }

                this.RecordRootZone(window, zone);

                // Rebuild layout now that the zone is fully registered with its window
                // so GetWindowForZone returns the correct window (fixes isInTearoff checks,
                // close button visibility, header-drag suppression for tearoff root zones).
                zone.TriggerLayoutRebuild();
            }
        }

        protected override void OnRootZoneDeregistered (DockZone zone)
        {
            zone.Manager = null;
        }

        // ===========[ Layout Control ]=======================================

        public void ShowAllTearoffWindows()
        {
            // The window manager preserves activation order, so iterating through windows in this way
            //  means we'll show our windows in the order they had activated them!
            m_windowManager.ShowAllWindows(includingRoot: true);
        }

        public void HideAllTearoffWindows()
        {
            // Hidden, not minimized (WindowXT's Hide): a tearoff is owned by the root window, and with no taskbar entry of
            //  its own (ShowTearoffWindowsInTaskbar off) minimized it would sit as a stub in the corner of the desktop
            List<Window> tearoffs = this.WindowsWithZones.Where(w => w != this.RootWindow).ToList();
            foreach (Window window in tearoffs)
            {
                window.AppWindow.Hide();
            }
        }

        // ===========[ Tearoff Window Ops ]===================================

        public Result<Window> DoTearoff(IDockableDisplayElement element, Point newWindowOrigin)
        {
            DockZoneSize dockSize = element.DockingAdapter.Location?.UI?.RenderSize ?? DockZoneSize.Empty;
            return this.DoTearoff(element, newWindowOrigin, new Size(dockSize.Width, dockSize.Height));
        }

        public Result<Window> DoTearoff(IDockableDisplayElement element, Point newWindowOrigin, Size newWindowSize)
            => this.DoTearoffCore(element, new DockWindowBounds(newWindowOrigin.X, newWindowOrigin.Y, newWindowSize.Width, newWindowSize.Height));

        public Result<Window> DoGroupTearoff(DockZoneViewModel sourceZone, Point newWindowOrigin)
        {
            var size = sourceZone.UI?.RenderSize ?? DockZoneSize.Empty;
            return this.DoGroupTearoff(sourceZone, newWindowOrigin, new Size(size.Width, size.Height));
        }

        public Result<Window> DoGroupTearoff(DockZoneViewModel sourceZone, Point newWindowOrigin, Size newTearoffWindowSize)
            => this.DoGroupTearoffCore(sourceZone, new DockWindowBounds(newWindowOrigin.X, newWindowOrigin.Y, newTearoffWindowSize.Width, newTearoffWindowSize.Height));

        // Initiates a zone drag: tears the zone off into its own window first, then
        // immediately starts RunDragSearch with that tearoff window as the drag source.
        // This means the root window's zones become valid drop targets (they are no
        // longer the "source" window and are not skipped in hit-testing).
        //
        // pressScreenPos:    screen cursor position when the user first pressed (for correct
        //                    window origin placement). If null, current cursor pos is used.
        // cursorWindowOffset: where the cursor should appear within the tearoff window, in XAML
        //                    units (i.e. the window is placed so this offset lands under the cursor).
        //                    If null, defaults to (windowWidth/2, 15). The placement scales it to
        //                    the physical pixels the cursor and AppWindow measure in.
        internal async Task InitiateDrag(DockZone zone, Point? pressScreenPos = null, Point? cursorWindowOffset = null)
        {
            if (!User32WindowFuncs.GetCursorPos(out var pt))
            {
                return;
            }

            Window hostWindow = this.GetWindowForZone(zone);
            DockTearoffScaling.DragPlacement placement = m_tearoffScaling.PlaceDrag(
                ((IDockZoneUI)zone).RenderSize,
                ToDockPoint(pressScreenPos ?? new Point(pt.X, pt.Y)),
                cursorWindowOffset.HasValue ? ToDockPoint(cursorWindowOffset.Value) : null,
                this.GetDisplayScale(hostWindow)
            );

            // A tearoff's own root zone moves its existing window, so a canceled drag has nowhere to go back to and
            // only stops. Anything else is torn out of a zone tree, and goes back there on cancel.
            bool isExistingTearoffRoot = (hostWindow != this.RootWindow) && (this.GetRootDockZoneForWindow(hostWindow) == zone);
            DockDragOrigin origin = isExistingTearoffRoot ? null : DockDragOrigin.ForZone(zone.ViewModel);

            Result<Window> tearoffResult = this.DoGroupTearoffCore(zone.ViewModel, placement.CreationBounds);
            if (!tearoffResult)
            {
                return;
            }

            var tearoffWindow = tearoffResult.Value;

            if (!this.TryGetZonesForWindow(tearoffWindow, out var tearoffZones)
                || tearoffZones.Count == 0)
            {
                return;
            }

            await this.RunDragSearch(tearoffWindow, tearoffZones[0], new Point(placement.ScreenCursorOffset.X, placement.ScreenCursorOffset.Y), origin);
        }

        // Initiates a drag for a single content element: tears only that element off into
        // its own window, then starts RunDragSearch. Called from tab-button drag threshold.
        // pressScreenPos / cursorWindowOffset: same semantics as InitiateDrag.
        internal async Task InitiateDragForContent(IDockableDisplayElement element, Point? pressScreenPos = null, Point? cursorWindowOffset = null)
        {
            if (element?.DockingAdapter == null)
            {
                return;
            }

            if (!User32WindowFuncs.GetCursorPos(out var pt))
            {
                return;
            }

            DockTearoffScaling.DragPlacement placement = m_tearoffScaling.PlaceDrag(
                element.DockingAdapter.Location?.UI?.RenderSize ?? DockDragRules.kFallbackPanelSize,
                ToDockPoint(pressScreenPos ?? new Point(pt.X, pt.Y)),
                cursorWindowOffset.HasValue ? ToDockPoint(cursorWindowOffset.Value) : null,
                this.GetDisplayScale(element.DockingAdapter.Location?.UI is DockZone hostZone ? this.GetWindowForZone(hostZone) : this.RootWindow)
            );

            DockDragOrigin origin = DockDragOrigin.ForPanel(element.DockingAdapter);
            Result<Window> tearoffResult = this.DoTearoffCore(element, placement.CreationBounds);
            if (!tearoffResult)
            {
                return;
            }

            var tearoffWindow = tearoffResult.Value;

            if (!this.TryGetZonesForWindow(tearoffWindow, out var tearoffZones)
                || tearoffZones.Count == 0)
            {
                return;
            }

            await this.RunDragSearch(tearoffWindow, tearoffZones[0], new Point(placement.ScreenCursorOffset.X, placement.ScreenCursorOffset.Y), origin);
        }

        // Drag search: moves the tearoff window with the cursor while polling for drop targets.
        // Hit-tests all registered windows EXCEPT the drag source for DockDropInsertionDriverWidget
        // elements (directional arrows shown when DockZone.IsDirectDropTarget=true).
        //
        // On mouse-up over a widget: DropAddSiblingIntoDock; close tearoff if now empty.
        // On mouse-up elsewhere: tearoff stays at current position as a detached window.
        // On Escape: the drag is canceled. What the drag tore off goes back where it came from
        // and the tearoff closes; a tearoff that existed before the drag just stays put.
        //
        // Called from InitiateDrag (UI thread); Task.Delay resumes on the UI thread because
        // WinUI3 registers a DispatcherQueueSynchronizationContext.
        //
        // cursorWindowOffset: where the cursor appears within the dragged window, in physical pixels
        // like the cursor position it is kept from. Defaults to the window's center across and 15
        // XAML units down, scaled to pixels, when not supplied.
        public Task RunDragSearch(Window dragSourceWindow, DockZone sourceDockZone, Point? cursorWindowOffset = null)
            => this.RunDragSearch(dragSourceWindow, sourceDockZone, cursorWindowOffset, null);

        // origin: where what the drag tore off came from, which a canceled drag returns it to; null
        // when the drag moves a tearoff that already existed.
        private async Task RunDragSearch(Window dragSourceWindow, DockZone sourceDockZone, Point? cursorWindowOffset, DockDragOrigin origin)
        {
            // The shared session decides which overlay shows, which widget is engaged, when the drag
            // source dims, and when a window the cursor rests on flashes and is raised. The host does
            // each of those with Win32 layered-window alpha and AppWindow z-order.
            var host = new DragSearchHost(this, dragSourceWindow);
            var session = new DockDragSession<DockZone, DockDropInsertionDriverWidget, Window>(host);
            var sourceAppWindow = dragSourceWindow.AppWindow;

            // Resolve the cursor-in-window offset once; fall back to the centered title bar default.
            double resolvedOffsetX = cursorWindowOffset.HasValue ? cursorWindowOffset.Value.X : -1;
            double resolvedOffsetY = cursorWindowOffset.HasValue ? cursorWindowOffset.Value.Y : DockDragRules.kDefaultCursorOffsetY * this.GetDisplayScale(dragSourceWindow);

            this.IsZoneDragDropUnderway = true;
            try
            {
                // --- Poll loop ---
                while (true)
                {
                    await Task.Delay(16);

                    // Exit when left mouse button is released
                    if ((User32WindowFuncs.GetAsyncKeyState(User32WindowFuncs.kVkLButton) & 0x8000) == 0)
                    {
                        break;
                    }

                    // Escape cancels: nothing drops, whatever the button does next
                    if ((User32WindowFuncs.GetAsyncKeyState(User32WindowFuncs.kVkEscape) & 0x8000) != 0)
                    {
                        session.Cancel();
                        break;
                    }

                    if (!User32WindowFuncs.GetCursorPos(out var pt))
                    {
                        break;
                    }

                    // Move tearoff so cursor stays at the captured offset within the window.
                    var sourceSize = sourceAppWindow.Size;
                    double offsetX = resolvedOffsetX >= 0 ? resolvedOffsetX : sourceSize.Width / 2.0;
                    sourceAppWindow.Move(new Windows.Graphics.PointInt32(
                        (int)(pt.X - offsetX),
                        (int)(pt.Y - resolvedOffsetY)
                    ));

                    // Hit-test all windows except the tearoff source
                    DockZone currentDropTarget = null;
                    DockDropInsertionDriverWidget currentInsertionWidget = null;

                    // Hover-candidate tracking: find the FRONTMOST (minimum-index) non-drag
                    // window whose client rect contains the cursor. Cannot take first-found
                    // because the registered windows iterate in arbitrary dict order - A might be
                    // visited before B even when B is in front of A at the cursor position.
                    Window hoverCandidateWindow = null;
                    int    hoverCandidateIdx    = int.MaxValue;

                    // Iterate non-drag windows frontmost-first (ascending window order index)
                    // so both the drop hit-test and hover-candidate tracking always pick the
                    // topmost visible window at the cursor - not whichever window happens to
                    // be first in the dictionary. The drop hit-test breaks on the first hit, so
                    // iterating frontmost-first ensures a foreground window's zones are preferred
                    // over background zones that overlap the same screen coordinates.
                    foreach (var window in this.WindowsWithZones
                        .Where(w => w != dragSourceWindow)
                        .OrderBy(w => { int i = host.WindowOrder.IndexOf(w); return i >= 0 ? i : int.MaxValue; }))
                    {
                        this.TryGetZonesForWindow(window, out var zones);

                        // Convert screen cursor position to window client coordinates via Win32
                        // (handles title-bar chrome offset automatically), then divide by the
                        // XAML DPI scale to get device-independent pixel coordinates that
                        // FindElementsInHostCoordinates expects.
                        nint winHwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
                        var screenPt = new User32WindowFuncs.POINT { X = pt.X, Y = pt.Y };
                        if (!User32WindowFuncs.ScreenToClient(winHwnd, ref screenPt) || screenPt.X < 0 || screenPt.Y < 0)
                        {
                            continue;
                        }

                        // Track the frontmost (minimum-index) non-drag window whose client rect
                        // contains the cursor. Evaluated for every non-skipped window so dict
                        // iteration order does not bias the result toward a background window.
                        int windowOrderIdx = host.WindowOrder.IndexOf(window);
                        var winSize        = window.AppWindow.Size;
                        if (windowOrderIdx > host.DragSourceOrderIndex
                            && screenPt.X < winSize.Width && screenPt.Y < winSize.Height
                            && windowOrderIdx < hoverCandidateIdx)
                        {
                            hoverCandidateWindow = window;
                            hoverCandidateIdx    = windowOrderIdx;
                        }

                        double dpiScale = (window.Content as Microsoft.UI.Xaml.FrameworkElement)
                            ?.XamlRoot?.RasterizationScale ?? 1.0;

                        foreach (var rootZone in zones)
                        {
                            var localPt = new Point(screenPt.X / dpiScale, screenPt.Y / dpiScale);
                            var hits = Microsoft.UI.Xaml.Media.VisualTreeHelper
                                .FindElementsInHostCoordinates(localPt, rootZone);

                            // Check insertion widget first - takes priority over zone hit.
                            // Skip disabled widgets (e.g. the center "+" on split zones).
                            var hitWidget = hits.OfType<DockDropInsertionDriverWidget>().FirstOrDefault(w => w.IsEnabled);
                            if (hitWidget != null)
                            {
                                currentInsertionWidget = hitWidget;
                                currentDropTarget = hitWidget.InsertionZone;
                                break;
                            }

                            // Fall back to DockZone hit (shows overlay but no committed direction)
                            var hitZone = hits.OfType<DockZone>().FirstOrDefault();
                            if (hitZone != null)
                            {
                                currentDropTarget = hitZone;
                                break;
                            }
                        }

                        if (currentDropTarget != null)
                        {
                            break;
                        }
                    }

                    // Only elevate if the candidate is NOT the globally frontmost non-drag dock
                    // window - that window is already accessible and needs no bring-forward.
                    // Hovering over it (or over a background window it occludes) should be silent.
                    Window currentHoverWindow = (hoverCandidateIdx > host.FrontmostNonDragOrderIndex)
                        ? hoverCandidateWindow
                        : null;

                    session.Update(currentDropTarget, currentInsertionWidget, currentHoverWindow);
                }

                // Execute drop if a widget was engaged when button was released
                DockDropInsertionDriverWidget engagedWidget = session.EngagedWidget;
                if (engagedWidget?.InsertionZone?.ViewModel != null)
                {
                    // Capture the target window NOW, before the drop restructures the zone
                    // tree and before closing the drag source removes it from the registry.
                    // GetWindowForZone is reliable at this point.
                    var dropTargetWindow = this.GetWindowForZone(engagedWidget.InsertionZone);

                    this.CommitDrop(
                        engagedWidget.InsertionZone.ViewModel,
                        sourceDockZone.ViewModel,
                        engagedWidget.Direction,
                        dragSourceWindow,
                        dropTargetWindow
                    );
                }
                else if (session.IsCanceled && (origin != null))
                {
                    // Canceled: what the drag tore off is dropped back where it came from, which closes the
                    // tearoff the drag made, then gets its tab position, selection and split sizes back
                    this.ReturnCanceledDrag(origin, sourceDockZone.ViewModel, dragSourceWindow);
                }
                // No widget, or canceled with nowhere to go back to: tearoff stays at its current position as a detached window
            }
            finally
            {
                this.IsZoneDragDropUnderway = false;

                // Ends any flash, disengages the widget and hides the overlay. Restoring the
                // tearoff's own opacity and style after a drop already closed the window is a
                // harmless no-op on the stale HWND.
                session.End();
                host.RestoreDragSource();
            }
        }

        // ===========[ DockingManagerBase Implementations ]===================

        protected override DockZoneViewModel GetZoneViewModel (DockZone zone) => zone.ViewModel;

        protected override string GetZoneGroupId (DockZone zone) => DockZone.GetGroupId(zone);

        protected override IEnumerable<DockZone> EnumerateZoneTree (DockZone rootZone) => TreeTraversal<DockZone>.All(rootZone);

        // Window placement on WinUI3 is in physical pixels, from AppWindow
        protected override DockWindowBounds GetWindowBounds (Window window)
        {
            var appWindow = window.AppWindow;
            return new DockWindowBounds(appWindow.Position.X, appWindow.Position.Y, appWindow.Size.Width, appWindow.Size.Height);
        }

        // A tearoff is created at a zone's logical size and CreateAndStockTearoffWindow scales it by the DPI into the
        // physical pixels AppWindow places windows in. Placement bounds (from AppWindow, layout files and hidden panels)
        // are already physical, so their size comes back down by the same scale first, or every load and re-show would
        // grow the window by it. The position is physical on both sides and stays as it is. The scale is the one of the
        // display the tearoff goes on, which can differ from the root window's.
        protected override DockWindowBounds ToTearoffCreationBounds (DockWindowBounds placementBounds) => m_tearoffScaling.ToCreationBounds(placementBounds);

        protected override bool IsWindowTracked (Window window) => m_windowManager.Contains(window);

        // Waits for the dispatcher's next pass at low priority, after the work already queued, so a burst of changes saves
        // once. With no dispatcher to wait on, or one that won't take the work, it saves now.
        protected override void RunAfterLayoutChangesSettle (Action save)
        {
            DispatcherQueue dispatcher = DispatcherQueue.GetForCurrentThread();
            if ((dispatcher == null)
                || !dispatcher.TryEnqueue(DispatcherQueuePriority.Low, new DispatcherQueueHandler(save)))
            {
                save();
            }
        }

        protected override void StopTrackingWindow (Window window) => m_windowManager.StopTracking(window);

        // Window.Title is what Windows shows for the tearoff (its taskbar entry, Alt+Tab, Task View, screen readers), and the
        // tearoff draws its own title bar (the OS one is off), so that takes the same title
        protected override void ApplyTearoffWindowTitle (Window window, IReadOnlyList<DockingContentAdapterModel> panels)
        {
            // A panel can be renamed after the root window has closed and before the tearoffs close behind it. The root's title
            //  can't be read by then (a closed window throws), and a tearoff about to close needs no new title. AppWindow is
            //  null once a window has closed, and is safe to ask for.
            if (this.RootWindow.AppWindow == null)
            {
                return;
            }

            string title = DockTearoffWindowTitle.Pick(
                this.TearoffWindowTitleStyle,
                panels,
                this.FixedTearoffWindowTitle,
                this.RootWindow.Title,
                this.TearoffWindowTitleSummaryLimit
            );

            window.Title = title;
            if (window.Content is DockTearoffContainerPanel drawnTitleBar)
            {
                drawnTitleBar.Title = title;
            }
        }

        protected override void CloseWindow (Window window) => window.Close();

        protected override void ActivateWindow (Window window) => window.Activate();

        // Leaves out a window whose AppWindow is already gone (closed, or in teardown)
        protected override bool TryCaptureWindowLayoutState (Window window, out DockWindowLayoutState state)
        {
            var appWindow = window.AppWindow;
            if (appWindow == null)
            {
                state = default;
                return false;
            }

            var presenter = appWindow.Presenter;
            bool isMaximized = (presenter is Microsoft.UI.Windowing.OverlappedPresenter op)
                && op.State == Microsoft.UI.Windowing.OverlappedPresenterState.Maximized;
            bool isFullscreen = presenter is Microsoft.UI.Windowing.FullScreenPresenter;

            state = new DockWindowLayoutState(this.GetWindowBounds(window), isMaximized, isFullscreen);
            return true;
        }

        protected override void ApplyWindowLayoutState (Window window, DockWindowLayoutState state)
        {
            var appWindow = window.AppWindow;
            if (state.IsFullscreen)
            {
                appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            }
            else
            {
                (appWindow.Presenter as OverlappedPresenter)?.Maximize();
            }
        }

        protected override Result<Window> CreateAndStockTearoffWindow (DockZoneViewModel rootZone, DockWindowBounds bounds)
        {
            Window window = null;
            DockZone newDockZone = null;
            try
            {
                window = this.CreateNewTearoffWindowHandler();

                // Tool-window presenter: keep the resize border so the user can resize
                // the tearoff, but remove the OS title bar. DockTearoffContainerPanel
                // provides a custom title bar with drag handle and close button.
                var overlappedPresenter = Microsoft.UI.Windowing.OverlappedPresenter.Create();
                overlappedPresenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
                window.AppWindow.SetPresenter(overlappedPresenter);
                this.MakeOwnedByRootWindow(window);
                this.ApplyTaskbarEntry(window);

                newDockZone = new DockZone { ViewModel = rootZone };
                var panel = new DockTearoffContainerPanel
                {
                    DockZoneContent = newDockZone,
                    DragThresholdPixels = this.DragThresholdPixels,
                    ShowIcon = this.ShowTearoffWindowIconInTitleBar,
                };

                panel.TitleBarDragInitiated += this.OnTearoffPanelDragInitiated;
                panel.CloseRequested += this.OnTearoffPanelCloseRequested;

                // Apply theme BEFORE assigning panel as window content. When window.Content
                // is set, the visual tree builds immediately (OnApplyTemplate chain fires) and
                // {ThemeResource} Style Setter values resolve using the element's current
                // ActualTheme. Setting RequestedTheme here ensures DockLeafLayout and all
                // other controls in the tearoff render with the correct theme on first paint.
                if (m_windowManager.Root?.Content is FrameworkElement rootContent)
                {
                    panel.RequestedTheme = rootContent.ActualTheme;
                }

                window.Content = panel;
                this.ApplyTearoffWindowIcon(window); // after Content, so the drawn title bar gets the icon too
                panel.SetupForWindow(window); // wire activation tracking + maximize-glyph updates
                m_windowManager.ApplyTheme(window); // belt-and-suspenders for any later theme change

                var appWindow = window.AppWindow;

                // RenderSize (the source of size) is in effective/logical pixels, but
                // AppWindow.Resize operates in raw/physical pixels. Scale by DPI.
                // Moved first: a window that moves to a display of another scale is told to resize, to look the same size
                // there (WM_DPICHANGED), which would undo a size given before the move.
                DockWindowBounds pixelBounds = m_tearoffScaling.ToPixelBounds(bounds);
                appWindow.Move(new Windows.Graphics.PointInt32((int)pixelBounds.X, (int)pixelBounds.Y));
                appWindow.Resize(new Windows.Graphics.SizeInt32((int)pixelBounds.Width, (int)pixelBounds.Height));
                appWindow.Closing += this.TearoffWindowAppWindow_EXTERNAL_OnClosing;
                window.Activated += this.OnTearoffWindowActivated;
                window.Closed += this.OnTearoffWindowClosed;

                this.RecordTearoffRootZone(window, rootZone);
                this.ShowTearoffWindowHandler(window);
                m_windowManager.Track(window);  // lifecycle tracking + bring-to-front ordering
                window.TrackActivation();        // activation visual state (active/inactive)
                this.RegisterRootDockZones(window, newDockZone);

                rootZone.ClearPassAlongUISize();
                return Result<Window>.Success(window);
            }
            catch (Exception exc)
            {
                // The zone outlives this window, so the control made to show it here lets go of it, and of its panel, which
                // can't be shown anywhere else until it does
                if (newDockZone != null)
                {
                    newDockZone.ViewModel = null;
                }

                if (window != null)
                {
                    this.DetachTearoffSubscriptions(window);
                    window.Close();
                }

                Logger.LogError("Window tearoff creation failed!", exc);
                return Result<Window>.Error("DockingManager: Window tearoff failed");
            }
        }

        // Drops the five subs DockingManager owns on a tearoff (AppWindow.Closing, Window.Activated,
        // Window.Closed, and the two panel-level events). Without this, the window's invocation lists keep a
        // strong ref to DockingManager until the OS finalizes the window object - which is
        // never deterministic and pins everything for the duration. Always call this just
        // before the window.Close() (or before the panel/window is otherwise abandoned).
        protected override void DetachTearoffSubscriptions(Window window)
        {
            if (window == null)
            {
                return;
            }

            window.Activated -= this.OnTearoffWindowActivated;
            window.Closed -= this.OnTearoffWindowClosed;

            // AppWindow can be null late in teardown; guard so this is safe to call from
            // any of the close paths.
            AppWindow appWindow = null;
            try { appWindow = window.AppWindow; }
            catch { /* window already destroyed */ }
            if (appWindow != null)
            {
                appWindow.Closing -= this.TearoffWindowAppWindow_EXTERNAL_OnClosing;
            }

            if (window.Content is DockTearoffContainerPanel panel)
            {
                panel.TitleBarDragInitiated -= this.OnTearoffPanelDragInitiated;
                panel.CloseRequested -= this.OnTearoffPanelCloseRequested;

                // Drop the panel's own AppWindow.Changed sub and its caption buttons' Window.Activated
                // subs, so the closing window's native peer can't keep the panel + DockZone graph rooted.
                panel.TeardownWindowHooks();
            }
        }

        /// <summary>
        /// This WILL NOT WORK for programatically called Close() it will only work if the user creates
        /// a windows event routed here
        /// </summary>
        private void TearoffWindowAppWindow_EXTERNAL_OnClosing(AppWindow sender, AppWindowClosingEventArgs e)
        {
            Window window = m_windowManager.FirstOrDefault(w => w.AppWindow == sender);
            if (!this.DoTearoffWindowClose(window))
            {
                e.Cancel = true;
            }
        }

        // ===========[ Internal Helpers ]=====================================

        // Called by DockZone.OnHeaderPointerPressed to resolve the host Window.
        // Searches every window's registered zones; falls back to RootWindow if not found.
        internal new Window GetWindowForZone(DockZone zone)
            => base.GetWindowForZone(zone);

        // A zone's size is part of what a layout saves, so DockZone reports each new size it is
        // arranged at, and an auto-saving manager saves once the change settles
        internal void OnZoneSizeChanged() => this.TriggerLayoutAutoSave();

        // Returns the root DockZone registered for a given window, or null if
        // the window has none registered. Used by OnHeaderPointerPressed
        // so that dragging a panel header inside a tearoff moves the whole tearoff
        // rather than tearing the panel out into yet another window.
        internal DockZone GetRootDockZoneForWindow(Window window)
            => this.GetRootZoneForWindow(window);

        // Exposes Win32 GetCursorPos to DockZone without duplicating the P/Invoke.
        internal bool TryGetCursorScreenPos(out Point pt)
        {
            if (User32WindowFuncs.GetCursorPos(out var raw))
            {
                pt = new Point(raw.X, raw.Y);
                return true;
            }

            pt = default;
            return false;
        }

        // ===========[ Private Helpers ]======================================

        // A tearoff is an owned window of the root window, the way Visual Studio's floating tool windows are: Windows always
        // keeps an owned window above its owner, hides it while the owner is minimized, and destroys it when the owner is
        // destroyed. Owning also takes away its taskbar entry, which ApplyTaskbarEntry gives back when
        // ShowTearoffWindowsInTaskbar is on.
        //   https://learn.microsoft.com/windows/win32/winmsg/window-features#owned-windows
        //
        // The owner is the root window, never the window the panel was torn from: destroying an owner destroys every window
        // it owns, so a tearoff owned by another tearoff would go when that one closed.
        //
        // WinAppSDK only takes an owner as it makes an AppWindow (AppWindow.Create with an owner id), and a XAML Window makes
        // its own, so the owner is set through Win32: SetWindowLongPtr with GWLP_HWNDPARENT sets a top-level window's owner,
        // despite the name. Owning changes what the rest of this manager can count on:
        //  - The root window is always behind every tearoff, so drag targeting keeps it last (DragSearchHost).
        //  - A minimized owned window with no taskbar entry sits as a stub in the corner of the desktop, so hiding tearoffs
        //    hides them rather than minimizing them (HideAllTearoffWindows), which holds whether they have an entry or not.
        //  - The root window's destruction would destroy the tearoffs before the deferred close gets to them, so they are let
        //    go first (ReleaseTearoffOwnershipForRootClose).
        //   https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowlongptrw
        private void MakeOwnedByRootWindow (Window window)
        {
            nint rootHwnd = WinRT.Interop.WindowNative.GetWindowHandle(this.RootWindow);
            nint tearoffHwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            User32WindowFuncs.SetWindowLongPtr(tearoffHwnd, User32WindowFuncs.kGwlpHwndParent, rootHwnd);
        }

        // The taskbar gives an owned window an entry of its own only when it has WS_EX_APPWINDOW, the way WPF's ShowInTaskbar
        // works, and a WinUI3 window doesn't have it, so it is added or taken off here to match ShowTearoffWindowsInTaskbar.
        // The taskbar reads the style as a window shows, so for a new tearoff this runs before it first shows, and a tearoff
        // already showing is hidden and shown again (without activating it) for the taskbar to see the change.
        //   https://learn.microsoft.com/windows/win32/shell/taskbar#managing-taskbar-buttons
        private void ApplyTaskbarEntry (Window window)
        {
            nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            nint exStyle = User32WindowFuncs.GetWindowLongPtr(hwnd, User32WindowFuncs.kGwlExStyle);
            nint newExStyle = this.ShowTearoffWindowsInTaskbar
                ? (exStyle | User32WindowFuncs.kWsExAppWindow)
                : (exStyle & ~User32WindowFuncs.kWsExAppWindow);

            if (newExStyle == exStyle)
            {
                return;
            }

            User32WindowFuncs.SetWindowLongPtr(hwnd, User32WindowFuncs.kGwlExStyle, newExStyle);
            if (window.AppWindow.IsVisible)
            {
                window.AppWindow.Hide();
                window.AppWindow.Show(activateWindow: false);
            }
        }

        // A tearoff window was made with no icon (WM_GETICON gave none, where the root window's gave the app's), so it showed
        //  as iconless in its taskbar entry and Alt+Tab. A tearoff always gets one: TearoffWindowIconPath's, else the root
        //  window's, else the app's own (DockTearoffWindowIcon.AppIcon). The drawn title bar shows the same icon.
        private void ApplyTearoffWindowIcon (Window window)
        {
            // Drawn at twice the title bar's 16 so it stays sharp up to 200% display scaling, and is scaled down below that
            const int kTitleBarIconPixelSize = 32;

            nint icon = m_tearoffWindowIcon;
            if (icon == 0)
            {
                icon = DockTearoffWindowIcon.GetWindowIcon(this.RootWindow);
            }

            if (icon == 0)
            {
                icon = DockTearoffWindowIcon.AppIcon();
            }

            DockTearoffWindowIcon.Apply(window, icon);
            if (window.Content is DockTearoffContainerPanel drawnTitleBar)
            {
                drawnTitleBar.Icon = DockTearoffWindowIcon.CreateImageSource(icon, kTitleBarIconPixelSize);
            }
        }

        // The root window is closing, and once its Closed handlers have run Windows destroys it, and every window it owns
        // with it. The tearoffs close later, on the dispatcher's next pass (see OnRootWindowClosed), and a window destroyed
        // under the manager would then be closed a second time, the double close that crashed the app before 2.0.1
        // (0xC000027B, inner 0x800710DD). So each tearoff is let go of first:
        // no longer owned, it outlives the root's destruction until the manager closes it.
        private void ReleaseTearoffOwnershipForRootClose ()
        {
            const nint kNoOwner = 0;
            foreach (Window tearoff in this.WindowsWithZones.Where(w => w != this.RootWindow).ToList())
            {
                nint tearoffHwnd = WinRT.Interop.WindowNative.GetWindowHandle(tearoff);
                User32WindowFuncs.SetWindowLongPtr(tearoffHwnd, User32WindowFuncs.kGwlpHwndParent, kNoOwner);
            }
        }

        // Physical pixels per XAML unit on the window's display: what AppWindow and GetCursorPos measure
        // in, against what XAML sizes and pointer points in that window measure in. The root window's
        // stands in for a window that shows nothing yet.
        private double GetDisplayScale(Window window)
            => (window?.Content as FrameworkElement)?.XamlRoot?.RasterizationScale
                ?? (this.RootWindow.Content as FrameworkElement)?.XamlRoot?.RasterizationScale
                ?? 1.0;

        private static DockPoint ToDockPoint(Point point) => new DockPoint(point.X, point.Y);

        private async void OnTearoffPanelDragInitiated(object sender, Point localPressPt)
        {
            var panel = (DockTearoffContainerPanel)sender;
            var sourceWindow = this.GetWindowForZone(panel.DockZoneContent);

            // If the tearoff is currently maximized, restore it before the drag begins.
            // DoGroupTearoff returns the existing window as-is (no size/position change),
            // so RunDragSearch would attempt to move a maximized window, which the OS ignores.
            // Restoring first lets AppWindow.Move work correctly.
            if (sourceWindow?.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter ovPresenter
                && ovPresenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Maximized)
            {
                ovPresenter.Restore();

                // Place the restored window so the cursor appears near the left of the title bar.
                // localPressPt.X was captured in maximized (full-screen) coordinates and is likely
                // wider than the restored window, so use a fixed modest offset instead. Both are in
                // XAML units, and the cursor and AppWindow are in physical pixels.
                const double kRestoredOffsetX = 40.0;
                double displayScale = this.GetDisplayScale(sourceWindow);
                var screenOffset = new Point(kRestoredOffsetX * displayScale, localPressPt.Y * displayScale);
                if (User32WindowFuncs.GetCursorPos(out var cursorPt))
                {
                    sourceWindow.AppWindow.Move(new Windows.Graphics.PointInt32(
                        (int)(cursorPt.X - screenOffset.X),
                        (int)(cursorPt.Y - screenOffset.Y)));
                }

                await this.RunDragSearch(sourceWindow, panel.DockZoneContent, screenOffset);
                return;
            }

            await this.InitiateDrag(panel.DockZoneContent, cursorWindowOffset: localPressPt);
        }

        private void OnTearoffPanelCloseRequested(object sender, EventArgs e)
        {
            var panel = (DockTearoffContainerPanel)sender;
            if (this.GetWindowForZone(panel.DockZoneContent) is Window window)
            {
                // DoTearoffWindowClose cleans up tracking but doesn't close the window itself
                // (it's designed for the AppWindow.Closing path where the OS handles the close),
                // so the base closes it once the close goes through.
                this.CloseTearoffWindowOnRequest(window);
            }
        }

        // WindowManager Remove events fire both for actual window closes AND for
        // in-place reordering (Remove + immediate re-Insert when activation changes).
        // Dropping a window's registered zones here would erase live tearoff entries on
        // every activation reorder. Cleanup is handled exclusively by the close paths
        // (AppWindow.Closing, CloseAll, and the root window closing).
        private void OnWindowManagerCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            // Intentional no-op - see comment above.
        }

        // Force-close all tearoff windows when the root window closes so no orphaned tool
        // windows linger after the app exits, but not until the root's close has been handled.
        //
        // Window.Closed handlers run in the order they were added. An app that saves its layout
        // from its own Closed handler, added after this manager was made, would run after this
        // one, find the tearoffs already gone, and save the layout without them. So the close waits
        // for the dispatcher's next pass, at low priority, which comes after every handler of this
        // close has run. Until then the tearoffs stay open and tracked, since the window manager
        // leaves them to this manager (CloseChildrenWithRoot is off), and a save still captures
        // their place and size.
        //
        // The dispatcher is this thread's, which the root window and its tearoffs all run on. With
        // none to wait on, or one that won't take the work, the tearoffs close now. An app that
        // exits from its own Closed handler never gets to the deferred close, and its tearoffs
        // go with the process. One that disposes this manager first has its tearoffs closed by
        // the Dispose, which leaves the deferred close nothing to do.
        private void OnRootWindowClosed(object sender, WindowEventArgs e)
        {
            // From here on the layout only comes apart, which auto-save must not write over the saved one
            this.MarkRootWindowClosing();
            this.ReleaseTearoffOwnershipForRootClose();

            DispatcherQueue dispatcher = DispatcherQueue.GetForCurrentThread();
            if ((dispatcher == null)
                || !dispatcher.TryEnqueue(DispatcherQueuePriority.Low, this.CloseTearoffsForRootWindowClosed))
            {
                this.CloseTearoffsForRootWindowClosed();
            }
        }

        // A tearoff closed some way none of the close paths ran for, such as code calling Close on
        // the window, which raises no AppWindow.Closing. Every close path this manager runs detaches
        // first, so this only hears about those. Its subscriptions are dropped now, while the window
        // can still be read, and once it is no longer tracked the base forgets it without closing it
        // again, so nothing reads or closes a window that is gone.
        private void OnTearoffWindowClosed(object sender, WindowEventArgs e)
        {
            if (sender is Window window)
            {
                this.StopTrackingWindow(window);
                this.DetachTearoffSubscriptions(window);
                this.SilentlyForceCloseTearoffWindow(window);
            }
        }

        // When the root window is re-activated (user clicks our taskbar entry, switches
        // back from another app, etc.), bring all tearoff windows back to front so they
        // don't stay buried behind unrelated app windows.
        // Windows are brought back-to-front (least-recently-activated first) so the
        // most-recently-activated tearoff ends up in front. The root is raised last, which
        // brings it up past other apps' windows but never past its tearoffs, since it owns them.
        private void OnRootWindowActivated(object sender, WindowActivatedEventArgs e)
        {
            this.RefreshPanelFocusInWindow(this.RootWindow, e.WindowActivationState != WindowActivationState.Deactivated);
            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                return;
            }

            // Snapshot in WindowManager's activation order (index 0 = most recently active).
            // Iterate in reverse so the most-recently-active tearoff is raised last.
            var tearoffs = m_windowManager
                .Where(w => w != this.RootWindow && this.TryGetZonesForWindow(w, out _))
                .Reverse()
                .ToList();

            foreach (var w in tearoffs)
            {
                try { w.AppWindow?.MoveInZOrderAtTop(); }
                catch { /* window may be in teardown */ }
            }

            // Keep the root above other apps' windows (it was just activated by the user).
            try { this.RootWindow.AppWindow?.MoveInZOrderAtTop(); }
            catch { }
        }

        private void OnTearoffWindowActivated(object sender, WindowActivatedEventArgs e)
        {
            if (sender is Window window)
            {
                this.RefreshPanelFocusInWindow(window, e.WindowActivationState != WindowActivationState.Deactivated);
            }
        }

        // A WinUI window keeps its focused element when it deactivates, so the zones are told, and the panel being typed
        // into stops showing it while its window is not the active one, as it does on WPF
        private void RefreshPanelFocusInWindow(Window window, bool isActive)
        {
            if (!this.TryGetZonesForWindow(window, out IReadOnlyList<DockZone> rootZones))
            {
                return;
            }

            foreach (DockZone rootZone in rootZones)
            {
                foreach (DockZone zone in TreeTraversal<DockZone>.All(rootZone))
                {
                    zone.RefreshPanelFocus(isActive);
                }
            }
        }

        // ===========[ Sub-classes ]===========================================

        // The WinUI3 side of one drag search, for the shared DockDragSession. Dimming and flashing
        // use Win32 layered-window alpha, which needs WS_EX_LAYERED on the window: the drag source
        // gets it for the whole drag, and a hovered window only while it flashes, each put back
        // the way it was afterward. Raising a window also keeps this run's snapshot of the window
        // order current, since MoveInZOrderAtTop does not fire WindowManager activation events.
        private sealed class DragSearchHost : IDockDragSessionHost<DockZone, DockDropInsertionDriverWidget, Window>
        {
            private readonly DockingManager m_manager;
            private readonly Window m_dragSourceWindow;
            private readonly nint m_dragSourceHwnd;
            private readonly nint m_dragSourceOriginalExStyle;
            private nint m_hoverHwnd;
            private nint m_hoverOriginalExStyle;

            public DragSearchHost(DockingManager manager, Window dragSourceWindow)
            {
                m_manager = manager;
                m_dragSourceWindow = dragSourceWindow;

                // Layered-window style on the drag source manages its opacity dynamically.
                // Starts at full opacity; dims to kTearoffDragOpacity only when the cursor is
                // over a valid drop-target window so the user can see through the ghost.
                m_dragSourceHwnd = WinRT.Interop.WindowNative.GetWindowHandle(dragSourceWindow);
                m_dragSourceOriginalExStyle = User32WindowFuncs.GetWindowLongPtr(m_dragSourceHwnd, User32WindowFuncs.kGwlExStyle);
                User32WindowFuncs.SetWindowLongPtr(m_dragSourceHwnd, User32WindowFuncs.kGwlExStyle, m_dragSourceOriginalExStyle | User32WindowFuncs.kWsExLayered);
                User32WindowFuncs.SetLayeredWindowAttributes(m_dragSourceHwnd, 0, 255, User32WindowFuncs.kLwaAlpha);

                // Snapshot WindowManager activation order once. Index 0 = most recently activated
                // (frontmost); higher index = further back. Only windows behind the drag source
                // (higher index) are eligible for hover-bring-forward - windows already in front
                // need no assistance. If the drag source isn't tracked, all windows are eligible.
                // Every tearoff is owned by the root window, which Windows keeps behind all of them whatever their activation
                // order, so the root goes last: otherwise, with the root last activated, a drop over a tearoff that overlaps it
                // would land in the root's zones underneath.
                this.WindowOrder = manager.m_windowManager.Where(w => w != manager.RootWindow).ToList();
                if (manager.m_windowManager.Contains(manager.RootWindow))
                {
                    this.WindowOrder.Add(manager.RootWindow);
                }

                this.DragSourceOrderIndex = this.WindowOrder.IndexOf(dragSourceWindow);
                this.RecalculateFrontmostNonDragOrderIndex();
            }

            /// <summary>This drag's snapshot of the window order, frontmost first</summary>
            public List<Window> WindowOrder { get; }

            /// <summary>Where the drag source sits in <see cref="WindowOrder"/>, or -1 if the window manager doesn't track it</summary>
            public int DragSourceOrderIndex { get; }

            /// <summary>
            /// Where the frontmost docking window behind the drag source sits in <see cref="WindowOrder"/>. Hovering it
            /// never raises it, since it is already the topmost window the cursor can reach.
            /// </summary>
            public int FrontmostNonDragOrderIndex { get; private set; }

            public void ShowDropTarget(DockZone zone, bool isTarget) => zone.IsDirectDropTarget = isTarget;

            public void EngageWidget(DockDropInsertionDriverWidget widget, bool isEngaged) => widget.IsEngaged = isEngaged;

            public void DimDragSource(bool isDimmed)
            {
                byte alpha = isDimmed ? (byte)(255 * kTearoffDragOpacity) : (byte)255;
                User32WindowFuncs.SetLayeredWindowAttributes(m_dragSourceHwnd, 0, alpha, User32WindowFuncs.kLwaAlpha);
            }

            public void BeginHoverFlash(Window window)
            {
                m_hoverHwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
                m_hoverOriginalExStyle = User32WindowFuncs.GetWindowLongPtr(m_hoverHwnd, User32WindowFuncs.kGwlExStyle);
                User32WindowFuncs.SetWindowLongPtr(m_hoverHwnd, User32WindowFuncs.kGwlExStyle, m_hoverOriginalExStyle | User32WindowFuncs.kWsExLayered);
            }

            public void SetHoverFlashOpacity(Window window, double opacity)
            {
                User32WindowFuncs.SetLayeredWindowAttributes(m_hoverHwnd, 0, (byte)(255 * opacity), User32WindowFuncs.kLwaAlpha);
            }

            public void EndHoverFlash(Window window)
            {
                if (m_hoverHwnd == 0)
                {
                    return;
                }

                User32WindowFuncs.SetLayeredWindowAttributes(m_hoverHwnd, 0, 255, User32WindowFuncs.kLwaAlpha);
                User32WindowFuncs.SetWindowLongPtr(m_hoverHwnd, User32WindowFuncs.kGwlExStyle, m_hoverOriginalExStyle);
                m_hoverHwnd = 0;
            }

            public void RaiseHoverWindow(Window window)
            {
                window.AppWindow.MoveInZOrderAtTop();
                m_dragSourceWindow.AppWindow.MoveInZOrderAtTop(); // keep drag source above the raised window

                // The raised window moves to right behind the drag source in this run's order, which
                // makes it the frontmost non-drag window, so returning to it doesn't raise it again.
                // The root window stays last, since it can't come up past the tearoffs it owns.
                if (window == m_manager.RootWindow)
                {
                    return;
                }

                this.WindowOrder.Remove(window);
                this.WindowOrder.Insert(this.DragSourceOrderIndex + 1, window);
                this.RecalculateFrontmostNonDragOrderIndex();
            }

            /// <summary>Puts the drag source's opacity and window style back the way they were before the drag</summary>
            public void RestoreDragSource()
            {
                User32WindowFuncs.SetLayeredWindowAttributes(m_dragSourceHwnd, 0, 255, User32WindowFuncs.kLwaAlpha);
                User32WindowFuncs.SetWindowLongPtr(m_dragSourceHwnd, User32WindowFuncs.kGwlExStyle, m_dragSourceOriginalExStyle);
            }

            private void RecalculateFrontmostNonDragOrderIndex()
            {
                this.FrontmostNonDragOrderIndex = m_manager.WindowsWithZones
                    .Where(w => w != m_dragSourceWindow)
                    .Select(w => this.WindowOrder.IndexOf(w))
                    .Where(i => i > this.DragSourceOrderIndex)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();
            }
        }

        // All user32.dll P/Invokes and their associated constants live here so
        // they are self-contained and not scattered throughout DockingManager.
        private static class User32WindowFuncs
        {
            internal const int kGwlExStyle = -20;
            internal const int kGwlpHwndParent = -8;
            internal const int kWsExLayered = 0x80000;
            internal const int kWsExAppWindow = 0x40000;
            internal const uint kLwaAlpha = 0x2;
            internal const int kVkLButton = 0x01;
            internal const int kVkEscape = 0x1B;

            [DllImport("user32.dll")]
            internal static extern bool GetCursorPos(out POINT lpPoint);

            [DllImport("user32.dll")]
            internal static extern short GetAsyncKeyState(int vKey);

            // 32-bit user32 exports no GetWindowLongPtrW or SetWindowLongPtrW. In the 32-bit Windows
            // headers both are macros over GetWindowLongW and SetWindowLongW, so only 64-bit user32 has
            // them, and binding the Ptr names alone throws EntryPointNotFoundException on the first call
            // in an x86 process (the first drag of a tearoff, which then never moves). Both pairs are bound
            // and these two pick by the process's bitness, so no call site has to. A 32-bit window long is
            // pointer sized there, so nothing is lost going through int.
            // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowlongptrw
            /// <summary>GetWindowLongPtrW, through the entry point user32 has in this process's bitness (GetWindowLongW in x86)</summary>
            internal static nint GetWindowLongPtr(nint hWnd, int nIndex)
                => Environment.Is64BitProcess ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);

            /// <summary>SetWindowLongPtrW, through the entry point user32 has in this process's bitness (SetWindowLongW in x86)</summary>
            internal static nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong)
                => Environment.Is64BitProcess ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLong32(hWnd, nIndex, (int)dwNewLong);

            [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
            private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

            [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
            private static extern nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

            [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
            private static extern int GetWindowLong32(nint hWnd, int nIndex);

            [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
            private static extern int SetWindowLong32(nint hWnd, int nIndex, int dwNewLong);

            [DllImport("user32.dll")]
            internal static extern bool SetLayeredWindowAttributes(nint hwnd, uint crKey, byte bAlpha, uint dwFlags);

            [DllImport("user32.dll")]
            internal static extern bool ScreenToClient(nint hWnd, ref POINT lpPoint);

            [StructLayout(LayoutKind.Sequential)]
            internal struct POINT { public int X; public int Y; }
        }

        private static class DisplayScaleFuncs
        {
            private const uint kMonitorDefaultToNearest = 2;
            private const int kMdtEffectiveDpi = 0;
            private const double kUnscaledDpi = 96.0;

            /// <summary>Pixels per XAML unit on the display at a screen position (or the nearest one to it), or null when Windows can't say</summary>
            internal static double? GetScaleAt (DockPoint screenPosition)
            {
                var point = new User32WindowFuncs.POINT { X = (int)screenPosition.X, Y = (int)screenPosition.Y };
                nint monitor = MonitorFromPoint(point, kMonitorDefaultToNearest);
                if ((monitor == 0) || (GetDpiForMonitor(monitor, kMdtEffectiveDpi, out uint dpiX, out _) != 0) || (dpiX == 0))
                {
                    return null;
                }

                return dpiX / kUnscaledDpi;
            }

            [DllImport("user32.dll")]
            private static extern nint MonitorFromPoint (User32WindowFuncs.POINT pt, uint dwFlags);

            [DllImport("shcore.dll")]
            private static extern int GetDpiForMonitor (nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        }
    }
}
