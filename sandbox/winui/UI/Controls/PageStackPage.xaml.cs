namespace AJutShowRoomWinUI.UI.Controls
{
    using System;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media;
    using Windows.UI;

    /// <summary>
    /// The PageStack demos: horizontal with dots, vertical, and a few pages with no dots, with the page and progression
    /// button knobs turned for all three at once. The pages are stocked from code because they are demo data, not layout.
    /// </summary>
    public sealed partial class PageStackPage : Page
    {
        public PageStackPage ()
        {
            this.InitializeComponent();
            this.StockPageStackDemos();
        }

        public string DemoCode { get; } = @"<ajut:PageStack x:Name=""PageStackHorizontal"" Width=""420"" Height=""180""
                ShowDots=""True"" DotReach=""3"" ShowPageCount=""True""/>
<ajut:PageStack Orientation=""Vertical"" ShowDots=""True"" TransitionDuration=""0:0:0.3""/>

<!-- The progression buttons are AJutButtons, run at most ProgressionButtonMaxLength (90 by default; 0 runs the full
     length) along their side, and sit ProgressionButtonEdgeMargin (3 by default) off the edge. The first and last
     pages sit ProgressionButtonContentMargin (3 by default) past their button. -->
<ajut:PageStack ProgressionButtonMaxLength=""120"" ProgressionButtonEdgeMargin=""6"" ProgressionButtonContentMargin=""4""
                ProgressionButtonCornerRadius=""4"" ProgressionButtonPadding=""8,4,8,4""
                ProgressionButtonIsGhost=""False"" ProgressionButtonPropagatedAccentColor=""#FF2E7D5B""
                BackButtonContent=""Back"" ForwardButtonContent=""Next""
                ForwardButtonContentTemplate=""{StaticResource PageButtonContentTemplate}""/>

// Pages are added like any panel's children, and SelectedIndex picks one (two way bindable)
this.PageStackHorizontal.Children.Add(page);
this.PageStackHorizontal.SelectedIndex = 4;";

        // The page and progression button knobs, turned from the showroom's sliders and checkboxes
        public Thickness PaddingFor (double sides, double ends) => new Thickness(sides, ends, sides, ends);
        public CornerRadius CornerRadiusFor (double radius) => new CornerRadius(radius);
        public bool IsOn (bool? isChecked) => isChecked == true;
        public TimeSpan DurationFor (double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
        public Color AccentFor (bool? isAccented, Color accent) => (isAccented == true) ? accent : default;
        public object? BackContentFor (bool? isCustom) => (isCustom == true) ? "Back" : null;
        public object? ForwardContentFor (bool? isCustom) => (isCustom == true) ? "Next" : null;
        public DataTemplate? ContentTemplateFor (bool? isTemplated)
        {
            return (isTemplated == true) ? (DataTemplate)this.Resources["PageButtonContentTemplate"] : null;
        }

        private void StockPageStackDemos ()
        {
            for (int i = 0; i < 20; ++i)
            {
                this.PageStackHorizontal.Children.Add(MakePage($"Page {i + 1}", i));
            }

            for (int i = 0; i < 6; ++i)
            {
                this.PageStackVertical.Children.Add(MakePage($"Card {i + 1}", i));
            }

            string[] words = { "First", "Second", "Third" };
            for (int i = 0; i < words.Length; ++i)
            {
                this.PageStackFew.Children.Add(MakePage(words[i], i));
            }
        }

        private static Border MakePage (string text, int index)
        {
            byte tint = (byte)(70 + ((index * 37) % 150));
            return new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(0x88, tint, 0x90, 0xC8)),
                Child = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = text, FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center },
                        new Button { Content = "A button on the page", HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            };
        }
    }
}
