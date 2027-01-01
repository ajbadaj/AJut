namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using ButtonPadding = AJut.UX.Controls.AJutButton.ButtonPadding;

    // ===========[ AutoBrushBorder ]============================================
    // A container that colors itself from its background, for pills, chips and badges: the border
    // color and the color of the text and icons inside are derived from BackgroundColor the way an
    // AJutButton derives its resting look from an accent (AutoBrushBorderRules.TryDerive), so a pill
    // of any color stays readable. It hosts one Content widget, or a single label through Text,
    // inside its Padding, with the AJut buttons' CornerRadius and BorderThickness.
    //
    // The text color is inherited, as on WinUI3 and WPF: every label and symbolic icon in the content
    // takes it, whenever it is added and however deep. What has a color of its own keeps it: a
    // button, an entry, a full color image, or another AutoBrushBorder, which colors its own content.
    //
    // With nothing to derive from (a null background, or a fully transparent one) it draws no border,
    // and the content takes Foreground, the themed button text color by default.
    //
    // The content fills the room inside the padding. GTK doesn't pass expanding up through a widget of
    // AJut's, so call SetHexpand or SetVexpand on the border itself.
    [GObject.Subclass<CustomWidget>]
    public partial class AutoBrushBorder : CustomWidget
    {
        private const string kDefaultBackgroundKey = "SystemAccentColor";
        private const string kDefaultForegroundKey = "ButtonForeground";
        private const double kDefaultCornerRadius = 4.0;
        private const double kDefaultBorderThickness = 1.0;

        private readonly ColorArgb[] m_backgroundSample = new ColorArgb[1];
        private bool m_isBackgroundSet;
        private ColorArgb? m_backgroundColor;
        private ColorArgb? m_foreground;
        private ColorArgb? m_contentColor;
        private double m_cornerRadius = kDefaultCornerRadius;
        private double m_borderThickness = kDefaultBorderThickness;
        private ButtonPadding m_padding = new ButtonPadding(8, 2, 8, 2);
        private Gtk.Label m_textLabel;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static AutoBrushBorder New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        // The content's color is a style rule and not looked up while drawing, so a theme change has to be heard about. That event is
        //  static, and a border is only on it while it is in a window.
        private void OnOwnRealize (Gtk.Widget sender, EventArgs e)
        {
            ThemedColors.ColorsInEffectChanged -= this.OnColorsInEffectChanged;
            ThemedColors.ColorsInEffectChanged += this.OnColorsInEffectChanged;
            this.UpdateContentColor();
        }

        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e)
        {
            ThemedColors.ColorsInEffectChanged -= this.OnColorsInEffectChanged;
            this.SetContentColor(null);
        }

        private void OnColorsInEffectChanged (object sender, EventArgs e) => this.UpdateContentColor();

        // ===========[ Properties ]============================================
        /// <summary>
        /// The color the border fills with, and derives its border color and its content's text color from. Until one is set it is
        /// the accent: the AJut accent with the theme loaded, GTK's without it, following each theme change. Null, or a fully
        /// transparent color, leaves nothing to derive from: no border, and the content takes <see cref="Foreground"/>.
        /// </summary>
        public ColorArgb? BackgroundColor
        {
            get => m_isBackgroundSet ? m_backgroundColor : ThemedColors.Get(kDefaultBackgroundKey);
            set
            {
                m_isBackgroundSet = true;
                m_backgroundColor = value;
                this.OnColorChanged();
            }
        }

        /// <summary>
        /// The color the content's text and icons take when there is nothing to derive from (see <see cref="BackgroundColor"/>).
        /// Null, the default, takes the themed button text color.
        /// </summary>
        public ColorArgb? Foreground
        {
            get => m_foreground;
            set
            {
                m_foreground = value;
                this.OnColorChanged();
            }
        }

        /// <summary>Corner radius of the background and the border in pixels, 4 by default</summary>
        public double CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.QueueDraw();
            }
        }

        /// <summary>Border width in pixels, drawn inside the bounds, 1 by default. The content sits inside it.</summary>
        public double BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.QueueResize();
            }
        }

        /// <summary>Space between the border and the content</summary>
        public ButtonPadding Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.QueueResize();
            }
        }

        /// <summary>The one widget the border hosts, or null for none. Setting it takes the widget it replaces out of the border.</summary>
        public Gtk.Widget Content
        {
            // The border's only child, so content taken out some other way (Unparent on it) is forgotten too
            get => this.GetFirstChild();
            set
            {
                Gtk.Widget current = this.Content;
                if (current == value)
                {
                    return;
                }

                current?.Unparent();
                m_textLabel = null;
                value?.SetParent(this);
                this.QueueResize();
            }
        }

        /// <summary>
        /// Text shown as the content, on a label the border makes: the common pill. Setting it while the content is some other widget
        /// replaces that widget with the label. Null when the content is not the border's own label.
        /// </summary>
        public string Text
        {
            get => this.TextLabel?.GetText();
            set
            {
                Gtk.Label label = this.TextLabel;
                if (label == null)
                {
                    label = Gtk.Label.New(null);
                    this.Content = label;
                    m_textLabel = label;
                }

                label.SetText(value ?? String.Empty);
            }
        }

        /// <summary>The label <see cref="Text"/> shows on, for styling its font; null while the content is some other widget</summary>
        public Gtk.Label TextLabel => ((m_textLabel != null) && (m_textLabel == this.Content)) ? m_textLabel : null;

        // ===========[ Public Interface Methods ]==============================
        protected override Gtk.SizeRequestMode OnGetRequestMode () => this.Content?.GetRequestMode() ?? Gtk.SizeRequestMode.ConstantSize;

        /// <summary>The content's size with the padding and the border around it, or just those with no content</summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            Insets insets = this.FindInsets();
            bool isWidth = orientation == Gtk.Orientation.Horizontal;
            int around = isWidth ? insets.Across : insets.Down;
            minimum = 0;
            natural = 0;

            Gtk.Widget content = this.Content;
            if (content != null && content.ShouldLayout())
            {
                int contentForSize = (forSize < 0) ? -1 : Math.Max(0, forSize - (isWidth ? insets.Down : insets.Across));
                content.Measure(orientation, contentForSize, out minimum, out natural, out _, out _);
            }

            minimum += around;
            natural += around;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            Gtk.Widget content = this.Content;
            if (content == null || !content.ShouldLayout())
            {
                return;
            }

            Insets insets = this.FindInsets();
            using (Graphene.Point topLeft = SnapshotXT.MakePoint(insets.Left, insets.Top))
            {
                content.Allocate(Math.Max(0, width - insets.Across), Math.Max(0, height - insets.Down), -1, Gsk.Transform.New().Translate(topLeft));
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            // With nothing to derive from, both colors are clear and nothing is drawn
            this.TryDerive(out SurfaceStateColors derived);
            snapshot.AppendRoundedSurface(this.GetWidth(), this.GetHeight(), m_cornerRadius, derived.Background, derived.Border, m_borderThickness);

            Gtk.Widget content = this.Content;
            if (content != null)
            {
                this.SnapshotChild(content, snapshot);
            }
        }

        // ===========[ Helper Methods ]========================================
        private bool TryDerive (out SurfaceStateColors derived)
        {
            derived = default;
            ColorArgb? background = this.BackgroundColor;
            if (background == null)
            {
                return false;
            }

            m_backgroundSample[0] = background.Value;
            return AutoBrushBorderRules.TryDerive(m_backgroundSample, out derived);
        }

        private void OnColorChanged ()
        {
            this.UpdateContentColor();
            this.QueueDraw();
        }

        // Out of a window there is nobody to see the content. It gets its color on the way in.
        private void UpdateContentColor ()
        {
            if (this.GetRealized())
            {
                this.SetContentColor(this.TryDerive(out SurfaceStateColors derived) ? derived.Foreground : m_foreground ?? ThemedColors.Get(kDefaultForegroundKey));
            }
        }

        private void SetContentColor (ColorArgb? color)
        {
            if (color == m_contentColor)
            {
                return;
            }

            if (m_contentColor != null)
            {
                ContentTextColor.LetGo(this, m_contentColor.Value);
            }

            m_contentColor = color;
            if (color != null)
            {
                ContentTextColor.Take(this, color.Value);
            }
        }

        // Whole pixels, so the content's text stays sharp
        private Insets FindInsets () => new Insets(
            (int)Math.Ceiling(m_padding.Left + m_borderThickness),
            (int)Math.Ceiling(m_padding.Top + m_borderThickness),
            (int)Math.Ceiling(m_padding.Right + m_borderThickness),
            (int)Math.Ceiling(m_padding.Bottom + m_borderThickness)
        );

        // ===========[ Subclasses/structs ]====================================
        /// <summary>The padding and the border together, on each side of the content</summary>
        private readonly record struct Insets (int Left, int Top, int Right, int Bottom)
        {
            public int Across => this.Left + this.Right;
            public int Down => this.Top + this.Bottom;
        }
    }
}
