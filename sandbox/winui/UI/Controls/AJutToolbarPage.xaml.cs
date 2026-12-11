namespace AJutShowRoomWinUI.UI.Controls
{
    using System.ComponentModel;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// AJutToolbar demos: a horizontal bar whose length a slider sets, with the shrink settings live and the hidden items
    /// reported beside it, and a vertical bar.
    /// </summary>
    public sealed partial class AJutToolbarPage : Page, INotifyPropertyChanged
    {
        private eShrinkBarWhen m_shrinkWhen = eShrinkBarWhen.OnOverflow;
        private double m_fixedShrinkLength = 600.0;
        private bool m_showsOverflowButton = true;
        private string m_hiddenItemsText = "nothing";
        private string m_lastAction = "none yet";

        public AJutToolbarPage ()
        {
            this.InitializeComponent();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void HorizontalBar_OnHiddenItemsChanged (object? sender, System.EventArgs e)
        {
            if (sender is not AJutToolbar toolbar)
            {
                return;
            }

            this.HiddenItemsText = toolbar.HiddenItems.Count == 0
                ? "nothing"
                : string.Join(", ", toolbar.HiddenItems.Select(LabelOf));
        }

        private void Item_OnClick (object sender, RoutedEventArgs e) => this.LastAction = LabelOf((FrameworkElement)sender);

        private void MenuItem_OnClick (object sender, RoutedEventArgs e) => this.LastAction = $"Insert {((MenuFlyoutItem)sender).Text}";

        private void Toggle_OnCheckChanged (object sender, RoutedEventArgs e)
        {
            var toggle = (AJutToolbarToggleButton)sender;
            this.LastAction = $"{toggle.Label} {(toggle.IsChecked == true ? "on" : "off")}";
        }

        public eShrinkBarWhen ShrinkWhen
        {
            get => m_shrinkWhen;
            set => this.SetAndNotify(ref m_shrinkWhen, value, nameof(ShrinkWhen));
        }

        public double FixedShrinkLength
        {
            get => m_fixedShrinkLength;
            set => this.SetAndNotify(ref m_fixedShrinkLength, value, nameof(FixedShrinkLength));
        }

        public bool ShowsOverflowButton
        {
            get => m_showsOverflowButton;
            set => this.SetAndNotify(ref m_showsOverflowButton, value, nameof(ShowsOverflowButton));
        }

        public string HiddenItemsText
        {
            get => m_hiddenItemsText;
            private set => this.SetAndNotify(ref m_hiddenItemsText, value, nameof(HiddenItemsText));
        }

        public string LastAction
        {
            get => m_lastAction;
            private set => this.SetAndNotify(ref m_lastAction, value, nameof(LastAction));
        }

        public string DemoCode { get; } = @"<ajut:AJutToolbar ShrinkWhen=""OnOverflow"" HiddenItemsChanged=""Bar_OnHiddenItemsChanged"">
    <ajut:AJutToolbarButton Label=""New"" Priority=""2"" Click=""New_OnClick"">
        <ajut:AJutToolbarButton.Icon><SymbolIconSource Symbol=""Add""/></ajut:AJutToolbarButton.Icon>
    </ajut:AJutToolbarButton>
    <ajut:AJutToolbarButton Label=""Cut"" Command=""{x:Bind CutCommand}"">
        <ajut:AJutToolbarButton.Icon><SymbolIconSource Symbol=""Cut""/></ajut:AJutToolbarButton.Icon>
    </ajut:AJutToolbarButton>
    <ajut:AJutToolbarSeparator/>
    <ajut:AJutToolbarToggleButton Label=""Bold"" IsChecked=""{x:Bind IsBold, Mode=TwoWay}"">
        <ajut:AJutToolbarToggleButton.Icon><SymbolIconSource Symbol=""Bold""/></ajut:AJutToolbarToggleButton.Icon>
    </ajut:AJutToolbarToggleButton>
    <ajut:AJutToolbarDropDownButton Label=""Insert"">
        <ajut:AJutToolbarDropDownButton.MenuItems>
            <MenuFlyoutItem Text=""Row""/>
            <MenuFlyoutItem Text=""Column""/>
        </ajut:AJutToolbarDropDownButton.MenuItems>
    </ajut:AJutToolbarDropDownButton>
</ajut:AJutToolbar>

// Below FixedShrinkLength every item is small, however much room there is
<ajut:AJutToolbar ShrinkWhen=""BelowFixedShrinkLength"" FixedShrinkLength=""600"" .../>

// An app showing the hidden items in its own menu turns the bar's off
<ajut:AJutToolbar ShowOverflowButton=""False"" HiddenItemsChanged=""Bar_OnHiddenItemsChanged"" .../>";

        private static string LabelOf (FrameworkElement item)
        {
            return item switch
            {
                AJutToolbarButton button => button.Label,
                AJutToolbarToggleButton toggle => toggle.Label,
                AJutToolbarDropDownButton dropDown => dropDown.Label,
                _ => item.GetType().Name,
            };
        }

        private void SetAndNotify<T> (ref T field, T value, string propertyName)
        {
            if (Equals(field, value))
            {
                return;
            }

            field = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
