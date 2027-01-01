namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ BumpStackButton ]============================================
    // The button at one end of a BumpStack: the stack's button fill and outline with a chevron pointing its way, faded the way
    // WinUI3's are (brighter under the pointer and while pressed, dimmed when the stack can't go further). It bumps the stack on
    // the press and again and again while held. It is not a Tab stop, as a scroll bar's arrows aren't: moving through what is in
    // the stack with the keyboard scrolls it by itself. It finds its stack by its parent, so it never keeps one.
    [GObject.Subclass<ManagedButton>]
    internal partial class BumpStackButton : ManagedButton
    {
        public const double kBorderThickness = 1.0;

        private bool m_isForward;
        private bool m_isHorizontal = true;
        private bool m_isRightToLeft;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static BumpStackButton New (bool isForward)
        {
            BumpStackButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_isForward = isForward;
            button.ApplyAccessibleName();
            return button;
        }

        partial void Initialize ()
        {
            this.IsRepeating = true;
            this.SetFocusable(false);
        }

        // ===========[ Properties ]============================================
        // Toward the right, or down
        private bool PointsAhead => m_isForward != (m_isHorizontal && m_isRightToLeft);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Turns the chevron, and what a screen reader calls the button, for the way the stack runs</summary>
        public void SetRun (bool isHorizontal, bool isRightToLeft)
        {
            if ((m_isHorizontal != isHorizontal) || (m_isRightToLeft != isRightToLeft))
            {
                m_isHorizontal = isHorizontal;
                m_isRightToLeft = isRightToLeft;
                this.ApplyAccessibleName();
                this.QueueDraw();
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            if (this.GetParent() is not BumpStack owner)
            {
                return;
            }

            double width = this.GetWidth();
            double height = this.GetHeight();
            snapshot.PushOpacity(BumpChevron.OpacityFor(this.CurrentState));
            snapshot.AppendRoundedSurface(width, height, 0.0, ThemedColors.Get(owner.ButtonBackgroundColorKey), ThemedColors.Get(owner.ButtonBorderColorKey), kBorderThickness);
            BumpChevron.Append(snapshot, width, height, this.PointsAhead, m_isHorizontal, owner.ButtonFontSize, ThemedColors.Get(owner.ButtonForegroundColorKey));
            snapshot.Pop();
        }

        // ===========[ Helper Methods ]========================================
        protected override void OnClick ()
        {
            (this.GetParent() as BumpStack)?.Bump(m_isForward);
            base.OnClick();
        }

        private void ApplyAccessibleName ()
        {
            string direction = m_isHorizontal ? (this.PointsAhead ? "right" : "left") : (m_isForward ? "down" : "up");
            this.SetAccessibleName("Scroll " + direction);
        }
    }
}
