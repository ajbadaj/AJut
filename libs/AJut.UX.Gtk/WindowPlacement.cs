namespace AJut.UX
{
    using System;
    using System.Runtime.InteropServices;
    using AJut.UX.Docking;

    // ===========[ WindowPlacement ]============================================
    /// <summary>
    /// Where windows are on the screen, and moving them there. GTK 4 has no calls for this, because Wayland doesn't let an app know
    /// or choose where its windows go. On X11 an app still can, so there are two of these, and the display decides which is
    /// <see cref="Current"/>.
    /// </summary>
    /// <remarks>
    /// Positions are in the screen's own pixels from its top left corner, which is what a saved layout holds. A window's position is
    /// that of the window as it is seen. GTK draws a window's shadow inside its X window, and that is left out. A frame the desktop
    /// drew around the window is counted in.
    /// </remarks>
    internal abstract class WindowPlacement
    {
        private static WindowPlacement g_current;

        // ===========[ Properties ]===================================
        /// <summary>The one for the display GTK is showing on. GTK has to be started first.</summary>
        public static WindowPlacement Current => g_current ??= Pick(Gdk.Display.GetDefault());

        /// <summary>Whether the display lets an app know and choose where its windows are: X11 does, and Wayland does not</summary>
        public abstract bool CanPlaceWindows { get; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Where a window is, or false where that can't be known</summary>
        public abstract bool TryGetPosition (Gtk.Window window, out DockPoint position);

        /// <summary>Moves a window that is showing. Does nothing where an app may not.</summary>
        public abstract void Move (Gtk.Window window, DockPoint position);

        /// <summary>Where the pointer is, or false where that can't be known</summary>
        public abstract bool TryGetPointer (out DockPoint position);

        // ===========[ Helper Methods ]===================================
        // The display is of a class GTK keeps to itself, so its name is what says which kind it is
        private static WindowPlacement Pick (Gdk.Display display)
        {
            const string kX11DisplayType = "GdkX11Display";
            string typeName = Marshal.PtrToStringUTF8(X11Native.g_type_name_from_instance(display.Handle.DangerousGetHandle()));
            return (typeName == kX11DisplayType) ? new X11(display) : new Wayland();
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class X11 : WindowPlacement
        {
            private readonly IntPtr m_display;
            private readonly UIntPtr m_screen;

            public X11 (Gdk.Display display)
            {
                m_display = X11Native.gdk_x11_display_get_xdisplay(display.Handle.DangerousGetHandle());
                m_screen = X11Native.XDefaultRootWindow(m_display);
            }

            public override bool CanPlaceWindows => true;

            public override bool TryGetPosition (Gtk.Window window, out DockPoint position)
            {
                position = default;
                if (!window.GetMapped())
                {
                    return false;
                }

                if (X11Native.XTranslateCoordinates(m_display, FindXWindow(window), m_screen, 0, 0, out int x, out int y, out UIntPtr _) == 0)
                {
                    return false;
                }

                DockPoint inset = this.MeasureInset(window);
                position = new DockPoint(x + inset.X, y + inset.Y);
                return true;
            }

            // A window manager is asked to move the window rather than told, and may keep it on the screen. It hears of a window
            //  showing and of its move in the order they were made, so moving one straight after it is shown works.
            public override void Move (Gtk.Window window, DockPoint position)
            {
                if (window.GetMapped())
                {
                    // Where a window manager draws a frame, it takes this as where the frame goes, so only the shadow is taken off
                    DockPoint shadow = MeasureShadow(window);
                    X11Native.XMoveWindow(m_display, FindXWindow(window), (int)Math.Round(position.X - shadow.X), (int)Math.Round(position.Y - shadow.Y));
                    X11Native.XFlush(m_display);
                }
            }

            public override bool TryGetPointer (out DockPoint position)
            {
                bool isKnown = X11Native.XQueryPointer(m_display, m_screen, out UIntPtr _, out UIntPtr _, out int x, out int y, out int _, out int _, out uint _) != 0;
                position = new DockPoint(x, y);
                return isKnown;
            }

            private static UIntPtr FindXWindow (Gtk.Window window) => X11Native.gdk_x11_surface_get_xid(window.GetSurface().Handle.DangerousGetHandle());

            // From the X window's corner to the corner of what is seen: in past GTK's shadow, or out to the edge of the desktop's frame
            private DockPoint MeasureInset (Gtk.Window window)
            {
                DockPoint shadow = MeasureShadow(window);
                DockPoint frame = this.MeasureFrame(window);
                return new DockPoint(shadow.X - frame.X, shadow.Y - frame.Y);
            }

            // How far a frame drawn by the window manager reaches past the window's left and top. It says so in a property on the
            //  window, left, right, top then bottom: https://specifications.freedesktop.org/wm-spec/latest/
            private DockPoint MeasureFrame (Gtk.Window window)
            {
                const int kAnyType = 0;
                const int kSideCount = 4;
                const int kTopIndex = 2;

                UIntPtr property = X11Native.XInternAtom(m_display, "_NET_FRAME_EXTENTS", 0);
                int failure = X11Native.XGetWindowProperty(
                    m_display,
                    FindXWindow(window),
                    property,
                    IntPtr.Zero,
                    kSideCount,
                    0,
                    kAnyType,
                    out UIntPtr _,
                    out int _,
                    out UIntPtr count,
                    out UIntPtr _,
                    out IntPtr sides
                );

                if ((failure != 0) || (sides == IntPtr.Zero))
                {
                    return default;
                }

                bool isWhole = (int)count == kSideCount;
                var frame = isWhole ? new DockPoint(Marshal.ReadIntPtr(sides), Marshal.ReadIntPtr(sides, kTopIndex * IntPtr.Size)) : default;
                X11Native.XFree(sides);
                return frame;
            }

            private static DockPoint MeasureShadow (Gtk.Window window)
            {
                window.GetSurfaceTransform(out double left, out double top);
                int scale = window.GetScaleFactor();
                return new DockPoint(left * scale, top * scale);
            }
        }

        private sealed class Wayland : WindowPlacement
        {
            public override bool CanPlaceWindows => false;

            public override bool TryGetPosition (Gtk.Window window, out DockPoint position)
            {
                position = default;
                return false;
            }

            public override void Move (Gtk.Window window, DockPoint position)
            {
            }

            public override bool TryGetPointer (out DockPoint position)
            {
                position = default;
                return false;
            }
        }
    }
}
