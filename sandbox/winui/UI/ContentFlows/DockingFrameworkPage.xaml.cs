namespace AJutShowRoomWinUI.UI.ContentFlows
{
    using System;
    using System.ComponentModel;
    using AJut.UX.Docking;
    using AJutShowRoomWinUI.UI.Diagnostics;
    using AJutShowRoomWinUI.UI.Samples;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// The docking framework demo: a DockingManager rooted to the main window, with registered panel types, a toolbar, a
    /// managed Panels menu, layout save and reload, the tear-off options, and leak probes for the managers.
    /// </summary>
    public sealed partial class DockingFrameworkPage : Page, INotifyPropertyChanged
    {
        private const string kLeakProbeNotRun = "(not run yet)";

        private DockingManager m_dockingManager;
        private bool m_dockZoneInitialized = false;
        private bool m_showTearoffWindowsInTaskbar = true;
        private eTearoffWindowTitleStyle m_tearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary;
        private string m_fixedTearoffWindowTitle = "Show Room";
        private string m_tearoffWindowIconPath;
        private int m_tearoffWindowTitleSummaryLimit = DockTearoffWindowTitle.kDefaultSummaryLimit;
        private bool m_showTearoffWindowIconInTitleBar = true;
        private string m_leakProbeDockingManagerStatus = kLeakProbeNotRun;
        private string m_leakProbeWindowManagerStatus = kLeakProbeNotRun;
        private string m_leakProbeCycleStatus = kLeakProbeNotRun;

        // ===========[ Setup/Construction/Teardown ]=====================================

        public DockingFrameworkPage ()
        {
            this.InitializeComponent();
        }

        private void Page_OnLoaded (object sender, RoutedEventArgs e)
        {
            if (m_dockZoneInitialized)
            {
                return;
            }

            m_dockZoneInitialized = true;

            m_dockingManager = new DockingManager(App.Instance.MainWindow, "ShowRoomDock");
            m_dockingManager.FixedTearoffWindowTitle = m_fixedTearoffWindowTitle;
            m_dockingManager.ShowTearoffWindowsInTaskbar = m_showTearoffWindowsInTaskbar;
            m_dockingManager.TearoffWindowTitleStyle = m_tearoffWindowTitleStyle;
            m_dockingManager.TearoffWindowIconPath = m_tearoffWindowIconPath;
            m_dockingManager.TearoffWindowTitleSummaryLimit = m_tearoffWindowTitleSummaryLimit;
            m_dockingManager.ShowTearoffWindowIconInTitleBar = m_showTearoffWindowIconInTitleBar;
            m_dockingManager.RegisterMainWindowRootDockZones(this.TestDockZone);
            m_dockingManager.RegisterDisplayFactory<ShowRoomPanel>();
            m_dockingManager.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(new DockPanelRegistrationRules {
                SingleInstanceOnly = true,
                GuaranteedOnStart = true,
                SpawnWidth = 200,
                SpawnHeight = 500,
            });
            m_dockingManager.RegisterDisplayFactory<HiddenInfraShowRoomPanel>(new DockPanelRegistrationRules {
                SingleInstanceOnly = true,
                IsHiddenFromToolbar = true,
                IsHiddenFromMenu = true,
            });

            m_dockingManager.UISyncVM.RegisterPanelDisplayOverride<SingleInstanceShowRoomPanel>("Single Inst", "Assets/PenguinExample.png");
            this.DockToolbar.DockingManager = m_dockingManager;
            m_dockingManager.ManageMenu(this.PanelsMenu);

            var zone = m_dockingManager.FindFirstAvailableDockZone();
            if (zone != null)
            {
                var panelA = m_dockingManager.DockNewPanel<ShowRoomPanel>(zone);
                panelA.Label = "Panel A";
                panelA.DockingAdapter.TitleContent = "Panel A";

                var panelB = m_dockingManager.DockNewPanel<ShowRoomPanel>(zone);
                panelB.Label = "Panel B";
                panelB.DockingAdapter.TitleContent = "Panel B";

                // Hidden infra panel - always present in layout, never in menu/toolbar
                m_dockingManager.DockNewPanel<HiddenInfraShowRoomPanel>(zone);
            }
        }

        // The page is dropped when navigated away from and rebuilt on return, so the manager goes with it:
        // Dispose tears down the zone tree and unhooks the root window, and clearing the flag lets the
        // next Loaded build a fresh one.
        private void Page_OnUnloaded (object sender, RoutedEventArgs e)
        {
            if (!m_dockZoneInitialized)
            {
                return;
            }

            m_dockZoneInitialized = false;
            this.DockToolbar.DockingManager = null;
            m_dockingManager?.Dispose();
            m_dockingManager = null;
        }

        // ===========[ Events ]==========================================================

        public event PropertyChangedEventHandler PropertyChanged;

        private void SaveLayout_OnClick (object sender, RoutedEventArgs e)
        {
            m_dockingManager?.SaveDockLayoutToPersistentStorage();
        }

        private void ReloadLayout_OnClick (object sender, RoutedEventArgs e)
        {
            m_dockingManager?.ReloadDockLayoutFromPersistentStorage();
        }

        private void SetAllValues_OnClick (object sender, RoutedEventArgs e)
        {
            if (m_dockingManager == null)
            {
                return;
            }

            Random rng = new Random(DateTime.Now.Second);
            double newValue = rng.NextDouble();
            foreach (var display in m_dockingManager.EnumerateDisplays())
            {
                if (display is ShowRoomPanel panel)
                {
                    panel.Value = newValue;
                }
            }
        }

        private void LeakProbe_OnDockingManagerClicked (object sender, RoutedEventArgs e)
        {
            this.LeakProbeDockingManagerStatus = LeakProbeHelpers.ProbeDockingManagerCollects(App.Instance.MainWindow)
                ? "PASS - DockingManager was collected after Dispose"
                : "FAIL - DockingManager survived Dispose + GC (something is still pinning it)";
        }

        private void LeakProbe_OnWindowManagerClicked (object sender, RoutedEventArgs e)
        {
            this.LeakProbeWindowManagerStatus = LeakProbeHelpers.ProbeWindowManagerCollects(App.Instance.MainWindow)
                ? "PASS - WindowManager was collected after Dispose"
                : "FAIL - WindowManager survived Dispose + GC (something is still pinning it)";
        }

        private void LeakProbe_OnCycleClicked (object sender, RoutedEventArgs e)
        {
            const int kCycles = 5;
            int passes = LeakProbeHelpers.ProbeDockingManagerCyclesCollected(App.Instance.MainWindow, kCycles);
            this.LeakProbeCycleStatus = passes == kCycles
                ? "PASS - all 5 cycles collected cleanly"
                : $"FAIL - only {passes}/{kCycles} cycles collected";
        }

        // ===========[ Properties ]======================================================

        /// <summary>
        /// The manager's ShowTearoffWindowsInTaskbar, kept here since the manager is rebuilt each time the page loads
        /// </summary>
        public bool ShowTearoffWindowsInTaskbar
        {
            get => m_showTearoffWindowsInTaskbar;
            set
            {
                if (m_showTearoffWindowsInTaskbar == value)
                {
                    return;
                }

                m_showTearoffWindowsInTaskbar = value;
                this.RaisePropertyChanged(nameof(ShowTearoffWindowsInTaskbar));
                if (m_dockingManager != null)
                {
                    m_dockingManager.ShowTearoffWindowsInTaskbar = value;
                }
            }
        }

        /// <summary>
        /// The manager's TearoffWindowTitleStyle, kept here since the manager is rebuilt each time the page loads. A plain
        /// property with an equality check rather than a dependency property: WinUI treats every set of an enum-typed
        /// dependency property as a change, so a two-way binding to EnumComboBox.SelectedItem would loop.
        /// </summary>
        public eTearoffWindowTitleStyle TearoffWindowTitleStyle
        {
            get => m_tearoffWindowTitleStyle;
            set
            {
                if (m_tearoffWindowTitleStyle == value)
                {
                    return;
                }

                m_tearoffWindowTitleStyle = value;
                this.RaisePropertyChanged(nameof(TearoffWindowTitleStyle));
                this.RaisePropertyChanged(nameof(IsFixedTitleStyle));
                if (m_dockingManager != null)
                {
                    m_dockingManager.TearoffWindowTitleStyle = value;
                }
            }
        }

        /// <summary>Whether the title style is Fixed, the one style the fixed title is used by, so its editor shows only then</summary>
        public bool IsFixedTitleStyle => m_tearoffWindowTitleStyle == eTearoffWindowTitleStyle.Fixed;

        /// <summary>
        /// The manager's FixedTearoffWindowTitle, kept here since the manager is rebuilt each time the page loads. Set as it
        /// is typed, so open tear-offs retitle with each keystroke.
        /// </summary>
        public string FixedTearoffWindowTitle
        {
            get => m_fixedTearoffWindowTitle;
            set
            {
                if (m_fixedTearoffWindowTitle == value)
                {
                    return;
                }

                m_fixedTearoffWindowTitle = value;
                this.RaisePropertyChanged(nameof(FixedTearoffWindowTitle));
                if (m_dockingManager != null)
                {
                    m_dockingManager.FixedTearoffWindowTitle = value;
                }
            }
        }

        /// <summary>
        /// The manager's TearoffWindowIconPath, kept here since the manager is rebuilt each time the page loads
        /// </summary>
        public string TearoffWindowIconPath
        {
            get => m_tearoffWindowIconPath;
            set
            {
                if (m_tearoffWindowIconPath == value)
                {
                    return;
                }

                m_tearoffWindowIconPath = value;
                this.RaisePropertyChanged(nameof(TearoffWindowIconPath));
                if (m_dockingManager != null)
                {
                    m_dockingManager.TearoffWindowIconPath = value;
                }
            }
        }

        /// <summary>
        /// The manager's TearoffWindowTitleSummaryLimit, kept here since the manager is rebuilt each time the page loads. An
        /// object, since that is what NumericEditor.Value is, so the two-way binding needs no cast; EnforceNumericType keeps
        /// it an int.
        /// </summary>
        public object TearoffWindowTitleSummaryLimit
        {
            get => m_tearoffWindowTitleSummaryLimit;
            set
            {
                if (value is not int limit || (limit == m_tearoffWindowTitleSummaryLimit))
                {
                    return;
                }

                m_tearoffWindowTitleSummaryLimit = limit;
                this.RaisePropertyChanged(nameof(TearoffWindowTitleSummaryLimit));
                if (m_dockingManager != null)
                {
                    m_dockingManager.TearoffWindowTitleSummaryLimit = limit;
                }
            }
        }

        /// <summary>
        /// The manager's ShowTearoffWindowIconInTitleBar, kept here since the manager is rebuilt each time the page loads
        /// </summary>
        public bool ShowTearoffWindowIconInTitleBar
        {
            get => m_showTearoffWindowIconInTitleBar;
            set
            {
                if (m_showTearoffWindowIconInTitleBar == value)
                {
                    return;
                }

                m_showTearoffWindowIconInTitleBar = value;
                this.RaisePropertyChanged(nameof(ShowTearoffWindowIconInTitleBar));
                if (m_dockingManager != null)
                {
                    m_dockingManager.ShowTearoffWindowIconInTitleBar = value;
                }
            }
        }

        /// <summary>The type the summary limit's NumericEditor keeps its value in</summary>
        public Type IntegerType { get; } = typeof(int);

        /// <summary>The result of the last DockingManager leak probe</summary>
        public string LeakProbeDockingManagerStatus
        {
            get => m_leakProbeDockingManagerStatus;
            private set
            {
                m_leakProbeDockingManagerStatus = value;
                this.RaisePropertyChanged(nameof(LeakProbeDockingManagerStatus));
            }
        }

        /// <summary>The result of the last WindowManager leak probe</summary>
        public string LeakProbeWindowManagerStatus
        {
            get => m_leakProbeWindowManagerStatus;
            private set
            {
                m_leakProbeWindowManagerStatus = value;
                this.RaisePropertyChanged(nameof(LeakProbeWindowManagerStatus));
            }
        }

        /// <summary>The result of the last run of five DockingManager leak probes</summary>
        public string LeakProbeCycleStatus
        {
            get => m_leakProbeCycleStatus;
            private set
            {
                m_leakProbeCycleStatus = value;
                this.RaisePropertyChanged(nameof(LeakProbeCycleStatus));
            }
        }

        /// <summary>The page's docking markup and the manager setup behind it, shown on the Code tab</summary>
        public string DemoCode { get; } = @"<MenuBar>
    <MenuBarItem x:Name=""PanelsMenu"" Title=""Panels""/>
</MenuBar>
<ajut:DockPanelAddRemoveToolbar x:Name=""DockToolbar""/>
<ajut:DockZone x:Name=""TestDockZone""/>

// Code-behind, in Loaded; Dispose the manager in Unloaded
m_dockingManager = new DockingManager(hostWindow, ""ShowRoomDock"");
m_dockingManager.TearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary; // its panels' titles, up to the limit, then ""Panel A +2"" (the default)
m_dockingManager.TearoffWindowTitleSummaryLimit = 2; // the most titles Summary lists by name (the default)
m_dockingManager.FixedTearoffWindowTitle = ""Show Room""; // the title under Fixed; empty takes the main window's
m_dockingManager.ShowTearoffWindowsInTaskbar = true; // each tear-off gets a taskbar entry (the default)
m_dockingManager.TearoffWindowIconPath = @""Assets\app.ico""; // empty, or one that doesn't load, takes the main window's icon
m_dockingManager.ShowTearoffWindowIconInTitleBar = true; // each tear-off draws its icon in its title bar (the default)
m_dockingManager.RegisterMainWindowRootDockZones(this.TestDockZone);
m_dockingManager.RegisterDisplayFactory<ShowRoomPanel>();
m_dockingManager.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(new DockPanelRegistrationRules {
    SingleInstanceOnly = true,
    GuaranteedOnStart = true,
});
this.DockToolbar.DockingManager = m_dockingManager;
m_dockingManager.ManageMenu(this.PanelsMenu);

var zone = m_dockingManager.FindFirstAvailableDockZone();
var panel = m_dockingManager.DockNewPanel<ShowRoomPanel>(zone);
panel.DockingAdapter.TitleContent = ""Panel A"";

// File > Save Layout, and File > Reload Layout
m_dockingManager.SaveDockLayoutToPersistentStorage();
m_dockingManager.ReloadDockLayoutFromPersistentStorage();";

        // ===========[ Helper Methods ]==================================================

        private void RaisePropertyChanged (string propertyName)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
