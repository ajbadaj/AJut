namespace AJutShowRoomWinUI.UI.ContentFlows
{
    using System;
    using System.ComponentModel;
    using AJut.UX.Docking;
    using AJutShowRoomWinUI.UI.Samples;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// The docking framework demo: a DockingManager rooted to the main window, with registered panel types, a
    /// toolbar, a managed View menu, and layout save and load.
    /// </summary>
    public sealed partial class DockingFrameworkPage : Page, INotifyPropertyChanged
    {
        private DockingManager m_dockingManager;
        private bool m_dockZoneInitialized = false;
        private bool m_showTearoffWindowsInTaskbar = true;
        private eTearoffWindowTitleStyle m_tearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary;
        private string m_tearoffWindowIconPath;
        private int m_tearoffWindowTitleSummaryLimit = DockTearoffWindowTitle.kDefaultSummaryLimit;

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
            m_dockingManager.FixedTearoffWindowTitle = "Show Room";
            m_dockingManager.ShowTearoffWindowsInTaskbar = this.ShowTearoffWindowsInTaskbar;
            m_dockingManager.TearoffWindowTitleStyle = this.TearoffWindowTitleStyle;
            m_dockingManager.TearoffWindowIconPath = this.TearoffWindowIconPath;
            m_dockingManager.TearoffWindowTitleSummaryLimit = m_tearoffWindowTitleSummaryLimit;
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
            m_dockingManager.ManageMenu(this.ViewMenu);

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
                this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowTearoffWindowsInTaskbar)));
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
                this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TearoffWindowTitleStyle)));
                if (m_dockingManager != null)
                {
                    m_dockingManager.TearoffWindowTitleStyle = value;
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
                this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TearoffWindowIconPath)));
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
                this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TearoffWindowTitleSummaryLimit)));
                if (m_dockingManager != null)
                {
                    m_dockingManager.TearoffWindowTitleSummaryLimit = limit;
                }
            }
        }

        /// <summary>The type the summary limit's NumericEditor keeps its value in</summary>
        public Type IntegerType { get; } = typeof(int);

        /// <summary>The dock zone markup and the manager setup behind it, shown beside the demo.</summary>
        public string DemoCode { get; } = @"<ajut:DockPanelAddRemoveToolbar x:Name=""DockToolbar""/>
<ajut:DockZone x:Name=""TestDockZone""/>

// Code-behind, in Loaded; Dispose the manager in Unloaded
m_dockingManager = new DockingManager(hostWindow, ""ShowRoomDock"");
m_dockingManager.ShowTearoffWindowsInTaskbar = true; // each tear-off gets a taskbar entry (the default)
m_dockingManager.TearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary; // its panels' titles, up to 2, then ""Panel A +2"" (the default)
m_dockingManager.TearoffWindowTitleSummaryLimit = 2; // the most titles Summary lists by name (the default)
m_dockingManager.TearoffWindowIconPath = @""Assets\app.ico""; // empty, or one that doesn't load, takes the main window's icon
m_dockingManager.RegisterMainWindowRootDockZones(this.TestDockZone);
m_dockingManager.RegisterDisplayFactory<ShowRoomPanel>();
m_dockingManager.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(new DockPanelRegistrationRules {
    SingleInstanceOnly = true,
    GuaranteedOnStart = true,
});
this.DockToolbar.DockingManager = m_dockingManager;
m_dockingManager.ManageMenu(this.ViewMenu);

var zone = m_dockingManager.FindFirstAvailableDockZone();
var panel = m_dockingManager.DockNewPanel<ShowRoomPanel>(zone);
panel.DockingAdapter.TitleContent = ""Panel A"";";

        // ===========[ Button handlers ]=================================================

        private void DockZone_OnSaveLayoutClicked(object sender, RoutedEventArgs e)
        {
            m_dockingManager?.SaveDockLayoutToPersistentStorage();
        }

        private void DockZone_OnLoadLayoutClicked(object sender, RoutedEventArgs e)
        {
            m_dockingManager?.ReloadDockLayoutFromPersistentStorage();
        }

        private void DockZone_OnSetAllValuesTestClicked(object sender, RoutedEventArgs e)
        {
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
    }
}
