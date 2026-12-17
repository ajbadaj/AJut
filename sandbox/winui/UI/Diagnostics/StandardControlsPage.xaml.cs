namespace AJutShowRoomWinUI.UI.Diagnostics
{
    using System;
    using AJut.UX;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// WinUI's own controls with the AJut theme applied, so a theme override that misbehaves is seen here first.
    /// </summary>
    public sealed partial class StandardControlsPage : Page
    {
        public StandardControlsPage ()
        {
            this.InitializeComponent();
        }

        // ===========[ Events ]================================================
        // Shown with ShowAsync, not the service, since that's the case the AJut theme's dialog style alone has to cover
        private async void OpenDialog_OnClick (object sender, RoutedEventArgs e)
        {
            await this.MakeStockControlsDialog("A plain ContentDialog").ShowAsync();
        }

        private async void OpenOwnStyleDialogThroughService_OnClick (object sender, RoutedEventArgs e)
        {
            ContentDialog dialog = this.MakeStockControlsDialog("Its own style, through ContentDialogService");
            dialog.Style = (Style)this.Resources["OwnDialogStyle"];
            await ContentDialogService.For(this).ShowAsync(dialog);
        }

        // ===========[ Helper Methods ]========================================
        private ContentDialog MakeStockControlsDialog (string title)
        {
            return new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = title,
                Content = new StockControlsInADialog(),
                PrimaryButtonText = "Primary",
                SecondaryButtonText = "Secondary",
                CloseButtonText = "Close",
                DefaultButton = ContentDialogButton.Primary,
            };
        }
    }
}
