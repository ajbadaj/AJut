namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Linq;
    using AJut.UX.Docking;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ DockZoneView ]===============================================
    // The GTK view of one AJut.UX DockZoneViewModel: the view model owns the dock tree (splits, tabs, closing, drop and reorder rules,
    // serialization), and this only shows the zone it is given, rebuilding whenever the zone's shape changes.
    //  - A split (Horizontal or Vertical) is a ThemedSplitView of child DockZoneViews. When its children change, each pane still
    //    showing keeps its size as its zone's pass-along size, and the rebuilt split gives every pane the size its zone passes
    //    along. A layout load and a drop leave pass-along sizes on the zones they build the same way.
    //  - A leaf (Single or Tabbed) is a DockLeafView: a header, the selected panel's display, and for Tabbed a tab strip.
    //  - An empty zone shows a placeholder while the pointer is over it.
    //
    // A panel's display is the IDockableDisplayElement the adapter carries, which on GTK has to be a Gtk.Widget. Titles follow the
    // adapter live.
    //
    // The header shows the panel being typed into in the focused header colors: focus within the zone, in the active window. GTK
    // keeps both as flags on every widget. A press inside a panel that nothing under it took gives the panel focus, as on the
    // other stacks.
    //
    // Dragging is the docking manager's: a header dragged past the threshold, or a tab dragged up or down out of the strip, hands the
    // drag to it. While a drag is over this zone the manager shows its drop overlay (DockDropOverlayView).
    //
    // Lifetime: the zone holds its view until Teardown, which the manager calls for every zone it is told of.
    [GObject.Subclass<ThemedView>]
    public partial class DockZoneView : ThemedView, IDockZoneUI
    {
        internal const double kEdgeThickness = 1.0;
        private const double kFallbackMinPanelSize = 30.0;

        private readonly List<DockZoneView> m_childViews = new List<DockZoneView>();
        private readonly List<DockingContentAdapterModel> m_watchedPanels = new List<DockingContentAdapterModel>();
        private DockZoneViewModel m_zone;
        private ThemedSplitView m_split;
        private DockLeafView m_leaf;
        private DockDropOverlayView m_dropOverlay;
        private DockPanelMenu m_menu;
        private List<double> m_pendingChildSizes;
        private bool m_needsPaneSizing;
        private DockZoneSize m_lastLaidOutSize = DockZoneSize.Empty;
        private bool m_isTornDown;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes the view of a zone. <see cref="DockingManager.CreateRootDockZone"/> makes a root zone and its view together.</summary>
        public static DockZoneView New (DockZoneViewModel zone)
        {
            DockZoneView view = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            view.SetZone(zone);
            return view;
        }

        partial void Initialize ()
        {
            // A zone fills whatever room it is in
            this.SetHexpand(true);
            this.SetVexpand(true);

            Gtk.GestureClick press = Gtk.GestureClick.New();
            press.OnPressed += WeakRelay.For<DockZoneView, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPressed);
            this.AddController(press);

            // GTK only keeps the pointer over flag, which the empty placeholder shows by, for a widget that watches the pointer
            this.AddController(Gtk.EventControllerMotion.New());
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
            this.OnMap += this.OnOwnMap;
        }

        private void SetZone (DockZoneViewModel zone)
        {
            m_zone = zone;
            m_zone.UI = this;
            m_zone.PropertyChanged += this.OnZonePropertyChanged;
            ((INotifyCollectionChanged)m_zone.Children).CollectionChanged += this.OnZoneCollectionChanged;
            ((INotifyCollectionChanged)m_zone.DockedContent).CollectionChanged += this.OnZoneCollectionChanged;
            this.RebuildLayout();
        }

        /// <summary>
        /// Unhooks this view and its child views from their zones and lets go of the panels' displays. Call it when the dock tree this
        /// shows is going away. The zones themselves are torn down by their manager.
        /// </summary>
        public void Teardown ()
        {
            if (m_isTornDown)
            {
                return;
            }

            m_isTornDown = true;
            m_zone.PropertyChanged -= this.OnZonePropertyChanged;
            ((INotifyCollectionChanged)m_zone.Children).CollectionChanged -= this.OnZoneCollectionChanged;
            ((INotifyCollectionChanged)m_zone.DockedContent).CollectionChanged -= this.OnZoneCollectionChanged;
            this.ClearLayout();
            if (m_zone.UI == this)
            {
                m_zone.UI = null;
            }
        }

        // ===========[ Events ]================================================
        private void OnZonePropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(DockZoneViewModel.Orientation) or nameof(DockZoneViewModel.SelectedIndex))
            {
                this.RebuildLayout();
            }
        }

        private void OnZoneCollectionChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            // A split's children changed: each pane still showing keeps the size it has now, so the rebuilt split can keep their
            //  proportions and make room for a new one
            foreach (DockZoneView child in m_childViews)
            {
                if (!child.m_zone.HasPassAlongUISize)
                {
                    child.m_zone.StorePassAlongUISize(((IDockZoneUI)child).RenderSize);
                }
            }

            this.RebuildLayout();
        }

        private void OnPanelPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(DockingContentAdapterModel.TitleContent) || (m_leaf == null))
            {
                return;
            }

            var panel = (DockingContentAdapterModel)sender;
            string title = ReadTitle(panel);
            if (m_leaf.Header.Panel == panel)
            {
                m_leaf.Header.Title = title;
            }

            DockTabView tab = m_leaf.Tabs?.Tabs.FirstOrDefault(t => t.Panel == panel);
            if (tab != null)
            {
                tab.Title = title;
            }
        }

        private static void OnPressed (DockZoneView self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e) => self.TakeFocusForPress();

        // One that was open as the zone was hidden would come back with it
        private void OnOwnMap (Gtk.Widget sender, EventArgs e) => this.DropMenu();

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            // Focusable only while it has the focus. It shows focus on its header, so Tab stopping on it as well as on the controls
            //  inside the panel would be a stop too many.
            Gtk.StateFlags flags = this.GetStateFlags();
            if (this.GetFocusable() && ((flags & Gtk.StateFlags.FocusWithin) == 0))
            {
                this.SetFocusable(false);
            }

            this.RefreshPanelFocus();
            if ((m_leaf == null) && (m_split == null))
            {
                this.QueueDraw();
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>The zone this view shows</summary>
        public DockZoneViewModel ViewModel => m_zone;

        /// <summary>
        /// The group a root zone is registered under: what a saved layout names it by, and where a panel registered with that
        /// DefaultGroupId docks. Only read from root zones.
        /// </summary>
        public string GroupId { get; set; }

        /// <summary>The zone views nested directly in this one while it shows a split, which the docking manager walks</summary>
        internal IReadOnlyList<DockZoneView> ChildZoneViews => m_childViews;

        /// <summary>The header, display and tabs, or null for a split or an empty zone</summary>
        internal DockLeafView Leaf => m_leaf;

        /// <summary>The panes of a split, or null</summary>
        internal ThemedSplitView Split => m_split;

        /// <summary>The overlay showing where a drop goes, or null while no drag is over the zone</summary>
        internal DockDropOverlayView DropOverlay => m_dropOverlay;

        /// <summary>How far the tab strip is scrolled, kept here since the strip is made anew on every selection change</summary>
        internal double TabScrollOffset { get; set; }

        /// <summary>How far a press on the header or a tab moves before it is a drag: the manager's, or the shared default</summary>
        internal double DragThreshold => this.Docking?.DragThreshold ?? DockDragRules.kDefaultDragThreshold;

        internal bool AllowsMiddleMouseClose => this.Docking?.AllowMiddleMouseClose ?? true;
        internal bool CanTearOffPanels => this.Docking != null;

        private DockingManager Docking => m_zone.Manager as DockingManager;

        // ===========[ IDockZoneUI Implementations ]===========================
        DockZoneSize IDockZoneUI.RenderSize => m_lastLaidOutSize;

        // The sizes can arrive before the split has been laid out, so they are kept for its next layout
        void IDockZoneUI.SetTargetSizeAsync (List<double> sizes)
        {
            m_pendingChildSizes = sizes;
            m_split?.QueueAllocate();
            this.QueueAllocate();
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            base.OnMeasure(orientation, forSize, out minimum, out natural);
            if ((m_split == null) && (m_leaf == null))
            {
                // Room for the placeholder, and to drop something on
                minimum = (int)((orientation == Gtk.Orientation.Horizontal) ? DockDragRules.kOverlayWidth : DockDragRules.kOverlayHeight);
                natural = minimum;
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            // A zone's size is part of what a layout saves, so a new one goes to the manager, which saves once the change settles when it
            //  auto-saves
            var size = new DockZoneSize(width, height);
            if (!size.Equals(m_lastLaidOutSize))
            {
                m_lastLaidOutSize = size;
                this.Docking?.OnZoneSizeChanged();
            }

            this.SizePanes(width, height);
            base.OnSizeAllocate(width, height, baseline);
            if (m_dropOverlay != null)
            {
                m_dropOverlay.Measure(Gtk.Orientation.Horizontal, -1, out int overlayWidth, out int _, out int _, out int _);
                m_dropOverlay.Measure(Gtk.Orientation.Vertical, -1, out int overlayHeight, out int _, out int _, out int _);
                DockPoint origin = this.FindOverlayOrigin();
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(origin.X, origin.Y))
                {
                    m_dropOverlay.Allocate(overlayWidth, overlayHeight, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }

            m_menu?.Present();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            base.OnSnapshot(snapshot);
            bool isPointerOver = (this.GetStateFlags() & Gtk.StateFlags.Prelight) != 0;
            if ((m_split == null) && (m_leaf == null) && isPointerOver)
            {
                this.DrawEmptyPlaceholder(snapshot);
            }

            if (m_dropOverlay != null)
            {
                this.SnapshotChild(m_dropOverlay, snapshot);
            }
        }

        /// <summary>What the dock calls a panel: its title as text, whatever it was given as</summary>
        internal static string ReadTitle (DockingContentAdapterModel panel) => panel.TitleContent?.ToString() ?? String.Empty;

        /// <summary>Shows or hides the drop overlay, centered over this zone, while a docking drag is over it</summary>
        internal void ShowDropOverlay (bool isShown)
        {
            m_dropOverlay?.Unparent();
            m_dropOverlay = null;
            if (isShown && !m_isTornDown)
            {
                m_dropOverlay = DockDropOverlayView.New(m_zone.Orientation);
                m_dropOverlay.SetParent(this);
            }
        }

        /// <summary>The overlay widget at a point in this zone, or null when the overlay isn't showing or no widget there takes a drop</summary>
        internal DockDropOverlayView.InsertionWidget FindDropWidget (DockPoint point)
        {
            DockPoint origin = this.FindOverlayOrigin();
            return m_dropOverlay?.FindWidgetAt(point.X - origin.X, point.Y - origin.Y);
        }

        internal void ClosePanel (DockingContentAdapterModel panel) => m_zone.RequestCloseAndRemoveDockedContent(panel);
        internal void TearOffPanel (DockingContentAdapterModel panel) => this.Docking?.TearOffPanel(panel);

        internal void SelectTab (int index)
        {
            if (index != m_zone.SelectedIndex)
            {
                m_zone.SelectedIndex = index;
            }
        }

        internal void ReorderTab (int fromIndex, int toIndex)
        {
            if (DockDragRules.ShouldCommitTabReorder(fromIndex, toIndex, m_zone.DockedContent.Count)
                && m_zone.SwapDockedContentOrder(fromIndex, toIndex))
            {
                m_zone.SelectedIndex = toIndex;
            }
        }

        /// <summary>A header drag past the threshold: the manager decides what it moves and runs the drag. The press is in <paramref name="widget"/>.</summary>
        internal void BeginHeaderDrag (Gtk.GestureDrag gesture, Gtk.Widget widget, double x, double y)
        {
            this.Docking?.DragFromHeader(this, gesture, this.PointFrom(widget, x, y));
        }

        /// <summary>A tab dragged up or down out of its strip: the manager runs the drag, and takes the panel out of its tabs</summary>
        internal void BeginTabDrag (Gtk.GestureDrag gesture, DockTabView tab)
        {
            this.Docking?.DragPanel(this, tab.Panel, gesture);
        }

        /// <summary>
        /// Gives this zone focus for a press inside its panel, unless focus is already within it. A split leaves this to the panels in it,
        /// and an empty zone has nothing to type into.
        /// </summary>
        internal void TakeFocusForPress ()
        {
            if ((m_leaf != null) && !this.HasFocusWithin())
            {
                this.SetFocusable(true);
                this.GrabFocus();
            }
        }

        /// <summary>Opens a panel's menu at a point in <paramref name="widget"/>, which is in this zone</summary>
        internal void ShowPanelMenu (DockingContentAdapterModel panel, Gtk.Widget widget, double x, double y)
        {
            this.DropMenu();
            m_menu = new DockPanelMenu(this, panel);
            DockPoint point = this.PointFrom(widget, x, y);
            m_menu.Open(point.X, point.Y);
        }

        // ===========[ Helper Methods ]========================================
        private void DropMenu ()
        {
            m_menu?.Teardown();
            m_menu = null;
        }

        // Takes the keyboard out of the zone before it is taken apart on its way out of a window, which is when it is hidden and still
        //  realized. When a widget with the keyboard in it is taken out of a window, GTK holds on to that widget until the next frame, to
        //  move the keyboard on from there. What comes out of the zone next has the keyboard in it too, and GTK 4.22 writes that over the
        //  first without letting the first go, so the zone is never freed, or its docking manager. An open menu has the keyboard as well.
        //  https://gitlab.gnome.org/GNOME/gtk/-/blob/4.22.4/gtk/gtkwindow.c#L5382
        // A zone rebuilt where it is shows the panel again, and gives it the keyboard back itself.
        private void LetKeyboardGo ()
        {
            Gtk.Root root = this.GetRoot();
            Gtk.Widget focused = root?.GetFocus();
            if ((focused != null)
                && this.GetRealized()
                && !this.GetMapped()
                && ((focused == this) || focused.IsAncestor(this)))
            {
                root.SetFocus(null);
            }
        }

        // Worked out rather than kept from the overlay's layout, since a drop can come before it has had one
        private DockPoint FindOverlayOrigin ()
        {
            return new DockPoint(
                Math.Floor((m_lastLaidOutSize.Width - DockDragRules.kOverlayWidth) / 2.0),
                Math.Floor((m_lastLaidOutSize.Height - DockDragRules.kOverlayHeight) / 2.0)
            );
        }

        private DockPoint PointFrom (Gtk.Widget widget, double x, double y)
        {
            using (Graphene.Point from = SnapshotXT.MakePoint(x, y))
            {
                if (!widget.ComputePoint(this, from, out Graphene.Point here))
                {
                    return new DockPoint(x, y);
                }

                using (here)
                {
                    return new DockPoint(here.X, here.Y);
                }
            }
        }

        private void ClearLayout ()
        {
            foreach (DockingContentAdapterModel panel in m_watchedPanels)
            {
                panel.PropertyChanged -= this.OnPanelPropertyChanged;
            }

            m_watchedPanels.Clear();
            this.LetKeyboardGo();
            this.DropMenu();
            this.ShowDropOverlay(false);
            foreach (DockZoneView child in m_childViews)
            {
                child.Teardown();
            }

            m_childViews.Clear();
            m_split?.ClearPanes();
            m_split = null;

            // Forgotten first: taking the display out moves the focus, and this hears about that while the leaf is half taken apart
            DockLeafView leaf = m_leaf;
            m_leaf = null;
            leaf?.Teardown();
            this.Child = null;
        }

        private void RebuildLayout ()
        {
            if (m_isTornDown)
            {
                return;
            }

            // Clearing takes the shown panel out of the window, and focus inside it goes too. Whatever had it gets it back once the
            //  rebuild has put it back in this zone. Failing that, a panel that held focus keeps it itself, so its header stays focused.
            Gtk.Widget focused = this.HasFocusWithin() ? (this.GetRoot() as Gtk.Window)?.GetFocus() : null;

            this.ClearLayout();
            this.BackgroundColorKey = null;
            this.BorderColorKey = null;
            if ((m_zone.Orientation & eDockOrientation.AnySplitOrientation) != 0)
            {
                this.BuildSplit();
            }
            else if (m_zone.DockedContent.Count > 0)
            {
                this.BuildLeaf();
            }
            else
            {
                this.BackgroundColorKey = AJutThemeKeys.DockZone_EmptyBackground;
                this.BorderColorKey = AJutThemeKeys.DockZone_EmptyBorderBrush;
                this.BorderThickness = kEdgeThickness;
            }

            if ((focused != null) && (m_leaf != null) && !this.HasFocusWithin())
            {
                bool isBackInZone = (focused != this) && focused.IsAncestor(this) && focused.GrabFocus();
                if (!isBackInZone)
                {
                    this.TakeFocusForPress();
                }
            }

            this.RefreshPanelFocus();

            // Without this, closing one tab after another with the pointer left where it is loses every second click
            if (this.GetMapped())
            {
                this.AimPointerAgain();
            }
        }

        private void BuildSplit ()
        {
            // Each pane draws its own outline, so a divider line between two would double it. The divider is still there to drag.
            m_split = ThemedSplitView.New(isVertical: m_zone.Orientation == eDockOrientation.Horizontal);
            m_split.MinPanelSize = m_zone.Manager?.MinPanelDimension ?? kFallbackMinPanelSize;
            m_split.DividerColorKey = null;
            foreach (DockZoneViewModel child in m_zone.Children)
            {
                DockZoneView childView = New(child);
                m_childViews.Add(childView);
                m_split.AddPane(childView);
            }

            // The panes are sized on this view's next layout, from their zones' pass-along sizes
            m_needsPaneSizing = true;
            this.Child = m_split;
        }

        private void BuildLeaf ()
        {
            int selected = Math.Clamp(m_zone.SelectedIndex, 0, m_zone.DockedContent.Count - 1);
            DockingContentAdapterModel shown = m_zone.DockedContent[selected];
            DockTabStripView tabs = (m_zone.DockedContent.Count > 1)
                ? DockTabStripView.New(this, m_zone.DockedContent, selected, this.Docking?.ShowTabHeaderClose ?? true)
                : null;

            m_leaf = DockLeafView.New(DockHeaderView.New(this, shown), shown.Display as Gtk.Widget, tabs);
            this.Child = m_leaf;
            foreach (DockingContentAdapterModel panel in m_zone.DockedContent)
            {
                panel.PropertyChanged += this.OnPanelPropertyChanged;
                m_watchedPanels.Add(panel);
            }
        }

        private void SizePanes (int width, int height)
        {
            bool isSideBySide = m_zone.Orientation == eDockOrientation.Horizontal;
            double splitLength = isSideBySide ? width : height;
            if ((m_split == null)
                || (m_zone.Children.Count < 2)
                || (splitLength <= 0.0)
                || (!m_needsPaneSizing && (m_pendingChildSizes == null)))
            {
                return;
            }

            // 1. Every child's pass-along size is taken, even when sizes were asked for directly, so none is left behind to size some
            //     later rebuild
            var passedAlong = new List<double>(m_zone.Children.Count);
            foreach (DockZoneViewModel child in m_zone.Children)
            {
                bool wasPassed = child.TakePassAlongUISize(out DockZoneSize stored);
                passedAlong.Add(wasPassed ? (isSideBySide ? stored.Width : stored.Height) : 0.0);
            }

            // 2. Sizes asked for directly win. Otherwise the panes keep the proportions they were passed along at, held to the smallest a
            //     panel may be. With nothing passed along they share the split equally.
            List<double> lengths = m_pendingChildSizes;
            double total = passedAlong.Sum();
            if ((lengths == null) && (total > 0.0))
            {
                lengths = passedAlong.Select(l => splitLength * (l / total)).ToList();
                DockZoneViewModel.EnforceMinPanelDimensions(lengths, splitLength, m_split.MinPanelSize);
            }

            m_split.SetPaneLengthsForThisLayout(lengths ?? passedAlong);
            m_pendingChildSizes = null;
            m_needsPaneSizing = false;
        }

        private void DrawEmptyPlaceholder (Gtk.Snapshot snapshot)
        {
            // Faint, and only while the pointer is over the zone, as on the other stacks
            const double kPlaceholderOpacity = 0.25;
            const string kPlaceholder = "Empty";

            DockTitleText.Measure(this, kPlaceholder, out int textWidth, out int _);
            double left = Math.Max(0.0, (this.GetWidth() - textWidth) / 2.0);
            ColorArgb color = ThemedColors.Get(AJutThemeKeys.DockZone_EmptyForeground).Faded(kPlaceholderOpacity);
            DockTitleText.Draw(this, snapshot, kPlaceholder, left, textWidth + 1.0, 0.0, this.GetHeight(), color);
        }

        private bool HasFocusWithin () => (this.GetStateFlags() & Gtk.StateFlags.FocusWithin) != 0;

        // GTK marks every widget in a window that isn't the active one as backdrop
        private void RefreshPanelFocus ()
        {
            if (m_leaf != null)
            {
                m_leaf.Header.IsPanelFocused = this.HasFocusWithin() && ((this.GetStateFlags() & Gtk.StateFlags.Backdrop) == 0);
            }
        }
    }
}
