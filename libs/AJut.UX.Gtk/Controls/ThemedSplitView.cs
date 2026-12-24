namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Theming;

    // ===========[ ThemedSplitView ]============================================
    // Drag-to-resize panes, the role GridSplitter fills on WinUI3: any number of panes in a row or
    // a column, with a divider between each two. Drag a divider, or give it the keyboard focus and
    // use the arrow keys.
    //
    // GTK has a split view of its own, Gtk.Paned, which only ever holds two. Nesting them for more
    // makes a drag of an outer divider squeeze one inner pane rather than the panes beside it, and
    // leaves no way to set every pane's length at once, so this lays its panes out itself.
    //
    // A pane is given a share of the length, not a number of pixels, so the panes keep their
    // proportions as the split view resizes. No pane is ever laid out smaller than its content's
    // own minimum, which GTK does not allow. MinPanelSize is a floor on top of that for dragging,
    // as it is on the other stacks.
    //
    // A pane that isn't visible takes no room, and neither does its divider.
    [GObject.Subclass<CustomWidget>]
    public partial class ThemedSplitView : CustomWidget
    {
        private const double kDefaultMinPanelSize = 30.0;
        private const double kDefaultThickness = 1.0;

        private readonly List<Pane> m_panes = new List<Pane>();
        private readonly List<ThemedSplitDivider> m_dividers = new List<ThemedSplitDivider>();
        private string m_dividerColorKey = ThemedColorKeys.Splitter_Divider;
        private double m_thickness = kDefaultThickness;
        private double m_initialSplitRatio = 0.5;
        private double[] m_pendingPaneLengths;
        private bool m_hasPlacedPanes;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a split view with its panes side by side, or one above the other when <paramref name="isVertical"/> is false</summary>
        /// <param name="isVertical">Whether the dividers are vertical lines, as on AppKit's split view</param>
        public static ThemedSplitView New (bool isVertical = true)
        {
            ThemedSplitView split = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            split.IsVertical = isVertical;
            return split;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised as the user resizes panes, with a drag or the arrow keys. Not raised for lengths set from code, or when the split view itself resizes.</summary>
        public event EventHandler<EventArgs> PanesResizedByUser;

        // ===========[ Properties ]============================================
        /// <summary>Whether the dividers are vertical lines, with the panes side by side. Set when it is made.</summary>
        public bool IsVertical { get; private set; } = true;

        /// <summary>The panes, first to last</summary>
        public IReadOnlyList<Gtk.Widget> Panes => m_panes.Select(p => p.Content).ToList();

        /// <summary>The length each pane has along the split, in pixels and in pane order, as last laid out. Zero for one that isn't visible.</summary>
        public IReadOnlyList<double> PaneLengths => m_panes.Select(p => (double)p.Length).ToList();

        /// <summary>The smallest a pane can be dragged to, in pixels</summary>
        public double MinPanelSize { get; set; } = kDefaultMinPanelSize;

        /// <summary>
        /// Where the first divider starts, from 0 (all the way to the left or top) to 1. The panes after it share the rest
        /// equally. Used for the first layout only: after that the user's drag (or <see cref="SetPaneLengths"/>) decides.
        /// </summary>
        public double InitialSplitRatio
        {
            get => m_initialSplitRatio;
            set => m_initialSplitRatio = Math.Clamp(value, 0.0, 1.0);
        }

        /// <summary>
        /// The <see cref="ThemedColors"/> key the dividers are drawn in. Null draws them clear, still there to grab, for panes that
        /// draw their own edges, where a line between them would double up.
        /// </summary>
        public string DividerColorKey
        {
            get => m_dividerColorKey;
            set
            {
                m_dividerColorKey = value;
                foreach (ThemedSplitDivider divider in m_dividers)
                {
                    divider.ColorKey = value;
                }
            }
        }

        /// <summary>How thick the dividers are, in pixels. A thin one can be grabbed from a few pixels to either side.</summary>
        public double Thickness
        {
            get => m_thickness;
            set
            {
                m_thickness = Math.Max(0.0, value);
                this.QueueResize();
            }
        }

        private Gtk.Orientation SplitOrientation => this.IsVertical ? Gtk.Orientation.Horizontal : Gtk.Orientation.Vertical;
        private int DividerLength => (int)Math.Round(m_thickness);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Adds a pane after the others</summary>
        public void AddPane (Gtk.Widget content) => this.InsertPane(m_panes.Count, content);

        /// <summary>Adds a pane at an index. Once the panes have been laid out, a new one takes an equal share, and the others keep their proportions.</summary>
        public void InsertPane (int index, Gtk.Widget content)
        {
            // Dividers stay after every pane among the children: GTK offers a click to the last child first, and a divider
            //  takes one a little way over the panes beside it
            Gtk.Widget next = (index < m_panes.Count) ? m_panes[index].Content : m_dividers.FirstOrDefault();
            double share = (m_panes.Count > 0) ? m_panes.Average(p => p.Share) : 1.0;
            content.InsertBefore(this, next);
            m_panes.Insert(index, new Pane(content) { Share = share });

            if (m_panes.Count > 1)
            {
                ThemedSplitDivider divider = ThemedSplitDivider.New(this.IsVertical, m_dividerColorKey);
                divider.SetParent(this);
                m_dividers.Add(divider);
            }

            this.QueueResize();
        }

        /// <summary>Takes a pane out. The others share its room, in proportion. Does nothing for a widget that isn't a pane here.</summary>
        public void RemovePane (Gtk.Widget content)
        {
            int index = m_panes.FindIndex(p => p.Content == content);
            if (index < 0)
            {
                return;
            }

            m_panes.RemoveAt(index);
            content.Unparent();
            if (m_dividers.Count > 0)
            {
                ThemedSplitDivider divider = m_dividers[^1];
                m_dividers.RemoveAt(m_dividers.Count - 1);
                divider.Unparent();
            }

            this.QueueResize();
        }

        /// <summary>Takes every pane out, back to how it was made: the next panes start from <see cref="InitialSplitRatio"/> again</summary>
        public void ClearPanes ()
        {
            while (m_panes.Count > 0)
            {
                this.RemovePane(m_panes[^1].Content);
            }

            m_hasPlacedPanes = false;
            m_pendingPaneLengths = null;
        }

        /// <summary>
        /// Sets every pane's length along the split, in pane order, for the next layout. The lengths are scaled to fill the space
        /// the panes share, so proportions work as well as pixels. With every length zero the panes share it equally.
        /// </summary>
        public void SetPaneLengths (IReadOnlyList<double> lengths)
        {
            m_pendingPaneLengths = lengths?.ToArray();
            this.QueueAllocate();
        }

        /// <summary><see cref="SetPaneLengths"/> for use while the split view's parent is laying it out, when asking for another layout would be one too many</summary>
        internal void SetPaneLengthsForThisLayout (IReadOnlyList<double> lengths) => m_pendingPaneLengths = lengths.ToArray();

        protected override Gtk.SizeRequestMode OnGetRequestMode () => Gtk.SizeRequestMode.ConstantSize;

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            List<Pane> visible = this.FindVisiblePanes();
            bool isAlongSplit = orientation == this.SplitOrientation;
            foreach (Pane pane in visible)
            {
                pane.Content.Measure(orientation, -1, out int paneMinimum, out int paneNatural, out _, out _);
                minimum = isAlongSplit ? minimum + paneMinimum : Math.Max(minimum, paneMinimum);
                natural = isAlongSplit ? natural + paneNatural : Math.Max(natural, paneNatural);
            }

            if (isAlongSplit && (visible.Count > 1))
            {
                int dividers = (visible.Count - 1) * this.DividerLength;
                minimum += dividers;
                natural += dividers;
            }
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            // 1. Work out every visible pane's length
            List<Pane> visible = this.FindVisiblePanes();
            int available = this.FindLengthForPanes(visible.Count, width, height);
            if (visible.Count > 0 && available > 0)
            {
                this.TakeNewShares(visible);
            }

            int[] lengths = Distribute(visible.Select(p => p.Share).ToList(), visible.Select(this.MeasureMinimum).ToList(), available);
            foreach (Pane pane in m_panes)
            {
                pane.Length = 0;
            }

            // 2. Place them in order, each with its divider after it
            int position = 0;
            for (int index = 0; index < visible.Count; ++index)
            {
                visible[index].Length = lengths[index];
                _Place(visible[index].Content, position, lengths[index]);
                position += lengths[index];
                if (index < visible.Count - 1)
                {
                    m_dividers[index].SetChildVisible(true);
                    _Place(m_dividers[index], position, this.DividerLength);
                    position += this.DividerLength;
                }
            }

            // 3. A divider beside a pane that isn't visible has nothing to divide
            for (int index = Math.Max(0, visible.Count - 1); index < m_dividers.Count; ++index)
            {
                m_dividers[index].SetChildVisible(false);
            }

            void _Place (Gtk.Widget child, int start, int length)
            {
                // GTK wants every child measured before it is placed
                child.Measure(this.SplitOrientation, -1, out _, out _, out _, out _);
                using (Graphene.Point topLeft = SnapshotXT.MakePoint(this.IsVertical ? start : 0, this.IsVertical ? 0 : start))
                {
                    child.Allocate(this.IsVertical ? length : width, this.IsVertical ? height : length, -1, Gsk.Transform.New().Translate(topLeft));
                }
            }
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            foreach (Pane pane in m_panes)
            {
                this.SnapshotChild(pane.Content, snapshot);
            }

            foreach (ThemedSplitDivider divider in m_dividers)
            {
                this.SnapshotChild(divider, snapshot);
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// Splits a length between panes by their shares, giving none less than its minimum. The panes held at their minimum are
        /// set aside, and the rest share what is left, until nobody else falls short. The lengths always add up to all of it,
        /// unless the minimums alone are more than there is.
        /// </summary>
        internal static int[] Distribute (IReadOnlyList<double> shares, IReadOnlyList<int> minimums, int available)
        {
            var lengths = new int[shares.Count];
            var isAtMinimum = new bool[shares.Count];
            while (true)
            {
                // 1. What the panes not at their minimum have to share, and by how much each counts
                double left = available;
                double shareTotal = 0.0;
                int sharerCount = 0;
                for (int index = 0; index < shares.Count; ++index)
                {
                    if (isAtMinimum[index])
                    {
                        left -= minimums[index];
                    }
                    else
                    {
                        shareTotal += Math.Max(0.0, shares[index]);
                        ++sharerCount;
                    }
                }

                left = Math.Max(0.0, left);

                // 2. Rounding where each ends, rather than its length, is what keeps the total exact
                bool foundShort = false;
                double end = 0.0;
                int placed = 0;
                for (int index = 0; index < shares.Count; ++index)
                {
                    if (isAtMinimum[index])
                    {
                        lengths[index] = minimums[index];
                        continue;
                    }

                    double fraction = (shareTotal > 0.0) ? Math.Max(0.0, shares[index]) / shareTotal : 1.0 / sharerCount;
                    end += left * fraction;
                    lengths[index] = (int)Math.Round(end) - placed;
                    placed += lengths[index];
                    if (lengths[index] < minimums[index])
                    {
                        isAtMinimum[index] = true;
                        foundShort = true;
                    }
                }

                if (!foundShort)
                {
                    return lengths;
                }
            }
        }

        /// <summary>
        /// How far a divider may go when it is asked to move by <paramref name="distance"/>: it stops where the pane it is moving
        /// into would get smaller than it may be. One that is that small already stays as it is.
        /// </summary>
        internal static int LimitMove (int distance, int lengthBefore, int smallestBefore, int lengthAfter, int smallestAfter)
        {
            int mostBack = Math.Max(0, lengthBefore - smallestBefore);
            int mostForward = Math.Max(0, lengthAfter - smallestAfter);
            return Math.Clamp(distance, -mostBack, mostForward);
        }

        /// <summary>Moves a divider as the user asked, by a distance in pixels: right or down when positive</summary>
        internal void MoveDivider (ThemedSplitDivider divider, int distance)
        {
            List<Pane> visible = this.FindVisiblePanes();
            int index = m_dividers.IndexOf(divider);
            if ((index < 0) || (index + 1 >= visible.Count))
            {
                return;
            }

            Pane before = visible[index];
            Pane after = visible[index + 1];
            distance = LimitMove(distance, before.Length, this.FindSmallest(before), after.Length, this.FindSmallest(after));
            if (distance == 0)
            {
                return;
            }

            // Every pane's share becomes the length it has, so moving one divider leaves the panes that aren't beside it alone. A pane that
            //  isn't visible has no length, and its share goes up or down with the others', so it comes back with as much as it had.
            double shareTotal = visible.Sum(p => p.Share);
            double lengthTotal = visible.Sum(p => p.Length);
            foreach (Pane hidden in m_panes.Except(visible))
            {
                hidden.Share = (shareTotal > 0.0) ? hidden.Share * lengthTotal / shareTotal : lengthTotal / visible.Count;
            }

            foreach (Pane pane in visible)
            {
                pane.Share = pane.Length;
            }

            before.Share += distance;
            after.Share -= distance;
            this.QueueAllocate();
            this.PanesResizedByUser?.Invoke(this, EventArgs.Empty);
        }

        // Lengths that were asked for, or the starting ratio, become the panes' shares on the first layout with room for them
        private void TakeNewShares (List<Pane> visible)
        {
            if (m_pendingPaneLengths != null)
            {
                for (int index = 0; index < m_panes.Count; ++index)
                {
                    m_panes[index].Share = (index < m_pendingPaneLengths.Length) ? Math.Max(0.0, m_pendingPaneLengths[index]) : 0.0;
                }

                m_pendingPaneLengths = null;
                m_hasPlacedPanes = true;
            }
            else if (!m_hasPlacedPanes && (visible.Count > 1))
            {
                foreach (Pane pane in m_panes)
                {
                    pane.Share = (1.0 - m_initialSplitRatio) / (visible.Count - 1);
                }

                visible[0].Share = m_initialSplitRatio;
                m_hasPlacedPanes = true;
            }
        }

        private List<Pane> FindVisiblePanes () => m_panes.Where(p => p.Content.ShouldLayout()).ToList();
        private int FindLengthForPanes (int visibleCount, int width, int height) => Math.Max(0, (this.IsVertical ? width : height) - (Math.Max(0, visibleCount - 1) * this.DividerLength));
        private int FindSmallest (Pane pane) => Math.Max((int)Math.Ceiling(this.MinPanelSize), this.MeasureMinimum(pane));

        private int MeasureMinimum (Pane pane)
        {
            pane.Content.Measure(this.SplitOrientation, -1, out int minimum, out _, out _, out _);
            return minimum;
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class Pane
        {
            public Pane (Gtk.Widget content)
            {
                this.Content = content;
            }

            public Gtk.Widget Content { get; }

            /// <summary>How much of the length this pane gets, against the others' shares</summary>
            public double Share { get; set; }

            /// <summary>The pixels it was last given</summary>
            public int Length { get; set; }
        }
    }
}
