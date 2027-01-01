namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    // ===========[ ThemedView ]=================================================
    // A panel in ThemedColors' colors, with one widget in it: a background, a border and rounded
    // corners. Named by key, they look right unthemed and follow every theme change. It is what an
    // app or a control puts behind GTK's own boxes and labels, which have no color of their own to
    // set from code.
    //
    // A background key can stand for a gradient (the pop-out surface,
    // AJut_Brush_PopOutControlBackground, is one), and is drawn as one while the theme is loaded.
    //
    // For a color that is data, such as one a user picked, the background also takes a plain color
    // or a gradient, and the border a plain color. Those stay the same in every theme and come ahead
    // of the key, and with null the panel goes back to its key.
    //
    // The child fills the panel, so give it margins to keep it off the edges. The border is drawn
    // inside the panel's box and over the child. GTK asks a widget it knows whether anything in it
    // wants to expand, and doesn't know this one, so call SetHexpand or SetVexpand on the panel
    // itself.
    [GObject.Subclass<CustomWidget>]
    public partial class ThemedView : CustomWidget
    {
        private string m_backgroundColorKey;
        private ColorArgb? m_backgroundColor;
        private IReadOnlyList<AJutGradientStop> m_backgroundGradient;
        private string m_borderColorKey;
        private ColorArgb? m_borderColor;
        private double m_borderThickness;
        private double m_cornerRadius;
        private Gtk.Widget m_child;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static ThemedView New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        // ===========[ Properties ]============================================
        /// <summary>
        /// The <see cref="ThemedColors"/> key for the background, or null for none. <see cref="BackgroundColor"/> and
        /// <see cref="BackgroundGradient"/> come ahead of it while one of them is set.
        /// </summary>
        public string BackgroundColorKey
        {
            get => m_backgroundColorKey;
            set
            {
                m_backgroundColorKey = value;
                this.QueueDraw();
            }
        }

        /// <summary>
        /// A color for the background, the same in every theme, shown in place of <see cref="BackgroundColorKey"/>. Null, the default,
        /// leaves it to the key. A fully transparent color is no background. Setting a color takes away a <see cref="BackgroundGradient"/>.
        /// </summary>
        public ColorArgb? BackgroundColor
        {
            get => m_backgroundColor;
            set
            {
                m_backgroundColor = value;
                if (value != null)
                {
                    m_backgroundGradient = null;
                }

                this.QueueDraw();
            }
        }

        /// <summary>
        /// A gradient for the background, from the top (offset 0) to the bottom (1), the same in every theme, shown in place of
        /// <see cref="BackgroundColorKey"/>. Null, the default, leaves it to the key. Setting a gradient takes away a
        /// <see cref="BackgroundColor"/>.
        /// </summary>
        /// <remarks>
        /// The stops are copied, so set them again after changing the list. They can be in any order, and one alone fills the panel. An
        /// offset outside 0 to 1 is moved to the nearer end, and a stop whose offset isn't a number is left out, each with a line in the
        /// log. A list with no stops to draw is logged too, and counts as null.
        /// </remarks>
        public IReadOnlyList<AJutGradientStop> BackgroundGradient
        {
            get => m_backgroundGradient;
            set
            {
                m_backgroundGradient = MakeDrawable(value);
                if (m_backgroundGradient != null)
                {
                    m_backgroundColor = null;
                }

                this.QueueDraw();
            }
        }

        /// <summary>The <see cref="ThemedColors"/> key for the border, or null for none. <see cref="BorderColor"/> comes ahead of it while it is set.</summary>
        public string BorderColorKey
        {
            get => m_borderColorKey;
            set
            {
                m_borderColorKey = value;
                this.QueueDraw();
            }
        }

        /// <summary>
        /// A color for the border, the same in every theme, shown in place of <see cref="BorderColorKey"/>. Null, the default, leaves it
        /// to the key.
        /// </summary>
        public ColorArgb? BorderColor
        {
            get => m_borderColor;
            set
            {
                m_borderColor = value;
                this.QueueDraw();
            }
        }

        /// <summary>Border width in pixels, drawn inside the panel. None by default.</summary>
        public double BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.QueueDraw();
            }
        }

        /// <summary>Corner radius in pixels, for both the background and the border. Square by default.</summary>
        public double CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.QueueDraw();
            }
        }

        /// <summary>The widget in the panel, or null</summary>
        public Gtk.Widget Child
        {
            get => m_child;
            set
            {
                if (m_child == value)
                {
                    return;
                }

                m_child?.Unparent();
                m_child = value;
                m_child?.SetParent(this);
                this.QueueResize();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        protected override Gtk.SizeRequestMode OnGetRequestMode () => m_child?.GetRequestMode() ?? Gtk.SizeRequestMode.ConstantSize;

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            if (m_child != null && m_child.ShouldLayout())
            {
                m_child.Measure(orientation, forSize, out minimum, out natural, out _, out _);
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            if (m_child != null && m_child.ShouldLayout())
            {
                m_child.Allocate(width, height, baseline, null);
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            int height = this.GetHeight();

            IReadOnlyList<AJutGradientStop> stops = m_backgroundGradient;
            if (stops != null || (m_backgroundColor == null && m_backgroundColorKey != null && ThemedColors.TryGetThemedGradient(m_backgroundColorKey, out stops)))
            {
                snapshot.AppendRoundedGradient(width, height, m_cornerRadius, stops);
            }
            else if (FindColor(m_backgroundColor, m_backgroundColorKey) is ColorArgb background)
            {
                snapshot.AppendRoundedSurface(width, height, m_cornerRadius, background, default, 0.0);
            }

            if (m_child != null)
            {
                this.SnapshotChild(m_child, snapshot);
            }

            if (FindColor(m_borderColor, m_borderColorKey) is ColorArgb border)
            {
                snapshot.AppendRoundedSurface(width, height, m_cornerRadius, default, border, m_borderThickness);
            }
        }

        // ===========[ Helper Methods ]========================================
        private static ColorArgb? FindColor (ColorArgb? color, string key) => color ?? (key != null ? ThemedColors.Get(key) : null);

        // GTK takes two stops or more, their offsets in order and from 0 to 1. Given anything else it reports a misuse and draws nothing.
        private static IReadOnlyList<AJutGradientStop> MakeDrawable (IReadOnlyList<AJutGradientStop> stops)
        {
            if (stops == null)
            {
                return null;
            }

            // 1. Only offsets that say a place in the panel
            var drawable = new List<AJutGradientStop>(stops.Count);
            foreach (AJutGradientStop stop in stops)
            {
                if (Double.IsNaN(stop.Offset))
                {
                    Logger.LogError("[ThemedView] A stop of a background gradient has no number for its offset, and is left out");
                    continue;
                }

                double offset = Math.Clamp(stop.Offset, 0.0, 1.0);
                if (offset != stop.Offset)
                {
                    Logger.LogError($"[ThemedView] A stop of a background gradient is at {stop.Offset}, outside 0 to 1, and is drawn at {offset}");
                }

                drawable.Add(stop with { Offset = offset });
            }

            // 2. At least two, which for a single stop is the same one twice
            if (drawable.Count == 0)
            {
                Logger.LogError("[ThemedView] A background gradient has no stops to draw, so it is not used");
                return null;
            }

            if (drawable.Count == 1)
            {
                drawable.Add(drawable[0]);
            }

            // 3. In order. This keeps two stops at the same offset as they were given, which is how a gradient has a hard edge.
            return drawable.OrderBy(stop => stop.Offset).ToList();
        }
    }
}
