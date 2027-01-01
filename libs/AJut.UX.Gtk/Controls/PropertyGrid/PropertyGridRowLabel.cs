namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ PropertyGridRowLabel ]=======================================
    // A property row's label: the name, bold when the value is away from its default, with an
    // optional subtitle under it. It is as wide as the grid's label column says, or as its text.
    //
    // It is also where a selected row is marked, the way WinUI3's PART_LabelBorder does it: a nub
    // down the leading edge and an outline around the rest, and no fill. The text sits inside those
    // edges whether or not they show, so nothing moves when the row is selected.
    [GObject.Subclass<CustomWidget>]
    internal partial class PropertyGridRowLabel : CustomWidget
    {
        /// <summary>How strong the subtitle and a list element's header are, over the name's color. WinUI3's.</summary>
        public const double kSecondaryTextOpacity = 0.85;

        private const int kNubWidth = 4;
        private const int kOutlineThickness = 1;
        private const int kSpaceAfterNub = 4;
        private const int kAcross = kNubWidth + kSpaceAfterNub + kOutlineThickness;
        private const int kDown = 2 * kOutlineThickness;

        private readonly Gtk.Box m_text = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        private readonly Gtk.Label m_name = PropertyGridRow.CreateText();
        private readonly Gtk.Label m_subtitle = PropertyGridRow.CreateText();
        private double m_fixedWidth = Double.NaN;
        private bool m_isSelected;
        private bool m_isBold;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PropertyGridRowLabel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // A name that can't be made as narrow as its column is cut off at the column's edge
            this.SetOverflow(Gtk.Overflow.Hidden);
            SetFont(m_subtitle, "0 -1 style italic, 0 -1 scale 0.85");
            m_subtitle.SetOpacity(kSecondaryTextOpacity);
            m_text.Append(m_name);
            m_text.Append(m_subtitle);
            m_text.SetParent(this);
        }

        // ===========[ Properties ]============================================
        public Gtk.Label NameText => m_name;
        public Gtk.Label SubtitleText => m_subtitle;

        /// <summary>The width it takes, edges included, or NaN for its text's</summary>
        public double FixedWidth
        {
            get => m_fixedWidth;
            set
            {
                if (!m_fixedWidth.Equals(value))
                {
                    m_fixedWidth = value;
                    this.QueueResize();
                }
            }
        }

        /// <summary>Shows the nub and outline</summary>
        public bool IsSelected
        {
            get => m_isSelected;
            set
            {
                if (m_isSelected != value)
                {
                    m_isSelected = value;
                    this.QueueDraw();
                }
            }
        }

        /// <summary>Whether the name is bold</summary>
        public bool IsBold
        {
            get => m_isBold;
            set
            {
                if (m_isBold != value)
                {
                    m_isBold = value;
                    SetFont(m_name, value ? "0 -1 weight bold" : String.Empty);
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>The width that shows the whole name and subtitle, edges included, whatever width it has now</summary>
        public int MeasureWholeText ()
        {
            m_text.Measure(Gtk.Orientation.Horizontal, -1, out _, out int natural, out _, out _);
            return natural + kAcross;
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            bool isWidth = orientation == Gtk.Orientation.Horizontal;
            if (isWidth && !Double.IsNaN(m_fixedWidth))
            {
                minimum = (int)Math.Round(m_fixedWidth);
                natural = minimum;
                return;
            }

            m_text.Measure(orientation, -1, out minimum, out natural, out _, out _);
            minimum += isWidth ? kAcross : kDown;
            natural += isWidth ? kAcross : kDown;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            m_text.Measure(Gtk.Orientation.Horizontal, -1, out int leastWidth, out _, out _, out _);
            m_text.Measure(Gtk.Orientation.Vertical, -1, out int leastHeight, out _, out _, out _);
            using (Graphene.Point corner = SnapshotXT.MakePoint(kNubWidth + kSpaceAfterNub, Math.Floor((height - leastHeight) / 2.0)))
            {
                m_text.Allocate(Math.Max(leastWidth, width - kAcross), leastHeight, -1, Gsk.Transform.New().Translate(corner));
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            if (m_isSelected)
            {
                const string kKey = AJutThemeKeys.PropertyGridItemRow_SelectionBorderBrush;
                double width = this.GetWidth();
                double height = this.GetHeight();
                snapshot.AppendThemedBox(kKey, 0.0, 0.0, kNubWidth, height);
                snapshot.AppendThemedBox(kKey, kNubWidth, 0.0, width - kNubWidth, kOutlineThickness);
                snapshot.AppendThemedBox(kKey, kNubWidth, height - kOutlineThickness, width - kNubWidth, kOutlineThickness);
                snapshot.AppendThemedBox(kKey, width - kOutlineThickness, kOutlineThickness, kOutlineThickness, height - kDown);
            }

            this.SnapshotChild(m_text, snapshot);
        }

        // ===========[ Helper Methods ]========================================
        // Pango's own text form of a list of attributes, each for the whole text: https://docs.gtk.org/Pango/method.AttrList.to_string.html
        private static void SetFont (Gtk.Label label, string attributes)
        {
            using (Pango.AttrList list = Pango.AttrList.FromString(attributes))
            {
                label.SetAttributes(list);
            }
        }
    }
}
