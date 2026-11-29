namespace AJut.UX.Controls
{
    using System;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Media;
    using DPUtils = AJut.UX.DPUtils<GeometryButton>;

    /// <summary>
    /// The shaped button from before the AJut button family. It is an <see cref="AJutButton"/> with a CustomShape now, and
    /// its shipped members map onto the new ones, so existing markup looks the same: <see cref="BackgroundGeometry"/> is
    /// CustomShape, <see cref="GeometryStretch"/> is CustomShapeStretch, <see cref="TraceThickness"/> is
    /// CustomShapeOutlineThickness (still no trace by default), and a Background, BorderBrush or Foreground set on it is its
    /// resting fill, trace or text, as before. Use AJutButton with a CustomShape.
    /// </summary>
    [Obsolete("GeometryButton is now AJutButton with a CustomShape: BackgroundGeometry is CustomShape, GeometryStretch is CustomShapeStretch and TraceThickness is CustomShapeOutlineThickness. GeometryButton will be removed in the next major version.")]
    public class GeometryButton : AJutButton
    {
        // Shipped, a GeometryButton with no geometry drew only its content, never a box, so it always has a shape
        private readonly Geometry m_noGeometry = new PathGeometry();
        private bool m_isBackgroundMapped;
        private bool m_isBorderBrushMapped;
        private bool m_isForegroundMapped;

        // ===========[ Setup/Construction/Teardown ]===================================
        public GeometryButton ()
        {
            this.DefaultStyleKey = typeof(GeometryButton);
            this.CustomShape = m_noGeometry;
            this.CustomShapeOutlineThickness = this.TraceThickness;

            // Its own properties, so the callbacks live exactly as long as the button and need no unregister
            this.RegisterPropertyChangedCallback(BackgroundProperty, this.OnShippedBrushChanged);
            this.RegisterPropertyChangedCallback(BorderBrushProperty, this.OnShippedBrushChanged);
            this.RegisterPropertyChangedCallback(ForegroundProperty, this.OnShippedBrushChanged);
        }

        // ===========[ Events ]===================================
        // Shipped, the shape filled with Background, traced with BorderBrush and drew its content in Foreground at rest, so
        //  a value of its own set on any of them still lands there, as the Normal slot. The style's values are only the
        //  defaults the Normal slots already have, so they are not copied, and a value of its own that is cleared takes its
        //  Normal slot back to its default.
        private void OnShippedBrushChanged (DependencyObject sender, DependencyProperty property)
        {
            if (property == BackgroundProperty)
            {
                m_isBackgroundMapped = this.MapShippedBrush(BackgroundProperty, NormalBackgroundProperty, m_isBackgroundMapped);
            }
            else if (property == BorderBrushProperty)
            {
                m_isBorderBrushMapped = this.MapShippedBrush(BorderBrushProperty, NormalBorderBrushProperty, m_isBorderBrushMapped);
            }
            else if (property == ForegroundProperty)
            {
                m_isForegroundMapped = this.MapShippedBrush(ForegroundProperty, NormalForegroundProperty, m_isForegroundMapped);
            }
        }

        // ===========[ Dependency Properties ]===================================
        public static readonly DependencyProperty BackgroundGeometryProperty = DPUtils.Register(_ => _.BackgroundGeometry, (d, e) => d.CustomShape = e.NewValue ?? d.m_noGeometry);
        /// <summary>The button's shape: CustomShape. In XAML the path mini-language string converts to one.</summary>
        public Geometry BackgroundGeometry
        {
            get => (Geometry)this.GetValue(BackgroundGeometryProperty);
            set => this.SetValue(BackgroundGeometryProperty, value);
        }

        public static readonly DependencyProperty GeometryStretchProperty = DPUtils.Register(_ => _.GeometryStretch, Stretch.UniformToFill, (d, e) => d.CustomShapeStretch = e.NewValue);
        /// <summary>How the shape is fitted to the button: CustomShapeStretch. Defaults to UniformToFill.</summary>
        public Stretch GeometryStretch
        {
            get => (Stretch)this.GetValue(GeometryStretchProperty);
            set => this.SetValue(GeometryStretchProperty, value);
        }

        public static readonly DependencyProperty TraceThicknessProperty = DPUtils.Register(_ => _.TraceThickness, (d, e) => d.CustomShapeOutlineThickness = e.NewValue);
        /// <summary>The width of the outline traced around the shape: CustomShapeOutlineThickness. Zero, the default, draws no trace.</summary>
        public double TraceThickness
        {
            get => (double)this.GetValue(TraceThicknessProperty);
            set => this.SetValue(TraceThicknessProperty, value);
        }

        // ===========[ Public Interface Methods ]===================================
        private bool MapShippedBrush (DependencyProperty shipped, DependencyProperty slot, bool wasMapped)
        {
            if (this.ReadLocalValue(shipped) != DependencyProperty.UnsetValue)
            {
                this.SetValue(slot, this.GetValue(shipped));
                return true;
            }

            if (wasMapped)
            {
                this.ClearValue(slot);
            }

            return false;
        }
    }
}
