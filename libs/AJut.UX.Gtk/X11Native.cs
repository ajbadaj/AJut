namespace AJut.UX
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The X11 calls that place windows and find the pointer, which GTK 4 has no calls for and GirCore no binding to. Only for use
    /// while GTK is showing on X11: see <see cref="WindowPlacement"/>.
    /// </summary>
    internal static class X11Native
    {
        private const string kGtk = "libgtk-4.so.1";
        private const string kX11 = "libX11.so.6";
        private const string kGObject = "libgobject-2.0.so.0";

        /// <summary>The X connection behind GTK's display: https://docs.gtk.org/gdk4-x11/method.X11Display.get_xdisplay.html</summary>
        [DllImport(kGtk)]
        public static extern IntPtr gdk_x11_display_get_xdisplay (IntPtr display);

        /// <summary>The X window behind a surface: https://docs.gtk.org/gdk4-x11/method.X11Surface.get_xid.html</summary>
        [DllImport(kGtk)]
        public static extern UIntPtr gdk_x11_surface_get_xid (IntPtr surface);

        /// <summary>The name of an object's class, which is how to tell an X11 display from any other. This one is safe on every display.</summary>
        [DllImport(kGObject)]
        public static extern IntPtr g_type_name_from_instance (IntPtr instance);

        [DllImport(kX11)]
        public static extern UIntPtr XDefaultRootWindow (IntPtr display);

        [DllImport(kX11)]
        public static extern int XMoveWindow (IntPtr display, UIntPtr window, int x, int y);

        [DllImport(kX11)]
        public static extern int XFlush (IntPtr display);

        /// <summary>Where a point in one window is in another. Answers 0 when the two are on different screens.</summary>
        [DllImport(kX11)]
        public static extern int XTranslateCoordinates (IntPtr display, UIntPtr source, UIntPtr destination, int x, int y, out int destinationX, out int destinationY, out UIntPtr child);

        [DllImport(kX11)]
        public static extern UIntPtr XInternAtom (IntPtr display, string name, int onlyIfExists);

        /// <summary>Reads a property off a window. The values come back as an array of C longs whatever their size, to be let go with XFree.</summary>
        [DllImport(kX11)]
        public static extern int XGetWindowProperty (IntPtr display, UIntPtr window, UIntPtr property, IntPtr offset, IntPtr length, int delete, UIntPtr wantedType, out UIntPtr type, out int format, out UIntPtr count, out UIntPtr bytesLeft, out IntPtr values);

        [DllImport(kX11)]
        public static extern int XFree (IntPtr memory);

        /// <summary>Where the pointer is. Answers 0 when it is on another screen than the window.</summary>
        [DllImport(kX11)]
        public static extern int XQueryPointer (IntPtr display, UIntPtr window, out UIntPtr root, out UIntPtr child, out int rootX, out int rootY, out int windowX, out int windowY, out uint mask);
    }
}
