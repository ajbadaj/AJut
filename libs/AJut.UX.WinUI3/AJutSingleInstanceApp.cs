namespace AJut.UX
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.UI.Dispatching;
    using Microsoft.Windows.AppLifecycle;

    /// <summary>
    /// What a second copy of the app was started with, and Windows App SDK's own object for it when it was more than a plain launch
    /// </summary>
    public class AnotherLaunchWithActivationEventArgs : AnotherLaunchEventArgs
    {
        public AnotherLaunchWithActivationEventArgs (AnotherLaunchEventArgs launch, AppActivationArguments activation)
            : base(launch.Arguments, launch.WorkingFolder)
        {
            this.Activation = activation;
        }

        /// <summary>
        /// What Windows App SDK says about a copy that was opened by a file, a link, a notification, or anything else it has a
        /// kind for. Null for a plain launch, and when it could not be passed on, such as between two installs of the app.
        /// Read what is needed from it before the event handler returns: it can belong to the other copy, which ends after that.
        /// </summary>
        public AppActivationArguments Activation { get; }
    }

    /// <summary>
    /// An optional way to keep an app to one running copy. A second launch gives the running copy its arguments and working
    /// folder, and ends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nothing in AJut calls this for an app, and an app that never calls <see cref="TryClaim"/> starts as many copies as it is
    /// asked to. To use it, define DISABLE_XAML_GENERATED_MAIN in the project, write the Main that the XAML compiler would
    /// have, and have it call <see cref="TryClaim"/> first and return when that says false. The launches of copies that end
    /// arrive in the running one as <see cref="AnotherLaunchArrived"/>, where the app decides what to do with them. The second
    /// copy has passed on its right to come to the front, so bringing a window forward from that event works.
    /// </para>
    /// <para>
    /// The other way is Windows App SDK's own AppInstance, with FindOrRegisterForKey and RedirectActivationToAsync. It is the
    /// one to pick for more than one kind of copy, such as one per open file. What the running copy gets from each:
    /// </para>
    /// <list type="table">
    /// <listheader><term>What</term><description>AJutSingleInstanceApp, then AppInstance</description></listheader>
    /// <item><term>Working folder</term><description>Given. AppInstance doesn't send it.</description></item>
    /// <item><term>Arguments</term><description>A list, as Main gets them. AppInstance sends one string, which starts with the program's path when unpackaged.</description></item>
    /// <item><term>Files, links, and notifications</term><description>In <see cref="AnotherLaunchWithActivationEventArgs.Activation"/>. The same object from AppInstance.</description></item>
    /// <item><term>Time limit</term><description><see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>. With AppInstance the second copy waits until it is answered.</description></item>
    /// <item><term>A hung app</term><description>Counts as not answering. AppInstance raises its event on a background thread, so a hung window still answers.</description></item>
    /// <item><term>The same app in two folders</term><description>One app if the key is the same. Always two apps to AppInstance.</description></item>
    /// </list>
    /// <para>
    /// An app can use both, since this registers no AppInstance key and leaves the app's own alone. Two things to know: a file,
    /// link, or notification launch that comes through here also raises the app's own AppInstance.Activated, if it listens to
    /// that, and what the app redirects itself never raises <see cref="AnotherLaunchArrived"/>. Redirect before calling
    /// <see cref="TryClaim"/>, which would otherwise end the copy first.
    /// </para>
    /// </remarks>
    public static class AJutSingleInstanceApp
    {
        private static readonly object g_lock = new object();
        private static AJutSingleInstanceAppCore g_core;
        private static DispatcherQueue g_dispatcher;
        private static EventHandler<AnotherLaunchWithActivationEventArgs> g_anotherLaunchArrived;

        // ===========[ Events ]===================================

        /// <summary>
        /// Another copy of the app was started, and has ended or is about to. Raised on the UI thread, with a null sender.
        /// </summary>
        /// <remarks>
        /// Subscribe on the UI thread, from the App's constructor or OnLaunched: in Main there is no UI thread to raise it on
        /// yet, and subscribing throws. Launches that come in before then are held, each for as long as its own copy waits
        /// (<see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>), so subscribe early. This is a static event: unsubscribe
        /// anything that does not live as long as the app.
        /// </remarks>
        public static event EventHandler<AnotherLaunchWithActivationEventArgs> AnotherLaunchArrived
        {
            add
            {
                lock (g_lock)
                {
                    g_dispatcher ??= DispatcherQueue.GetForCurrentThread()
                        ?? throw new InvalidOperationException($"Subscribe to {nameof(AJutSingleInstanceApp)}.{nameof(AnotherLaunchArrived)} on the UI thread, from the App's constructor or later. This thread has no DispatcherQueue.");

                    g_anotherLaunchArrived += value;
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
                FindAttachment = FindActivation,
                ReceiveAttachment = ReceiveActivationAsync,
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

        // ------ How an Activation gets across
        //
        // AppActivationArguments can't be made or written down by an app. The only thing that gets one into another process is
        //  AppInstance.RedirectActivationToAsync, which copies a few kinds and passes the rest as a COM object that goes on
        //  living in the process that sent it. So the pipe says one is coming, the running copy starts listening for it, and only
        //  then is it redirected. The redirect is over once the running copy's Activated handlers have returned, so by the time
        //  the second copy says it has been sent, it has been received.
        //  https://github.com/microsoft/WindowsAppSDK/blob/main/dev/AppLifecycle/AppInstance.cpp (QueueRequest)
        //
        // A plain launch has nothing in it the pipe doesn't carry, so nothing is redirected for one.

        /// <summary>In a second copy: what redirects this launch's activation, or null when it's a plain launch</summary>
        private static Func<int, Task> FindActivation ()
        {
            AppActivationArguments activation;
            try
            {
                activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            }
            catch (Exception exc)
            {
                Logger.LogError("[SINGLE-INSTANCE] Windows App SDK could not say how this copy was started, so the running one is only told the arguments and folder", exc);
                return null;
            }

            if ((activation == null) || (activation.Kind == ExtendedActivationKind.Launch))
            {
                return null;
            }

            return RedirectAsync;

            async Task RedirectAsync (int processId)
            {
                // AppInstance only sees copies started from the same exe, so a copy from another folder isn't found
                AppInstance running = AppInstance.GetInstances().FirstOrDefault(instance => instance.ProcessId == processId);
                if (running == null)
                {
                    Logger.LogInfo($"[SINGLE-INSTANCE] [WARNING] The running copy was started from another folder, so it is told the arguments and folder of this launch but not its {activation.Kind} activation");
                    return;
                }

                await running.RedirectActivationToAsync(activation);
            }
        }

        /// <summary>In the running copy: has the activation sent, and puts it with the launch it belongs to</summary>
        private static async Task<AnotherLaunchEventArgs> ReceiveActivationAsync (AnotherLaunchEventArgs launch, Func<Task> letItBeSent)
        {
            AppActivationArguments received = null;
            AppInstance thisCopy = AppInstance.GetCurrent();
            thisCopy.Activated += OnActivated;
            try
            {
                await letItBeSent().ConfigureAwait(false);
            }
            finally
            {
                thisCopy.Activated -= OnActivated;
            }

            return new AnotherLaunchWithActivationEventArgs(launch, received);

            void OnActivated (object sender, AppActivationArguments activation) => received = activation;
        }

        private static void StartDeliveringIfReady ()
        {
            if ((g_core != null) && (g_dispatcher != null))
            {
                g_core.StartDelivering(RunOnUIThread);
            }
        }

        private static void RunOnUIThread (Action action) => g_dispatcher.TryEnqueue(() => action());

        private static void OnAnotherLaunchArrived (object sender, AnotherLaunchEventArgs e)
            => g_anotherLaunchArrived?.Invoke(null, (e as AnotherLaunchWithActivationEventArgs) ?? new AnotherLaunchWithActivationEventArgs(e, activation: null));
    }
}
