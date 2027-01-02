namespace AJut.UX
{
    using System;

    /// <summary>
    /// An optional way to keep an app to one running copy. A second launch gives the running copy its arguments and working
    /// folder, and ends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nothing in AJut calls this for an app, and an app that never calls <see cref="TryClaim"/> starts as many copies as it is
    /// asked to, unless GTK keeps it to one. To use it, call <see cref="TryClaim"/> first thing in Main, ahead of making the
    /// Gtk.Application, and return when it says false. The launches of copies that end arrive in the running one as
    /// <see cref="AnotherLaunchArrived"/>, where the app decides what to do with them. To come to the front, call Present on a
    /// window from that event. On Wayland that works for a launch from the desktop, such as its app menu. One typed in a terminal
    /// has nothing that lets another window take the front, so there the desktop may only mark the window as wanting attention.
    /// </para>
    /// <para>
    /// The other way is GTK's own: a Gtk.Application with an id keeps to one copy by itself. It is the one to pick for an app
    /// that is only on Linux and that the desktop starts over D-Bus, since those starts come straight to the running copy's
    /// signals. What an app gets from each:
    /// </para>
    /// <list type="table">
    /// <listheader><term>What</term><description>AJutSingleInstanceApp, then Gtk.Application</description></listheader>
    /// <item><term>Arguments and working folder</term><description>Given. Gtk.Application sends them with its HandlesCommandLine flag, and without it only says that it was started again.</description></item>
    /// <item><term>Time limit</term><description><see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>. With HandlesCommandLine the second copy waits until it is answered.</description></item>
    /// <item><term>A hung app</term><description>Counts as not answering, and the app decides what happens. With Gtk.Application the second copy waits for it.</description></item>
    /// <item><term>The running copy closes without answering</term><description>The second copy becomes the first. With HandlesCommandLine it ends with an error.</description></item>
    /// <item><term>What makes two copies the same app</term><description>The key, for one user. For Gtk.Application the id, on one session bus.</description></item>
    /// <item><term>Files, actions, and notifications from the desktop</term><description>Only as arguments. Gtk.Application has signals for them.</description></item>
    /// <item><term>Other stacks</term><description>The same on WPF, WinUI3, and AppKit. Gtk.Application is GTK's alone.</description></item>
    /// </list>
    /// <para>
    /// An app with a Gtk.Application can use this by giving it the NonUnique flag. Without the flag GTK still keeps the app to one
    /// copy by its id, which only shows when <see cref="eUnansweredLaunchResponse.RunAnyway"/> is chosen: GTK then hands that copy
    /// to the running one as well.
    /// </para>
    /// </remarks>
    public static class AJutSingleInstanceApp
    {
        private static readonly object g_lock = new object();
        private static AJutSingleInstanceAppCore g_core;
        private static bool g_isListening;
        private static EventHandler<AnotherLaunchEventArgs> g_anotherLaunchArrived;

        // ===========[ Events ]===================================

        /// <summary>
        /// Another copy of the app was started, and has ended or is about to. Raised on the GTK thread, with a null sender.
        /// </summary>
        /// <remarks>
        /// Launches that come in before anything is subscribed are held until something is and GTK's main loop runs, each for as
        /// long as its own copy waits (<see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>), so subscribe early. An exception a
        /// handler lets out ends the app, as one from any idle callback does. This is a static event: unsubscribe anything that does
        /// not live as long as the app.
        /// </remarks>
        public static event EventHandler<AnotherLaunchEventArgs> AnotherLaunchArrived
        {
            add
            {
                lock (g_lock)
                {
                    g_anotherLaunchArrived += value;
                    g_isListening = true;
                    StartDeliveringIfReady();
                }
            }
            remove
            {
                lock (g_lock)
                {
                    g_anotherLaunchArrived -= value;
                }
            }
        }

        // ===========[ Public Interface Methods ]===================================

        /// <summary>
        /// Makes this the app's one running copy, or hands this launch to the copy that already is. Blocks while it waits for
        /// that copy, up to <see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>.
        /// </summary>
        /// <returns>True to start up, false when this copy is done and should end</returns>
        public static bool TryClaim (AJutSingleInstanceAppConfig config)
        {
            if (g_core != null)
            {
                return true;
            }

            var core = new AJutSingleInstanceAppCore(config)
            {
                FindStartupToken = FindStartupToken,
                UseStartupToken = UseStartupToken,
            };

            if (!core.TryClaim())
            {
                core.Dispose();
                return false;
            }

            lock (g_lock)
            {
                // Never unsubscribed: both last as long as the app does
                g_core = core;
                g_core.AnotherLaunchArrived += OnAnotherLaunchArrived;
                StartDeliveringIfReady();
            }

            return true;
        }

        // ===========[ Helper Methods ]===================================

        // ------ Coming to the front on Linux
        //
        // A Wayland desktop only brings an app's window forward for a token, which it gives to what it starts: here, the second copy.
        //  It comes in an environment variable, the older one of the two being X11's. Without it the window asks for attention
        //  instead, in whatever way the desktop has. So the token goes along with the launch, and GTK uses it for the next window that
        //  is presented.
        //  https://wayland.app/protocols/xdg-activation-v1
        //
        // GTK takes both variables out of the environment when it starts, but .NET keeps its own copy of them from before that.
        private static string FindStartupToken ()
        {
            string token = Environment.GetEnvironmentVariable("XDG_ACTIVATION_TOKEN");
            return String.IsNullOrEmpty(token) ? Environment.GetEnvironmentVariable("DESKTOP_STARTUP_ID") : token;
        }

        // Every window gets it, since only the app knows which one it's about to present
        private static void UseStartupToken (string token)
        {
            Gio.ListModel windows = Gtk.Window.GetToplevels();
            for (uint index = 0; index < windows.GetNItems(); ++index)
            {
                ((Gtk.Window)windows.GetObject(index)).SetStartupId(token);
            }
        }

        private static void StartDeliveringIfReady ()
        {
            if ((g_core != null) && g_isListening)
            {
                GLib.Module.Initialize();
                g_core.StartDelivering(RunOnUIThread);
            }
        }

        // GLib takes these from any thread, and runs them on the one the main loop is on
        private static void RunOnUIThread (Action action)
        {
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, _RunOnce);

            bool _RunOnce ()
            {
                action();
                return GLib.Constants.SOURCE_REMOVE;
            }
        }

        private static void OnAnotherLaunchArrived (object sender, AnotherLaunchEventArgs e) => g_anotherLaunchArrived?.Invoke(null, e);
    }
}
