namespace TheAJutShowRoom.UI.Controls
{
    using System.Windows;
    using System.Windows.Controls;

    public partial class PopupMenuButtonControlExample : UserControl
    {
        public PopupMenuButtonControlExample ()
        {
            this.InitializeComponent();
        }

        private void Item_OnClick (object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Got it!");
        }
    }
}
