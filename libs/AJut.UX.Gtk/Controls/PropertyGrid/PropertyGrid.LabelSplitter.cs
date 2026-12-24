namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.PropertyInteraction;
    using AJut.UX.Theming;

    // ===========[ PropertyGrid: label splitter ]==============================
    // With the pointer on a row's label within PropertyGridRowRules.kLabelSplitterHitDistance of the
    // boundary between the label and its editor, a line shows on the boundary. Dragging it sets
    // LabelColumnWidth, and double clicking it fits LabelColumnWidth to the labels on screen.
    //
    // The line is only drawn, over the rows, and there is no widget to press. The grid hears the
    // pointer and presses on their way down to the rows, and takes a press for itself when it is
    // near a boundary. Any other goes on to the row, and nothing on the editor side is ever taken.
    public partial class PropertyGrid
    {
        private const string kResizeCursor = "col-resize";

        // In the grid's coordinates: where the boundary under the pointer is, or null with no line showing, the label column width
        // that boundary stands for, and where the drag in progress started
        private double? m_labelSplitterBoundaryX;
        private double m_labelSplitterColumnWidth;
        private double m_labelSplitterDragStartX;
        private double m_labelSplitterDragStartBoundaryX;
        private double m_labelSplitterDragStartWidth;
        private bool m_isDraggingLabelSplitter;

        // ===========[ Setup/Construction/Teardown ]===========================
        private void InitializeLabelSplitter ()
        {
            Gtk.EventControllerMotion pointer = Gtk.EventControllerMotion.New();
            pointer.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            pointer.OnMotion += WeakRelay.For<PropertyGrid, Gtk.EventControllerMotion, Gtk.EventControllerMotion.MotionSignalArgs>(this, OnPointerMoved);
            pointer.OnLeave += WeakRelay.For<PropertyGrid, Gtk.EventControllerMotion>(this, OnPointerLeft);
            this.AddController(pointer);

            // The main button only, which is a click gesture's default
            Gtk.GestureClick press = Gtk.GestureClick.New();
            press.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            press.OnPressed += WeakRelay.For<PropertyGrid, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPointerPressed);
            press.OnUpdate += WeakRelay.For<PropertyGrid, Gtk.Gesture, Gtk.Gesture.UpdateSignalArgs>(this, OnPointerDragged);
            press.OnEnd += WeakRelay.For<PropertyGrid, Gtk.Gesture, Gtk.Gesture.EndSignalArgs>(this, OnPressEnded);
            press.OnCancel += WeakRelay.For<PropertyGrid, Gtk.Gesture, Gtk.Gesture.CancelSignalArgs>(this, OnPressCanceled);
            this.AddController(press);
        }

        // ===========[ Events ]================================================
        private static void OnPointerMoved (PropertyGrid self, Gtk.EventControllerMotion pointer, Gtk.EventControllerMotion.MotionSignalArgs e)
        {
            if (!self.m_isDraggingLabelSplitter)
            {
                self.ShowLabelSplitterNear(e.X, e.Y);
            }
        }

        private static void OnPointerLeft (PropertyGrid self, Gtk.EventControllerMotion pointer)
        {
            if (!self.m_isDraggingLabelSplitter)
            {
                self.HideLabelSplitter();
            }
        }

        private static void OnPointerPressed (PropertyGrid self, Gtk.GestureClick press, Gtk.GestureClick.PressedSignalArgs e)
        {
            // Looked for again here, since the rows can have moved under a pointer that hasn't
            self.ShowLabelSplitterNear(e.X, e.Y);
            if (self.m_labelSplitterBoundaryX is not double boundaryX)
            {
                return;
            }

            press.SetState(Gtk.EventSequenceState.Claimed);
            if (e.NPress == 2)
            {
                self.FitLabelColumnWidthToShownLabels();
                return;
            }

            self.m_labelSplitterDragStartX = e.X;
            self.m_labelSplitterDragStartBoundaryX = boundaryX;
            self.m_labelSplitterDragStartWidth = self.m_labelSplitterColumnWidth;
            self.m_isDraggingLabelSplitter = true;
        }

        // Every move is measured from where the drag started. The line follows the width actually set, which stops at the limits even
        //  when the pointer doesn't. A press with no move never gets here, so a click on the splitter doesn't fix an auto sized column.
        private static void OnPointerDragged (PropertyGrid self, Gtk.Gesture press, Gtk.Gesture.UpdateSignalArgs e)
        {
            if (!self.m_isDraggingLabelSplitter || !press.GetBoundingBoxCenter(out double pointerX, out _))
            {
                return;
            }

            double pointerDelta = pointerX - self.m_labelSplitterDragStartX;
            double width = PropertyGridRowRules.ComputeDraggedLabelColumnWidth(self.m_labelSplitterDragStartWidth, pointerDelta, self.GetWidth());
            self.LabelColumnWidth = width;
            self.PlaceLabelSplitter(self.m_labelSplitterDragStartBoundaryX + (width - self.m_labelSplitterDragStartWidth));
        }

        private static void OnPressEnded (PropertyGrid self, Gtk.Gesture press, Gtk.Gesture.EndSignalArgs e) => self.EndLabelSplitterDrag();
        private static void OnPressCanceled (PropertyGrid self, Gtk.Gesture press, Gtk.Gesture.CancelSignalArgs e) => self.EndLabelSplitterDrag();

        // ===========[ Properties ]============================================
        /// <summary>Whether the splitter's line shows, for tests</summary>
        internal bool IsLabelSplitterShown => m_labelSplitterBoundaryX != null;

        // ===========[ Helper Methods ]========================================
        // Puts the line on the boundary of the row under a point, when the point is near it, and takes it away otherwise
        private void ShowLabelSplitterNear (double x, double y)
        {
            PropertyGridRow row = this.FindRowAt(x, y);
            if (row != null)
            {
                double boundaryX = row.GetLabelBoundary(this);
                if (PropertyGridRowRules.IsNearLabelBoundary(x, boundaryX))
                {
                    // A set width is the same boundary on every row, so a drag starts from it rather than
                    // from a row whose label is held wider than it
                    m_labelSplitterColumnWidth = Double.IsNaN(this.LabelColumnWidth) ? row.ShownLabelColumnWidth : this.LabelColumnWidth;
                    this.PlaceLabelSplitter(boundaryX);
                    return;
                }
            }

            this.HideLabelSplitter();
        }

        private PropertyGridRow FindRowAt (double x, double y)
        {
            for (Gtk.Widget at = this.Pick(x, y, Gtk.PickFlags.Default); (at != null) && (at != this); at = at.GetParent())
            {
                if (at is FlatTreeRow row)
                {
                    return row.Content as PropertyGridRow;
                }
            }

            return null;
        }

        private void PlaceLabelSplitter (double boundaryX)
        {
            if (m_labelSplitterBoundaryX == null)
            {
                this.SetCursorFromName(kResizeCursor);
            }

            if (m_labelSplitterBoundaryX != boundaryX)
            {
                m_labelSplitterBoundaryX = boundaryX;
                this.QueueDraw();
            }
        }

        private void HideLabelSplitter ()
        {
            if (m_labelSplitterBoundaryX != null)
            {
                m_labelSplitterBoundaryX = null;
                this.SetCursor(null);
                this.QueueDraw();
            }
        }

        private void EndLabelSplitterDrag () => m_isDraggingLabelSplitter = false;

        private void FitLabelColumnWidthToShownLabels ()
        {
            var widths = new List<double>();
            foreach (PropertyGridRow row in m_liveRows)
            {
                if (row.IsShownIn(this))
                {
                    widths.Add(row.MeasureFittingLabelColumnWidth());
                }
            }

            double fit = PropertyGridRowRules.FitLabelColumnWidth(widths, this.GetWidth());
            if (!Double.IsNaN(fit))
            {
                this.LabelColumnWidth = fit;
            }

            this.HideLabelSplitter();
        }

        private void SnapshotLabelSplitter (Gtk.Snapshot snapshot)
        {
            const double kLineWidth = 2.0;

            if (m_labelSplitterBoundaryX is double boundaryX)
            {
                snapshot.AppendThemedBox(AJutThemeKeys.PropertyGrid_LabelSplitterBrush, boundaryX - kLineWidth, 0.0, kLineWidth, this.GetHeight());
            }
        }
    }
}
