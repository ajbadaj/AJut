namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    // ===========[ AutoGridAxis ]===============================================
    // An AutoGrid's rows, or its columns: how many there are, their shares, their lengths at the
    // last layout, the resizers between them, and a resizer drag in progress. The rules are
    // AutoGridLayout's.
    //
    // It is here, and not AJut.UX's AutoGridTracks, for the one thing GTK does its own way: a widget
    // can't be given less than the minimum it asks for. So each track has a minimum of its own, from
    // what is in it, on top of the grid's one for all of them.
    internal sealed class AutoGridAxis
    {
        private readonly List<double> m_shares = new List<double>();
        private double[] m_lengths = Array.Empty<double>();
        private int[] m_minimums = Array.Empty<int>();
        private ResizerDrag m_drag;

        // ===========[ Properties ]============================================
        /// <summary>Whether a resizer sits between each pair of tracks</summary>
        public bool HasResizers { get; set; }

        /// <summary>The shortest a track is laid out or dragged to, whatever is in it</summary>
        public double MinElementLength { get; set; } = AutoGridLayout.kDefaultMinElementLength;

        /// <summary>Each track's share of the grid's length; they sum to 1</summary>
        public IReadOnlyList<double> Shares => m_shares;

        public int Count => m_shares.Count;

        /// <summary>How many resizers there are to draw and drag, going by the last layout</summary>
        public int ResizerCount => Math.Min(AutoGridLayout.ResizerCount(this.HasResizers, this.Count), Math.Max(0, m_lengths.Length - 1));

        /// <summary>The length of every track together, at the last layout</summary>
        public double TotalLength => m_lengths.Sum();

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Sets how many tracks there are, one added coming in at the average share. A drag under way ends when that changes.</summary>
        public void SetCount (int count)
        {
            if (count != this.Count)
            {
                m_drag = null;
            }

            AutoGridLayout.ResizeShares(m_shares, count);
        }

        /// <summary>The least each track can be, given the least that what is in each can be</summary>
        public int[] RaiseToMinimum (IReadOnlyList<int> contentLengths)
        {
            int minimum = (int)Math.Ceiling(this.MinElementLength);
            return contentLengths.Select(length => Math.Max(minimum, length)).ToArray();
        }

        /// <summary>How long each track is with this much to share, without keeping it: for asking what size the grid wants without moving its cells</summary>
        public int[] Measure (int length, IReadOnlyList<int> minimums) => ThemedSplitView.Distribute(m_shares, minimums, Math.Max(0, length));

        /// <summary>Shares a length out between the tracks, and keeps it</summary>
        public void Arrange (int length, int[] minimums)
        {
            m_minimums = minimums;
            m_lengths = this.Measure(length, minimums).Select(trackLength => (double)trackLength).ToArray();
        }

        /// <summary>Where a track starts and how long it is, from the last layout</summary>
        public Span GetTrack (int index)
        {
            return ((index >= 0) && (index < m_lengths.Length)) ? new Span(m_lengths.Take(index).Sum(), m_lengths[index]) : default;
        }

        /// <summary>Where a resizer starts and how thick it is: on the far edge of the track it comes after</summary>
        public Span GetResizer (int index, double sizerLength)
        {
            double start = AutoGridLayout.ResizerStart(m_lengths, index, sizerLength);
            Span track = this.GetTrack(index);
            return new Span(start, track.Start + track.Length - start);
        }

        /// <summary>The resizer a press at a place along the axis takes hold of, or -1 for none</summary>
        public int FindResizerAt (double position, double sizerLength, double grabLength)
        {
            return AutoGridLayout.FindResizerAt(m_lengths, this.ResizerCount, position, sizerLength, grabLength);
        }

        /// <summary>Gives one track a share, and spreads the difference over the others</summary>
        public void SetShare (int index, double share) => AutoGridLayout.SetShare(m_shares, index, share);

        public void BeginDrag (int resizerIndex, double position)
        {
            // The drag goes by the lengths the tracks have. A share says less than the length where a track is held at its minimum, and trading
            //  those would move the tracks that aren't beside the resizer.
            double total = this.TotalLength;
            m_drag = new ResizerDrag(resizerIndex, position, m_lengths.Select(length => length / total).ToArray(), m_lengths);
        }

        /// <summary>Moves the drag to a place along the axis, and says whether that changed anything</summary>
        public bool ContinueDrag (double position)
        {
            if (m_drag == null)
            {
                return false;
            }

            int before = m_drag.ResizerIndex;
            int after = before + 1;
            int distance = ThemedSplitView.LimitMove(
                (int)Math.Round(position - m_drag.StartPosition),
                (int)m_drag.StartLengths[before],
                m_minimums[before],
                (int)m_drag.StartLengths[after],
                m_minimums[after]
            );
            if (distance == m_drag.Distance)
            {
                return false;
            }

            m_drag.Distance = distance;
            double[] dragged = AutoGridLayout.ComputeDraggedShares(m_drag.StartShares, m_drag.StartLengths, before, distance, minLength: 0.0);
            m_shares.Clear();
            m_shares.AddRange(dragged);
            return true;
        }

        public void EndDrag () => m_drag = null;

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A stretch of the axis, from the start of the grid's inside</summary>
        public readonly record struct Span (double Start, double Length);

        /// <summary>The drag under way: which resizer, and how things were when it was pressed</summary>
        private sealed class ResizerDrag (int resizerIndex, double startPosition, double[] startShares, double[] startLengths)
        {
            public int ResizerIndex { get; } = resizerIndex;
            public double StartPosition { get; } = startPosition;
            public double[] StartShares { get; } = startShares;
            public double[] StartLengths { get; } = startLengths;

            /// <summary>How far the resizer has gone from where it was pressed</summary>
            public int Distance { get; set; }
        }
    }
}
