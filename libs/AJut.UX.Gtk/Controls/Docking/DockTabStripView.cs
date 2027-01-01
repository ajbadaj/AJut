namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Docking;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ DockTabStripView ]===========================================
    // The tabs of a zone with more than one panel, along the bottom. The strip overlaps the panel's bottom edge by that edge's
    // thickness, so the selected tab covers it and joins the panel above.
    //
    // Tabs keep their own widths. When they don't all fit, the strip scrolls sideways: a button shows at each end, and the wheel or
    // a sideways swipe scrolls it too. The offset lives on the zone view, since the strip is made anew on every selection change,
    // and each new strip brings the selected tab into view.
    //
    // The strip takes the pointer for its tabs (a tab's X takes its own). A click selects, and a middle click closes. A press that
    // moves past the threshold is decided once, by the shared rule: along the strip it reorders, and up or down out of it starts a
    // docking drag, when the panel allows it. While a reorder runs a copy of the tab follows the pointer along the strip, and a line
    // shows where it will land. The reorder itself is the view model's, on release.
    [GObject.Subclass<CustomWidget>]
    internal partial class DockTabStripView : CustomWidget
    {
        private const double kScrollStep = 80.0;

        private readonly List<DockTabView> m_tabs = new List<DockTabView>();
        private readonly List<double> m_tabWidths = new List<double>();
        private readonly Gtk.GestureDrag m_drag = Gtk.GestureDrag.New();
        private DockZoneView m_owner;
        private DockGlyphButton m_scrollBack;
        private DockGlyphButton m_scrollForward;
        private int m_selectedIndex;
        private double m_viewportStart;
        private double m_viewportWidth;
        private bool m_isScrolling;
        private bool m_needsSelectedTabInView = true;
        private int m_dragFromIndex = -1;
        private int m_dragTargetIndex = -1;
        private double m_dragX;
        private bool m_isReordering;
        private int m_middlePressIndex = -1;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static DockTabStripView New (DockZoneView owner, IReadOnlyList<DockingContentAdapterModel> panels, int selectedIndex, bool showsClose)
        {
            DockTabStripView strip = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            strip.m_owner = owner;
            strip.m_selectedIndex = selectedIndex;

            // A left edge on the first tab and the selected one, and a right edge on every tab but the one just before the selected one,
            //  since the selected tab draws that edge itself
            for (int index = 0; index < panels.Count; ++index)
            {
                bool isSelected = index == selectedIndex;
                DockTabView tab = DockTabView.New(owner, panels[index], isSelected, (index == 0) || isSelected, (index + 1) != selectedIndex, showsClose);
                tab.SetParent(strip);
                strip.m_tabs.Add(tab);
            }

            strip.m_scrollBack = _MakeScrollButton(eDockGlyph.ScrollBack, "Scroll tabs back", strip.OnScrollBackClicked);
            strip.m_scrollForward = _MakeScrollButton(eDockGlyph.ScrollForward, "Scroll tabs forward", strip.OnScrollForwardClicked);
            return strip;

            DockGlyphButton _MakeScrollButton (eDockGlyph glyph, string name, EventHandler<EventArgs> onClicked)
            {
                DockGlyphButton button = DockGlyphButton.New(glyph, name);
                button.Clicked += onClicked;
                button.SetParent(strip);
                return button;
            }
        }

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.TabList;

            // Tabs scrolled out past the strip's ends are neither seen nor clicked
            this.SetOverflow(Gtk.Overflow.Hidden);

            m_drag.OnDragBegin += WeakRelay.For<DockTabStripView, Gtk.GestureDrag, Gtk.GestureDrag.DragBeginSignalArgs>(this, OnDragBegin);
            m_drag.OnDragUpdate += WeakRelay.For<DockTabStripView, Gtk.GestureDrag, Gtk.GestureDrag.DragUpdateSignalArgs>(this, OnDragUpdate);
            m_drag.OnDragEnd += WeakRelay.For<DockTabStripView, Gtk.GestureDrag, Gtk.GestureDrag.DragEndSignalArgs>(this, OnDragEnd);
            m_drag.OnCancel += WeakRelay.For<DockTabStripView, Gtk.Gesture, Gtk.Gesture.CancelSignalArgs>(this, OnDragCanceled);
            this.AddController(m_drag);

            const uint kAnyButton = 0;
            Gtk.GestureClick otherClicks = Gtk.GestureClick.New();
            otherClicks.SetButton(kAnyButton);
            otherClicks.OnPressed += WeakRelay.For<DockTabStripView, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnOtherButtonPressed);
            otherClicks.OnReleased += WeakRelay.For<DockTabStripView, Gtk.GestureClick, Gtk.GestureClick.ReleasedSignalArgs>(this, OnOtherButtonReleased);
            this.AddController(otherClicks);

            Gtk.EventControllerScroll wheel = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.BothAxes);
            wheel.OnScroll += WeakRelay.For<DockTabStripView, Gtk.EventControllerScroll, Gtk.EventControllerScroll.ScrollSignalArgs, bool>(this, OnScroll);
            this.AddController(wheel);
        }

        /// <summary>Lets go of the tabs and buttons, which they and the strip would otherwise hold each other through</summary>
        public void Teardown ()
        {
            foreach (DockTabView tab in m_tabs)
            {
                tab.Teardown();
                tab.Unparent();
            }

            m_tabs.Clear();
            if (m_scrollBack != null)
            {
                m_scrollBack.Clicked -= this.OnScrollBackClicked;
                m_scrollBack.Unparent();
                m_scrollBack = null;
                m_scrollForward.Clicked -= this.OnScrollForwardClicked;
                m_scrollForward.Unparent();
                m_scrollForward = null;
            }
        }

        // ===========[ Events ]================================================
        private void OnScrollBackClicked (object sender, EventArgs e) => this.ScrollBy(-kScrollStep);
        private void OnScrollForwardClicked (object sender, EventArgs e) => this.ScrollBy(kScrollStep);

        private static bool OnScroll (DockTabStripView self, Gtk.EventControllerScroll wheel, Gtk.EventControllerScroll.ScrollSignalArgs e)
        {
            // A wheel counts in clicks, and a touchpad in pixels
            const double kWheelClickDistance = 40.0;

            double delta = (Math.Abs(e.Dx) >= Math.Abs(e.Dy)) ? e.Dx : e.Dy;
            if (!self.m_isScrolling || (delta == 0.0))
            {
                return false;
            }

            self.ScrollBy((wheel.GetUnit() == Gdk.ScrollUnit.Wheel) ? delta * kWheelClickDistance : delta);
            return true;
        }

        private static void OnDragBegin (DockTabStripView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragBeginSignalArgs e)
        {
            drag.SetState(Gtk.EventSequenceState.Claimed);
            self.EndReorder();
            self.m_dragFromIndex = self.FindTabIndexAt(e.StartX, clampToLast: false);
            self.m_owner.TakeFocusForPress();
        }

        private static void OnDragUpdate (DockTabStripView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragUpdateSignalArgs e)
        {
            if ((self.m_dragFromIndex < 0) || (self.m_dragFromIndex >= self.m_tabs.Count))
            {
                return;
            }

            drag.GetStartPoint(out double startX, out double _);
            if (self.m_isReordering)
            {
                self.UpdateReorder(startX + e.OffsetX);
                return;
            }

            DockTabView tab = self.m_tabs[self.m_dragFromIndex];
            switch (DockDragRules.DecideTabDrag(tab.Panel, e.OffsetX, e.OffsetY, self.m_owner.DragThreshold))
            {
                case eTabDragKind.Reorder:
                    self.m_isReordering = true;
                    self.UpdateReorder(startX + e.OffsetX);
                    break;

                case eTabDragKind.Tearoff:
                    // From here the pointer is the docking drag's, and this gesture hears nothing more until the next press
                    self.m_dragFromIndex = -1;
                    self.m_owner.BeginTabDrag(drag, tab);
                    break;
            }
        }

        private static void OnDragEnd (DockTabStripView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragEndSignalArgs e)
        {
            int fromIndex = self.m_dragFromIndex;
            int targetIndex = self.m_dragTargetIndex;
            bool wasReordering = self.m_isReordering;
            self.EndReorder();
            if (fromIndex < 0)
            {
                return;
            }

            // Either makes the zone build a new strip in place of this one, so it is the last thing done here
            if (wasReordering)
            {
                self.m_owner.ReorderTab(fromIndex, targetIndex);
                return;
            }

            drag.GetStartPoint(out double startX, out double _);
            if (self.FindTabIndexAt(startX + e.OffsetX, clampToLast: false) == fromIndex)
            {
                self.m_owner.SelectTab(fromIndex);
            }
        }

        private static void OnDragCanceled (DockTabStripView self, Gtk.Gesture drag, Gtk.Gesture.CancelSignalArgs e) => self.EndReorder();

        private static void OnOtherButtonPressed (DockTabStripView self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            int index = self.FindTabIndexAt(e.X, clampToLast: false);
            self.m_middlePressIndex = (click.GetCurrentButton() == Gdk.Constants.BUTTON_MIDDLE) ? index : -1;
            if ((click.GetCurrentButton() == Gdk.Constants.BUTTON_SECONDARY) && (index >= 0))
            {
                click.SetState(Gtk.EventSequenceState.Claimed);
                self.m_owner.TakeFocusForPress();
                self.m_owner.ShowPanelMenu(self.m_tabs[index].Panel, self, e.X, e.Y);
            }
        }

        private static void OnOtherButtonReleased (DockTabStripView self, Gtk.GestureClick click, Gtk.GestureClick.ReleasedSignalArgs e)
        {
            // Only a tab the button also went down on, as a click is anywhere else
            int index = self.FindTabIndexAt(e.X, clampToLast: false);
            if ((click.GetCurrentButton() == Gdk.Constants.BUTTON_MIDDLE)
                && (index >= 0)
                && (index == self.m_middlePressIndex)
                && self.OnContains(e.X, e.Y)
                && self.m_owner.AllowsMiddleMouseClose
                && self.m_tabs[index].Panel.IsClosable)
            {
                self.m_owner.ClosePanel(self.m_tabs[index].Panel);
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>The tabs, first to last</summary>
        public IReadOnlyList<DockTabView> Tabs => m_tabs;

        /// <summary>Whether the tabs don't all fit, and the scroll buttons show</summary>
        public bool IsScrolling => m_isScrolling;

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            foreach (DockTabView tab in m_tabs)
            {
                tab.Measure(orientation, -1, out int tabMinimum, out int _, out int _, out int _);
                natural = (orientation == Gtk.Orientation.Horizontal) ? natural + tabMinimum : Math.Max(natural, tabMinimum);
            }

            // It scrolls in any width there is, so its tabs never hold a zone open
            if (orientation == Gtk.Orientation.Vertical)
            {
                minimum = natural;
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            const double kScrollButtonWidth = 16.0;

            // 1. Each tab is as wide as it wants to be, and they sit edge to edge
            m_tabWidths.Clear();
            foreach (DockTabView tab in m_tabs)
            {
                tab.Measure(Gtk.Orientation.Horizontal, -1, out int tabWidth, out int _, out int _, out int _);
                m_tabWidths.Add(tabWidth);
            }

            // 2. Scroll when they don't fit, bringing the selected tab into view the first time
            double contentWidth = m_tabWidths.Sum();
            m_isScrolling = contentWidth > width;
            m_viewportStart = m_isScrolling ? kScrollButtonWidth : 0.0;
            m_viewportWidth = Math.Max(0.0, width - (2.0 * m_viewportStart));
            double furthest = Math.Max(0.0, contentWidth - m_viewportWidth);
            double offset = m_isScrolling ? m_owner.TabScrollOffset : 0.0;
            if (m_needsSelectedTabInView && m_isScrolling)
            {
                double selectedStart = m_tabWidths.Take(m_selectedIndex).Sum();
                double selectedEnd = selectedStart + m_tabWidths[m_selectedIndex];
                offset = (selectedStart < offset) ? selectedStart : Math.Max(offset, selectedEnd - m_viewportWidth);
            }

            m_needsSelectedTabInView = false;
            offset = Math.Clamp(offset, 0.0, furthest);
            m_owner.TabScrollOffset = offset;

            // 3. Place them, with the scroll buttons over the ends, below the panel's edge
            double x = m_viewportStart - offset;
            for (int index = 0; index < m_tabs.Count; ++index)
            {
                _Place(m_tabs[index], x, 0.0, m_tabWidths[index], height);
                x += m_tabWidths[index];
            }

            m_scrollBack.SetChildVisible(m_isScrolling);
            m_scrollForward.SetChildVisible(m_isScrolling);
            if (m_isScrolling)
            {
                double buttonHeight = height - DockZoneView.kEdgeThickness;
                _Place(m_scrollBack, 0.0, DockZoneView.kEdgeThickness, kScrollButtonWidth, buttonHeight);
                _Place(m_scrollForward, width - kScrollButtonWidth, DockZoneView.kEdgeThickness, kScrollButtonWidth, buttonHeight);
                m_scrollBack.SetSensitive(offset > 0.0);
                m_scrollForward.SetSensitive(offset < furthest);
            }

            void _Place (Gtk.Widget child, double left, double top, double childWidth, double childHeight)
            {
                child.Measure(Gtk.Orientation.Horizontal, -1, out int _, out int _, out int _, out int _);
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(left, top))
                {
                    child.Allocate((int)childWidth, (int)childHeight, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int height = this.GetHeight();

            // 1. The tabs, between the scroll buttons. The strip has no color of its own: its gaps show whatever is behind the zone.
            using (Graphene.Rect viewport = SnapshotXT.MakeRect(m_viewportStart, 0.0, m_viewportWidth, height))
            {
                snapshot.PushClip(viewport);
                foreach (DockTabView tab in m_tabs)
                {
                    this.SnapshotChild(tab, snapshot);
                }

                snapshot.Pop();
            }

            if (m_isScrolling)
            {
                this.SnapshotChild(m_scrollBack, snapshot);
                this.SnapshotChild(m_scrollForward, snapshot);
            }

            // 2. While a tab is dragged along the strip, the line where it will land and the copy that follows the pointer
            if (m_isReordering)
            {
                this.DrawReorder(snapshot, height);
            }
        }

        // ===========[ Helper Methods ]========================================
        private void DrawReorder (Gtk.Snapshot snapshot, int height)
        {
            const double kLineWidth = 2.0;
            const double kGhostOpacity = 0.85;
            const double kTitleInset = 8.0;

            double? lineX = DockDragRules.FindInsertLineX(m_tabWidths, m_dragFromIndex, m_dragTargetIndex);
            if (lineX.HasValue)
            {
                double stripX = m_viewportStart - m_owner.TabScrollOffset + lineX.Value - (kLineWidth / 2.0);
                double x = Math.Clamp(stripX, m_viewportStart, Math.Max(m_viewportStart, m_viewportStart + m_viewportWidth - kLineWidth));
                using (Graphene.Rect line = SnapshotXT.MakeRect(x, 0.0, kLineWidth, height))
                using (Gdk.RGBA color = ThemedColors.Get(AJutThemeKeys.DockZone_DragInsertLineBrush).ToRgba())
                {
                    snapshot.AppendColor(color, line);
                }
            }

            // The copy stays in the strip, and only moves along it
            double ghostWidth = m_tabWidths[m_dragFromIndex];
            double ghostX = Math.Clamp(m_dragX - (ghostWidth / 2.0), 0.0, Math.Max(0.0, this.GetWidth() - ghostWidth));
            snapshot.Save();
            using (Graphene.Point topLeft = SnapshotXT.MakePoint(ghostX, 0.0))
            {
                snapshot.Translate(topLeft);
            }

            ColorArgb text = ThemedColors.Get(ThemedColorKeys.DockZone_HeaderForeground).Faded(kGhostOpacity);
            snapshot.AppendRoundedSurface(
                ghostWidth,
                height,
                0.0,
                ThemedColors.Get(AJutThemeKeys.DockZone_DragGhostBackground).Faded(kGhostOpacity),
                ThemedColors.Get(AJutThemeKeys.DockZone_DragGhostBorderBrush),
                DockZoneView.kEdgeThickness
            );
            DockTitleText.Draw(this, snapshot, m_tabs[m_dragFromIndex].Title, kTitleInset, ghostWidth - kTitleInset, 0.0, height, text);
            snapshot.Restore();
        }

        private void UpdateReorder (double x)
        {
            m_dragX = x;
            m_dragTargetIndex = this.FindTabIndexAt(x, clampToLast: true);
            this.QueueDraw();
        }

        private void EndReorder ()
        {
            m_dragFromIndex = -1;
            m_dragTargetIndex = -1;
            m_isReordering = false;
            this.QueueDraw();
        }

        private void ScrollBy (double distance)
        {
            // How far it can go is worked out as it is laid out, which holds the offset to that
            m_owner.TabScrollOffset = Math.Max(0.0, m_owner.TabScrollOffset + distance);
            this.QueueAllocate();
        }

        // The tab at a place along the strip, by the shared rule. Past either end is the end tab when clamped, or no tab (-1).
        private int FindTabIndexAt (double x, bool clampToLast)
        {
            double inTabs = x - m_viewportStart + m_owner.TabScrollOffset;
            if ((m_tabWidths.Count == 0) || (!clampToLast && ((inTabs < 0.0) || (inTabs >= m_tabWidths.Sum()))))
            {
                return -1;
            }

            return DockDragRules.FindTabIndexAtX(m_tabWidths, inTabs);
        }
    }
}
