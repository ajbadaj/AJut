namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ ToggleStripScrollArrow ]=====================================
    // The arrow at one end of a Scroll mode ToggleStrip whose items don't fit: a chevron at a bump button's strengths. Across a
    // horizontal strip it draws no fill, so the strip's own surface shows, and takes the items' text. Across a vertical one it
    // takes the plain button fill, outline and text, since the strip's surface shades top to bottom and a slice of it across an
    // end reads as part of neither. On a disabled strip it takes the strip's disabled fill and text.
    //
    // It steps the strip on the press and keeps going while held. It is not a Tab stop, as a scroll bar's arrows aren't: moving
    // through the items with the keyboard scrolls the strip by itself.
    [GObject.Subclass<ManagedButton>]
    internal partial class ToggleStripScrollArrow : ManagedButton
    {
        private WeakReference<ToggleStrip> m_owner;
        private bool m_isForward;
        private bool m_isVertical;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static ToggleStripScrollArrow New (ToggleStrip owner, bool isForward)
        {
            ToggleStripScrollArrow arrow = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            arrow.m_owner = new WeakReference<ToggleStrip>(owner);
            arrow.m_isForward = isForward;
            arrow.ApplyAccessibleName();
            return arrow;
        }

        partial void Initialize ()
        {
            this.IsRepeating = true;
            this.SetFocusable(false);
        }

        // ===========[ Properties ]============================================
        /// <summary>Whether it sits at a vertical strip's top or foot, pointing up or down, rather than left or right</summary>
        public bool IsVertical
        {
            get => m_isVertical;
            set
            {
                if (m_isVertical != value)
                {
                    m_isVertical = value;
                    this.ApplyAccessibleName();
                    this.QueueDraw();
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kGlyphSize = 12.0;
            const double kBorderThickness = 1.0;
            const string kVerticalBorder = "ButtonBorderBrush";

            double width = this.GetWidth();
            double height = this.GetHeight();
            bool isStripEnabled = !m_owner.TryGetTarget(out ToggleStrip owner) || owner.IsSensitive();
            snapshot.PushOpacity(BumpChevron.OpacityFor(this.CurrentState));

            string glyphKey = MobileLook.ToggleStrip.ItemTextFor(isStripEnabled, isPressed: false, isPointerOver: false);
            if (!isStripEnabled)
            {
                snapshot.AppendThemedBox(MobileLook.ToggleStrip.StripDisabledSurface, 0.0, 0.0, width, height);
            }
            else if (m_isVertical)
            {
                snapshot.AppendRoundedSurface(width, height, 0.0, ThemedColors.Get(MobileLook.ToggleStrip.OverflowVerticalFill), ThemedColors.Get(kVerticalBorder), kBorderThickness);
                glyphKey = MobileLook.ToggleStrip.OverflowText;
            }

            BumpChevron.Append(snapshot, width, height, m_isForward, !m_isVertical, kGlyphSize, ThemedColors.Get(glyphKey));
            snapshot.Pop();
        }

        // ===========[ Helper Methods ]========================================
        protected override void OnClick ()
        {
            if (m_owner.TryGetTarget(out ToggleStrip owner))
            {
                owner.StepScroll(m_isForward);
            }

            base.OnClick();
        }

        private void ApplyAccessibleName ()
        {
            string direction = m_isVertical ? (m_isForward ? "down" : "up") : (m_isForward ? "right" : "left");
            this.SetAccessibleName("Scroll " + direction);
        }
    }
}
