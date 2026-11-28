namespace AJutShowRoomWinUI
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using DPUtils = AJut.UX.DPUtils<BrushButtonExample>;

    /// <summary>
    /// The Buttons page's demos: the AJut button family (AJutButton, AJutToggleButton, AJutRepeatButton and the WinUI3 only
    /// shapes) with their slots, IsGhost, IsSymbolColored and CustomShape. Coloring from one accent is on the Auto Brush page.
    /// </summary>
    public sealed partial class BrushButtonExample : UserControl
    {
        public BrushButtonExample ()
        {
            this.InitializeComponent();
        }

        public static readonly DependencyProperty RepeatClickCountProperty = DPUtils.Register(_ => _.RepeatClickCount);
        /// <summary>How many times the repeat buttons have clicked, so holding one shows the repeats</summary>
        public int RepeatClickCount
        {
            get => (int)this.GetValue(RepeatClickCountProperty);
            set => this.SetValue(RepeatClickCountProperty, value);
        }

        private void OnRepeatButtonClick (object sender, RoutedEventArgs e)
        {
            ++this.RepeatClickCount;
        }
    }
}
