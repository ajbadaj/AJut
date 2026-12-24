namespace AJut.UX.Tests
{
    using System;
    using System.Globalization;

    /// <summary>
    /// The mouse of the <see cref="HiddenDisplay"/>. A click goes through the X server and back into GTK as a real one does, so it
    /// only reaches a widget that is showing, enabled, and not covered by another. Use it from the test's own thread.
    /// </summary>
    /// <remarks>
    /// These return once the X server has the event, which is before GTK has acted on it. Events do arrive in order, so a test
    /// that nothing happened clicks something else after, waits for that, and then looks.
    /// </remarks>
    internal static class HiddenPointer
    {
        /// <summary>Waits for <paramref name="widget"/> to be showing, then clicks the middle of it</summary>
        public static void Click (Gtk.Widget widget) => Click(widget, 0.5, 0.5);

        /// <summary>Waits for <paramref name="widget"/> to be showing, then clicks a point in it, given as <see cref="MoveTo(Gtk.Widget, double, double)"/> takes it</summary>
        public static void Click (Gtk.Widget widget, double across, double down)
        {
            MoveTo(widget, across, down);
            HiddenDisplay.RunXDoTool("click", "1");
        }

        /// <summary>Waits for <paramref name="widget"/> to be showing, then moves to the middle of it</summary>
        public static void MoveTo (Gtk.Widget widget) => MoveTo(widget, 0.5, 0.5);

        /// <summary>
        /// Waits for <paramref name="widget"/> to be showing, then moves to a point in it, given as fractions of its size: 0, 0 is
        /// its top left corner and 1, 1 its bottom right. Beyond those is off the widget.
        /// </summary>
        public static void MoveTo (Gtk.Widget widget, double across, double down)
        {
            GtkTestThread.WaitUntil(_IsShowing, "the widget to point at is showing");
            WindowPoint target = GtkTestThread.Run(_FindTarget);
            HiddenDisplay.RunXDoTool("mousemove", "--window", _Text(target.WindowId), _Text(target.X), _Text(target.Y));

            bool _IsShowing () => widget.GetMapped() && (widget.GetWidth() > 0) && (widget.GetHeight() > 0);
            WindowPoint _FindTarget () => FindPoint(widget, across, down);
            string _Text (IFormattable number) => number.ToString(null, CultureInfo.InvariantCulture);
        }

        /// <summary>Presses the main button where the pointer is, and holds it</summary>
        public static void Press () => HiddenDisplay.RunXDoTool("mousedown", "1");

        /// <summary>Lets the main button go where the pointer is</summary>
        public static void Release () => HiddenDisplay.RunXDoTool("mouseup", "1");

        // ===========[ Helper Methods ]===================================
        private static WindowPoint FindPoint (Gtk.Widget widget, double across, double down)
        {
            // A widget knows where it is in its window's content. The X window is bigger than that when GTK draws the window's
            // frame and shadow itself, which is what the surface transform is for, and X counts in device pixels.
            Gtk.Native window = widget.GetNative();
            Gdk.Surface surface = window.GetSurface();
            var point = new Graphene.Point { X = (float)(widget.GetWidth() * across), Y = (float)(widget.GetHeight() * down) };
            if (!widget.ComputePoint((Gtk.Widget)window, point, out Graphene.Point inWindow))
            {
                throw new InvalidOperationException("The widget to point at has no position in its window");
            }

            window.GetSurfaceTransform(out double offsetX, out double offsetY);
            int scale = surface.GetScaleFactor();
            return new WindowPoint(
                GdkX11Native.GetWindowId(surface),
                (int)((inWindow.X + offsetX) * scale),
                (int)((inWindow.Y + offsetY) * scale)
            );
        }

        // ===========[ Subclasses/structs ]===================================
        private readonly record struct WindowPoint (ulong WindowId, int X, int Y);
    }
}
