namespace AJut.UX.Tests
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>GTK's own checks of what a widget tells a screen reader, which GirCore has no call for since they take a C argument list</summary>
    internal static class GtkAccessibleNative
    {
        private const string kGtk = "libgtk-4.so.1";

        /// <summary>What is wrong with a widget's accessible name, or null when it is <paramref name="expected"/></summary>
        public static string CheckName (Gtk.Widget widget, string expected)
        {
            return TakeText(CheckProperty(widget.Handle.DangerousGetHandle(), Gtk.AccessibleProperty.Label, expected));
        }

        /// <summary>What is wrong with a widget's pressed state, or null when it is <paramref name="expected"/></summary>
        public static string CheckPressed (Gtk.Widget widget, bool expected)
        {
            return TakeText(CheckState(widget.Handle.DangerousGetHandle(), Gtk.AccessibleState.Pressed, expected ? Gtk.AccessibleTristate.True : Gtk.AccessibleTristate.False));
        }

        /// <summary>What is wrong with whether a widget is said to be open, or null when it is <paramref name="expected"/></summary>
        public static string CheckExpanded (Gtk.Widget widget, bool expected)
        {
            return TakeText(CheckState(widget.Handle.DangerousGetHandle(), Gtk.AccessibleState.Expanded, expected ? Gtk.AccessibleTristate.True : Gtk.AccessibleTristate.False));
        }

        // ===========[ Helper Methods ]===================================
        // Null for no difference, otherwise a string to free
        private static string TakeText (IntPtr text)
        {
            string result = Marshal.PtrToStringUTF8(text);
            GLib.Functions.Free(text);
            return result;
        }

        // The expected value is the one argument after the named ones, and an integer or a pointer is passed there as anywhere else
        [DllImport(kGtk, EntryPoint = "gtk_test_accessible_check_property")]
        private static extern IntPtr CheckProperty (IntPtr accessible, Gtk.AccessibleProperty property, [MarshalAs(UnmanagedType.LPUTF8Str)] string expected);

        [DllImport(kGtk, EntryPoint = "gtk_test_accessible_check_state")]
        private static extern IntPtr CheckState (IntPtr accessible, Gtk.AccessibleState state, Gtk.AccessibleTristate expected);
    }
}
