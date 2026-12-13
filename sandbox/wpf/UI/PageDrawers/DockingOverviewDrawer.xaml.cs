namespace TheAJutShowRoom.UI.PageDrawers
{
    using System.Windows;
    using System.Windows.Controls;
    using AJut.UX.Docking;

    public partial class DockingOverviewDrawer : UserControl
    {
        private DockingManager m_docking;
        public DockingOverviewDrawer (DockingManager dockingManager)
        {
            m_docking = dockingManager;
            this.InitializeComponent();
        }

        // AddPanel goes through the manager's add/remove sync, rather than building a panel and adding it to a zone
        // directly: the toolbar and Panels menu stay in step, and the single-instance command panel is shown, not doubled
        private void AddColorPanel_OnClick (object sender, RoutedEventArgs e)
        {
            m_docking.AddPanel(typeof(Pages.DockExampleControls.ColorController));
        }

        private void AddCommandPanel_OnClick (object sender, RoutedEventArgs e)
        {
            m_docking.AddPanel(typeof(Pages.DockExampleControls.CommandSender));
        }
    }
}
