namespace AJut.UX.Tests
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The one thread GTK runs on in this test process, with its main loop going on a <see cref="HiddenDisplay"/>. A test runs
    /// everything that touches a widget through <see cref="Run(Action)"/>. The first call starts it all.
    /// </summary>
    /// <remarks>
    /// GTK may only be used from the thread that initialized it, and can only be initialized once in a process, while MSTest
    /// promises nothing about which thread a test runs on. Keeping the main loop on a thread of its own also leaves the test's
    /// thread free to wait for what the loop does, such as a frame being laid out or a click arriving.
    /// </remarks>
    [TestClass]
    public static class GtkTestThread
    {
        private static readonly object g_startLock = new object();
        private static HiddenDisplay g_display;
        private static Thread g_thread;
        private static GLib.MainLoop g_mainLoop;
        private static SynchronizationContext g_context;

        // ===========[ Setup/Construction/Teardown ]===================================
        [AssemblyCleanup]
        public static void Stop ()
        {
            lock (g_startLock)
            {
                if (g_context != null)
                {
                    Run(g_mainLoop.Quit);
                    g_thread.Join();
                    g_context = null;
                }

                g_display?.Dispose();
                g_display = null;
            }
        }

        // ===========[ Properties ]===================================
        /// <summary>The display the tests' windows open on</summary>
        internal static HiddenDisplay Display
        {
            get
            {
                EnsureStarted();
                return g_display;
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Runs <paramref name="action"/> on the GTK thread and waits for it. What it throws is thrown here.</summary>
        public static void Run (Action action)
        {
            Run(_RunAction);

            bool _RunAction ()
            {
                action();
                return true;
            }
        }

        /// <summary>Runs <paramref name="function"/> on the GTK thread and returns its result. What it throws is thrown here.</summary>
        public static T Run<T> (Func<T> function)
        {
            EnsureStarted();
            if (Thread.CurrentThread == g_thread)
            {
                return function();
            }

            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            g_context.Post(_RunFunction, null);
            return result.Task.GetAwaiter().GetResult();

            void _RunFunction (object state)
            {
                try
                {
                    result.SetResult(function());
                }
                catch (Exception exc)
                {
                    result.SetException(exc);
                }
            }
        }

        /// <summary>
        /// Waits, off the GTK thread, until <paramref name="condition"/> (which is run on it) is true. GTK lays out, draws and takes
        /// input as its loop turns, so what a test just did shows up a little later.
        /// </summary>
        /// <param name="condition">What to wait for</param>
        /// <param name="description">What is being waited for, as the failure says it</param>
        public static void WaitUntil (Func<bool> condition, string description)
        {
            const int kMillisecondsBetweenChecks = 5;

            // Only how long a failing test takes to say so, so it is far longer than a slow machine needs
            TimeSpan giveUpAfter = TimeSpan.FromSeconds(60);

            Stopwatch waited = Stopwatch.StartNew();
            while (!Run(condition))
            {
                if (waited.Elapsed > giveUpAfter)
                {
                    throw new TimeoutException($"Waited {giveUpAfter.TotalSeconds} seconds, and this never happened: {description}");
                }

                Thread.Sleep(kMillisecondsBetweenChecks);
            }
        }

        // ===========[ Helper Methods ]===================================
        private static void EnsureStarted ()
        {
            lock (g_startLock)
            {
                if (g_context != null)
                {
                    return;
                }

                g_display ??= new HiddenDisplay();
                var started = new TaskCompletionSource<SynchronizationContext>(TaskCreationOptions.RunContinuationsAsynchronously);
                g_thread = new Thread(_RunGtk) { IsBackground = true, Name = "GTK" };
                g_thread.Start();
                g_context = started.Task.GetAwaiter().GetResult();

                void _RunGtk ()
                {
                    try
                    {
                        // In this order: GirCore's Gtk.Module.Initialize also initializes GTK, which picks its display there and then
                        GLib.Module.Initialize();
                        SetNativeEnvironment(g_display);
                        Gtk.Module.Initialize();

                        // A critical is GTK saying it was misused, often about memory: a widget freed twice, or one freed with its
                        // children. It would only print it, so this ends the run there instead, with the message as the last line.
                        GLib.Functions.LogSetAlwaysFatal(GLib.LogLevelFlags.LevelCritical | GLib.LogLevelFlags.LevelError);

                        // Left to itself GTK opens on the desktop of whoever is running the tests, so nothing goes on without this
                        string displayName = Gdk.Display.GetDefault()?.GetName();
                        if (displayName != g_display.Name)
                        {
                            throw new InvalidOperationException($"GTK opened on display '{displayName}', not on the hidden one, '{g_display.Name}'");
                        }

                        g_mainLoop = GLib.MainLoop.New(null, false);
                        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, _ReportStarted);
                    }
                    catch (Exception exc)
                    {
                        started.SetException(exc);
                        return;
                    }

                    // Installs a SynchronizationContext that posts to the loop, as an app's own run does, and BindingSet needs one
                    g_mainLoop.RunWithSynchronizationContext();
                }

                bool _ReportStarted ()
                {
                    started.SetResult(SynchronizationContext.Current);
                    return GLib.Constants.SOURCE_REMOVE;
                }
            }
        }

        // GTK reads its settings from the C library's environment. Environment.SetEnvironmentVariable does not reach that on Linux:
        // .NET keeps a copy of its own from when the process started, and changes only the copy. So these go through GLib.
        private static void SetNativeEnvironment (HiddenDisplay display)
        {
            _Set("DISPLAY", display.Name);
            _Set("XAUTHORITY", display.AuthorityFilePath);

            // GTK tries Wayland first, and would open its windows on the real desktop wherever there is one
            _Set("GDK_BACKEND", "x11");

            // Draw without a GPU, keep settings in memory rather than reading the user's, and tell the tests what a
            // screen reader would hear rather than the accessibility bus, so a run comes out the same on a desktop, in a container and
            // in CI
            _Set("GDK_DISABLE", "gl,vulkan");
            _Set("GSK_RENDERER", "cairo");
            _Set("GSETTINGS_BACKEND", "memory");
            _Set("GTK_A11Y", "test");

            // Where the desktop has portals, a file dialog would open there, out of the tests' reach
            _Set("GDK_DEBUG", "no-portals");

            void _Set (string name, string value) => GLib.Functions.Setenv(name, value, true);
        }
    }
}
