namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;

    // ===========[ PageStackButton ]============================================
    // The progression button at one end of a PageStack: an AJutButton, so its fill, outline and foreground are the AJut button look,
    // its ghosting and its accent, with a chevron pointing its way in place of the title, or the picture it was given, in the
    // state's foreground. It pages once for each click. It is not a Tab stop: the stack is one itself, and its keys do the same.
    // It finds its stack by its parent, so it never keeps one.
    [GObject.Subclass<AJutButton>]
    internal partial class PageStackButton : AJutButton
    {
        private bool m_isForward;
        private bool m_isHorizontal = true;
        private bool m_isRightToLeft;
        private double m_glyphSize;
        private Gdk.Paintable m_content;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PageStackButton New (bool isForward)
        {
            PageStackButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_isForward = isForward;
            button.SetAccessibleName(isForward ? "Next page" : "Previous page");
            return button;
        }

        partial void Initialize ()
        {
            this.SetFocusable(false);
        }

        // ===========[ Properties ]============================================
        /// <summary>The chevron's size, in pixels</summary>
        public double GlyphSize
        {
            get => m_glyphSize;
            set
            {
                m_glyphSize = value;
                this.QueueResize();
            }
        }

        /// <summary>The picture drawn in place of the chevron, or null for the chevron</summary>
        public Gdk.Paintable Content
        {
            get => m_content;
            set
            {
                m_content = value;
                this.QueueResize();
            }
        }

        // Toward the right, or down
        private bool PointsAhead => m_isForward != (m_isHorizontal && m_isRightToLeft);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Turns the chevron for the way the stack runs</summary>
        public void SetRun (bool isHorizontal, bool isRightToLeft)
        {
            if ((m_isHorizontal != isHorizontal) || (m_isRightToLeft != isRightToLeft))
            {
                m_isHorizontal = isHorizontal;
                m_isRightToLeft = isRightToLeft;
                this.QueueDraw();
            }
        }

        /// <summary>How much room the button wants one way: its chevron or picture, plus the padding and the border on each side</summary>
        public int FindLength (Gtk.Orientation orientation)
        {
            bool isWidth = orientation == Gtk.Orientation.Horizontal;
            double padding = isWidth ? this.Padding.Left + this.Padding.Right : this.Padding.Top + this.Padding.Bottom;
            double content = isWidth ? this.FindContentWidth() : this.FindContentHeight();
            return (int)Math.Ceiling(Math.Max(0.0, content + padding + (2.0 * this.BorderThickness)));
        }

        // The stack can cut it as short as ProgressionButtonMaxLength, so it insists on nothing
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = this.FindLength(orientation);
        }

        // ===========[ Helper Methods ]========================================
        protected override void OnClick ()
        {
            (this.GetParent() as PageStack)?.GoToNeighbor(m_isForward);
            base.OnClick();
        }

        internal override void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            // In the middle of what is inside the padding, so a lopsided padding moves it as it would a title
            double shiftX = (this.Padding.Left - this.Padding.Right) / 2.0;
            double shiftY = (this.Padding.Top - this.Padding.Bottom) / 2.0;
            if (m_content != null)
            {
                double size = Math.Max(this.FindContentWidth(), this.FindContentHeight());
                snapshot.AppendTinted(m_content, ((width - size) / 2.0) + shiftX, ((height - size) / 2.0) + shiftY, size, foreground);
                return;
            }

            using (Graphene.Point shift = SnapshotXT.MakePoint(shiftX, shiftY))
            {
                snapshot.Save();
                snapshot.Translate(shift);
                BumpChevron.Append(snapshot, width, height, this.PointsAhead, m_isHorizontal, m_glyphSize, foreground);
                snapshot.Restore();
            }
        }

        // A picture with no size of its own is drawn at the chevron's
        private double FindContentWidth () => (m_content?.GetIntrinsicWidth() > 0) ? m_content.GetIntrinsicWidth() : m_glyphSize;
        private double FindContentHeight () => (m_content?.GetIntrinsicHeight() > 0) ? m_content.GetIntrinsicHeight() : m_glyphSize;
    }
}
