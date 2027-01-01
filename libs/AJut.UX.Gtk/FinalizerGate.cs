namespace AJut.UX
{
    using System;
    using System.Threading;

    // ===========[ FinalizerGate ]==============================================
    // Keeps GTK's main loop from taking apart an object while the garbage collector is still letting go of its handlers. Without
    // it an app that drops widgets ends sooner or later, with nothing on the stack to say why:
    //   GLib-GObject:ERROR:gsignal.c:invalid_closure_notify: assertion failed: (handler != NULL)
    //
    // What goes wrong: when a GTK object's C# half is collected, GirCore 0.8.1 has two things to let go of, both from .NET's
    // finalizer thread. It asks the main loop to drop its hold on the object, and it invalidates the closure behind each handler
    // that was put on it, right there on the finalizer thread. The main loop doesn't wait for the second. Dropping the last hold
    // destroys the object's handlers, and when the finalizer thread invalidates one of those at the same moment, GObject finds it
    // half gone and aborts. See ClosureHandle.cs and ToggleRegistration.cs in https://github.com/gircore/gir.core.
    //
    // What this does: after every collection, and before the main loop gets to anything GirCore asked of it, the loop waits for
    // the finalizer thread to finish. Then every closure is already gone when its object is taken apart. It works because .NET
    // runs ordinary finalizers ahead of the critical ones, which SafeHandles have and GirCore's handles are. So the ordinary
    // finalizer below is heard from first, and what it posts has a higher priority than what GirCore does.
    //
    // It covers the whole process, GTK's own widgets included, and starts with the first AJut widget or the app's setup. The wait
    // is as long as the finalizers take, normally well under a millisecond. It can go once GirCore invalidates closures on the
    // main loop itself.
    internal static class FinalizerGate
    {
        private static int g_isStarted;
        private static int g_isWaitPosted;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Starts it, the first time this is called</summary>
        public static void EnsureStarted ()
        {
            if (Interlocked.Exchange(ref g_isStarted, 1) == 0)
            {
                PlantSentinel();
            }
        }

        // ===========[ Helper Methods ]===================================
        // Nothing keeps it, so the next collection finds it, whichever generation that collection is of. That is why each one plants
        //  a new one: registering the same one again would move it to an older generation, which most collections leave alone.
        private static void PlantSentinel () => _ = new Sentinel();

        // One wait covers every collection before it starts, so there is never more than one waiting its turn
        private static void PostWait ()
        {
            if (Interlocked.Exchange(ref g_isWaitPosted, 1) == 0)
            {
                GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH, WaitForFinalizers);
            }
        }

        private static bool WaitForFinalizers ()
        {
            // Cleared first: a collection from here on needs a wait of its own
            Interlocked.Exchange(ref g_isWaitPosted, 0);
            GC.WaitForPendingFinalizers();
            return GLib.Constants.SOURCE_REMOVE;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Its finalizer is how a collection is noticed</summary>
        private sealed class Sentinel
        {
            ~Sentinel ()
            {
                if (!Environment.HasShutdownStarted)
                {
                    PlantSentinel();
                    PostWait();
                }
            }
        }
    }
}
