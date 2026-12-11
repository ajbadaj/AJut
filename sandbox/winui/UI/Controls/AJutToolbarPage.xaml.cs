namespace AJutShowRoomWinUI.UI.Controls
{
    using System;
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
        // The zoom the repeat buttons step, in percent: each click is one step, kept between the smallest and largest
        private const int kZoomStep = 10;
        private const int kSmallestZoom = 10;
        private const int kLargestZoom = 800;
        private const int kStartingZoom = 100;

        private eToolbarShrinkEffect m_horizontalShrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow;
        private eToolbarLabelOnlyShrinkEffect m_horizontalLabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
        private eToolbarLabelOnlyShrinkEffect m_verticalLabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
        private double m_fixedShrinkWidth = 600.0;
        private bool m_showsOverflowButton = true;
        private string m_hiddenItemsText = "nothing";
        private string m_lastAction = "none yet";
        private int m_zoomPercent = kStartingZoom;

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

        // Each repeat clicks again, so holding a zoom button keeps stepping the zoom
        private void ZoomIn_OnClick (object sender, RoutedEventArgs e) => this.ZoomPercent = Math.Min(kLargestZoom, this.ZoomPercent + kZoomStep);

        private void ZoomOut_OnClick (object sender, RoutedEventArgs e) => this.ZoomPercent = Math.Max(kSmallestZoom, this.ZoomPercent - kZoomStep);

        private void ResetZoom_OnClick (object sender, RoutedEventArgs e) => this.ZoomPercent = kStartingZoom;

        private void Toggle_OnCheckChanged (object sender, RoutedEventArgs e)
        {
            var toggle = (AJutToolbarToggleButton)sender;
            this.LastAction = $"{toggle.Label} {(toggle.IsChecked == true ? "on" : "off")}";
        }

        public eToolbarShrinkEffect HorizontalShrinkEffect
        {
            get => m_horizontalShrinkEffect;
            set => this.SetAndNotify(ref m_horizontalShrinkEffect, value, nameof(HorizontalShrinkEffect));
        }

        /// <summary>How a label-only item shrinks on the two horizontal bars, the first and the Icon kinds bar</summary>
        public eToolbarLabelOnlyShrinkEffect HorizontalLabelOnlyShrinkEffect
        {
            get => m_horizontalLabelOnlyShrinkEffect;
            set => this.SetAndNotify(ref m_horizontalLabelOnlyShrinkEffect, value, nameof(HorizontalLabelOnlyShrinkEffect));
        }

        /// <summary>How a label-only item shrinks on the vertical bar</summary>
        public eToolbarLabelOnlyShrinkEffect VerticalLabelOnlyShrinkEffect
        {
            get => m_verticalLabelOnlyShrinkEffect;
            set => this.SetAndNotify(ref m_verticalLabelOnlyShrinkEffect, value, nameof(VerticalLabelOnlyShrinkEffect));
        }

        public double FixedShrinkWidth
        {
            get => m_fixedShrinkWidth;
            set => this.SetAndNotify(ref m_fixedShrinkWidth, value, nameof(FixedShrinkWidth));
        }

        /// <summary>An icon given as a Uri, loaded as a bitmap</summary>
        public Uri PenguinIconUri { get; } = new Uri("ms-appx:///Assets/PenguinExample.png");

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

        public int ZoomPercent
        {
            get => m_zoomPercent;
            private set => this.SetAndNotify(ref m_zoomPercent, value, nameof(ZoomPercent));
        }

        public string DemoCode { get; } = @"<ajut:AJutToolbar HorizontalShrinkEffect=""RemoveLabelsOnOverflow"" HiddenItemsChanged=""Bar_OnHiddenItemsChanged"">
    <ajut:AJutToolbarButton Label=""New"" Priority=""2"" Click=""New_OnClick"">
        <ajut:AJutToolbarButton.Icon><SymbolIconSource Symbol=""Add""/></ajut:AJutToolbarButton.Icon>
    </ajut:AJutToolbarButton>
    <ajut:AJutToolbarButton Label=""Cut"" Command=""{x:Bind CutCommand}"">
        <ajut:AJutToolbarButton.Icon><SymbolIconSource Symbol=""Cut""/></ajut:AJutToolbarButton.Icon>
    </ajut:AJutToolbarButton>
    <ajut:AJutToolbarRepeatButton Label=""Zoom in"" Command=""{x:Bind ZoomInCommand}"">
        <ajut:AJutToolbarRepeatButton.Icon><SymbolIconSource Symbol=""ZoomIn""/></ajut:AJutToolbarRepeatButton.Icon>
    </ajut:AJutToolbarRepeatButton>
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

// Narrower than FixedShrinkWidth, every item loses its label, however much room there is
<ajut:AJutToolbar HorizontalShrinkEffect=""RemoveLabelsBelowFixedWidth"" FixedShrinkWidth=""600"" .../>

// An app showing the hidden items in its own menu turns the bar's off
<ajut:AJutToolbar ShowOverflowButton=""False"" HiddenItemsChanged=""Bar_OnHiddenItemsChanged"" .../>

// An item with no icon shrinks its label once small: to its initials (""RZ"", or its own), its label trimmed with an
//  ellipsis, or its label cut off. Every item is at least MinItemSize across and along.
<ajut:AJutToolbar LabelOnlyShrinkEffect=""Ellipsis"" MinItemSize=""30"" .../>
<ajut:AJutToolbarButton Label=""Reset zoom"" Initials=""RZ""/>

// An icon can be an IconSource, an ImageSource (an SvgImageSource for an SVG), a Geometry, a Uri, or text: a Segoe
//  symbol glyph or an emoji is drawn in its own font. Anything else is drawn by IconTemplate.
<ajut:AJutToolbarButton Label=""Copy"" Icon=""&#xE8C8;""/>";

        private static string LabelOf (FrameworkElement item)
        {
            return item switch
            {
                AJutToolbarButton button => button.Label,
                AJutToolbarRepeatButton repeatButton => repeatButton.Label,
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
