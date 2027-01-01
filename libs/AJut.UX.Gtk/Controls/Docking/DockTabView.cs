namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Docking;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ DockTabView ]================================================
    // One tab in a DockTabStripView: its title and, for a closable panel, an X that closes it, on a face drawn with the edges the
    // strip asks for. The strip takes the pointer for its tabs. A screen reader finds each as a tab, picked or not.
    //
    // Unselected tabs sit a little short of the strip's bottom, with their title and X faint. The one under the pointer takes the
    // hover fill, which says it can be dragged off, and reaches the bottom.
    [GObject.Subclass<CustomWidget>]
    internal partial class DockTabView : CustomWidget
    {
        private const double kUnselectedLabelOpacity = 0.35;
        private const int kTitleInset = 8;
        private const int kCloseSize = 16;
        private const int kCloseGap = 2;

        private DockZoneView m_owner;
        private DockGlyphButton m_close;
        private string m_title;
        private bool m_isSelected;
        private bool m_hasLeftEdge;
        private bool m_hasRightEdge;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static DockTabView New (DockZoneView owner, DockingContentAdapterModel panel, bool isSelected, bool hasLeftEdge, bool hasRightEdge, bool showsClose)
        {
            DockTabView tab = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            tab.m_owner = owner;
            tab.Panel = panel;
            tab.m_isSelected = isSelected;
            tab.m_hasLeftEdge = hasLeftEdge;
            tab.m_hasRightEdge = hasRightEdge;
            tab.Title = DockZoneView.ReadTitle(panel);
            tab.SetTooltipText(panel.TooltipContent?.ToString());
            tab.SetAccessibleSelected(isSelected);
            if (showsClose && panel.IsClosable)
            {
                tab.m_close = DockGlyphButton.New(eDockGlyph.Close, panel.HideDontClose ? "Hide" : "Close");
                tab.m_close.SetOpacity(isSelected ? 1.0 : kUnselectedLabelOpacity);
                tab.m_close.Clicked += tab.OnCloseClicked;
                tab.m_close.SetParent(tab);
            }

            return tab;
        }

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Tab;

            // GTK only keeps the pointer over flag for a widget that watches the pointer
            this.AddController(Gtk.EventControllerMotion.New());
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
        }

        /// <summary>Lets go of the close button, which the tab and it would otherwise hold each other through</summary>
        public void Teardown ()
        {
            if (m_close != null)
            {
                m_close.Clicked -= this.OnCloseClicked;
                m_close.Unparent();
                m_close = null;
            }
        }

        // ===========[ Events ]================================================
        private void OnCloseClicked (object sender, EventArgs e) => m_owner.ClosePanel(this.Panel);

        // GTK keeps whether the pointer is over a widget among its flags
        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e) => this.QueueDraw();

        // ===========[ Properties ]============================================
        /// <summary>The panel this tab stands for</summary>
        public DockingContentAdapterModel Panel { get; private set; }

        public string Title
        {
            get => m_title;
            set
            {
                m_title = value;
                this.SetAccessibleName(value);
                this.QueueResize();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            const int kLeastHeight = 25;
            const int kRoomAroundText = 6;

            DockTitleText.Measure(this, m_title, out int titleWidth, out int titleHeight);
            minimum = (orientation == Gtk.Orientation.Horizontal)
                ? kTitleInset + titleWidth + ((m_close != null) ? kCloseGap + kCloseSize + kCloseGap : kTitleInset)
                : Math.Max(kLeastHeight, titleHeight + kRoomAroundText);
            natural = minimum;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            if (m_close != null)
            {
                m_close.Measure(Gtk.Orientation.Horizontal, -1, out int _, out int _, out int _, out int _);
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(width - kCloseSize - kCloseGap, (height - kCloseSize) / 2))
                {
                    m_close.Allocate(kCloseSize, kCloseSize, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kUnselectedBottomInset = 2.0;
            const double kHoverFillInset = 1.0;
            const double kEdge = DockZoneView.kEdgeThickness;

            // 1. The face. The selected one starts at the very top, over the panel's bottom edge, so it reads as part of the panel.
            bool isPointerOver = (this.GetStateFlags() & Gtk.StateFlags.Prelight) != 0;
            double width = this.GetWidth();
            double top = m_isSelected ? 0.0 : kEdge;
            double bottom = this.GetHeight() - ((m_isSelected || isPointerOver) ? 0.0 : kUnselectedBottomInset);
            _Fill(0.0, top, width, bottom, m_isSelected ? ThemedColorKeys.DockZone_SelectedTabBackground : ThemedColorKeys.DockZone_TabBackground);
            if (isPointerOver)
            {
                _Fill(kHoverFillInset, top + kHoverFillInset, width - kHoverFillInset, bottom - kHoverFillInset, ThemedColorKeys.DockZone_TabPointerOverBackground);
            }

            // 2. The edges the strip gave it, and one along the bottom
            if (m_hasLeftEdge)
            {
                _Fill(0.0, top, kEdge, bottom, ThemedColorKeys.DockZone_PanelBorder);
            }

            if (m_hasRightEdge)
            {
                _Fill(width - kEdge, top, width, bottom, ThemedColorKeys.DockZone_PanelBorder);
            }

            _Fill(0.0, bottom - kEdge, width, bottom, ThemedColorKeys.DockZone_PanelBorder);

            // 3. The title and X
            ColorArgb text = ThemedColors.Get(ThemedColorKeys.DockZone_HeaderForeground).Faded(m_isSelected ? 1.0 : kUnselectedLabelOpacity);
            DockTitleText.Draw(this, snapshot, m_title, kTitleInset, width, top, bottom, text);
            if (m_close != null)
            {
                this.SnapshotChild(m_close, snapshot);
            }

            void _Fill (double left, double from, double right, double to, string colorKey)
            {
                using (Graphene.Rect area = SnapshotXT.MakeRect(left, from, Math.Max(0.0, right - left), Math.Max(0.0, to - from)))
                using (Gdk.RGBA color = ThemedColors.Get(colorKey).ToRgba())
                {
                    snapshot.AppendColor(color, area);
                }
            }
        }
    }
}
