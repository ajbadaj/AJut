namespace TheAJutShowRoom.UI.Controls
{
    using System.Windows;
    using System.Windows.Controls;
    using DPUtils = AJut.UX.DPUtils<BrushButtonExample>;

    public partial class BrushButtonExample : UserControl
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
