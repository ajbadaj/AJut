namespace AJut.UX
{
    using System;
    using CoreFoundation;

    /// <summary>
    /// An optional way to keep an app to one running copy. A second launch gives the running copy its arguments and working
    /// folder, and ends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nothing in AJut calls this for an app. To use it, call <see cref="TryClaim"/> first thing in Main, ahead of
    /// NSApplication.Init, and return when it says false. The launches of copies that end arrive in the running one as
    /// <see cref="AnotherLaunchArrived"/>, where the app decides what to do with them. To come to the front, make a window key and
    /// call NSApplication's ActivateIgnoringOtherApps(true) from that event: Activate() only works for an app that the one in front
    /// lets by, and a terminal doesn't.
    /// </para>
    /// <para>
    /// The Mac does part of this for every app. Opening one that is running, from Finder, the Dock, or a file, starts no second
    /// copy. So this is for the copies that do start: from a terminal, by another program, or with open -n. The two don't
    /// overlap, and an app listens to both:
    /// </para>
    /// <list type="table">
    /// <listheader><term>What</term><description>AJutSingleInstanceApp, then the Mac itself</description></listheader>
    /// <item><term>Opened from Finder or the Dock</term><description>Not raised, as there is no second copy. The app's delegate gets ApplicationShouldHandleReopen.</description></item>
    /// <item><term>Opened with a file or a link</term><description>Not raised. The delegate gets OpenUrls.</description></item>
    /// <item><term>Started from a terminal, or by another program</term><description>Given to the running copy. The Mac starts a second one.</description></item>
    /// <item><term>Arguments and working folder</term><description>Given. The Mac sends a running app neither.</description></item>
    /// <item><term>A hung app</term><description>Counts as not answering, and the app decides what happens. Opening one from Finder does nothing.</description></item>
    /// </list>
    /// <para>
    /// One thing is lost: a file given to open -n. The Mac hands it to the second copy after Main has started, and by then that copy
    /// has ended. Its launch still arrives, without the file.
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
        /// Another copy of the app was started, and has ended or is about to. Raised on the main thread, with a null sender.
        /// </summary>
        /// <remarks>
        /// Launches that come in before anything is subscribed are held until something is and the app is running, each for as long
        /// as its own copy waits (<see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>), so subscribe early. This is a static
        /// event: unsubscribe anything that does not live as long as the app.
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

            var core = new AJutSingleInstanceAppCore(config);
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

        private static void StartDeliveringIfReady ()
        {
            if ((g_core != null) && g_isListening)
            {
                g_core.StartDelivering(RunOnUIThread);
            }
        }

        private static void RunOnUIThread (Action action) => DispatchQueue.MainQueue.DispatchAsync(action);

        private static void OnAnotherLaunchArrived (object sender, AnotherLaunchEventArgs e) => g_anotherLaunchArrived?.Invoke(null, e);
    }
}
