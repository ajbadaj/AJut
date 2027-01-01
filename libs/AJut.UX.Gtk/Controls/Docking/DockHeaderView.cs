namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Docking;
    using AJut.UX.Theming;

    // ===========[ DockHeaderView ]=============================================
    // The header over a zone's shown panel: the panel's title, the X that closes it, and an outline all around, so the bottom edge
    // of it is the line between it and the panel. A press on it anywhere but the X, dragged past the threshold, starts a docking
    // drag. It is part of a DockZoneView, which makes it anew for each panel it shows and says when it is focused.
    [GObject.Subclass<CustomWidget>]
    internal partial class DockHeaderView : CustomWidget
    {
        private const int kTitleInset = 8;
        private const int kCloseSize = 20;
        private const int kCloseInset = 4;

        private readonly Gtk.GestureDrag m_drag = Gtk.GestureDrag.New();
        private DockZoneView m_owner;
        private DockGlyphButton m_close;
        private string m_title;
        private bool m_isPanelFocused;
        private bool m_isPressPending;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static DockHeaderView New (DockZoneView owner, DockingContentAdapterModel shown)
        {
            DockHeaderView header = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            header.m_owner = owner;
            header.Panel = shown;
            header.m_title = DockZoneView.ReadTitle(shown);
            if (shown.IsClosable)
            {
                header.m_close = DockGlyphButton.New(eDockGlyph.Close, shown.HideDontClose ? "Hide" : "Close");
                header.m_close.Clicked += header.OnCloseClicked;
                header.m_close.SetParent(header);
            }

            return header;
        }

        partial void Initialize ()
        {
            m_drag.OnDragBegin += WeakRelay.For<DockHeaderView, Gtk.GestureDrag, Gtk.GestureDrag.DragBeginSignalArgs>(this, OnDragBegin);
            m_drag.OnDragUpdate += WeakRelay.For<DockHeaderView, Gtk.GestureDrag, Gtk.GestureDrag.DragUpdateSignalArgs>(this, OnDragUpdate);
            m_drag.OnDragEnd += WeakRelay.For<DockHeaderView, Gtk.GestureDrag, Gtk.GestureDrag.DragEndSignalArgs>(this, OnDragEnd);
            this.AddController(m_drag);

            Gtk.GestureClick menuClick = Gtk.GestureClick.New();
            menuClick.SetButton(Gdk.Constants.BUTTON_SECONDARY);
            menuClick.OnPressed += WeakRelay.For<DockHeaderView, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnMenuPressed);
            this.AddController(menuClick);
        }

        /// <summary>Lets go of the close button, which the header and it would otherwise hold each other through</summary>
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

        private static void OnDragBegin (DockHeaderView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragBeginSignalArgs e)
        {
            // Claimed, so nothing the dock sits in takes the press too
            drag.SetState(Gtk.EventSequenceState.Claimed);
            self.m_isPressPending = true;
            self.m_owner.TakeFocusForPress();
        }

        private static void OnDragUpdate (DockHeaderView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragUpdateSignalArgs e)
        {
            if (self.m_isPressPending && DockDragRules.HasMovedPastThreshold(e.OffsetX, e.OffsetY, self.m_owner.DragThreshold))
            {
                self.m_isPressPending = false;
                drag.GetStartPoint(out double x, out double y);
                self.m_owner.BeginHeaderDrag(drag, self, x, y);
            }
        }

        private static void OnDragEnd (DockHeaderView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragEndSignalArgs e) => self.m_isPressPending = false;

        private static void OnMenuPressed (DockHeaderView self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            click.SetState(Gtk.EventSequenceState.Claimed);
            self.m_owner.TakeFocusForPress();
            self.m_owner.ShowPanelMenu(self.Panel, self, e.X, e.Y);
        }

        // ===========[ Properties ]============================================
        /// <summary>The panel this is the header of</summary>
        public DockingContentAdapterModel Panel { get; private set; }

        public string Title
        {
            get => m_title;
            set
            {
                m_title = value;
                this.QueueDraw();
            }
        }

        /// <summary>Shows the panel as the one being typed into: the focused fill, with the title and the X in the text that reads on it</summary>
        public bool IsPanelFocused
        {
            get => m_isPanelFocused;
            set
            {
                m_isPanelFocused = value;
                if (m_close != null)
                {
                    m_close.GlyphColorKey = this.TextColorKey;
                }

                this.QueueDraw();
            }
        }

        private string TextColorKey => m_isPanelFocused ? ThemedColorKeys.DockZone_HeaderFocusedForeground : ThemedColorKeys.DockZone_HeaderForeground;

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // The title gives way to any width there is, so the header never holds a zone open
            const int kLeastHeight = 24;
            const int kRoomAroundText = 6;

            DockTitleText.Measure(this, m_title, out int titleWidth, out int titleHeight);
            if (orientation == Gtk.Orientation.Vertical)
            {
                minimum = Math.Max(kLeastHeight, titleHeight + kRoomAroundText);
                natural = minimum;
                return;
            }

            minimum = 0;
            natural = kTitleInset + titleWidth + kTitleInset + kCloseSize + kCloseInset;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            if (m_close != null)
            {
                m_close.Measure(Gtk.Orientation.Horizontal, -1, out int _, out int _, out int _, out int _);
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(width - kCloseSize - kCloseInset, (height - kCloseSize) / 2))
                {
                    m_close.Allocate(kCloseSize, kCloseSize, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            int height = this.GetHeight();
            string fillKey = m_isPanelFocused ? ThemedColorKeys.DockZone_HeaderFocusedBackground : ThemedColorKeys.DockZone_HeaderBackground;
            snapshot.AppendRoundedSurface(width, height, 0.0, ThemedColors.Get(fillKey), ThemedColors.Get(ThemedColorKeys.DockZone_PanelBorder), DockZoneView.kEdgeThickness);

            double titleEnd = (m_close != null) ? width - kCloseSize - (2 * kCloseInset) : width - kTitleInset;
            DockTitleText.Draw(this, snapshot, m_title, kTitleInset, titleEnd - kTitleInset, 0.0, height, ThemedColors.Get(this.TextColorKey));
            if (m_close != null)
            {
                this.SnapshotChild(m_close, snapshot);
            }
        }
    }
}
