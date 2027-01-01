namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;

    /// <summary>
    /// When GTK's own objects are destroyed, watched without holding them. GirCore's half of an object holds it, and so does everything a
    /// signal hands to a GirCore handler, until the garbage collector runs.
    /// </summary>
    internal static class GObjectNative
    {
        // GTK can call one long after the test that gave it is over, so none is ever let go
        private static readonly List<Delegate> g_given = new List<Delegate>();

        public delegate void WeakNotify (IntPtr data, IntPtr whereTheObjectWas);
        private delegate int AcceptHandler (IntPtr target, IntPtr drop, IntPtr data);

        /// <summary>Asks to be told as an object is destroyed. See https://docs.gtk.org/gobject/method.Object.weak_ref.html</summary>
        public static void NotifyWhenDestroyed (IntPtr source, WeakNotify notify)
        {
            g_given.Add(notify);
            g_object_weak_ref(source, notify, IntPtr.Zero);
        }

        /// <summary>Has a drop target turn everything down, telling of each it is asked about: GTK's drop, and the app's own drag it is part of</summary>
        public static void RefuseEveryDrop (Gtk.DropTargetAsync target, Action<IntPtr, IntPtr> onAsked)
        {
            AcceptHandler handler = _Refuse;
            g_given.Add(handler);
            g_signal_connect_data(target.Handle.DangerousGetHandle(), "accept", handler, IntPtr.Zero, IntPtr.Zero, 0);

            int _Refuse (IntPtr sender, IntPtr drop, IntPtr data)
            {
                onAsked(drop, gdk_drop_get_drag(drop));
                return 0;
            }
        }

        [DllImport("libgtk-4.so.1")]
        private static extern IntPtr gdk_drop_get_drag (IntPtr drop);

        [DllImport("libgobject-2.0.so.0")]
        private static extern void g_object_weak_ref (IntPtr source, WeakNotify notify, IntPtr data);

        [DllImport("libgobject-2.0.so.0")]
        private static extern UIntPtr g_signal_connect_data (IntPtr instance, string signal, AcceptHandler handler, IntPtr data, IntPtr destroyData, int flags);
    }
}
