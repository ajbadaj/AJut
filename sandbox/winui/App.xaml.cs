namespace AJutShowRoomWinUI
{
    using AJut;
    using AJut.TypeManagement;
    using AJut.UX;
    using AJut.UX.Theming;
    using Microsoft.UI.Xaml;
    using System;
    using System.Collections.ObjectModel;
    using System.Diagnostics;

    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        private readonly WindowManager m_windowManager = new WindowManager();

        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App ()
        {
            this.UnhandledException += (sender, e) =>
            {
                e.Handled = true;   // prevents the crash
                Debug.WriteLine(e.Exception.ToString());
            };

            // Goes in before AJut's setup runs, the way a host app with its own crash reporter would - see the Crash Filter tab
            StandInHostCrashFilter.Install();

            Instance = this;
            this.InitializeComponent();

            // Lives as long as the app, so it's never unsubscribed
            AJutSingleInstanceApp.AnotherLaunchArrived += this.OnAnotherLaunchArrived;

            var assembly = typeof(Logger).Assembly;
            var versionInfo = FileVersionInfo.GetVersionInfo(assembly.Location);
            this.AJut_Core_Version = versionInfo.FileVersion?.ToString() ?? "unknown version";

            assembly = typeof(ApplicationUtilities).Assembly;
            versionInfo = FileVersionInfo.GetVersionInfo(assembly.Location);
            this.AJut_UX_WinUI_Version = versionInfo.FileVersion?.ToString() ?? "unknown version";
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched (LaunchActivatedEventArgs args)
        {
            ApplicationUtilities.RunOnetimeSetup(this, 
                new ApplicationSetupConfig("WinUI_ShowRoom")
                {
                    SharedProjectName = "AJut.ShowRoom",
                    OnExceptionReceived = LogException,
                }
            );
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.LogInfo("Starting up AJut Show Room for WinUI");
            Logger.LogInfo($"Using AJut.Core version #{this.AJut_Core_Version}");
            Logger.LogInfo($"Using AJut.UX.WinUI version #{this.AJut_UX_WinUI_Version}");

#if false // Example of verbostiy, very useful in debug scenarios!
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.None;
            Logger.VerbosityManager.Scenarios.Add(new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Normal,
                EnterCriteria = new LogTextMatchCriteria
                {
                    SearchText = "[DOCK-SIZE]",
                },
                // Don't log anything until we see our text, then let that line plus the 9 after it through
                ExitCriteria = new LogCountCriteria
                {
                    CountThreshold = 10,
                }
            });
#endif

            TypeIdRegistrar.RegisterAllTypeIds(this.GetType().Assembly);

            m_window = new MainWindow(m_windowManager, this.ThemeManager);
            m_window.Activate();
            this.ThemeManager.Setup(this, m_windowManager);
        }

        private void OnAnotherLaunchArrived (object? sender, AnotherLaunchWithActivationEventArgs e)
        {
            string activation = e.Activation == null ? "" : $"   activation: {e.Activation.Kind}";
            OtherLaunches.Insert(0, $"{DateTime.Now:T}   {e.Arguments.Count} argument(s): [{String.Join("] [", e.Arguments)}]   from {e.WorkingFolder}{activation}");
            if (m_window != null)
            {
                m_window.Show();
                Win32Foreground.SetForegroundWindow(m_window.GetHWND());
            }
        }

        private bool LogException (UnhandledExceptionReport report)
        {
            return true;
        }

        private MainWindow? m_window;

        /// <summary>The showroom window, for pages that need the Window itself or its chrome.</summary>
        public MainWindow MainWindow => m_window!;

        public string AJut_Core_Version { get; }
        public string AJut_UX_WinUI_Version { get; }
        public static App? Instance { get; private set; }

        /// <summary>What other copies of the showroom were started with, newest first, for the Single Instance page</summary>
        public static ObservableCollection<string> OtherLaunches { get; } = new ObservableCollection<string>();

        public AppThemeManager ThemeManager { get; } = new AppThemeManager();

        /// <summary>The navigation footer's "follow Windows touch" switch</summary>
        public TouchVariantFollower TouchVariant => m_touchVariant ??= new TouchVariantFollower(this.ThemeManager);
        private TouchVariantFollower? m_touchVariant;
        public WindowManager Windows => m_windowManager;
    }
}
