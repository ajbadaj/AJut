namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Theming;
    using ButtonPadding = AJut.UX.Controls.AJutButton.ButtonPadding;

    // ===========[ AutoGrid ]===================================================
    // A grid that adds rows and columns as widgets come in, the GTK twin of WPF's AutoGrid: each
    // child takes the next cell, across a row or down a column, wrapping at FixedColumnCount or
    // FixedRowCount, and with AddColumnResizers or AddRowResizers a resizer between each pair of
    // columns or rows can be dragged to trade space between them. The rules are AJut.UX's
    // AutoGridLayout, shared with every stack's AutoGrid.
    //
    // Each child fills its cell. The columns and rows share the grid's inside by their shares, each at
    // least MinElementWidth or MinElementHeight long, and at least as long as the least any child in
    // it can be, since GTK gives no widget less than that. The grid asks for the room its widest
    // children want in each column, and its tallest in each row. Laid out, the rows and columns share
    // whatever room it gets by their shares.
    //
    // A child that isn't visible keeps its cell and wants no room. One past the last cell of a grid
    // with both counts fixed isn't shown (GetIsInRange says which). Where text runs right to left,
    // column 0 is on the right.
    //
    // The resizers take ThemedColorKeys.Splitter_Divider, ThemedSplitView's divider color, and the
    // border at the grid's edge ThemedColorKeys.AutoGrid_Border unless another key is set.
    [GObject.Subclass<CustomWidget>]
    public partial class AutoGrid : CustomWidget
    {
        private const double kResizerGrabLength = 6.0;

        private readonly AutoGridAxis m_rows = new AutoGridAxis();
        private readonly AutoGridAxis m_columns = new AutoGridAxis();
        private readonly AutoGridResizers m_resizers = AutoGridResizers.New();
        private int m_fixedColumnCount = AutoGridLayout.kUnlimited;
        private int m_fixedRowCount = AutoGridLayout.kUnlimited;
        private eAutoPopulationOrder m_autoPopulationOrder = eAutoPopulationOrder.ColumnsFirst;
        private bool m_shrinkToUtilizedCount;
        private double m_sizerLength = AutoGridLayout.kDefaultSizerLength;
        private ButtonPadding m_padding;
        private ButtonPadding m_borderThickness;
        private string m_borderColorKey = ThemedColorKeys.AutoGrid_Border;
        private bool m_isEnabled = true;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static AutoGrid New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // GTK offers a click to the last child first, so this one stays after the cells
            m_resizers.SetParent(this);
        }

        // ===========[ Properties ]============================================
        /// <summary>How many columns a row holds before the next row starts. <see cref="AutoGridLayout.kUnlimited"/> (the default) never wraps.</summary>
        public int FixedColumnCount
        {
            get => m_fixedColumnCount;
            set
            {
                m_fixedColumnCount = value;
                this.QueueResize();
            }
        }

        /// <summary>How many rows a column holds before the next column starts. <see cref="AutoGridLayout.kUnlimited"/> (the default) never wraps.</summary>
        public int FixedRowCount
        {
            get => m_fixedRowCount;
            set
            {
                m_fixedRowCount = value;
                this.QueueResize();
            }
        }

        /// <summary>Whether children fill a row before the next (the default) or a column before the next</summary>
        public eAutoPopulationOrder AutoPopulationOrder
        {
            get => m_autoPopulationOrder;
            set
            {
                m_autoPopulationOrder = value;
                this.QueueResize();
            }
        }

        /// <summary>With both counts fixed: whether the grid has only the rows and columns its children use, rather than all of them</summary>
        public bool ShrinkRowColumnsToUtilizedElementCount
        {
            get => m_shrinkToUtilizedCount;
            set
            {
                m_shrinkToUtilizedCount = value;
                this.QueueResize();
            }
        }

        /// <summary>Whether a resizer sits between each pair of columns</summary>
        public bool AddColumnResizers
        {
            get => m_columns.HasResizers;
            set
            {
                m_columns.HasResizers = value;
                this.QueueDraw();
            }
        }

        /// <summary>Whether a resizer sits between each pair of rows</summary>
        public bool AddRowResizers
        {
            get => m_rows.HasResizers;
            set
            {
                m_rows.HasResizers = value;
                this.QueueDraw();
            }
        }

        /// <summary>How thick a resizer is drawn, in pixels. 2 unless set.</summary>
        public double SizerLength
        {
            get => m_sizerLength;
            set
            {
                m_sizerLength = Math.Max(0.0, value);
                this.QueueDraw();
            }
        }

        /// <summary>The narrowest a column is laid out or dragged to, in pixels, when nothing in it needs more. 10 unless set.</summary>
        public double MinElementWidth
        {
            get => m_columns.MinElementLength;
            set
            {
                m_columns.MinElementLength = Math.Max(0.0, value);
                this.QueueResize();
            }
        }

        /// <summary>The shortest a row is laid out or dragged to, in pixels, when nothing in it needs more. 10 unless set.</summary>
        public double MinElementHeight
        {
            get => m_rows.MinElementLength;
            set
            {
                m_rows.MinElementLength = Math.Max(0.0, value);
                this.QueueResize();
            }
        }

        /// <summary>Space between the border and the cells, on each side</summary>
        public ButtonPadding Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// How thick the border at the grid's edge is on each side, in pixels. The cells sit inside it, and inside the
        /// <see cref="Padding"/> within it, as in WPF's AutoGrid. Zero (the default) is no border.
        /// </summary>
        public ButtonPadding BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.QueueResize();
            }
        }

        /// <summary>
        /// The <see cref="ThemedColors"/> key the border is drawn in, WPF's AutoGrid.BorderBrush: the common border color by
        /// default. Null draws no border, whatever its thickness.
        /// </summary>
        public string BorderColorKey
        {
            get => m_borderColorKey;
            set
            {
                m_borderColorKey = value;
                this.QueueDraw();
            }
        }

        /// <summary>Whether the resizers can be dragged. The children's own state is left to them, where making the grid insensitive takes them with it.</summary>
        public bool Enabled
        {
            get => m_isEnabled;
            set
            {
                m_isEnabled = value;
                if (!value)
                {
                    this.EndResizerDrag();
                }
            }
        }

        /// <summary>Each row's share of the grid's height; they sum to 1. A drag or a target share changes them at once.</summary>
        public IReadOnlyList<double> RowShares => m_rows.Shares;

        /// <summary>Each column's share of the grid's width; they sum to 1. A drag or a target share changes them at once.</summary>
        public IReadOnlyList<double> ColumnShares => m_columns.Shares;

        /// <summary>The widgets in the grid's cells, in cell order</summary>
        public Gtk.Widget[] GridChildren
        {
            get
            {
                var children = new List<Gtk.Widget>();
                for (Gtk.Widget child = this.GetFirstChild(); child != null; child = child.GetNextSibling())
                {
                    if (child != m_resizers)
                    {
                        children.Add(child);
                    }
                }

                return children.ToArray();
            }
        }

        private bool IsRightToLeft => this.GetDirection() == Gtk.TextDirection.Rtl;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Adds a widget in the next cell</summary>
        public void Append (Gtk.Widget child) => child.InsertBefore(this, m_resizers);

        /// <summary>Takes a widget out, and those after it each move up a cell. Does nothing for one that isn't in the grid.</summary>
        public void Remove (Gtk.Widget child)
        {
            if ((child != m_resizers) && (child.GetParent() == this))
            {
                child.Unparent();
            }
        }

        /// <summary>Whether <paramref name="child"/> has a cell; false for one past the last cell of a grid with both counts fixed, or for a widget that isn't in the grid</summary>
        public bool GetIsInRange (Gtk.Widget child)
        {
            int index = Array.IndexOf(this.GridChildren, child);
            return (index >= 0) && this.TryGetCell(index, out _, out _);
        }

        /// <summary>
        /// Gives one row and one column a share of the grid, spreading the difference over the others, as WPF's AutoGrid
        /// does. -1 for either leaves that axis as it is, and 0 for either changes nothing.
        /// </summary>
        public void SetTargetSizePercentageFor (int targetRow, int targetColumn, double newRowSizePercent, double newColumnWidthPercent)
        {
            if ((newRowSizePercent == 0.0) || (newColumnWidthPercent == 0.0))
            {
                return;
            }

            // A row or column a child added since the last layout has needs to be there to take a share
            this.UpdateTrackCounts(this.GridChildren.Length);
            m_rows.SetShare(targetRow, newRowSizePercent);
            m_columns.SetShare(targetColumn, newColumnWidthPercent);
            this.QueueResize();
        }

        /// <summary>Gives one row and one column the share a size in pixels is of the grid at its last layout, as WPF's AutoGrid does</summary>
        public void SetTargetFixedSizeFor (int targetRow, int targetColumn, double width, double height)
        {
            if ((width == 0.0) || (height == 0.0))
            {
                return;
            }

            this.SetTargetSizePercentageFor(
                targetRow,
                targetColumn,
                AutoGridLayout.ShareOfLength(height, m_rows.TotalLength),
                AutoGridLayout.ShareOfLength(width, m_columns.TotalLength)
            );
        }

        /// <summary>Adds a widget at a place among the cells, for the repeater, which keeps its own at the front</summary>
        internal void Insert (int index, Gtk.Widget child)
        {
            Gtk.Widget[] children = this.GridChildren;
            child.InsertBefore(this, (index < children.Length) ? children[index] : m_resizers);
        }

        internal bool IsOnResizer (double x, double y, out bool isColumnResizer) => this.FindResizer(x, y, out isColumnResizer) >= 0;

        internal bool BeginResizerDrag (double x, double y)
        {
            int index = this.FindResizer(x, y, out bool isColumnResizer);
            if (index < 0)
            {
                return false;
            }

            Inside inside = this.FindInside(this.GetWidth(), this.GetHeight());
            if (isColumnResizer)
            {
                m_columns.BeginDrag(index, this.ToColumnPosition(x, inside));
            }
            else
            {
                m_rows.BeginDrag(index, y - inside.Y);
            }

            return true;
        }

        internal void ContinueResizerDrag (double x, double y)
        {
            Inside inside = this.FindInside(this.GetWidth(), this.GetHeight());
            bool movedColumn = m_columns.ContinueDrag(this.ToColumnPosition(x, inside));
            bool movedRow = m_rows.ContinueDrag(y - inside.Y);
            if (movedColumn || movedRow)
            {
                this.QueueResize();
            }
        }

        internal void EndResizerDrag ()
        {
            m_columns.EndDrag();
            m_rows.EndDrag();
        }

        // Wrapping text makes a cell taller as its column gets narrower
        protected override Gtk.SizeRequestMode OnGetRequestMode ()
        {
            bool dependsOnWidth = this.GridChildren.Any(child => child.ShouldLayout() && (child.GetRequestMode() != Gtk.SizeRequestMode.ConstantSize));
            return dependsOnWidth ? Gtk.SizeRequestMode.HeightForWidth : Gtk.SizeRequestMode.ConstantSize;
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            Gtk.Widget[] children = this.GridChildren;
            this.UpdateTrackCounts(children.Length);
            this.MeasureColumns(children, out int[] columnMinimums, out int[] columnNaturals);
            if (orientation == Gtk.Orientation.Horizontal)
            {
                int insetAcross = this.FindInsetAcross();
                minimum = columnMinimums.Sum() + insetAcross;
                natural = columnNaturals.Sum() + insetAcross;
                return;
            }

            int[] columnWidths = (forSize >= 0) ? m_columns.Measure(forSize - this.FindInsetAcross(), columnMinimums) : null;
            this.MeasureRows(children, columnWidths, out int[] rowMinimums, out int[] rowNaturals);
            int insetDown = this.FindInsetDown();
            minimum = rowMinimums.Sum() + insetDown;
            natural = rowNaturals.Sum() + insetDown;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            // 1. Share the room inside the border and padding out between the columns, then the rows
            Gtk.Widget[] children = this.GridChildren;
            this.UpdateTrackCounts(children.Length);
            Inside inside = this.FindInside(width, height);
            this.MeasureColumns(children, out int[] columnMinimums, out _);
            int[] columnWidths = m_columns.Measure(inside.Width, columnMinimums);
            this.MeasureRows(children, columnWidths, out int[] rowMinimums, out _);
            m_columns.Arrange(inside.Width, columnMinimums);
            m_rows.Arrange(inside.Height, rowMinimums);

            // 2. Each child fills its cell, and one with no cell isn't shown
            for (int index = 0; index < children.Length; ++index)
            {
                bool isInRange = this.TryGetCell(index, out int row, out int column);
                children[index].SetChildVisible(isInRange);
                if (isInRange && children[index].ShouldLayout())
                {
                    AutoGridAxis.Span across = m_columns.GetTrack(column);
                    AutoGridAxis.Span down = m_rows.GetTrack(row);
                    using (Graphene.Point topLeft = SnapshotXT.MakePoint(this.ToX(across, inside), inside.Y + down.Start))
                    {
                        children[index].Allocate((int)across.Length, (int)down.Length, -1, Gsk.Transform.New().Translate(topLeft));
                    }
                }
            }

            // 3. What takes the pointer on the resizers covers all of it. GTK wants every child measured before it is placed.
            m_resizers.Measure(Gtk.Orientation.Horizontal, -1, out _, out _, out _, out _);
            m_resizers.Allocate(width, height, -1, null);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            foreach (Gtk.Widget child in this.GridChildren)
            {
                this.SnapshotChild(child, snapshot);
            }

            this.DrawBorder(snapshot);
            Inside inside = this.FindInside(this.GetWidth(), this.GetHeight());
            for (int index = 0; index < m_columns.ResizerCount; ++index)
            {
                AutoGridAxis.Span across = m_columns.GetResizer(index, m_sizerLength);
                snapshot.AppendThemedBox(ThemedColorKeys.Splitter_Divider, this.ToX(across, inside), inside.Y, across.Length, m_rows.TotalLength);
            }

            for (int index = 0; index < m_rows.ResizerCount; ++index)
            {
                AutoGridAxis.Span down = m_rows.GetResizer(index, m_sizerLength);
                snapshot.AppendThemedBox(ThemedColorKeys.Splitter_Divider, inside.X, inside.Y + down.Start, m_columns.TotalLength, down.Length);
            }
        }

        // ===========[ Helper Methods ]========================================
        private bool TryGetCell (int childIndex, out int row, out int column)
        {
            return AutoGridLayout.TryGetCell(childIndex, m_fixedRowCount, m_fixedColumnCount, m_autoPopulationOrder, out row, out column);
        }

        private void UpdateTrackCounts (int childCount)
        {
            AutoGridLayout.TrackCounts counts = AutoGridLayout.ComputeTrackCounts(
                childCount,
                m_fixedRowCount,
                m_fixedColumnCount,
                m_autoPopulationOrder,
                m_shrinkToUtilizedCount
            );
            m_rows.SetCount(counts.Rows);
            m_columns.SetCount(counts.Columns);
        }

        private void MeasureColumns (Gtk.Widget[] children, out int[] minimums, out int[] naturals)
        {
            var childMinimums = new int[m_columns.Count];
            var childNaturals = new int[m_columns.Count];
            for (int index = 0; index < children.Length; ++index)
            {
                if (children[index].ShouldLayout() && this.TryGetCell(index, out _, out int column))
                {
                    children[index].Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out int natural, out _, out _);
                    childMinimums[column] = Math.Max(childMinimums[column], minimum);
                    childNaturals[column] = Math.Max(childNaturals[column], natural);
                }
            }

            minimums = m_columns.RaiseToMinimum(childMinimums);
            naturals = m_columns.RaiseToMinimum(childNaturals);
        }

        /// <param name="columnWidths">How wide each column will be, or null when that isn't settled</param>
        private void MeasureRows (Gtk.Widget[] children, int[] columnWidths, out int[] minimums, out int[] naturals)
        {
            var childMinimums = new int[m_rows.Count];
            var childNaturals = new int[m_rows.Count];
            for (int index = 0; index < children.Length; ++index)
            {
                if (children[index].ShouldLayout() && this.TryGetCell(index, out int row, out int column))
                {
                    children[index].Measure(Gtk.Orientation.Vertical, columnWidths?[column] ?? -1, out int minimum, out int natural, out _, out _);
                    childMinimums[row] = Math.Max(childMinimums[row], minimum);
                    childNaturals[row] = Math.Max(childNaturals[row], natural);
                }
            }

            minimums = m_rows.RaiseToMinimum(childMinimums);
            naturals = m_rows.RaiseToMinimum(childNaturals);
        }

        // Each side of the border is its own band at the grid's edge, so uneven sides draw the way WPF's AutoGrid draws them
        private void DrawBorder (Gtk.Snapshot snapshot)
        {
            if (m_borderColorKey == null)
            {
                return;
            }

            ButtonPadding border = m_borderThickness;
            int width = this.GetWidth();
            int height = this.GetHeight();
            double middleHeight = height - border.Top - border.Bottom;
            _Band(0.0, 0.0, width, border.Top);
            _Band(0.0, height - border.Bottom, width, border.Bottom);
            _Band(0.0, border.Top, border.Left, middleHeight);
            _Band(width - border.Right, border.Top, border.Right, middleHeight);

            void _Band (double x, double y, double bandWidth, double bandHeight)
            {
                if ((bandWidth > 0.0) && (bandHeight > 0.0))
                {
                    snapshot.AppendThemedBox(m_borderColorKey, x, y, bandWidth, bandHeight);
                }
            }
        }

        private int FindInsetAcross () => (int)Math.Ceiling(m_padding.Left + m_borderThickness.Left + m_padding.Right + m_borderThickness.Right);
        private int FindInsetDown () => (int)Math.Ceiling(m_padding.Top + m_borderThickness.Top + m_padding.Bottom + m_borderThickness.Bottom);

        private Inside FindInside (int width, int height) => new Inside(
            m_padding.Left + m_borderThickness.Left,
            m_padding.Top + m_borderThickness.Top,
            Math.Max(0, width - this.FindInsetAcross()),
            Math.Max(0, height - this.FindInsetDown())
        );

        // From a stretch of the columns to where it starts in the grid, mirrored where text runs right to left
        private double ToX (AutoGridAxis.Span across, Inside inside)
        {
            return inside.X + (this.IsRightToLeft ? inside.Width - across.Start - across.Length : across.Start);
        }

        // And the other way, from a point in the grid
        private double ToColumnPosition (double x, Inside inside)
        {
            double position = x - inside.X;
            return this.IsRightToLeft ? inside.Width - position : position;
        }

        // The resizer at a point, column resizers first where the two cross, or -1 for none
        private int FindResizer (double x, double y, out bool isColumnResizer)
        {
            isColumnResizer = false;
            if (!m_isEnabled)
            {
                return -1;
            }

            Inside inside = this.FindInside(this.GetWidth(), this.GetHeight());
            double across = this.ToColumnPosition(x, inside);
            double down = y - inside.Y;
            if ((down >= 0.0) && (down <= m_rows.TotalLength))
            {
                int column = m_columns.FindResizerAt(across, m_sizerLength, kResizerGrabLength);
                if (column >= 0)
                {
                    isColumnResizer = true;
                    return column;
                }
            }

            bool isAcrossRows = (across >= 0.0) && (across <= m_columns.TotalLength);
            return isAcrossRows ? m_rows.FindResizerAt(down, m_sizerLength, kResizerGrabLength) : -1;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>The box the cells share: the grid's, inside its border and padding</summary>
        private readonly record struct Inside (double X, double Y, int Width, int Height);
    }
}
