namespace AJut.UX
{
    using System;
    using System.Windows;
    using System.Windows.Threading;

    /// <summary>
    /// An optional way to keep an app to one running copy. A second launch gives the running copy its arguments and working
    /// folder, and ends.
    /// </summary>
    /// <remarks>
    /// Nothing in AJut calls this for an app, and an app that never calls <see cref="TryClaim"/> starts as many copies as it is
    /// asked to. To use it, call <see cref="TryClaim"/> first thing in a Main of your own, ahead of making the Application, and
    /// return when it says false. The launches of copies that end arrive in the running one as
    /// <see cref="AnotherLaunchArrived"/>, where the app decides what to do with them. The second copy has passed on its right
    /// to come to the front, so bringing a window forward from that event works.
    /// </remarks>
    public static class AJutSingleInstanceApp
    {
        private static readonly object g_lock = new object();
        private static AJutSingleInstanceAppCore g_core;
        private static Dispatcher g_dispatcher;
        private static EventHandler<AnotherLaunchEventArgs> g_anotherLaunchArrived;

        // ===========[ Events ]===================================

        /// <summary>
        /// Another copy of the app was started, and has ended or is about to. Raised on the UI thread, with a null sender.
        /// </summary>
        /// <remarks>
        /// Launches that come in before anything is subscribed are held until something is, each for as long as its own copy
        /// waits (<see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>), so subscribe early. This is a static event: unsubscribe
        /// anything that does not live as long as the app.
        /// </remarks>
        public static event EventHandler<AnotherLaunchEventArgs> AnotherLaunchArrived
        {
            add
            {
                lock (g_lock)
                {
                    g_anotherLaunchArrived += value;
                    g_dispatcher ??= Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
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
            if ((g_core != null) && (g_dispatcher != null))
            {
                g_core.StartDelivering(RunOnUIThread);
            }
        }

        private static void RunOnUIThread (Action action) => g_dispatcher.BeginInvoke(action);

        private static void OnAnotherLaunchArrived (object sender, AnotherLaunchEventArgs e) => g_anotherLaunchArrived?.Invoke(null, e);
    }
}
