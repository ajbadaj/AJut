namespace TheAJutShowRoom.UI.Controls
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using AJut.UX.Controls;
    using DPUtils = AJut.UX.DPUtils<AJutToolbarExample>;

    /// <summary>
    /// AJutToolbar demos: a horizontal bar whose length a slider sets, with the shrink settings live and the hidden items
    /// reported beside it, a vertical bar, a bar of every icon kind, and a recolored bar.
    /// </summary>
    public partial class AJutToolbarExample : UserControl
    {
        private const string kNothingHidden = "nothing";

        // The zoom the repeat buttons step, in percent: each click is one step, kept between the smallest and largest
        private const int kZoomStep = 10;
        private const int kSmallestZoom = 10;
        private const int kLargestZoom = 800;
        private const int kStartingZoom = 100;

        public AJutToolbarExample ()
        {
            this.InitializeComponent();
        }

        private void HorizontalBar_OnHiddenItemsChanged (object sender, EventArgs e)
        {
            var toolbar = (AJutToolbar)sender;
            this.HiddenItemsText = toolbar.HiddenItems.Count == 0
                ? kNothingHidden
                : string.Join(", ", toolbar.HiddenItems.Select(LabelOf));
        }

        private void Item_OnClick (object sender, RoutedEventArgs e) => this.LastAction = LabelOf((FrameworkElement)sender);

        private void MenuItem_OnClick (object sender, RoutedEventArgs e) => this.LastAction = $"Insert {((MenuItem)sender).Header}";

        // Each repeat clicks again, so holding a zoom button keeps stepping the zoom
        private void ZoomIn_OnClick (object sender, RoutedEventArgs e) => this.ZoomPercent = Math.Min(kLargestZoom, this.ZoomPercent + kZoomStep);

        private void ZoomOut_OnClick (object sender, RoutedEventArgs e) => this.ZoomPercent = Math.Max(kSmallestZoom, this.ZoomPercent - kZoomStep);

        private void ResetZoom_OnClick (object sender, RoutedEventArgs e) => this.ZoomPercent = kStartingZoom;

        private void Toggle_OnCheckChanged (object sender, RoutedEventArgs e)
        {
            var toggle = (AJutToolbarToggleButton)sender;
            this.LastAction = $"{toggle.Label} {(toggle.IsChecked == true ? "on" : "off")}";
        }

        public static readonly DependencyProperty HorizontalShrinkEffectProperty = DPUtils.Register(_ => _.HorizontalShrinkEffect, eToolbarShrinkEffect.RemoveLabelsOnOverflow);
        public eToolbarShrinkEffect HorizontalShrinkEffect
        {
            get => (eToolbarShrinkEffect)this.GetValue(HorizontalShrinkEffectProperty);
            set => this.SetValue(HorizontalShrinkEffectProperty, value);
        }

        public static readonly DependencyProperty FixedShrinkWidthProperty = DPUtils.Register(_ => _.FixedShrinkWidth, 600.0);
        public double FixedShrinkWidth
        {
            get => (double)this.GetValue(FixedShrinkWidthProperty);
            set => this.SetValue(FixedShrinkWidthProperty, value);
        }

        public static readonly DependencyProperty ShowsOverflowButtonProperty = DPUtils.Register(_ => _.ShowsOverflowButton, true);
        public bool ShowsOverflowButton
        {
            get => (bool)this.GetValue(ShowsOverflowButtonProperty);
            set => this.SetValue(ShowsOverflowButtonProperty, value);
        }

        public static readonly DependencyProperty HorizontalLabelOnlyShrinkEffectProperty = DPUtils.Register(_ => _.HorizontalLabelOnlyShrinkEffect, eToolbarLabelOnlyShrinkEffect.Initials);
        /// <summary>How a label-only item shrinks on the two horizontal bars, the first and the Icon kinds bar</summary>
        public eToolbarLabelOnlyShrinkEffect HorizontalLabelOnlyShrinkEffect
        {
            get => (eToolbarLabelOnlyShrinkEffect)this.GetValue(HorizontalLabelOnlyShrinkEffectProperty);
            set => this.SetValue(HorizontalLabelOnlyShrinkEffectProperty, value);
        }

        public static readonly DependencyProperty VerticalLabelOnlyShrinkEffectProperty = DPUtils.Register(_ => _.VerticalLabelOnlyShrinkEffect, eToolbarLabelOnlyShrinkEffect.Initials);
        /// <summary>How a label-only item shrinks on the vertical bar</summary>
        public eToolbarLabelOnlyShrinkEffect VerticalLabelOnlyShrinkEffect
        {
            get => (eToolbarLabelOnlyShrinkEffect)this.GetValue(VerticalLabelOnlyShrinkEffectProperty);
            set => this.SetValue(VerticalLabelOnlyShrinkEffectProperty, value);
        }

        public static readonly DependencyProperty HiddenItemsTextProperty = DPUtils.Register(_ => _.HiddenItemsText, kNothingHidden);
        public string HiddenItemsText
        {
            get => (string)this.GetValue(HiddenItemsTextProperty);
            set => this.SetValue(HiddenItemsTextProperty, value);
        }

        public static readonly DependencyProperty ZoomPercentProperty = DPUtils.Register(_ => _.ZoomPercent, kStartingZoom);
        public int ZoomPercent
        {
            get => (int)this.GetValue(ZoomPercentProperty);
            set => this.SetValue(ZoomPercentProperty, value);
        }

        public static readonly DependencyProperty LastActionProperty = DPUtils.Register(_ => _.LastAction, "none yet");
        public string LastAction
        {
            get => (string)this.GetValue(LastActionProperty);
            set => this.SetValue(LastActionProperty, value);
        }

        /// <summary>An icon given as a Uri ending in .svg, loaded from the file copied beside the app</summary>
        public Uri PenguinSvgUri { get; } = new Uri(Path.Combine(AppContext.BaseDirectory, "Images", "PenguinExample.svg"));

        /// <summary>An icon given as a Uri, loaded as a bitmap from the app's resources</summary>
        public Uri PenguinBitmapUri { get; } = new Uri("pack://application:,,,/Images/PenguinExample.png");

        public string DemoCode { get; } = @"<ajut:AJutToolbar HorizontalShrinkEffect=""RemoveLabelsOnOverflow"" HiddenItemsChanged=""Bar_OnHiddenItemsChanged"">
    <ajut:AJutToolbarButton Label=""New"" Priority=""2"" Icon=""&#xE710;"" Click=""New_OnClick""/>
    <ajut:AJutToolbarButton Label=""Cut"" Icon=""&#xE8C6;"" Command=""{Binding CutCommand}""/>
    <ajut:AJutToolbarRepeatButton Label=""Zoom in"" Icon=""&#xE8A3;"" Command=""{Binding ZoomInCommand}""/>
    <ajut:AJutToolbarSeparator/>
    <ajut:AJutToolbarToggleButton Label=""Bold"" Icon=""&#xE8DD;"" IsChecked=""{Binding IsBold, Mode=TwoWay}""/>
    <ajut:AJutToolbarDropDownButton Label=""Insert"" Icon=""&#xE710;"">
        <MenuItem Header=""Row""/>
        <MenuItem Header=""Column""/>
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

// An icon can be an ImageSource, an SvgSource, a Geometry, a Uri (an SVG or a bitmap), or text: a Segoe symbol glyph
//  or an emoji is drawn in its own font. Anything else is drawn by IconTemplate.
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
    }
}
