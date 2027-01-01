namespace AJut.UX.Controls
{
    using System;

    // ===========[ AutoGridResizers ]===========================================
    // What takes the pointer on an AutoGrid's resizers. It covers the whole grid, over the cells, and
    // is only there where a resizer is, so every other click goes to the cell under it. The grid says
    // where the resizers are, moves them, and draws them.
    //
    // The grid is asked for with GetParent, since GTK holds this widget, and anything here that held
    // the grid would keep both for good.
    [GObject.Subclass<CustomWidget>]
    internal partial class AutoGridResizers : CustomWidget
    {
        private readonly Gtk.GestureDrag m_drag = Gtk.GestureDrag.New();
        private string m_cursorName;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static AutoGridResizers New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            m_drag.OnDragBegin += WeakRelay.For<AutoGridResizers, Gtk.GestureDrag, Gtk.GestureDrag.DragBeginSignalArgs>(this, OnDragBegin);
            m_drag.OnDragUpdate += WeakRelay.For<AutoGridResizers, Gtk.GestureDrag, Gtk.GestureDrag.DragUpdateSignalArgs>(this, OnDragUpdate);
            m_drag.OnDragEnd += WeakRelay.For<AutoGridResizers, Gtk.GestureDrag, Gtk.GestureDrag.DragEndSignalArgs>(this, OnDragEnd);
            this.AddController(m_drag);

            Gtk.EventControllerMotion motion = Gtk.EventControllerMotion.New();
            motion.OnEnter += WeakRelay.For<AutoGridResizers, Gtk.EventControllerMotion, Gtk.EventControllerMotion.EnterSignalArgs>(this, OnEnter);
            motion.OnMotion += WeakRelay.For<AutoGridResizers, Gtk.EventControllerMotion, Gtk.EventControllerMotion.MotionSignalArgs>(this, OnMotion);
            this.AddController(motion);
        }

        // ===========[ Events ]================================================
        private static void OnDragBegin (AutoGridResizers self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragBeginSignalArgs e)
        {
            // Claimed, so a scrolling page the grid sits in doesn't take the drag too
            bool isOnResizer = self.Grid?.BeginResizerDrag(e.StartX, e.StartY) == true;
            drag.SetState(isOnResizer ? Gtk.EventSequenceState.Claimed : Gtk.EventSequenceState.Denied);
        }

        private static void OnDragUpdate (AutoGridResizers self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragUpdateSignalArgs e)
        {
            if (drag.GetPoint(null, out double x, out double y))
            {
                self.Grid?.ContinueResizerDrag(x, y);
            }
        }

        private static void OnDragEnd (AutoGridResizers self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragEndSignalArgs e) => self.Grid?.EndResizerDrag();
        private static void OnEnter (AutoGridResizers self, Gtk.EventControllerMotion motion, Gtk.EventControllerMotion.EnterSignalArgs e) => self.ShowCursorFor(e.X, e.Y);
        private static void OnMotion (AutoGridResizers self, Gtk.EventControllerMotion motion, Gtk.EventControllerMotion.MotionSignalArgs e) => self.ShowCursorFor(e.X, e.Y);

        // ===========[ Properties ]============================================
        private AutoGrid Grid => this.GetParent() as AutoGrid;

        // ===========[ Public Interface Methods ]==============================
        protected override bool OnContains (double x, double y) => this.Grid?.IsOnResizer(x, y, out _) == true;

        // ===========[ Helper Methods ]========================================
        private void ShowCursorFor (double x, double y)
        {
            if (this.Grid?.IsOnResizer(x, y, out bool isColumnResizer) != true)
            {
                return;
            }

            string cursorName = isColumnResizer ? "col-resize" : "row-resize";
            if (cursorName != m_cursorName)
            {
                m_cursorName = cursorName;
                this.SetCursorFromName(cursorName);
            }
        }
    }
}
