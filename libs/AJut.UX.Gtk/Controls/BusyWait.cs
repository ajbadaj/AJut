namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ BusyWait ]===================================================
    // A busy indicator: GTK's own spinner beside a line of text, the way WPF's BusyWait puts its
    // spinning glyph beside its content, and the same control AppKit and the phones have. IsSpinning
    // turns it on and off, and SpinnerDock puts the spinner on any side of the text.
    //
    // As an overlay (IsOverlay) it is laid over what it covers, filling the same space: a
    // Gtk.Overlay's overlay child is one way. While spinning it fills that space with the blockout
    // fill and takes every click and scroll, so nothing under it can be used, with the spinner and
    // text in its middle. Stopped, it draws nothing and lets the mouse through. So an overlay can sit
    // over a page for good and be switched on while the page is busy. It blocks the mouse only:
    // the keyboard can still reach what is under it.
    //
    // Stopped inline, the spinner hides but keeps its room, so the text does not move when it starts
    // again. Inline it never takes the mouse.
    //
    // The spinner takes its color from the text around it, as the theme's other symbols do, so on
    // this stack it follows the AJut palette. GTK only turns it while it shows.
    /// <summary>
    /// A spinner beside a line of text, for work that has no progress to show. With <see cref="IsOverlay"/> it covers what is under
    /// it and keeps the mouse from it while it spins.
    /// </summary>
    [GObject.Subclass<ThemedView>]
    public partial class BusyWait : ThemedView
    {
        private const int kSpinnerSpacing = (int)MobileLook.BusyWait.SpinnerSpacing;
        private const int kOverlayPadding = (int)MobileLook.BusyWait.OverlayPadding;

        private readonly Gtk.Spinner m_spinner = Gtk.Spinner.New();
        private readonly Gtk.Label m_label = Gtk.Label.New(null);
        private string m_backgroundKeyBeforeOverlay;
        private bool m_isSpinning = true;
        private bool m_isOverlay;
        private bool m_isShowingOverlay;
        private double m_spinnerSize = MobileLook.BusyWait.SpinnerSize;
        private eBusyWaitSpinnerDock m_spinnerDock = eBusyWaitSpinnerDock.Right;
        private ColorArgb? m_contentColor;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes one that is spinning, inline, with no text</summary>
        public static new BusyWait New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // 1. The spinner and the text. Neither is ever clicked: the mouse goes through them, or stops at the overlay.
            m_label.SetWrap(true);
            m_label.SetJustify(Gtk.Justification.Center);
            m_label.SetVisible(false);
            m_label.SetCanTarget(false);
            m_label.SetParent(this);
            m_spinner.SetCanTarget(false);
            m_spinner.SetParent(this);

            // 2. What a spinning overlay takes, so that it doesn't go on to whatever the overlay is in. It is only under the pointer
            //  while it spins as an overlay (see OnContains).
            Gtk.GestureClick click = Gtk.GestureClick.New();
            click.SetButton(0);
            click.OnPressed += TakePress;
            this.AddController(click);

            Gtk.EventControllerScroll scroll = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.BothAxes);
            scroll.OnScroll += TakeScroll;
            this.AddController(scroll);

            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
            this.ApplySpinning();
        }

        // ===========[ Events ]================================================
        // Neither reaches the control, so neither keeps it
        private static void TakePress (Gtk.GestureClick sender, Gtk.GestureClick.PressedSignalArgs e) => sender.SetState(Gtk.EventSequenceState.Claimed);
        private static bool TakeScroll (Gtk.EventControllerScroll sender, Gtk.EventControllerScroll.ScrollSignalArgs e) => true;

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
        /// <summary>Whether the spinner is spinning. On by default, as on WPF.</summary>
        public bool IsSpinning
        {
            get => m_isSpinning;
            set
            {
                if (m_isSpinning != value)
                {
                    m_isSpinning = value;
                    this.ApplySpinning();
                }
            }
        }

        /// <summary>
        /// Whether this covers what is under it while spinning: the blockout fill, every click and scroll taken, and the
        /// spinner and text in the middle. Stopped, an overlay draws nothing and lets the mouse through. Off by default.
        /// </summary>
        public bool IsOverlay
        {
            get => m_isOverlay;
            set
            {
                if (m_isOverlay != value)
                {
                    m_isOverlay = value;
                    this.UpdateContentColor();
                    this.ApplySpinning();
                    this.QueueResize();
                }
            }
        }

        /// <summary>Which side of the text the spinner sits on. Right by default, as on WPF.</summary>
        public eBusyWaitSpinnerDock SpinnerDock
        {
            get => m_spinnerDock;
            set
            {
                if (m_spinnerDock != value)
                {
                    m_spinnerDock = value;
                    this.QueueResize();
                }
            }
        }

        /// <summary>The spinner's width and height, in pixels</summary>
        public double SpinnerSize
        {
            get => m_spinnerSize;
            set
            {
                if (m_spinnerSize != value)
                {
                    m_spinnerSize = value;
                    this.QueueResize();
                }
            }
        }

        /// <summary>The text beside the spinner. Null or empty shows the spinner alone.</summary>
        public string Text
        {
            get => m_label.GetText();
            set
            {
                m_label.SetText(value ?? String.Empty);
                m_label.SetVisible(!String.IsNullOrEmpty(value));
            }
        }

        /// <summary>The label, for styling the text the way the app styles its other text</summary>
        public Gtk.Label TextLabel => m_label;

        internal Gtk.Spinner Spinner => m_spinner;

        private bool HasText => m_label.GetVisible();

        private bool IsRow => (m_spinnerDock == eBusyWaitSpinnerDock.Left) || (m_spinnerDock == eBusyWaitSpinnerDock.Right);

        private int SpinnerRoom => (int)Math.Ceiling(Math.Max(0.0, m_spinnerSize));

        // None inline
        private int Padding => m_isOverlay ? kOverlayPadding : 0;

        // ===========[ Public Interface Methods ]==============================
        // Text that wraps is taller the narrower it is
        protected override Gtk.SizeRequestMode OnGetRequestMode () => this.HasText ? Gtk.SizeRequestMode.HeightForWidth : Gtk.SizeRequestMode.ConstantSize;

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // GTK wants every child asked
            m_spinner.Measure(orientation, -1, out _, out _, out _, out _);
            int around = 2 * this.Padding;
            minimum = this.SpinnerRoom;
            natural = minimum;
            if (this.HasText)
            {
                int beside = this.SpinnerRoom + kSpinnerSpacing;
                bool isWidth = orientation == Gtk.Orientation.Horizontal;
                int labelForSize = (isWidth || (forSize < 0)) ? -1 : this.FitLabelWidth(forSize - around);
                m_label.Measure(orientation, labelForSize, out int labelMinimum, out int labelNatural, out _, out _);

                bool isBeside = this.IsRow == isWidth;
                minimum = isBeside ? beside + labelMinimum : Math.Max(minimum, labelMinimum);
                natural = isBeside ? beside + labelNatural : Math.Max(natural, labelNatural);
            }

            minimum += around;
            natural += around;
        }

        // Left and Right lay the spinner and the text out in a row, Top and Bottom in a column, centered together in the
        //  middle and kept clear of the edges by the overlay's padding
        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            base.OnSizeAllocate(width, height, baseline);

            // 1. How big the text is in the room there is. Wrapped, it is as wide as its longest line, not as the room it wraps in, so
            //  the spinner stays beside it.
            int labelWidth = 0;
            int labelHeight = 0;
            int spacing = 0;
            if (this.HasText)
            {
                spacing = kSpinnerSpacing;
                int room = this.FitLabelWidth(width - (2 * this.Padding));
                m_label.Measure(Gtk.Orientation.Vertical, room, out _, out labelHeight, out _, out _);
                m_label.Measure(Gtk.Orientation.Horizontal, labelHeight, out _, out labelWidth, out _, out _);
                labelWidth = Math.Min(labelWidth, room);
            }

            // 2. The two together, in the middle
            bool isSpinnerFirst = (m_spinnerDock == eBusyWaitSpinnerDock.Left) || (m_spinnerDock == eBusyWaitSpinnerDock.Top);
            int spinnerRoom = this.SpinnerRoom;
            int contentWidth = this.IsRow ? spinnerRoom + spacing + labelWidth : Math.Max(spinnerRoom, labelWidth);
            int contentHeight = this.IsRow ? Math.Max(spinnerRoom, labelHeight) : spinnerRoom + spacing + labelHeight;
            double left = (width - contentWidth) / 2.0;
            double top = (height - contentHeight) / 2.0;
            if (this.IsRow)
            {
                this.PlaceSpinner(isSpinnerFirst ? left : left + labelWidth + spacing, top + ((contentHeight - spinnerRoom) / 2.0));
                if (this.HasText)
                {
                    PlaceChild(m_label, isSpinnerFirst ? left + spinnerRoom + spacing : left, top + ((contentHeight - labelHeight) / 2.0), labelWidth, labelHeight);
                }
            }
            else
            {
                this.PlaceSpinner(left + ((contentWidth - spinnerRoom) / 2.0), isSpinnerFirst ? top : top + labelHeight + spacing);
                if (this.HasText)
                {
                    PlaceChild(m_label, left + ((contentWidth - labelWidth) / 2.0), isSpinnerFirst ? top + spinnerRoom + spacing : top, labelWidth, labelHeight);
                }
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            base.OnSnapshot(snapshot);
            this.SnapshotChild(m_spinner, snapshot);
            this.SnapshotChild(m_label, snapshot);
        }

        // A stopped overlay and an inline BusyWait let the mouse through to what is under them. A spinning overlay is under it
        //  everywhere in its box.
        protected override bool OnContains (double x, double y) => m_isShowingOverlay && base.OnContains(x, y);

        // ===========[ Helper Methods ]========================================
        /// <summary>The width the text gets of a width for both, never less than GTK can lay it out in</summary>
        private int FitLabelWidth (int widthForBoth)
        {
            m_label.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out int natural, out _, out _);
            int room = this.IsRow ? widthForBoth - this.SpinnerRoom - kSpinnerSpacing : widthForBoth;
            return Math.Clamp(room, minimum, natural);
        }

        // A GTK theme gives the spinner a least size, so one asked to be smaller than that is laid out at it and scaled down
        private void PlaceSpinner (double x, double y)
        {
            m_spinner.Measure(Gtk.Orientation.Horizontal, -1, out int leastWidth, out _, out _, out _);
            m_spinner.Measure(Gtk.Orientation.Vertical, -1, out int leastHeight, out _, out _, out _);
            int size = Math.Max(this.SpinnerRoom, Math.Max(leastWidth, leastHeight));
            float scale = (size == 0) ? 1.0f : (float)this.SpinnerRoom / size;
            using (Graphene.Point topLeft = SnapshotXT.MakePoint(Math.Round(x), Math.Round(y)))
            {
                m_spinner.Allocate(size, size, -1, Gsk.Transform.New().Translate(topLeft).Scale(scale, scale));
            }
        }

        // The background key a spinning overlay replaced goes back when it stops, so a background an app gave an inline BusyWait stays
        private void ApplySpinning ()
        {
            bool showsOverlay = m_isOverlay && m_isSpinning;
            if (showsOverlay && !m_isShowingOverlay)
            {
                m_backgroundKeyBeforeOverlay = this.BackgroundColorKey;
                this.BackgroundColorKey = ThemedColorKeys.BusyWait_OverlayBackground;
            }
            else if (!showsOverlay && m_isShowingOverlay)
            {
                this.BackgroundColorKey = m_backgroundKeyBeforeOverlay;
                m_backgroundKeyBeforeOverlay = null;
            }

            // Stopped, an overlay shows nothing. Stopped inline, GTK hides the spinner and it keeps its room, so the text stays put.
            bool isContentShown = !m_isOverlay || m_isSpinning;
            m_label.SetChildVisible(isContentShown);
            m_spinner.SetChildVisible(isContentShown);
            m_spinner.SetSpinning(m_isSpinning);

            if (showsOverlay != m_isShowingOverlay)
            {
                // The button that started the work is often still under the pointer, and a second click on it has to find the overlay
                m_isShowingOverlay = showsOverlay;
                this.AimPointerAgain();
            }
        }

        private void UpdateContentColor ()
        {
            if (this.GetRealized())
            {
                this.SetContentColor(ThemedColors.Get(m_isOverlay ? ThemedColorKeys.BusyWait_OverlayForeground : ThemedColorKeys.BusyWait_Foreground));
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
    }
}
