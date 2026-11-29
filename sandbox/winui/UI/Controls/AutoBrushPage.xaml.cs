namespace AJutShowRoomWinUI.UI.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media;
    using Windows.UI;
    using DPUtils = AJut.UX.DPUtils<AutoBrushPage>;

    /// <summary>
    /// The Auto Brush page: what one color drives, the color math in AJut.UX behind it, AutoBrushBorder, and a live accent
    /// driving AJut buttons and an AutoBrushBorder together.
    /// </summary>
    public sealed partial class AutoBrushPage : Page
    {
        public AutoBrushPage ()
        {
            this.InitializeComponent();
            this.DemoAccentBrush = new SolidColorBrush(this.DemoAccent);
        }

        public static readonly DependencyProperty DemoAccentProperty = DPUtils.Register(_ => _.DemoAccent, Color.FromArgb(255, 139, 0, 0), (d, e) => d.DemoAccentBrush = new SolidColorBrush(e.NewValue));
        /// <summary>The live accent the ColorPicker edits</summary>
        public Color DemoAccent
        {
            get => (Color)this.GetValue(DemoAccentProperty);
            set
            {
                // The ColorPicker binds two-way to this, and WinUI3 raises a change for an equal value on both sides, so
                //  without this skip the two trade the same color until the stack runs out (debug fact
                //  winui3-two-way-x-bind-between)
                if (!Equals(this.DemoAccent, value))
                {
                    this.SetValue(DemoAccentProperty, value);
                }
            }
        }

        public static readonly DependencyProperty DemoAccentBrushProperty = DPUtils.Register(_ => _.DemoAccentBrush);
        /// <summary>A fresh brush per pick, so the live AutoBrushBorder re-derives from a Background swap</summary>
        public SolidColorBrush DemoAccentBrush
        {
            get => (SolidColorBrush)this.GetValue(DemoAccentBrushProperty);
            set => this.SetValue(DemoAccentBrushProperty, value);
        }
    }
}
