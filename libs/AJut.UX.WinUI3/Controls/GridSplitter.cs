namespace AJut.UX.Controls
{
    using AJut.UX;
    using Microsoft.UI.Input;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Input;
    using System;
    using System.Linq;
    using Windows.Foundation;
    using DPUtils = AJut.UX.DPUtils<GridSplitter>;

    public enum eGridSplitterOrientation
    {
        /// <summary>Auto-detect from RowSpan, ColumnSpan, and alignment at DetectAndApply time.</summary>
        Auto,

        /// <summary>Resize adjacent columns - splitter appears as a vertical bar.</summary>
        Columns,

        /// <summary>Resize adjacent rows - splitter appears as a horizontal bar.</summary>
        Rows
    }

    // ===========[ GridSplitter ]===============================================
    // General-purpose drag-to-resize splitter placed between sibling cells in a
    // Grid. Orientation is auto-detected from RowSpan, ColumnSpan, and alignment
    // properties, or set authoritatively via the Orientation DP or by passing
    // an explicit value to DetectAndApply().
    //
    // Typical usage in XAML: place in a Grid cell between two content cells,
    // set Orientation if auto-detection would be ambiguous.
    //
    // Programmatic usage (e.g. DockZone): add to the grid first, then call
    // DetectAndApply(eGridSplitterOrientation.Columns/Rows).
    //
    // What a drag does depends on how the rows or columns on either side are sized:
    //  - Both star: they stay stars, and trade their share between them.
    //  - One star: the other one is resized in pixels, and the star takes up the difference.
    //  - Neither star: they trade pixels.
    // Whichever it is, the rest of the grid stays where it is, with two exceptions. A star at its maximum can't
    // take up any more, so the grid's other stars do, or the space goes unused. And a star squeezed almost to
    // nothing by the limits of the others keeps its value, so it gets some of its share back.
    // A pixel size stays a pixel size, and an Auto one becomes a pixel size once a drag resizes it. Neither
    // side is taken under MinPanelSize, or outside its own definition's minimum and maximum. With no row or
    // column on one side (the splitter is in the first or last), there is nothing to resize.
    //
    // A pixel size that was dragged beside a star gives way when the grid gets too small for it, just enough for the star
    // to keep its minimum and the splitter to stay in view, and gets the size it was dragged to back as the grid grows.
    // The row or column is set to the size that shows, so that is what an app reads from it. A size the app set is the
    // app's: it keeps its value even where it no longer fits, and dragged then, it starts from the part of it that shows.
    //
    // Template: transparent hit-testable background with a toggling 1px stripe.
    // VSM group OrientationStates: ColumnResize (vertical stripe) / RowResize (horizontal stripe).

    public class GridSplitter : Control
    {
        // ===========[ Const/Static ]==========================================
        private const double kDefaultMinPanelSize = 30.0;
        private const string kState_ColumnResize = "ColumnResize";
        private const string kState_RowResize = "RowResize";

        // ===========[ Fields ]===============================================
        private Grid m_parentGrid;
        private int m_anteriorDefinitionIndex = -1;
        private int m_posteriorDefinitionIndex = -1;
        private bool m_resizesColumns;
        private bool m_isDragging;
        private bool m_hasDragResized;
        private double m_dragStart;
        private DefinitionSize m_beforeAtStart;
        private DefinitionSize m_afterAtStart;
        private DefinitionSize[] m_sizesAtStart;
        private double m_starsPerPixel;
        private bool m_areStarsOnTheirShares;
        private bool m_hasSetOtherStars;
        private double m_unusedAtStart;
        private double m_hiddenAtStart;
        private DraggedSize m_draggedSize;
        private DraggedSize m_draggedSizeAtStart;
        private bool m_isFollowingLayout;

        // ===========[ Construction ]=========================================
        public GridSplitter()
        {
            this.DefaultStyleKey = typeof(GridSplitter);
            this.Loaded += this.OnLoaded;
            this.Unloaded += this.OnUnloaded;
        }

        // ===========[ Dependency Properties ]================================
        public static readonly DependencyProperty OrientationProperty = DPUtils.Register(_ => _.Orientation, eGridSplitterOrientation.Auto);
        public eGridSplitterOrientation Orientation
        {
            get => (eGridSplitterOrientation)this.GetValue(OrientationProperty);
            set => this.SetValue(OrientationProperty, value);
        }

        public static readonly DependencyProperty MinPanelSizeProperty = DPUtils.Register(_ => _.MinPanelSize, kDefaultMinPanelSize);
        public double MinPanelSize
        {
            get => (double)this.GetValue(MinPanelSizeProperty);
            set => this.SetValue(MinPanelSizeProperty, value);
        }

        public static readonly DependencyProperty ThicknessProperty = DPUtils.Register(_ => _.Thickness);
        public double Thickness
        {
            get => (double)this.GetValue(ThicknessProperty);
            set => this.SetValue(ThicknessProperty, value);
        }

        // ===========[ Properties ]===========================================
        private bool IsBetweenStars => m_beforeAtStart.Length.IsStar && m_afterAtStart.Length.IsStar;
        private int DefinitionCount => m_resizesColumns ? m_parentGrid.ColumnDefinitions.Count : m_parentGrid.RowDefinitions.Count;

        // ===========[ Events ]===============================================
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (m_parentGrid == null)
            {
                this.DetectAndApply();
            }

            this.FollowLayoutWhileNeeded();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) => this.FollowLayoutWhileNeeded();

        private void OnLayoutUpdated(object sender, object e) => this.FitDraggedSize();

        // ===========[ Public Interface Methods ]=============================
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (m_parentGrid != null)
            {
                this.ApplyOrientationState();
            }
        }

        protected override void OnPointerPressed(PointerRoutedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (!this.TryBeginResize(e.GetCurrentPoint(m_parentGrid).Position))
            {
                return;
            }

            this.CapturePointer(e.Pointer);
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerRoutedEventArgs e)
        {
            base.OnPointerMoved(e);
            if (!m_isDragging)
            {
                return;
            }

            this.ContinueResize(e.GetCurrentPoint(m_parentGrid).Position);
            e.Handled = true;
        }

        protected override void OnPointerReleased(PointerRoutedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (m_isDragging)
            {
                this.EndResize();
                this.ReleasePointerCapture(e.Pointer);
                e.Handled = true;
            }
        }

        protected override void OnPointerCaptureLost(PointerRoutedEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            this.EndResize();
        }

        // ===========[ Internal Interface Methods ]=========================

        /// <summary>
        /// Resolves the parent grid, orientation, and adjacent definition indices,
        /// then applies cursor and VSM state. Must be called after the element has
        /// been added to a Grid. Pass an explicit orientation to override auto-detect
        /// (overrides the Orientation DP as well). Pass null to use the Orientation
        /// DP value, falling back to auto-detect if it is Auto.
        /// </summary>
        internal void DetectAndApply(eGridSplitterOrientation? orientation = null)
        {
            var parentGrid = this.GetFirstParentOf<Grid>();
            if (parentGrid == null)
            {
                Logger.LogInfo("[WARNING] GridSplitter.DetectAndApply: no parent Grid found", eLogVerbosity.Detailed);
                return;
            }

            this.DetectAndApply(parentGrid, orientation);
        }

        /// <summary><see cref="DetectAndApply(eGridSplitterOrientation?)"/>, for the grid this is known to be in</summary>
        internal void DetectAndApply(Grid parentGrid, eGridSplitterOrientation? orientation)
        {
            m_parentGrid = parentGrid;
            this.SetDraggedSize(null);

            // 1. Resolve orientation - explicit arg wins, then DP, then auto-detect
            var resolved = orientation ?? this.Orientation;
            if (resolved == eGridSplitterOrientation.Auto)
            {
                if (!this.TryDetectOrientation(out bool detected))
                {
                    Logger.LogInfo("[WARNING] GridSplitter.DetectAndApply: could not auto-detect orientation", eLogVerbosity.Detailed);
                    m_parentGrid = null;
                    return;
                }

                m_resizesColumns = detected;
            }
            else
            {
                m_resizesColumns = (resolved == eGridSplitterOrientation.Columns);
            }

            // 2. Resolve anterior/posterior definition indices from grid position + alignment.
            //    Alignment indicates which edge of the cell the splitter sits at:
            //      Left/Top   -> near edge -> resizes the cell before this one and this cell
            //      Right/Bottom -> far edge -> resizes this cell and the cell after it
            //      Stretch/Center -> dedicated splitter cell -> resizes the cells on either side
            if (m_resizesColumns)
            {
                int col = Grid.GetColumn(this);
                switch (this.HorizontalAlignment)
                {
                    case HorizontalAlignment.Left:
                        m_anteriorDefinitionIndex = col - 1;
                        m_posteriorDefinitionIndex = col;
                        break;
                    case HorizontalAlignment.Right:
                        m_anteriorDefinitionIndex = col;
                        m_posteriorDefinitionIndex = col + 1;
                        break;
                    default: // Stretch or Center - dedicated splitter column
                        m_anteriorDefinitionIndex = col - 1;
                        m_posteriorDefinitionIndex = col + 1;
                        break;
                }
            }
            else
            {
                int row = Grid.GetRow(this);
                switch (this.VerticalAlignment)
                {
                    case VerticalAlignment.Top:
                        m_anteriorDefinitionIndex = row - 1;
                        m_posteriorDefinitionIndex = row;
                        break;
                    case VerticalAlignment.Bottom:
                        m_anteriorDefinitionIndex = row;
                        m_posteriorDefinitionIndex = row + 1;
                        break;
                    default: // Stretch or Center - dedicated splitter row
                        m_anteriorDefinitionIndex = row - 1;
                        m_posteriorDefinitionIndex = row + 1;
                        break;
                }
            }

            this.UpdateCursor();
            this.ApplyOrientationState();
        }

        /// <summary>
        /// Starts a drag at <paramref name="position"/>, in the parent grid's coordinates. False when there is nothing
        /// to resize.
        /// </summary>
        internal bool TryBeginResize(Point position)
        {
            if (!this.HasDefinitionsToResize())
            {
                return false;
            }

            m_isDragging = true;
            m_hasDragResized = false;
            m_dragStart = m_resizesColumns ? position.X : position.Y;
            m_sizesAtStart = this.ReadDefinitionSizes();
            m_beforeAtStart = m_sizesAtStart[m_anteriorDefinitionIndex];
            m_afterAtStart = m_sizesAtStart[m_posteriorDefinitionIndex];
            m_draggedSizeAtStart = this.IsDraggedSizeStillSet(m_sizesAtStart) ? m_draggedSize : null;
            m_unusedAtStart = this.FindUnusedLength();
            m_hiddenAtStart = this.FindHiddenLength();
            this.ReadStarShares();
            return true;
        }

        /// <summary>Resizes the definitions on either side for a drag that has reached <paramref name="position"/>, in the parent grid's coordinates</summary>
        internal void ContinueResize(Point position)
        {
            // The grid's definitions can change under a drag
            if (!this.HasDefinitionsToResize())
            {
                return;
            }

            // 1. Find how far the splitter can go each way
            double roomBefore = Math.Min(this.FindRoomToShrink(m_beforeAtStart), this.FindRoomToGrow(m_afterAtStart));
            double roomAfter = Math.Min(this.FindRoomToShrink(m_afterAtStart) - m_hiddenAtStart, this.FindRoomToGrow(m_beforeAtStart));
            double delta = (m_resizesColumns ? position.X : position.Y) - m_dragStart;
            delta = Math.Clamp(delta, -Math.Max(0.0, roomBefore), Math.Max(0.0, roomAfter));

            // 2. A press that hasn't moved anything yet leaves the sizes as they are, or it would turn an Auto into pixels
            if (delta == 0.0 && !m_hasDragResized)
            {
                return;
            }

            // 3. Resize. Back where the drag started, the hidden length is given back too
            m_hasDragResized = true;
            this.ResizeNonStar(m_anteriorDefinitionIndex, m_beforeAtStart, delta);
            this.ResizeNonStar(m_posteriorDefinitionIndex, m_afterAtStart, (delta == 0.0) ? 0.0 : -delta - m_hiddenAtStart);
            this.ResizeStars(delta);
            this.RememberDraggedSize(delta);
        }

        /// <summary>Ends a drag</summary>
        internal void EndResize() => m_isDragging = false;

        /// <summary>
        /// Makes the size that was dragged as much of itself as the grid has room for now. Called after each layout.
        /// </summary>
        internal void FitDraggedSize()
        {
            if (m_draggedSize == null || m_isDragging)
            {
                return;
            }

            // 1. Once the app or another splitter sets the size, it's theirs
            DefinitionSize[] sizes = this.HasDefinitionsToResize() ? this.ReadDefinitionSizes() : [];
            if (!this.IsDraggedSizeStillSet(sizes))
            {
                this.SetDraggedSize(null);
                return;
            }

            // 2. Find the most it can be, with every star at its minimum. A grid that isn't showing has no room to go by.
            if (this.FindRoom() <= 0.0)
            {
                return;
            }

            // The other pixel sizes count as what they are set to, not as what the last layout made of them. Another splitter may
            //  have fitted its own since, and two going by each other's old sizes would take turns changing them without end.
            double shared = this.FindSharedLength(sizes);
            double fits = shared;
            for (int index = 0; index < sizes.Length; ++index)
            {
                if (sizes[index].Length.IsStar)
                {
                    fits -= (index == m_draggedSize.StarIndex) ? m_draggedSize.StarMinimum : sizes[index].Minimum;
                }
                else if (sizes[index].Length.IsAbsolute && index != m_draggedSize.Index)
                {
                    fits -= Math.Max(sizes[index].Minimum, Math.Min(sizes[index].Length.Value, sizes[index].Maximum));
                }
            }

            // 3. It only gets back what the grid has gained. Room that another splitter's drag makes is for the star there.
            fits = Math.Min(fits, m_draggedSize.Shown + Math.Max(0.0, shared - m_draggedSize.Shared));

            // 4. Set it. It never goes under what a drag could make it. XAML keeps a length as a float, so it's rounded to one here:
            //  the size read back is then the size that was set, which is how a size the app has set since is told apart.
            double smallest = Math.Min(m_draggedSize.Wanted, Math.Max(this.MinPanelSize, sizes[m_draggedSize.Index].Minimum));
            double shown = (float)Math.Clamp(fits, smallest, m_draggedSize.Wanted);
            bool isChanged = shown != m_draggedSize.Shown;
            m_draggedSize = m_draggedSize with { Shown = shown, Shared = shared };
            if (isChanged)
            {
                this.SetDefinitionLength(m_draggedSize.Index, new GridLength(shown));
            }
        }

        // ===========[ Private helpers ]=======================================
        private bool TryDetectOrientation(out bool resizesColumns)
        {
            int rowSpan = Grid.GetRowSpan(this);
            int colSpan = Grid.GetColumnSpan(this);

            // Spans more rows than columns - tall and narrow - column splitter
            if (rowSpan > colSpan)
            {
                resizesColumns = true;
                return true;
            }

            // Spans more columns than rows - wide and flat - row splitter
            if (colSpan > rowSpan)
            {
                resizesColumns = false;
                return true;
            }

            // Equal spans - use alignment as tiebreaker
            bool hStretch = (this.HorizontalAlignment == HorizontalAlignment.Stretch);
            bool vStretch = (this.VerticalAlignment == VerticalAlignment.Stretch);

            if (vStretch && !hStretch)
            {
                resizesColumns = true;
                return true;
            }

            if (hStretch && !vStretch)
            {
                resizesColumns = false;
                return true;
            }

            // Still ambiguous - use rendered size as final tiebreaker
            if (this.ActualHeight > this.ActualWidth)
            {
                resizesColumns = true;
                return true;
            }

            if (this.ActualWidth > this.ActualHeight)
            {
                resizesColumns = false;
                return true;
            }

            resizesColumns = false;
            return false;
        }

        private bool HasDefinitionsToResize()
        {
            if (m_parentGrid == null)
            {
                return false;
            }

            return m_anteriorDefinitionIndex >= 0 && m_posteriorDefinitionIndex < this.DefinitionCount;
        }

        private DefinitionSize[] ReadDefinitionSizes() => Enumerable.Range(0, this.DefinitionCount).Select(this.ReadDefinitionSize).ToArray();

        private DefinitionSize ReadDefinitionSize(int index)
        {
            if (m_resizesColumns)
            {
                ColumnDefinition column = m_parentGrid.ColumnDefinitions[index];
                return new DefinitionSize(column.Width, column.ActualWidth, column.MinWidth, column.MaxWidth);
            }

            RowDefinition row = m_parentGrid.RowDefinitions[index];
            return new DefinitionSize(row.Height, row.ActualHeight, row.MinHeight, row.MaxHeight);
        }

        // Stars share out what the pixel and Auto sizes leave, each by its value. As long as they all have their share, a length
        //  turns into a value by what one star comes to, and only the two neighbors need setting.
        //
        // A star held at its own minimum or maximum doesn't have its share, and what the others then get isn't in step with
        //  their values either (three of 1* min 400, 1* and 3* in 1000 come out as 400, 0 and 600). No value for the neighbors
        //  alone gives the lengths wanted then. Setting every star to the length it has does: they are all on their shares
        //  again, inside their limits, with nothing for the grid to even out. WPF's GridSplitter sets them all every time:
        //  https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Controls/GridSplitter.cs
        //
        // Values are scaled so that their sum stays what it was. An app that saves one of a grid's two stars as its part of that
        //  sum counts on it, and so does the share of a star that isn't counted in, below.
        private void ReadStarShares()
        {
            m_hasSetOtherStars = false;

            // 1. The usual case: every star that shows has its share
            DefinitionSize[] shown = m_sizesAtStart.Where(_size => _size.Length.IsStar && _size.Pixels > 0.0).ToArray();
            m_starsPerPixel = FindStarsPerPixel(shown);
            m_areStarsOnTheirShares = (shown.Length > 1) && AreOnTheirShares(shown, m_starsPerPixel);
            if (m_areStarsOnTheirShares)
            {
                return;
            }

            // 2. Otherwise by the stars that a drag sets
            DefinitionSize[] set = Enumerable.Range(0, m_sizesAtStart.Length).Where(this.IsStarSetByDrags).Select(_index => m_sizesAtStart[_index]).ToArray();
            m_starsPerPixel = FindStarsPerPixel(set);
            m_areStarsOnTheirShares = AreOnTheirShares(set, m_starsPerPixel);
        }

        // Zero for a star on its own: it takes what is left whatever its value, so it's left alone
        private static double FindStarsPerPixel(DefinitionSize[] stars)
        {
            double pixels = stars.Sum(_star => _star.Pixels);
            return (stars.Length > 1 && pixels > 0.0) ? stars.Sum(_star => _star.Length.Value) / pixels : 0.0;
        }

        private static bool AreOnTheirShares(DefinitionSize[] stars, double starsPerPixel)
        {
            // Layout rounds each length to whole device pixels
            const double kRoundingLength = 1.0;
            return stars.All(_star => Math.Abs(_star.Length.Value - (_star.Pixels * starsPerPixel)) <= kRoundingLength * starsPerPixel);
        }

        // The two neighbors, and every other star that has a length to be set to. One hidden or squeezed down to nothing, or
        //  close to it, keeps its value. Its length says nothing about the share it's meant to have, and with no splitter
        //  beside it, it could never get that back.
        private bool IsStarSetByDrags(int index)
        {
            DefinitionSize size = m_sizesAtStart[index];
            if (!size.Length.IsStar)
            {
                return false;
            }

            return this.IsNeighbor(index)
                || (size.Pixels >= kDefaultMinPanelSize)
                || (size.Pixels > 0.0 && (size.IsAtMaximum || size.IsHeldAtMinimum));
        }

        private bool IsNeighbor(int index) => (index == m_anteriorDefinitionIndex) || (index == m_posteriorDefinitionIndex);

        /// <summary>The length no row or column takes up, which there is when every star is at its maximum</summary>
        private double FindUnusedLength()
        {
            double length = m_resizesColumns ? m_parentGrid.ActualWidth : m_parentGrid.ActualHeight;
            return Math.Max(0.0, length - this.FindTakenLength(m_sizesAtStart));
        }

        /// <summary>
        /// How much of the pixel or Auto size after the splitter is past the end of the room the grid has, when it follows a star
        /// </summary>
        private double FindHiddenLength()
        {
            // A pixel size dragged large in a maximized window doesn't fit in the restored one. The star before it is then
            //  held at its minimum, and the end of the pixel size is cut off. Taking a drag off the whole size would only
            //  shorten the part that is cut off, and the splitter would stay where it is until that was used up.
            //
            // A size before the splitter needs none of this: the splitter sits at its end, so it moves with it either way.
            if (!m_beforeAtStart.Length.IsStar || m_afterAtStart.Length.IsStar)
            {
                return 0.0;
            }

            // Layout rounds each length to whole device pixels, so a grid that fits can come out a little over
            const double kRoundingLength = 1.0;
            double hidden = this.FindTakenLength(m_sizesAtStart) - this.FindRoom();
            return (hidden > kRoundingLength) ? hidden : 0.0;
        }

        /// <summary>The length the grid has room for, whatever its rows or columns come to</summary>
        private double FindRoom()
        {
            // The grid's own actual length doesn't show it. A panel whose content doesn't fit is arranged at the length it asked
            //  for and clipped, so the room it has is the slot its parent gave it, or its own limit where that is smaller.
            Rect slot = LayoutInformation.GetLayoutSlot(m_parentGrid);
            Thickness margin = m_parentGrid.Margin;
            return m_resizesColumns
                ? Math.Min(slot.Width - margin.Left - margin.Right, FindLengthLimit(m_parentGrid.Width, m_parentGrid.MaxWidth))
                : Math.Min(slot.Height - margin.Top - margin.Bottom, FindLengthLimit(m_parentGrid.Height, m_parentGrid.MaxHeight));
        }

        /// <summary>The length the pixel and star sizes have between them, once the Auto ones and the grid's own edges have theirs</summary>
        private double FindSharedLength(DefinitionSize[] sizes)
        {
            return this.FindRoom() - this.FindTakenLength(sizes.Select(_size => _size.Length.IsAuto ? _size : _size with { Pixels = 0.0 }).ToArray());
        }

        // A length that isn't set is NaN
        private static double FindLengthLimit(double length, double maximum) => double.IsNaN(length) ? maximum : Math.Min(length, maximum);

        /// <summary>What the rows or columns take up between them, with the grid's own spacing, padding and border</summary>
        private double FindTakenLength(DefinitionSize[] sizes)
        {
            Thickness padding = m_parentGrid.Padding;
            Thickness border = m_parentGrid.BorderThickness;
            double taken = m_resizesColumns
                ? padding.Left + padding.Right + border.Left + border.Right
                : padding.Top + padding.Bottom + border.Top + border.Bottom;

            taken += (sizes.Length - 1) * (m_resizesColumns ? m_parentGrid.ColumnSpacing : m_parentGrid.RowSpacing);
            return taken + sizes.Sum(_size => _size.Pixels);
        }

        // Only a pixel size beside a star: two stars share what there is, and two pixel sizes take up no more after a drag than before
        private void RememberDraggedSize(double delta)
        {
            if (m_beforeAtStart.Length.IsStar == m_afterAtStart.Length.IsStar)
            {
                return;
            }

            bool isPanelBefore = m_afterAtStart.Length.IsStar;
            int panelIndex = isPanelBefore ? m_anteriorDefinitionIndex : m_posteriorDefinitionIndex;
            double shown = this.ReadDefinitionSize(panelIndex).Length.Value;

            // Back where the drag started, what was remembered then still holds
            if (delta == 0.0)
            {
                this.SetDraggedSize((m_draggedSizeAtStart == null) ? null : m_draggedSizeAtStart with { Shown = shown });
                return;
            }

            // A star that is under the smallest panel size already isn't given more at the panel's cost
            DefinitionSize star = isPanelBefore ? m_afterAtStart : m_beforeAtStart;
            double starPixels = this.FindAvailableLength(star) + (isPanelBefore ? -delta : delta);
            this.SetDraggedSize(new DraggedSize(
                panelIndex,
                isPanelBefore ? m_posteriorDefinitionIndex : m_anteriorDefinitionIndex,
                Wanted: shown,
                Shown: shown,
                StarMinimum: Math.Max(star.Minimum, Math.Min(this.MinPanelSize, starPixels)),
                Shared: this.FindSharedLength(this.ReadDefinitionSizes())
            ));
        }

        private bool IsDraggedSizeStillSet(DefinitionSize[] sizes)
        {
            return m_draggedSize != null
                && m_draggedSize.Index < sizes.Length
                && m_draggedSize.StarIndex < sizes.Length
                && sizes[m_draggedSize.StarIndex].Length.IsStar
                && sizes[m_draggedSize.Index].Length == new GridLength(m_draggedSize.Shown);
        }

        private void SetDraggedSize(DraggedSize size)
        {
            m_draggedSize = size;
            this.FollowLayoutWhileNeeded();
        }

        // The grid's SizeChanged would miss it: once the star is at its minimum, a grid given less room is still arranged at the
        //  length its rows come to, so its actual size doesn't change. LayoutUpdated comes after every layout of anything in the
        //  window, so it's only followed while there is a dragged size to fit, and not by a splitter that isn't showing.
        private void FollowLayoutWhileNeeded()
        {
            bool isNeeded = m_draggedSize != null && this.IsLoaded;
            if (isNeeded == m_isFollowingLayout)
            {
                return;
            }

            m_isFollowingLayout = isNeeded;
            if (isNeeded)
            {
                this.LayoutUpdated += this.OnLayoutUpdated;
            }
            else
            {
                this.LayoutUpdated -= this.OnLayoutUpdated;
            }
        }

        private double FindRoomToShrink(DefinitionSize size)
        {
            return this.FindAvailableLength(size) - Math.Max(this.MinPanelSize, size.Minimum);
        }

        // Beside a pixel size, what a star at its maximum leaves unused goes before the star itself starts to shrink
        private double FindAvailableLength(DefinitionSize size)
        {
            return (size.Length.IsStar && size.IsAtMaximum && !this.IsBetweenStars) ? size.Pixels + m_unusedAtStart : size.Pixels;
        }

        private double FindRoomToGrow(DefinitionSize size)
        {
            // A star only follows a pixel size, so its own maximum doesn't stop that one getting smaller
            return (size.Length.IsStar && !this.IsBetweenStars) ? double.PositiveInfinity : size.Maximum - size.Pixels;
        }

        private void ResizeNonStar(int index, DefinitionSize sizeAtStart, double change)
        {
            if (!sizeAtStart.Length.IsStar)
            {
                this.SetDefinitionLength(index, new GridLength(sizeAtStart.Pixels + change));
            }
        }

        private void ResizeStars(double delta)
        {
            if (m_starsPerPixel <= 0.0)
            {
                this.OpenStarWithNoValue(m_anteriorDefinitionIndex, m_beforeAtStart, delta);
                this.OpenStarWithNoValue(m_posteriorDefinitionIndex, m_afterAtStart, -delta);
                return;
            }

            // Back where the drag started, or with only the unused length beside a star at its maximum changed so far, every star
            //  has the value it came with
            bool keepsValues = (delta == 0.0) || this.StaysAtMaximum(m_beforeAtStart, delta) || this.StaysAtMaximum(m_afterAtStart, -delta);
            this.ResizeStar(m_anteriorDefinitionIndex, m_beforeAtStart, delta, keepsValues);
            this.ResizeStar(m_posteriorDefinitionIndex, m_afterAtStart, -delta, keepsValues);
            if (m_areStarsOnTheirShares || (keepsValues && !m_hasSetOtherStars))
            {
                return;
            }

            // The grid's other stars are set to the lengths they have, or put back
            m_hasSetOtherStars = true;
            for (int index = 0; index < m_sizesAtStart.Length && index < this.DefinitionCount; ++index)
            {
                if (!this.IsNeighbor(index) && this.IsStarSetByDrags(index))
                {
                    this.ResizeStar(index, m_sizesAtStart[index], 0.0, keepsValues);
                }
            }
        }

        // A star left alone still needs a value to get any of the length a drag makes room for. It gets the most any star has.
        private void OpenStarWithNoValue(int index, DefinitionSize sizeAtStart, double change)
        {
            if (sizeAtStart.Length.IsStar && sizeAtStart.Length.Value == 0.0)
            {
                double most = m_sizesAtStart.Where(_size => _size.Length.IsStar).Max(_size => _size.Length.Value);
                double value = (change <= 0.0) ? 0.0 : (most > 0.0) ? most : 1.0;
                this.SetDefinitionLength(index, new GridLength(value, GridUnitType.Star));
            }
        }

        private void ResizeStar(int index, DefinitionSize sizeAtStart, double change, bool keepsValue)
        {
            if (sizeAtStart.Length.IsStar)
            {
                double pixels = (change == 0.0) ? sizeAtStart.Pixels : this.FindAvailableLength(sizeAtStart) + change;
                this.SetDefinitionLength(index, keepsValue ? sizeAtStart.Length : new GridLength(pixels * m_starsPerPixel, GridUnitType.Star));
            }
        }

        private bool StaysAtMaximum(DefinitionSize sizeAtStart, double change)
        {
            return sizeAtStart.Length.IsStar
                && !this.IsBetweenStars
                && sizeAtStart.IsAtMaximum
                && (this.FindAvailableLength(sizeAtStart) + change >= sizeAtStart.Pixels);
        }

        private void SetDefinitionLength(int index, GridLength length)
        {
            if (m_resizesColumns)
            {
                m_parentGrid.ColumnDefinitions[index].Width = length;
            }
            else
            {
                m_parentGrid.RowDefinitions[index].Height = length;
            }
        }

        private void UpdateCursor()
        {
            this.ProtectedCursor = m_resizesColumns
                ? InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast)
                : InputSystemCursor.Create(InputSystemCursorShape.SizeNorthSouth);
        }

        private void ApplyOrientationState()
        {
            VisualStateManager.GoToState(this, m_resizesColumns ? kState_ColumnResize : kState_RowResize, false);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// A pixel size a drag set beside a star: the size it was dragged to, the size it is set to while the grid has less room
        /// than that, the least the star is left, and the length the grid's pixel and star sizes had between them then
        /// </summary>
        private sealed record DraggedSize(int Index, int StarIndex, double Wanted, double Shown, double StarMinimum, double Shared);

        /// <summary>A row's height or a column's width: what it is set to, what that came to, and its limits</summary>
        private readonly record struct DefinitionSize(GridLength Length, double Pixels, double Minimum, double Maximum)
        {
            // Layout rounds lengths to whole device pixels, so one held at a limit can be this far from it
            private const double kRoundingLength = 1.0;

            public bool IsHeldAtMinimum => this.Minimum > 0.0 && this.Pixels < this.Minimum + kRoundingLength;
            public bool IsAtMaximum => this.Pixels > this.Maximum - kRoundingLength;
        }
    }
}
