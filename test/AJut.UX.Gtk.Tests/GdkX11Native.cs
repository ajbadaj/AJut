namespace AJut.UX.Tests
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>GDK's X11 calls, which GirCore has no binding for</summary>
    internal static class GdkX11Native
    {
        /// <summary>The X window behind a GdkSurface. See https://docs.gtk.org/gdk4-x11/method.X11Surface.get_xid.html</summary>
        public static ulong GetWindowId (Gdk.Surface surface) => gdk_x11_surface_get_xid(surface.Handle.DangerousGetHandle()).ToUInt64();

        [DllImport("libgtk-4.so.1")]
        private static extern UIntPtr gdk_x11_surface_get_xid (IntPtr surface);
    }
}
