namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ DockLeafView ]===============================================
    // How a zone that shows a panel is laid out: the header, over the panel's display in a filled, outlined frame whose bottom
    // corners are rounded, and with more than one panel the tab strip below the frame, in from the zone's edges. The display is in a
    // DockDisplayClip, which cuts it off when there isn't room for it.
    [GObject.Subclass<CustomWidget>]
    internal partial class DockLeafView : CustomWidget
    {
        private const double kPanelCornerRadius = 8.0;
        private const int kDisplayPadding = 2;
        private const int kTabStripInset = 7;
        private const int kEdge = (int)DockZoneView.kEdgeThickness;

        private DockHeaderView m_header;
        private DockTabStripView m_tabs;
        private DockDisplayClip m_display;
        private int m_headerHeight;
        private int m_panelBottom;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes one around a header, a panel's display (or null), and a tab strip (or null for a panel on its own)</summary>
        public static DockLeafView New (DockHeaderView header, Gtk.Widget display, DockTabStripView tabs)
        {
            DockLeafView leaf = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            leaf.m_header = header;
            leaf.m_tabs = tabs;
            leaf.m_display = DockDisplayClip.New(display);
            leaf.m_display.SetParent(leaf);
            tabs?.SetParent(leaf);
            header.SetParent(leaf);
            return leaf;
        }

        /// <summary>Lets go of everything in it, the panel's display first of all, so another zone can show it</summary>
        public void Teardown ()
        {
            if (m_display != null)
            {
                m_display.Release();
                m_display.Unparent();
                m_display = null;
            }

            if (m_header != null)
            {
                m_header.Teardown();
                m_header.Unparent();
                m_header = null;
            }

            if (m_tabs != null)
            {
                m_tabs.Teardown();
                m_tabs.Unparent();
                m_tabs = null;
            }
        }

        // ===========[ Properties ]============================================
        public DockHeaderView Header => m_header;

        /// <summary>The tab strip, or null for a panel on its own</summary>
        public DockTabStripView Tabs => m_tabs;

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            _Measure(m_display, out int _, out int displayNatural);
            _Measure(m_header, out int headerMinimum, out int headerNatural);
            _Measure(m_tabs, out int tabsMinimum, out int _);
            const int kAroundDisplay = 2 * (kEdge + kDisplayPadding);
            if (orientation == Gtk.Orientation.Horizontal)
            {
                minimum = kAroundDisplay;
                natural = Math.Max(headerNatural, displayNatural + kAroundDisplay);
                return;
            }

            int tabsRoom = (m_tabs != null) ? tabsMinimum - kEdge + kTabStripInset : 0;
            minimum = headerMinimum + kAroundDisplay + tabsRoom;
            natural = minimum + displayNatural;

            void _Measure (Gtk.Widget child, out int childMinimum, out int childNatural)
            {
                childMinimum = 0;
                childNatural = 0;
                child?.Measure(orientation, -1, out childMinimum, out childNatural, out int _, out int _);
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            // 1. The tabs at the bottom, overlapping the panel's edge so the selected one can cover it
            m_panelBottom = height;
            if (m_tabs != null)
            {
                m_tabs.Measure(Gtk.Orientation.Vertical, -1, out int tabsHeight, out int _, out int _, out int _);
                int tabsTop = height - kTabStripInset - tabsHeight;
                m_panelBottom = tabsTop + kEdge;
                _Place(m_tabs, kTabStripInset, tabsTop, Math.Max(0, width - (2 * kTabStripInset)), tabsHeight);
            }

            // 2. The header along the top
            m_header.Measure(Gtk.Orientation.Vertical, -1, out m_headerHeight, out int _, out int _, out int _);
            _Place(m_header, 0, 0, width, m_headerHeight);

            // 3. The display in what is left of the frame
            const int kInset = kEdge + kDisplayPadding;
            int displayTop = m_headerHeight + kDisplayPadding;
            _Place(m_display, kInset, displayTop, Math.Max(0, width - (2 * kInset)), Math.Max(0, m_panelBottom - kInset - displayTop));

            void _Place (Gtk.Widget child, int left, int top, int childWidth, int childHeight)
            {
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(left, top))
                {
                    child.Allocate(childWidth, childHeight, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }
        }

        // The header covers the frame's top corners, so only the bottom ones show rounded
        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            snapshot.AppendRoundedSurface(width, m_panelBottom, kPanelCornerRadius, ThemedColors.Get(ThemedColorKeys.DockZone_PanelBackground), default, 0.0);
            using (Graphene.Rect frame = SnapshotXT.MakeRect(0.0, 0.0, width, m_panelBottom))
            {
                var clip = new Gsk.RoundedRect();
                clip.InitFromRect(frame, (float)kPanelCornerRadius);
                snapshot.PushRoundedClip(clip);
                this.SnapshotChild(m_display, snapshot);
                snapshot.Pop();
            }

            snapshot.AppendRoundedSurface(width, m_panelBottom, kPanelCornerRadius, default, ThemedColors.Get(ThemedColorKeys.DockZone_PanelBorder), kEdge);
            this.SnapshotChild(m_header, snapshot);
            if (m_tabs != null)
            {
                this.SnapshotChild(m_tabs, snapshot);
            }
        }
    }
}
