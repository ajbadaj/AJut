namespace AJutShowRoomWinUI.UI.Diagnostics
{
    using AJut.UX.Theming;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// Stock buttons, a menu, a flyout and a ComboBox beside an AJutButton, as the content of a ContentDialog, with a theme
    /// picker to switch the theme while the dialog is open
    /// </summary>
    public sealed partial class StockControlsInADialog : UserControl
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        public StockControlsInADialog ()
        {
            this.InitializeComponent();
            this.Unloaded += this.OnUnloaded;
        }

        // The theme manager lives as long as the app, and the TwoWay binding to its ThemeConfiguration keeps a handler on its
        //  PropertyChanged until the bindings stop tracking, so each dialog's content would otherwise outlive the dialog
        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            this.Unloaded -= this.OnUnloaded;
            this.Bindings.StopTracking();
        }

        // ===========[ Properties ]===============================================
        public string[] Choices { get; } = new[] { "Choice Alpha", "Choice Beta", "Choice Gamma" };

        public AppThemeManager ThemeManager => App.Instance!.ThemeManager;
    }
}
