namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ DateTimePickerButton ]=======================================
    // The button that opens a DateTimeEditIngressControl's pickers. No fill at rest, so it reads as part of the control, then the
    // highlight under the pointer, while pressed, and while its pickers are open, with the glyph lit on it. The control rounds its
    // end with its own corners.
    [GObject.Subclass<ManagedButton>]
    internal partial class DateTimePickerButton : ManagedButton
    {
        // A page with its two rings and its days, and a clock face with its hands
        private static readonly PathMarkupData kCalendar = PathMarkup.Parse("F0 M 0,2 H 14 V 14 H 0 Z M 1.2,5.4 V 12.8 H 12.8 V 5.4 Z M 3,0 H 4.4 V 2 H 3 Z M 9.6,0 H 11 V 2 H 9.6 Z M 3,7 H 5 V 8.6 H 3 Z M 6,7 H 8 V 8.6 H 6 Z M 9,7 H 11 V 8.6 H 9 Z M 3,9.8 H 5 V 11.4 H 3 Z M 6,9.8 H 8 V 11.4 H 6 Z");
        private static readonly PathMarkupData kClock = PathMarkup.Parse("F0 M 0,7 A 7,7 0 1 1 14,7 A 7,7 0 1 1 0,7 Z M 1.2,7 A 5.8,5.8 0 1 0 12.8,7 A 5.8,5.8 0 1 0 1.2,7 Z M 6.4,3 H 7.6 V 6.6 H 10.4 V 7.8 H 6.4 Z");

        private Gdk.Paintable m_content;
        private bool m_isForTime;
        private bool m_isOpen;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static DateTimePickerButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.SetAccessibleHasPopup();
            this.SetAccessibleExpanded(false);
            this.SayWhatItPicks();
        }

        // ===========[ Properties ]============================================
        /// <summary>What it shows, in its glyph color, or null for a calendar or a clock</summary>
        public Gdk.Paintable Content
        {
            get => m_content;
            set
            {
                m_content = value;
                this.QueueDraw();
            }
        }

        /// <summary>Whether it picks a time alone, so shows a clock</summary>
        public bool IsForTime
        {
            get => m_isForTime;
            set
            {
                m_isForTime = value;
                this.SayWhatItPicks();
                this.QueueDraw();
            }
        }

        /// <summary>Whether its pickers are open, which it shows as being pressed</summary>
        public bool IsOpen
        {
            get => m_isOpen;
            set
            {
                m_isOpen = value;
                this.SetAccessibleExpanded(value);
                this.QueueDraw();
            }
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kGlyphSize = 14.0;

            int width = this.GetWidth();
            int height = this.GetHeight();
            eManagedButtonState state = this.CurrentState;
            if (m_isOpen && (state != eManagedButtonState.Disabled))
            {
                state = eManagedButtonState.Pressed;
            }

            if (state is eManagedButtonState.PointerOver or eManagedButtonState.Pressed)
            {
                string fillKey = (state == eManagedButtonState.Pressed) ? MobileLook.DateTimeEditIngressControl.ButtonPressedFill : MobileLook.DateTimeEditIngressControl.ButtonPointerOverFill;
                snapshot.AppendThemedBox(fillKey, 0.0, 0.0, width, height);
            }

            ColorArgb glyph = ThemedColors.Get(ForegroundKeyFor(state));
            double x = (width - kGlyphSize) / 2.0;
            double y = (height - kGlyphSize) / 2.0;
            if (m_content != null)
            {
                snapshot.AppendTinted(m_content, x, y, kGlyphSize, glyph);
            }
            else
            {
                snapshot.AppendFittedShape(m_isForTime ? kClock : kCalendar, x, y, kGlyphSize, kGlyphSize, glyph);
            }

            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(width, height);
            }
        }

        // ===========[ Helper Methods ]========================================
        private void SayWhatItPicks () => this.SetAccessibleName(m_isForTime ? "Pick a time" : "Pick a date");

        private static string ForegroundKeyFor (eManagedButtonState state)
        {
            switch (state)
            {
                case eManagedButtonState.PointerOver:
                case eManagedButtonState.Pressed:
                    return MobileLook.DateTimeEditIngressControl.ButtonHighlightGlyph;

                case eManagedButtonState.Disabled:
                    return MobileLook.NumericEditor.ReadOnlyText;

                default:
                    return MobileLook.DateTimeEditIngressControl.ButtonGlyph;
            }
        }
    }
}
