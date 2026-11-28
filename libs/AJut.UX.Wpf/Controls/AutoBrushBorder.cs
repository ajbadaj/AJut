namespace AJut.UX.Controls
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using AJut.UX.Helpers;
    using DPUtils = AJut.UX.DPUtils<AutoBrushBorder>;

    /// <summary>
    /// A border that colors itself from its Background, for pills, chips and badges: the border brush and the foreground
    /// of everything inside are derived from the background the way AutoBrushButton derives its resting look
    /// (<see cref="AutoBrushBorderRules.TryDerive"/>), so a pill of any color stays readable. It has a border's corner
    /// rounding, border thickness and padding, and holds any content.
    ///
    /// The derived brushes are the whole point, so BorderBrush and Foreground are not used to draw it: BorderBrush is
    /// ignored, and Foreground is only the fallback for a background there is nothing to derive from (none, fully
    /// transparent, or a brush that paints no color, such as an image). A gradient derives from the average of its stops.
    /// It re-derives whenever Background changes (a DynamicResource swapping in another theme's brush), and while it is
    /// loaded, whenever a Background that is not frozen changes in place (a bound or animated color, a gradient's stops).
    ///
    /// The derived foreground reaches the content through WPF's inherited TextElement.Foreground, which the template sets
    /// on its ContentPresenter, so every TextBlock inside takes it however deep. A child that sets its own Foreground keeps
    /// it, as does a control inside whose style sets one.
    /// </summary>
    public class AutoBrushBorder : ContentControl
    {
        private Brush m_watchedBackground;

        static AutoBrushBorder ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AutoBrushBorder), new FrameworkPropertyMetadata(typeof(AutoBrushBorder)));
        }

        public AutoBrushBorder ()
        {
            // Its own events, so the handlers live exactly as long as the border and need no unsubscribe
            this.Loaded += this.OnLoaded;
            this.Unloaded += this.OnUnloaded;
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty CornerRadiusProperty = DPUtils.Register(_ => _.CornerRadius, new CornerRadius(10));
        public CornerRadius CornerRadius
        {
            get => (CornerRadius)this.GetValue(CornerRadiusProperty);
            set => this.SetValue(CornerRadiusProperty, value);
        }

        private static readonly DependencyPropertyKey EffectiveForegroundPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveForeground);
        public static readonly DependencyProperty EffectiveForegroundProperty = EffectiveForegroundPropertyKey.DependencyProperty;
        /// <summary>The foreground the content takes: derived from the Background, or Foreground when nothing can be derived</summary>
        public Brush EffectiveForeground
        {
            get => (Brush)this.GetValue(EffectiveForegroundProperty);
            private set => this.SetValue(EffectiveForegroundPropertyKey, value);
        }

        private static readonly DependencyPropertyKey EffectiveBorderBrushPropertyKey = DPUtils.RegisterReadOnly(_ => _.EffectiveBorderBrush);
        public static readonly DependencyProperty EffectiveBorderBrushProperty = EffectiveBorderBrushPropertyKey.DependencyProperty;
        /// <summary>The border brush drawn: derived from the Background, or transparent when nothing can be derived</summary>
        public Brush EffectiveBorderBrush
        {
            get => (Brush)this.GetValue(EffectiveBorderBrushProperty);
            private set => this.SetValue(EffectiveBorderBrushPropertyKey, value);
        }

        // ===========[ Public Interface Methods ]===================================
        public override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();
            this.Rederive();
        }

        private void Rederive ()
        {
            if (AutoBrushBorderRules.TryDerive(_ColorsOf(this.Background), out SurfaceStateColors derived))
            {
                this.EffectiveBorderBrush = derived.Border.ToBrush();
                this.EffectiveForeground = derived.Foreground.ToBrush();
            }
            else
            {
                this.EffectiveBorderBrush = Brushes.Transparent;
                this.EffectiveForeground = this.Foreground;
            }
        }

        // A brush that is not frozen raises Changed for any change inside it, and the handler holds this border, so the
        // watch runs only while the border is loaded and moves with the Background, or a long lived brush would hold every
        // border ever shown. A frozen brush cannot change, so it needs no watch.
        private void WatchBackground ()
        {
            this.StopWatchingBackground();
            if (this.Background is Brush brush && !brush.IsFrozen)
            {
                m_watchedBackground = brush;
                m_watchedBackground.Changed += this.OnWatchedBackgroundChanged;
            }
        }

        private void StopWatchingBackground ()
        {
            if (m_watchedBackground != null)
            {
                m_watchedBackground.Changed -= this.OnWatchedBackgroundChanged;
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

        // ===========[ Events ]===================================
        protected override void OnPropertyChanged (DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == BackgroundProperty)
            {
                if (this.IsLoaded)
                {
                    this.WatchBackground();
                }

                this.Rederive();
            }
            else if (e.Property == ForegroundProperty)
            {
                this.Rederive();
            }
        }

        private void OnLoaded (object sender, RoutedEventArgs e)
        {
            this.WatchBackground();
            this.Rederive();
        }

        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            this.StopWatchingBackground();
        }

        private void OnWatchedBackgroundChanged (object sender, System.EventArgs e)
        {
            this.Rederive();
        }
    }
}
