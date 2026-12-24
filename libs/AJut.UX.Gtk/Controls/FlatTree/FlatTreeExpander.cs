namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ FlatTreeExpander ]===========================================
    // The chevron that opens and closes a FlatTreeListView's row: right while closed, down while
    // open. Pointed at or pressed, it lightens and a rounded box fills behind it. The row opens or
    // closes on the press, and the click goes no further, so it never selects the row.
    [GObject.Subclass<CustomWidget>]
    internal partial class FlatTreeExpander : CustomWidget
    {
        /// <summary>The expander is this wide and this tall</summary>
        public const int kSize = 18;

        private const double kGlyphHalfLength = 3.5;
        private const double kGlyphThickness = 1.5;

        private bool m_isExpanded;
        private bool m_isHighlighted;
        private bool m_isPressed;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static FlatTreeExpander New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Button;
            this.ApplyAccessibleName();

            Gtk.GestureClick click = Gtk.GestureClick.New();
            click.OnPressed += WeakRelay.For<FlatTreeExpander, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPointerPressed);
            click.OnReleased += WeakRelay.For<FlatTreeExpander, Gtk.GestureClick, Gtk.GestureClick.ReleasedSignalArgs>(this, OnPointerReleased);
            click.OnCancel += WeakRelay.For<FlatTreeExpander, Gtk.Gesture, Gtk.Gesture.CancelSignalArgs>(this, OnPressCanceled);
            this.AddController(click);

            // GTK only tells a widget the pointer is over it when something on the widget listens for the pointer
            this.AddController(Gtk.EventControllerMotion.New());
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
        }

        // ===========[ Events ]================================================
        private static void OnPointerPressed (FlatTreeExpander self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            click.SetState(Gtk.EventSequenceState.Claimed);
            self.SetPressed(true);

            // Asked for as it is needed. A handler the row put on the expander would keep the row for good, through GTK.
            (self.GetParent() as FlatTreeRow)?.ToggleExpanded();
        }

        private static void OnPointerReleased (FlatTreeExpander self, Gtk.GestureClick click, Gtk.GestureClick.ReleasedSignalArgs e) => self.SetPressed(false);
        private static void OnPressCanceled (FlatTreeExpander self, Gtk.Gesture click, Gtk.Gesture.CancelSignalArgs e) => self.SetPressed(false);
        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e) => this.QueueDraw();

        // ===========[ Properties ]============================================
        public bool IsExpanded
        {
            get => m_isExpanded;
            set
            {
                if (m_isExpanded != value)
                {
                    m_isExpanded = value;
                    this.ApplyAccessibleName();
                    this.QueueDraw();
                }
            }
        }

        /// <summary>Whether the chevron is in the drag highlight, as it is while a drop would land under its row</summary>
        public bool IsHighlighted
        {
            get => m_isHighlighted;
            set
            {
                if (m_isHighlighted != value)
                {
                    m_isHighlighted = value;
                    this.QueueDraw();
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Where the line from a drop to its new parent meets this chevron, in the expander's own coordinates: the tip of the
        /// chevron while open, or the bottom of it while closed
        /// </summary>
        public static Graphene.Point MakeConnectorAnchor (bool isExpanded)
        {
            const double kCenter = kSize / 2.0;
            return SnapshotXT.MakePoint(kCenter, kCenter + (isExpanded ? (kGlyphHalfLength / 2.0) : kGlyphHalfLength) + (kGlyphThickness / 2.0));
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = kSize;
            natural = kSize;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            // The box WinUI3 draws: its 9 pixel glyph with 3 around it, and its corners rounded by 2
            const double kBoxSize = 15.0;
            const double kBoxCornerRadius = 2.0;

            double centerX = this.GetWidth() / 2.0;
            double centerY = this.GetHeight() / 2.0;
            bool isPointerOver = (this.GetStateFlags() & Gtk.StateFlags.Prelight) != 0;

            // 1. The box behind the chevron
            if (m_isPressed || isPointerOver)
            {
                string boxKey = m_isPressed ? AJutThemeKeys.FlatTreeItemRow_ExpanderPressedBackground : AJutThemeKeys.FlatTreeItemRow_ExpanderPointerOverBackground;
                using (Graphene.Point corner = SnapshotXT.MakePoint(centerX - (kBoxSize / 2.0), centerY - (kBoxSize / 2.0)))
                {
                    snapshot.Save();
                    snapshot.Translate(corner);
                    snapshot.AppendRoundedSurface(kBoxSize, kBoxSize, kBoxCornerRadius, ThemedColors.Get(boxKey), default, 0.0);
                    snapshot.Restore();
                }
            }

            // 2. The chevron
            string glyphKey = m_isHighlighted ? AJutThemeKeys.FlatTree_DragTargetHighlight
                : !this.IsSensitive() ? MobileLook.FlatTreeList.ExpanderGlyphDisabled
                : (m_isPressed || isPointerOver) ? AJutThemeKeys.FlatTreeItemRow_ExpanderGlyphPointerOverForeground
                : ThemedColorKeys.kSymbolForeground;
            using (Gsk.Path chevron = this.MakeChevron(centerX, centerY))
            using (Gsk.Stroke stroke = Gsk.Stroke.New((float)kGlyphThickness))
            using (Gdk.RGBA color = ThemedColors.Get(glyphKey).ToRgba())
            {
                stroke.SetLineCap(Gsk.LineCap.Round);
                stroke.SetLineJoin(Gsk.LineJoin.Round);
                snapshot.AppendStroke(chevron, stroke, color);
            }
        }

        // ===========[ Helper Methods ]========================================
        private Gsk.Path MakeChevron (double centerX, double centerY)
        {
            const double kLong = kGlyphHalfLength;
            const double kShort = kGlyphHalfLength / 2.0;

            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                if (m_isExpanded)
                {
                    builder.MoveTo((float)(centerX - kLong), (float)(centerY - kShort));
                    builder.LineTo((float)centerX, (float)(centerY + kShort));
                    builder.LineTo((float)(centerX + kLong), (float)(centerY - kShort));
                }
                else
                {
                    builder.MoveTo((float)(centerX - kShort), (float)(centerY - kLong));
                    builder.LineTo((float)(centerX + kShort), (float)centerY);
                    builder.LineTo((float)(centerX - kShort), (float)(centerY + kLong));
                }

                return builder.ToPath();
            }
        }

        private void ApplyAccessibleName () => this.SetAccessibleName(m_isExpanded ? "Collapse" : "Expand");

        private void SetPressed (bool isPressed)
        {
            if (m_isPressed != isPressed)
            {
                m_isPressed = isPressed;
                this.QueueDraw();
            }
        }
    }
}
