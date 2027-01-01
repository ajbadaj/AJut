namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.Storage;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // Dragging rows to reorder or reparent them. FlatTreeDragDropManager decides where a drop lands; this finds the row under the
    // pointer for it, draws the answer, and does the move. A row never leaves its tree, so this follows the pointer itself with a
    // Gtk.GestureDrag. GTK's own drag and drop is for carrying something from one widget to another.
    //
    // A drag starts once the pointer has gone far enough from the press. Until then the press can still be a click. From then on it
    // is the drag's alone, so letting go selects nothing. A selected row takes the whole selection along, and another goes alone.
    // Escape puts everything back.
    public partial class FlatTreeListView
    {
        private FlatTreeItem m_pressedItem;
        private FlatTreeItem[] m_draggedItems;
        private FlatTreeDropTarget m_dropTarget;
        private DropMark m_dropMark;
        private FlatTreeRow m_highlightedParent;
        private Pango.Layout m_dragGhostText;
        private Gtk.GestureDrag m_drag;
        private uint m_dragTick;
        private double m_dragX;
        private double m_dragY;

        // ===========[ Setup/Construction/Teardown ]===========================
        private void InitializeDragDrop ()
        {
            m_drag = Gtk.GestureDrag.New();
            m_drag.OnDragBegin += WeakRelay.For<FlatTreeListView, Gtk.GestureDrag, Gtk.GestureDrag.DragBeginSignalArgs>(this, OnPointerPressed);
            m_drag.OnDragUpdate += WeakRelay.For<FlatTreeListView, Gtk.GestureDrag, Gtk.GestureDrag.DragUpdateSignalArgs>(this, OnPointerDragged);
            m_drag.OnDragEnd += WeakRelay.For<FlatTreeListView, Gtk.GestureDrag, Gtk.GestureDrag.DragEndSignalArgs>(this, OnPointerReleased);
            m_drag.OnCancel += WeakRelay.For<FlatTreeListView, Gtk.Gesture, Gtk.Gesture.CancelSignalArgs>(this, OnPointerTakenOver);
            m_list.AddController(m_drag);
        }

        // ===========[ Events ]================================================
        private static void OnPointerPressed (FlatTreeListView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragBeginSignalArgs e)
        {
            self.m_pressedItem = null;

            // A finger scrolls the list
            if (self.IsDragDropReorderEnabled && (drag.GetDevice()?.GetSource() != Gdk.InputSource.Touchscreen))
            {
                FlatTreeItem item = self.FindDragHandle(e.StartX, e.StartY);
                if ((item != null) && self.CanStartDrag(item))
                {
                    self.m_pressedItem = item;
                }
            }
        }

        private static void OnPointerDragged (FlatTreeListView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragUpdateSignalArgs e)
        {
            if (!drag.GetStartPoint(out double startX, out double startY))
            {
                return;
            }

            self.m_dragX = startX + e.OffsetX;
            self.m_dragY = startY + e.OffsetY;
            if (self.m_draggedItems == null)
            {
                if ((self.m_pressedItem == null)
                    || !self.m_list.DragCheckThreshold((int)startX, (int)startY, (int)self.m_dragX, (int)self.m_dragY))
                {
                    return;
                }

                drag.SetState(Gtk.EventSequenceState.Claimed);
                self.BeginDrag();
            }

            self.UpdateDropTarget();
        }

        // The drop lands exactly where the line last said it would. It is never worked out again here, so what was shown and what is
        //  done can't come apart.
        private static void OnPointerReleased (FlatTreeListView self, Gtk.GestureDrag drag, Gtk.GestureDrag.DragEndSignalArgs e)
        {
            FlatTreeItem[] dragged = self.m_draggedItems;
            FlatTreeDropTarget target = self.m_dropTarget;
            self.CancelDrag();
            if ((dragged != null) && (target != null) && target.IsValid)
            {
                self.CompleteDrop(dragged, target);
            }
        }

        private static void OnPointerTakenOver (FlatTreeListView self, Gtk.Gesture drag, Gtk.Gesture.CancelSignalArgs e) => self.CancelDrag();

        // Every frame of a drag: near the top or the bottom the list scrolls, whether or not the pointer moves
        private bool OnDragTick (Gtk.Widget list, Gdk.FrameClock clock)
        {
            const double kScrollEdge = 24.0;
            const double kLongestScrollStep = 12.0;

            double step = FlatTreeDragDropManager.ComputeAutoScrollStep(m_dragY, m_list.GetHeight(), kScrollEdge, kLongestScrollStep);
            if (step != 0.0)
            {
                Gtk.Adjustment scroll = m_scroll.GetVadjustment();
                scroll.SetValue(scroll.GetValue() + step);
                this.UpdateDropTarget();
            }

            return GLib.Constants.SOURCE_CONTINUE;
        }

        // ===========[ Properties ]============================================
        internal bool IsDragging => m_draggedItems != null;

        // ===========[ Helper Methods ]========================================
        private bool CanStartDrag (FlatTreeItem item)
        {
            // Roots never drag: a row at depth 0 has nowhere above it to go
            return this.IsDragDropReorderEnabled
                && item.TreeDepth > 0
                && !item.IsFalseRoot
                && (this.CanDragItem == null || this.CanDragItem(item.Source));
        }

        // The item whose row a press can pick up, or null. A press on something in the row that takes the keyboard (an entry, a
        //  button) is meant for that thing, and dragging it is too: selecting text, say.
        private FlatTreeItem FindDragHandle (double x, double y)
        {
            for (Gtk.Widget at = m_list.Pick(x, y, Gtk.PickFlags.Default); (at != null) && (at != m_list); at = at.GetParent())
            {
                if (at is FlatTreeRow row)
                {
                    return row.Item;
                }

                if (at.GetFocusable() || (at is FlatTreeExpander))
                {
                    return null;
                }
            }

            return null;
        }

        private void BeginDrag ()
        {
            var dragged = new List<FlatTreeItem>();
            if (m_pressedItem.IsSelected)
            {
                foreach (FlatTreeItem selected in m_selectedItems)
                {
                    if (this.CanStartDrag(selected))
                    {
                        dragged.Add(selected);
                    }
                }
            }
            else
            {
                dragged.Add(m_pressedItem);
            }

            m_draggedItems = dragged.ToArray();
            m_dragGhostText = this.CreatePangoLayout(this.MakeDragGhostText());

            // Held by GTK, and the tree with it, only until the drag ends
            m_dragTick = m_list.AddTickCallback(this.OnDragTick);
        }

        /// <summary>Ends a drag with nothing moved. False if there was none.</summary>
        private bool CancelDrag ()
        {
            m_pressedItem = null;
            if (m_draggedItems == null)
            {
                return false;
            }

            m_draggedItems = null;
            m_dragGhostText = null;
            m_list.RemoveTickCallback(m_dragTick);
            this.ShowDropMark(FlatTreeDropTarget.Invalid, null);
            return true;
        }

        // What the drag ghost says: one row's text, by DragGhostTextFactory or its source's ToString, or how many rows go
        private string MakeDragGhostText ()
        {
            if (m_draggedItems.Length != 1)
            {
                return $"{m_draggedItems.Length} items";
            }

            FlatTreeItem item = m_draggedItems[0];
            return this.DragGhostTextFactory?.Invoke(item) ?? item.Source?.ToString() ?? "Item";
        }

        private void UpdateDropTarget ()
        {
            // 1. The row under the pointer, and how far down it. Past the last row is that row's bottom edge, as on WinUI3.
            int hoverIndex = m_store.Count - 1;
            double yFraction = 1.0;
            double y = Math.Clamp(m_dragY, 0.0, Math.Max(0.0, m_list.GetHeight() - 1.0));
            double x = m_dragX - m_rowContentInset;
            foreach (FlatTreeRow row in m_shownRows)
            {
                RowPlace place = this.FindPlace(row);
                if ((y >= place.Top) && (y < place.Bottom))
                {
                    hoverIndex = m_store.IndexOf(row.Item);
                    yFraction = (y - place.Top) / (place.Bottom - place.Top);
                    x = m_dragX - place.Left;
                    break;
                }
            }

            // 2. Where a drop there would land
            FlatTreeDropTarget target = FlatTreeDragDropManager.ComputeDropTarget(m_store, m_draggedItems, hoverIndex, yFraction, x, m_treeDepthIndentSize, m_siblingDisplayOrder);
            if (!FlatTreeDragDropManager.ValidateDropTarget(m_draggedItems, target, this.CanDropItem))
            {
                target = FlatTreeDropTarget.Invalid;
            }

            this.ShowDropMark(target, FlatTreeDragDropManager.ComputeInsertionLine(m_store, target, hoverIndex, yFraction, m_siblingDisplayOrder));
        }

        // The line starts where the content of a row at the target's depth does, and a dashed L runs to it from the new parent's
        //  chevron, which is highlighted: the same pieces and rules as the WinUI3 tree's
        private void ShowDropMark (FlatTreeDropTarget target, FlatTreeInsertionLine line)
        {
            m_dropTarget = target;
            m_dropMark = null;
            FlatTreeRow parentRow = null;
            if (line != null)
            {
                int parentIndex = FlatTreeDragDropManager.FindParentStoreIndex(m_store, target);
                parentRow = (parentIndex >= 0) ? this.FindShownRow(m_store[parentIndex]) : null;

                double left = m_rowContentInset - m_scroll.GetHadjustment().GetValue();
                double lineX = left + (target.TargetDepth * m_treeDepthIndentSize) + FlatTreeExpander.kSize;
                double anchorX = left + ((target.TargetDepth - 1) * m_treeDepthIndentSize) + (FlatTreeExpander.kSize / 2.0);

                // A parent with no row on show is above the ones that have, so its line comes in from the top
                double anchorY = 0.0;
                if (parentRow != null)
                {
                    using (Graphene.Point anchor = FlatTreeExpander.MakeConnectorAnchor(m_store[parentIndex].IsExpanded))
                    {
                        if (parentRow.Expander.ComputePoint(m_list, anchor, out Graphene.Point inList))
                        {
                            using (inList)
                            {
                                anchorX = inList.X;
                                anchorY = inList.Y;
                            }
                        }
                    }
                }

                // The gap can be out of sight as well, when the pointer is moved left to a depth whose last row is far down. The
                //  connector then runs off that way.
                double lineY = m_list.GetHeight() * 2.0;
                FlatTreeRow lineRow = this.FindShownRow(m_store[line.Row]);
                if (lineRow != null)
                {
                    RowPlace place = this.FindPlace(lineRow);
                    lineY = line.IsBelowRow ? place.Bottom : place.Top;
                }

                m_dropMark = new DropMark(lineX, lineY, parentIndex >= 0, anchorX, anchorY);
            }

            if (m_highlightedParent != parentRow)
            {
                if (m_highlightedParent != null)
                {
                    m_highlightedParent.Expander.IsHighlighted = false;
                }

                m_highlightedParent = parentRow;
            }

            if (m_highlightedParent != null)
            {
                m_highlightedParent.Expander.IsHighlighted = true;
            }

            this.QueueDraw();
        }

        private void CompleteDrop (FlatTreeItem[] dragged, FlatTreeDropTarget target)
        {
            var sources = new IObservableTreeNode[dragged.Length];
            for (int index = 0; index < sources.Length; ++index)
            {
                sources[index] = dragged[index].Source;
            }

            var args = new FlatTreeReorderEventArgs(sources, target.TargetParent, target.InsertIndex);
            this.DragDropReorderRequested?.Invoke(this, args);
            if (!args.Cancel)
            {
                FlatTreeDragDropManager.ExecuteReorder(sources, target);
            }
        }

        private FlatTreeRow FindShownRow (FlatTreeItem item)
        {
            foreach (FlatTreeRow row in m_shownRows)
            {
                if (row.Item == item)
                {
                    return row;
                }
            }

            return null;
        }

        // GTK has no way to ask a list where one of its rows is, or which row is at a point, so each row is asked for itself
        private RowPlace FindPlace (FlatTreeRow row)
        {
            using (Graphene.Point topLeft = SnapshotXT.MakePoint(0.0, 0.0))
            {
                if (!row.ComputePoint(m_list, topLeft, out Graphene.Point inList))
                {
                    return default;
                }

                using (inList)
                {
                    return new RowPlace(inList.X, inList.Y, inList.Y + row.GetHeight());
                }
            }
        }

        // The drop and the ghost, over the rows and cut off at the list's edges
        private void SnapshotDrag (Gtk.Snapshot snapshot)
        {
            if (m_draggedItems == null)
            {
                return;
            }

            int inset = this.ListInset;
            using (Graphene.Point listCorner = SnapshotXT.MakePoint(inset, inset))
            using (Graphene.Rect listBounds = SnapshotXT.MakeRect(0.0, 0.0, m_scroll.GetWidth(), m_scroll.GetHeight()))
            {
                snapshot.Save();
                snapshot.Translate(listCorner);
                snapshot.PushClip(listBounds);
                if (m_dropMark != null)
                {
                    this.SnapshotDropMark(snapshot);
                }

                this.SnapshotDragGhost(snapshot);
                snapshot.Pop();
                snapshot.Restore();
            }
        }

        private void SnapshotDropMark (Gtk.Snapshot snapshot)
        {
            // The connector is WinUI3's: 2 thick, and drawn at 0.8 on top of its key's own 0.5
            const double kLineThickness = 3.0;
            const double kLineEndInset = 4.0;
            const float kConnectorThickness = 2.0f;
            const double kConnectorOpacity = 0.8;
            const float kConnectorDash = 4.0f;
            const float kConnectorGap = 3.0f;

            // 1. The line
            double lineWidth = Math.Max(0.0, m_scroll.GetWidth() - m_dropMark.LineX - kLineEndInset);
            using (Graphene.Rect line = SnapshotXT.MakeRect(m_dropMark.LineX, m_dropMark.LineY - (kLineThickness / 2.0), lineWidth, kLineThickness))
            using (Gdk.RGBA lineColor = ThemedColors.Get(AJutThemeKeys.FlatTree_DragInsertionLine).ToRgba())
            {
                snapshot.AppendColor(lineColor, line);
            }

            if (!m_dropMark.HasConnector)
            {
                return;
            }

            // 2. The connector, down from the parent's chevron and across to the line
            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                builder.MoveTo((float)m_dropMark.AnchorX, (float)Math.Min(m_dropMark.AnchorY, m_dropMark.LineY));
                builder.LineTo((float)m_dropMark.AnchorX, (float)Math.Max(m_dropMark.AnchorY, m_dropMark.LineY));
                builder.LineTo((float)m_dropMark.LineX, (float)Math.Max(m_dropMark.AnchorY, m_dropMark.LineY));
                using (Gsk.Path connector = builder.ToPath())
                using (Gsk.Stroke stroke = Gsk.Stroke.New(kConnectorThickness))
                using (Gdk.RGBA connectorColor = ThemedColors.Get(AJutThemeKeys.FlatTree_DragParentConnector).ToRgba())
                {
                    stroke.SetLineJoin(Gsk.LineJoin.Round);
                    stroke.SetDash([kConnectorDash, kConnectorGap]);
                    snapshot.PushOpacity(kConnectorOpacity);
                    snapshot.AppendStroke(connector, stroke, connectorColor);
                    snapshot.Pop();
                }
            }
        }

        // The label beside the pointer that says what is being dragged, faded as one
        private void SnapshotDragGhost (Gtk.Snapshot snapshot)
        {
            const double kPointerGap = 12.0;
            const double kPaddingX = 8.0;
            const double kPaddingY = 4.0;
            const double kCornerRadius = 4.0;
            const double kBorderThickness = 1.0;
            const double kOpacity = 0.65;

            m_dragGhostText.GetPixelSize(out int textWidth, out int textHeight);
            double width = textWidth + (2.0 * (kPaddingX + kBorderThickness));
            double height = textHeight + (2.0 * (kPaddingY + kBorderThickness));
            using (Graphene.Point corner = SnapshotXT.MakePoint(m_dragX + kPointerGap, m_dragY - (height / 2.0)))
            {
                snapshot.Save();
                snapshot.Translate(corner);
                snapshot.PushOpacity(kOpacity);
                snapshot.AppendRoundedSurface(width, height, kCornerRadius, ThemedColors.Get(AJutThemeKeys.FlatTree_DragGhostBackground), ThemedColors.Get(AJutThemeKeys.FlatTree_DragGhostBorderBrush), kBorderThickness);
                snapshot.AppendText(m_dragGhostText, kPaddingX + kBorderThickness, kPaddingY + kBorderThickness, ThemedColors.Get(AJutThemeKeys.FlatTree_DragGhostForeground));
                snapshot.Pop();
                snapshot.Restore();
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>Where a row is in the list's visible area, which can be above or below what shows</summary>
        private readonly record struct RowPlace (double Left, double Top, double Bottom);

        /// <summary>What a drop would do, as it is drawn: the line it lands on, and the new parent's chevron the connector runs from. In the list's visible area.</summary>
        private sealed record DropMark (double LineX, double LineY, bool HasConnector, double AnchorX, double AnchorY);
    }
}
