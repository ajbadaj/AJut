namespace TheAJutShowRoom
{
    using System;
    using System.Collections.ObjectModel;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Windows;
    using System.Windows.Controls.Primitives;
    using AJut;
    using AJut.Text.AJson;
    using AJut.TypeManagement;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Theming;

    public partial class App : Application, INotifyPropertyChanged
    {
        private const int kThemeMeatIndex = 1; // 0 is the theme colors, controlled by the ThemeTracker - 1 is the control styles or the backup
        private const string kConfigFileName = ".ajut-showroom-config";
        public static Random kRNG = new Random(DateTime.Now.Millisecond);
        private static bool g_restrictThemeChangeNotification = true;
        private ResourceDictionary m_controlThemes;
        private ResourceDictionary m_themesAreOff;
        private bool m_useThemes = true;
        private bool m_showMinimizeToTrayButton;

        // ==================[ Construction ]========================
        static App ()
        {
            var assembly = typeof(Logger).Assembly;
            var versionInfo = FileVersionInfo.GetVersionInfo(assembly.Location);
            AJut_Core_Version = versionInfo.FileVersion?.ToString() ?? "unknown version";
            Logger.LogInfo($"Using AJut.Core version #{AJut_Core_Version}");

            assembly = typeof(ApplicationUtilities).Assembly;
            versionInfo = FileVersionInfo.GetVersionInfo(assembly.Location);
            AJut_Ux_Wpf_Version = versionInfo.FileVersion?.ToString() ?? "unknown version";
            Logger.LogInfo($"Using AJut.UX.Wpf version #{AJut_Ux_Wpf_Version}");

            App.Pages = new StackNavFlowController();
        }
        public App ()
        {
            // Go through all types and find type id registrations, this will allow automatic discovery and propogation of type matching
            TypeIdRegistrar.RegisterAllTypeIds(typeof(App).Assembly);

            // Run a one time setup which will establish an appdata location, project name, logging, seed obfuscation, and optionally apply root exception handling
            ApplicationUtilities.RunOnetimeSetup(new ApplicationSetupConfig("WPF_ShowRoom")
            {
                SharedProjectName = "AJut.ShowRoom",
                OnExceptionReceived = UnhandledExceptionProcessor,

                // Both showrooms share the one root, so they seed from the shared name and can read each other's obfuscated data
                CryptoSeedSource = eCryptoSeedSource.SharedProjectNameFirst,
            });

            // Add an entry to the log so we know we got this far!
            Logger.LogInfo("Starting up AJut Show Room");

            // Lives as long as the app, so it's never unsubscribed
            AJutSingleInstanceApp.AnotherLaunchArrived += this.OnAnotherLaunchArrived;
        }

        protected override void OnStartup (StartupEventArgs e)
        {
            ThemeTracker = new AppThemeManager();
            TouchVariant = new TouchVariantFollower(ThemeTracker);

            AJutShowroomAppConfig config = GetConfig();
            ThemeTracker.ThemeConfiguration = config.Theme;
            m_useThemes = config.UseThemes;

            // We want startup to be all the way correct, as swapping things with staticresource dependency after the fact does not work very well.
            //  Thus instead of starting off with control themes in the App.xaml.cs like we normally we would, we're going to insert the correct
            //  theme thing pre-startup instead.
            m_controlThemes = (ResourceDictionary)Application.LoadComponent(new Uri($"Themes/ThemedControlStyles.xaml", UriKind.Relative));
            m_themesAreOff = (ResourceDictionary)Application.LoadComponent(new Uri($"Themes/ThemesAreOffBackup.xaml", UriKind.Relative));
            this.Resources.MergedDictionaries.Insert(kThemeMeatIndex, config.UseThemes ? m_controlThemes : m_themesAreOff);

            base.OnStartup(e);
            ThemeTracker.PropertyChanged += _OnThemeTrackerChanged;

            g_restrictThemeChangeNotification = false;

            App.Pages.GenerateAndPushDisplay<UI.Pages.LandingPage>();

            void _OnThemeTrackerChanged (object? sender, PropertyChangedEventArgs e)
            {
                SaveConfig();
            }
        }

        // ==================[ Events ]========================
        public event PropertyChangedEventHandler? PropertyChanged;

        // ==================[ Properties ]========================
        public static string AJut_Core_Version { get; }
        public static string AJut_Ux_Wpf_Version { get; }
        public static StackNavFlowController Pages { get; }

        /// <summary>What other copies of the showroom were started with, newest first, for the Single Instance tab</summary>
        public static ObservableCollection<string> OtherLaunches { get; } = new ObservableCollection<string>();

        public static AppThemeManager? ThemeTracker { get; private set; }

        /// <summary>The drawer's "follow Windows touch" switch</summary>
        public static TouchVariantFollower? TouchVariant { get; private set; }

        public bool UseThemes
        {
            get => m_useThemes;
            set 
            {
                if (m_useThemes == value)
                {
                    return;
                }

                m_useThemes = value;
                this.ResetThemeUsage();
                App.SaveConfig();
                this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseThemes)));
            }
        }

        /// <summary>Whether the main window's button strip has its minimize to tray button, which the tray icon page turns on</summary>
        public bool ShowMinimizeToTrayButton
        {
            get => m_showMinimizeToTrayButton;
            set
            {
                if (m_showMinimizeToTrayButton != value)
                {
                    m_showMinimizeToTrayButton = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowMinimizeToTrayButton)));
                }
            }
        }

        // ==================[ Private Utilities ]========================
        private void OnAnotherLaunchArrived (object? sender, AnotherLaunchEventArgs e)
        {
            OtherLaunches.Insert(0, $"{DateTime.Now:T}   {e.Arguments.Count} argument(s): [{String.Join("] [", e.Arguments)}]   from {e.WorkingFolder}");
            if (this.MainWindow is Window window)
            {
                // It may be in the tray, where activating it alone would give the focus to a window nobody can see
                window.Show();
                if (window.WindowState == WindowState.Minimized)
                {
                    SystemCommands.RestoreWindow(window);
                }

                window.Activate();
            }
        }

        private static bool UnhandledExceptionProcessor (UnhandledExceptionReport report)
        {
            Logger.LogError(report.Exception);
            var result = MessageBox.Show($"Whoopsie daisies!!!\n\nException Detected: {report.ExceptionObject}\n\nWould you like to mark it as handled?", "Exception caught", MessageBoxButton.YesNo);
            return result == MessageBoxResult.Yes;
        }

        private async void ResetThemeUsage ()
        {
            this.Resources.MergedDictionaries.RemoveAt(1);

            if (m_useThemes)
            {
                this.Resources.MergedDictionaries.Insert(kThemeMeatIndex, m_controlThemes);
            }
            else
            {
                this.Resources.MergedDictionaries.Insert(kThemeMeatIndex, m_themesAreOff);
            }

            SaveConfig();

            if (!g_restrictThemeChangeNotification)
            {
                string msg = m_useThemes ? "on" : "off";
                await App.Pages.StackTopDisplayAdapter.ShowPopover(MessageBoxPopover.Generate($"Themes are now {msg}, this may require restart to take proper effect", "Ok"));
            }
        }


        private static void SaveConfig ()
        {
            string configFilePath = ApplicationUtilities.BuildAppDataProjectPath(kConfigFileName);

            Json json = JsonHelper.BuildJsonForObject(new AJutShowroomAppConfig
            {
                Theme = ThemeTracker?.ThemeConfiguration ?? eAppThemeConfiguration.UseSameAsOS,
                UseThemes = ((App)App.Current).UseThemes,
            });

            if (!json)
            {
                Logger.LogError($"Failed to build json for showroom config - errors were: {json.GetErrorReport()}");
                return;
            }

            File.Delete(configFilePath);
            File.WriteAllText(configFilePath, json.ToString());
        }

        private static AJutShowroomAppConfig GetConfig ()
        {
            var defaultConfig = new AJutShowroomAppConfig
            {
                Theme = ThemeTracker?.ThemeConfiguration ?? eAppThemeConfiguration.UseSameAsOS,
                UseThemes = true,
            };

            string configFilePath = ApplicationUtilities.BuildAppDataProjectPath(kConfigFileName);
            if (File.Exists(configFilePath))
            {
                Json configJson = JsonHelper.ParseFile(configFilePath);
                if (configJson)
                {
                    return _GetConfig(JsonHelper.BuildObjectForJson<AJutShowroomAppConfig>(configJson));
                }

                Logger.LogError($"Failed to build json for showroom config - errors were: {configJson.GetErrorReport()}");
            }

            return _GetConfig(null);

            AJutShowroomAppConfig _GetConfig (AJutShowroomAppConfig? _built)
            {
                if (_built == null)
                {
                    Logger.LogInfo("Due to invalid or missing config, building new default showroom config");
                    return defaultConfig;
                }

                return _built;
            }
        }

        [OptimizeAJson]
        private class AJutShowroomAppConfig
        {
            public eAppThemeConfiguration Theme { get; set; }
            public bool UseThemes { get; set; }
        }
    }
}
