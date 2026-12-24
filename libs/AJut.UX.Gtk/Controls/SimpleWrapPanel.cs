namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A no-frills horizontal wrap panel, the GTK twin of WinUI3's SimpleWrapPanel: widgets flow left to right at the size they
    /// want and the next one drops to a new line when it would run past the width, with <see cref="HorizontalSpacing"/> between
    /// widgets on a line and <see cref="VerticalSpacing"/> between lines. The layout is AJut.UX's <see cref="SimpleWrapLayout"/>,
    /// shared with every stack's wrap panel. Where text runs right to left the flow does too. It paints nothing, so there is
    /// nothing to theme.
    /// </summary>
    /// <remarks>
    /// Its height follows the width it is given, as a wrapping label's does. Given all the width it asks for, everything is on one
    /// line. A widget that wants more than the whole width gets the whole width, so text in it wraps or is cut short. One that
    /// isn't visible takes no place, and hiding or showing one flows the rest again.
    /// </remarks>
    [GObject.Subclass<CustomWidget>]
    public partial class SimpleWrapPanel : CustomWidget
    {
        private const double kDefaultHorizontalSpacing = 8.0;
        private const double kDefaultVerticalSpacing = 6.0;

        private double m_horizontalSpacing = kDefaultHorizontalSpacing;
        private double m_verticalSpacing = kDefaultVerticalSpacing;

        // ===========[ Setup/Construction/Teardown ]===================================
        public static SimpleWrapPanel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        // ===========[ Properties ]===================================
        /// <summary>The gap between widgets on a line, in pixels. 8 unless set.</summary>
        public double HorizontalSpacing
        {
            get => m_horizontalSpacing;
            set
            {
                m_horizontalSpacing = Math.Max(0.0, value);
                this.QueueResize();
            }
        }

        /// <summary>The gap between lines, in pixels. 6 unless set.</summary>
        public double VerticalSpacing
        {
            get => m_verticalSpacing;
            set
            {
                m_verticalSpacing = Math.Max(0.0, value);
                this.QueueResize();
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Adds a widget after the others</summary>
        public void Append (Gtk.Widget child) => child.SetParent(this);

        /// <summary>Takes a widget out, and the rest close up. Does nothing for one that isn't in the panel.</summary>
        public void Remove (Gtk.Widget child)
        {
            if (child.GetParent() == this)
            {
                child.Unparent();
            }
        }

        protected override Gtk.SizeRequestMode OnGetRequestMode () => Gtk.SizeRequestMode.HeightForWidth;

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            List<Gtk.Widget> children = this.FindChildren();
            if (orientation == Gtk.Orientation.Vertical)
            {
                minimum = (int)Math.Ceiling(this.ComputeLayout(children, forSize).Height);
                natural = minimum;
                return;
            }

            // It can go as narrow as one widget to a line
            minimum = 0;
            foreach (Gtk.Widget child in children)
            {
                child.Measure(Gtk.Orientation.Horizontal, -1, out int childMinimum, out _, out _, out _);
                minimum = Math.Max(minimum, childMinimum);
            }

            natural = (int)Math.Ceiling(this.ComputeLayout(children, -1).Width);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            List<Gtk.Widget> children = this.FindChildren();
            SimpleWrapLayout layout = this.ComputeLayout(children, width);
            bool isRightToLeft = this.GetDirection() == Gtk.TextDirection.Rtl;
            for (int index = 0; index < children.Count; ++index)
            {
                SimpleWrapLayout.Slot slot = layout.Slots[index];
                double x = isRightToLeft ? width - slot.X - slot.Width : slot.X;
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(Math.Round(x), Math.Round(slot.Y)))
                {
                    children[index].Allocate((int)slot.Width, (int)slot.Height, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            foreach (Gtk.Widget child in this.FindChildren())
            {
                this.SnapshotChild(child, snapshot);
            }
        }

        // ===========[ Helper Methods ]===================================
        private List<Gtk.Widget> FindChildren ()
        {
            var children = new List<Gtk.Widget>();
            for (Gtk.Widget child = this.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (child.ShouldLayout())
                {
                    children.Add(child);
                }
            }

            return children;
        }

        /// <param name="children">The widgets to lay out</param>
        /// <param name="width">How wide the panel is, or -1 when that isn't settled, which puts everything on one line</param>
        private SimpleWrapLayout ComputeLayout (List<Gtk.Widget> children, int width)
        {
            var sizes = new WrapItemSize[children.Count];
            for (int index = 0; index < children.Count; ++index)
            {
                children[index].Measure(Gtk.Orientation.Horizontal, -1, out int minimumWidth, out int childWidth, out _, out _);
                if (width >= 0)
                {
                    childWidth = Math.Min(childWidth, Math.Max(minimumWidth, width));
                }

                children[index].Measure(Gtk.Orientation.Vertical, childWidth, out _, out int childHeight, out _, out _);
                sizes[index] = new WrapItemSize(childWidth, childHeight);
            }

            return SimpleWrapLayout.Compute(sizes, (width >= 0) ? width : Double.PositiveInfinity, m_horizontalSpacing, m_verticalSpacing);
        }
    }
}
