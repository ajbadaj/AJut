namespace AJut.UX.Tests
{
    using System;
    using System.Runtime.CompilerServices;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Checks that a control is let go once it is out of its window and nobody holds it. Every AJut control gets this test: one
    /// handler put on a child or a controller without WeakRelay is enough to keep a control, and all it holds, for good.
    /// </summary>
    internal static class CollectionCheck
    {
        /// <summary>Makes a control, shows it, uses it, takes it out of the window, drops it, and waits for it to be collected</summary>
        /// <param name="make">Makes the control. Run on the GTK thread.</param>
        /// <param name="use">Uses it while it shows, from the test's thread: click it, type in it, set what makes it hook things up</param>
        public static void IsLetGo<T> (Func<T> make, Action<T> use = null)
            where T : Gtk.Widget
        {
            TestWindow window = GtkTestThread.Run(() => new TestWindow());
            try
            {
                WeakReference control = MakeUseAndDrop(window, make, use);
                GtkTestThread.WaitUntil(() => _IsGone(control), $"the {typeof(T).Name} was collected once nothing held it");
            }
            finally
            {
                GtkTestThread.Run(window.Dispose);
            }

            // GirCore finishes letting a GTK object go on the main loop, after the first collection finds it, so this is run again and
            // again from there, with the loop turning in between
            bool _IsGone (WeakReference control)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !control.IsAlive;
            }
        }

        // Never inlined, so no local here can still be holding the control once this has returned
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeUseAndDrop<T> (TestWindow window, Func<T> make, Action<T> use)
            where T : Gtk.Widget
        {
            T control = GtkTestThread.Run(make);
            GtkTestThread.Run(() => window.Add(control));
            GtkTestThread.WaitUntil(() => control.GetMapped() && (control.GetWidth() > 0), "the control is showing");
            use?.Invoke(control);
            GtkTestThread.Run(() => window.Remove(control));
            return new WeakReference(control);
        }
    }
}
