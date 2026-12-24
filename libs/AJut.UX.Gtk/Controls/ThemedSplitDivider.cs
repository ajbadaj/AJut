namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ ThemedSplitDivider ]=========================================
    // The line between two panes of a ThemedSplitView: it says how far it was dragged, or asked to
    // move with the arrow keys, and the split view decides how far it goes. With the keyboard
    // focus it is drawn in the accent color, since it is too thin for a focus rectangle.
    [GObject.Subclass<CustomWidget>]
    internal partial class ThemedSplitDivider : CustomWidget
    {
        private readonly Gtk.GestureDrag m_drag = Gtk.GestureDrag.New();
        private bool m_isVertical = true;
        private string m_colorKey;
        private double m_grabbedAt;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static ThemedSplitDivider New (bool isVertical, string colorKey)
        {
            ThemedSplitDivider divider = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            divider.m_isVertical = isVertical;
            divider.m_colorKey = colorKey;
            divider.SetCursorFromName(isVertical ? "col-resize" : "row-resize");
            return divider;
        }

        partial void Initialize ()
        {
            this.SetFocusable(true);
            this.AccessibleRole = Gtk.AccessibleRole.Separator;

            m_drag.OnDragBegin += WeakRelay.For<ThemedSplitDivider, Gtk.GestureDrag, Gtk.GestureDrag.DragBeginSignalArgs>(this, OnDragBegin);
            m_drag.OnDragUpdate += WeakRelay.For<ThemedSplitDivider, Gtk.GestureDrag, Gtk.GestureDrag.DragUpdateSignalArgs>(this, OnDragUpdate);
            this.AddController(m_drag);

            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.OnKeyPressed += WeakRelay.For<ThemedSplitDivider, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnKeyPressed);
            this.AddController(keys);

            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
        }

        // ===========[ Events ]================================================
        private static void OnDragBegin (ThemedSplitDivider self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragBeginSignalArgs e)
        {
            // Claimed, so a title bar or a scrolling page the split view sits in doesn't take the drag too
            drag.SetState(Gtk.EventSequenceState.Claimed);
            self.m_grabbedAt = self.m_isVertical ? e.StartX : e.StartY;
        }

        // The divider moves under the pointer as it is dragged, and GTK gives the pointer's place in the divider as it is now. So how
        //  far it is from where it was grabbed is always how far there still is to go.
        private static void OnDragUpdate (ThemedSplitDivider self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragUpdateSignalArgs e)
        {
            if (drag.GetPoint(null, out double x, out double y))
            {
                self.AskToMove((int)Math.Round((self.m_isVertical ? x : y) - self.m_grabbedAt));
            }
        }

        private static bool OnKeyPressed (ThemedSplitDivider self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            const int kPixelsPerKey = 10;

            bool isBack = e.Keyval == (self.m_isVertical ? Gdk.Constants.KEY_Left : Gdk.Constants.KEY_Up);
            bool isForward = e.Keyval == (self.m_isVertical ? Gdk.Constants.KEY_Right : Gdk.Constants.KEY_Down);
            if (!isBack && !isForward)
            {
                return false;
            }

            self.AskToMove(isBack ? -kPixelsPerKey : kPixelsPerKey);
            return true;
        }

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e) => this.QueueDraw();

        // ===========[ Properties ]============================================
        public string ColorKey
        {
            get => m_colorKey;
            set
            {
                m_colorKey = value;
                this.QueueDraw();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        // A one pixel line is hard to hit, so a thin divider takes the pointer from a little to either side as well
        protected override bool OnContains (double x, double y)
        {
            const double kSmallestTarget = 7.0;

            double thickness = m_isVertical ? this.GetWidth() : this.GetHeight();
            double beyond = Math.Max(0.0, (kSmallestTarget - thickness) / 2.0);
            double across = m_isVertical ? x : y;
            double along = m_isVertical ? y : x;
            return (across >= -beyond)
                && (across < thickness + beyond)
                && (along >= 0.0)
                && (along < (m_isVertical ? this.GetHeight() : this.GetWidth()));
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            string key = this.HasVisibleFocus() ? MobileLook.FocusVisual.Stroke : m_colorKey;
            if (key != null)
            {
                snapshot.AppendRoundedSurface(this.GetWidth(), this.GetHeight(), 0.0, ThemedColors.Get(key), default, 0.0);
            }
        }

        // ===========[ Helper Methods ]========================================
        // The split view is asked directly. A C# event would hold it, and GTK holds this divider, so neither would ever be let go.
        private void AskToMove (int distance)
        {
            if (distance != 0)
            {
                (this.GetParent() as ThemedSplitView)?.MoveDivider(this, distance);
            }
        }
    }
}
