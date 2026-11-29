namespace AJutShowRoomWinUI.UI.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using DPUtils = AJut.UX.DPUtils<AJutButtonPage>;

    /// <summary>
    /// The AJutButton page: the AJut button family (AJutButton, AJutToggleButton, AJutRepeatButton, the WinUI3 only
    /// shapes and PopupMenuButton) with their slots, IsGhost, IsSymbolColored, CustomShape and PropagatedAccentColor, and
    /// last the obsolete buttons kept for existing markup. The color math and AutoBrushBorder are on the Auto Brush page.
    /// </summary>
    public sealed partial class AJutButtonPage : Page
    {
        public AJutButtonPage ()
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
