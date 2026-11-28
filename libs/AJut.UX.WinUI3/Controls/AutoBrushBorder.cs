namespace AJut.UX.Controls
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Helpers;
    using Microsoft.UI;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media;

    /// <summary>
    /// A border that colors itself from its Background, for pills, chips and badges: the border brush and the foreground
    /// of everything inside are derived from the background the way AutoBrushButton derives its resting look
    /// (<see cref="AutoBrushBorderRules.TryDerive"/>), so a pill of any color stays readable. It has a border's corner
    /// rounding, border thickness and padding, and holds any content.
    ///
    /// The derived brushes are the whole point, so BorderBrush and Foreground are not used to draw it: BorderBrush is
    /// ignored, and Foreground is only the fallback for a background there is nothing to derive from (none, fully
    /// transparent, or a brush that paints no color, such as an image). A gradient derives from the average of its stops.
    /// It re-derives whenever Background changes (a theme resource swapping in another theme's brush), and while it is
    /// loaded, whenever a solid Background's Color changes in place (a theme brush whose color is itself a theme
    /// resource, or an animated or bound color). A gradient's stops changing in place are not watched: re-set Background.
    /// </summary>
    [TemplatePart(Name = nameof(PART_Root), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_ContentPresenter), Type = typeof(ContentPresenter))]
    public class AutoBrushBorder : ContentControl
    {
        private SolidColorBrush m_transparent;
        private SolidColorBrush m_watchedBackground;
        private long m_watchedBackgroundToken;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AutoBrushBorder ()
        {
            this.DefaultStyleKey = typeof(AutoBrushBorder);

            // Its own properties, so the callbacks live exactly as long as the border and need no unregister
            this.RegisterPropertyChangedCallback(BackgroundProperty, this.OnBackgroundChanged);
            this.RegisterPropertyChangedCallback(ForegroundProperty, this.OnForegroundChanged);

            // Its own events too, for the same reason
            this.Loaded += this.OnLoaded;
            this.Unloaded += this.OnUnloaded;
        }

        // ===========[ Events ]===================================
        private void OnLoaded (object sender, RoutedEventArgs e)
        {
            this.WatchBackgroundColor();
            this.Rederive();
        }

        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            this.StopWatchingBackgroundColor();
        }

        private void OnBackgroundChanged (DependencyObject sender, DependencyProperty property)
        {
            if (this.IsLoaded)
            {
                this.WatchBackgroundColor();
            }

            this.Rederive();
        }

        private void OnForegroundChanged (DependencyObject sender, DependencyProperty property)
        {
            this.Rederive();
        }

        private void OnWatchedBackgroundColorChanged (DependencyObject sender, DependencyProperty property)
        {
            this.Rederive();
        }

        // ===========[ Properties ]===================================
        protected Border PART_Root { get; private set; }
        protected ContentPresenter PART_ContentPresenter { get; private set; }

        // ===========[ Public Interface Methods ]===================================
        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();
            this.PART_Root = this.GetTemplateChild(nameof(PART_Root)) as Border;
            this.PART_ContentPresenter = this.GetTemplateChild(nameof(PART_ContentPresenter)) as ContentPresenter;
            this.Rederive();
        }

        private void Rederive ()
        {
            if (this.PART_Root == null)
            {
                return;
            }

            // How foreground reaches the content: WinUI3 inherits Foreground from a ContentPresenter down to the text
            // elements and icons in its content (TextBlock, RichTextBlock, IconElement), which is how a stock Button's
            // text takes its foreground. Painting the derived brush onto PART_ContentPresenter therefore reaches every
            // TextBlock and icon inside, however deep. A child that sets its own Foreground keeps it, and so does a
            // control inside (a Button, a CheckBox) whose style sets its own; those are deliberate choices of their own.
            // An attached property AJut's own controls read, or implicit styles in Resources, were the alternatives:
            // the first reaches only AJut controls, and the second clobbers styles a child was given, so inheritance it is.
            if (AutoBrushBorderRules.TryDerive(_ColorsOf(this.Background), out SurfaceStateColors derived))
            {
                this.PART_Root.BorderBrush = derived.Border.ToBrush();
                if (this.PART_ContentPresenter != null)
                {
                    this.PART_ContentPresenter.Foreground = derived.Foreground.ToBrush();
                }
            }
            else
            {
                this.PART_Root.BorderBrush = m_transparent ??= new SolidColorBrush(Colors.Transparent);
                if (this.PART_ContentPresenter != null)
                {
                    this.PART_ContentPresenter.Foreground = this.Foreground;
                }
            }
        }

        // A theme brush lives as long as the app, and a color callback registered on it holds this border, so the watch
        // runs only while the border is loaded and moves with the Background, or every border ever shown would leak
        private void WatchBackgroundColor ()
        {
            this.StopWatchingBackgroundColor();
            if (this.Background is SolidColorBrush solid)
            {
                m_watchedBackground = solid;
                m_watchedBackgroundToken = solid.RegisterPropertyChangedCallback(SolidColorBrush.ColorProperty, this.OnWatchedBackgroundColorChanged);
            }
        }

        private void StopWatchingBackgroundColor ()
        {
            if (m_watchedBackground != null)
            {
                m_watchedBackground.UnregisterPropertyChangedCallback(SolidColorBrush.ColorProperty, m_watchedBackgroundToken);
                m_watchedBackground = null;
            }
        }

        private static IReadOnlyList<ColorArgb> _ColorsOf (Brush brush)
        {
            switch (brush)
            {
                case SolidColorBrush solid:
                    return [_WithOpacity(solid.Color.ToColorArgb(), solid.Opacity)];

                case GradientBrush gradient:
                    return gradient.GradientStops.Select(stop => _WithOpacity(stop.Color.ToColorArgb(), gradient.Opacity)).ToList();
            }

            return [];
        }

        private static ColorArgb _WithOpacity (ColorArgb color, double opacity) => color.WithAlpha((byte)(color.A * opacity));
    }
}
