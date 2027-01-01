namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Docking;
    using AJut.UX.Theming;

    // ===========[ DockDropOverlayView ]========================================
    /// <summary>
    /// The drop overlay a <see cref="DockZoneView"/> shows while a docking drag is over it: five insertion widgets in the shared 84
    /// by 60 grid (<see cref="DockDragRules"/>). Left, Top, Right and Bottom split the zone, and the center adds to its tabs. An empty
    /// zone shows only the center. A split shows the center faded and takes no drop there, since it holds zones rather than panels.
    /// </summary>
    /// <remarks>
    /// The pointer goes through it to the zone, since the drag is followed by the docking manager, which asks <see cref="FindWidgetAt"/>.
    /// </remarks>
    [GObject.Subclass<CustomWidget>]
    internal partial class DockDropOverlayView : CustomWidget
    {
        private readonly List<InsertionWidget> m_widgets = new List<InsertionWidget>();

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes the overlay for a zone of <paramref name="zoneOrientation"/></summary>
        public static DockDropOverlayView New (eDockOrientation zoneOrientation)
        {
            const double kMiddleX = DockDragRules.kOverlayEdgeColumnWidth;
            const double kRight = kMiddleX + DockDragRules.kOverlayCenterColumnWidth;
            const double kMiddleY = DockDragRules.kOverlayEdgeRowHeight;
            const double kBottom = kMiddleY + DockDragRules.kOverlayCenterRowHeight;

            DockDropOverlayView overlay = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            if (DockDragRules.ShowsSplitWidgets(zoneOrientation))
            {
                _Add(eDockInsertionDirection.Left, "M 3,0 L 0,4 L 3,8", 0.0, kMiddleY, true);
                _Add(eDockInsertionDirection.Top, "M 0,3 L 4,0 L 8,3", kMiddleX, 0.0, true);
                _Add(eDockInsertionDirection.Right, "M 0,0 L 3,4 L 0,8", kRight, kMiddleY, true);
                _Add(eDockInsertionDirection.Bottom, "M 0,0 L 4,3 L 8,0", kMiddleX, kBottom, true);
            }

            _Add(eDockInsertionDirection.AddToTabbedDisplay, "M 4,0 L 4,8 M 0,4 L 8,4", kMiddleX, kMiddleY, DockDragRules.IsCenterWidgetEnabled(zoneOrientation));
            return overlay;

            void _Add (eDockInsertionDirection direction, string glyph, double x, double y, bool isEnabled)
            {
                overlay.m_widgets.Add(new InsertionWidget(overlay, direction, glyph, x, y, isEnabled));
            }
        }

        partial void Initialize () => this.SetCanTarget(false);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// The widget a drop at a point in the overlay would use, or null over a corner, outside the overlay, or over a widget this
        /// zone doesn't take a drop on
        /// </summary>
        public InsertionWidget FindWidgetAt (double x, double y)
        {
            eDockInsertionDirection? direction = DockDragRules.FindOverlayDirectionAt(x, y);
            return m_widgets.Find(w => w.IsEnabled && (w.Direction == direction));
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = (int)((orientation == Gtk.Orientation.Horizontal) ? DockDragRules.kOverlayWidth : DockDragRules.kOverlayHeight);
            natural = minimum;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            foreach (InsertionWidget widget in m_widgets)
            {
                widget.Draw(snapshot);
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>One insertion widget: a bordered cell with an arrow (or a plus for the center), drawn engaged while a drop would use it</summary>
        public sealed class InsertionWidget
        {
            private readonly DockDropOverlayView m_overlay;
            private readonly string m_glyph;
            private readonly double m_x;
            private readonly double m_y;
            private bool m_isEngaged;

            internal InsertionWidget (DockDropOverlayView overlay, eDockInsertionDirection direction, string glyph, double x, double y, bool isEnabled)
            {
                m_overlay = overlay;
                m_glyph = glyph;
                m_x = x;
                m_y = y;
                this.Direction = direction;
                this.IsEnabled = isEnabled;
            }

            /// <summary>Where a drop on this widget puts what is dragged</summary>
            public eDockInsertionDirection Direction { get; }

            /// <summary>False for one that shows but takes no drops (the center over a split)</summary>
            public bool IsEnabled { get; }

            /// <summary>True while a drop now would use this widget</summary>
            public bool IsEngaged
            {
                get => m_isEngaged;
                set
                {
                    m_isEngaged = value;
                    m_overlay.QueueDraw();
                }
            }

            internal void Draw (Gtk.Snapshot snapshot)
            {
                const double kDisabledOpacity = 0.5;
                const double kGlyphThickness = 1.5;

                double opacity = this.IsEnabled ? 1.0 : kDisabledOpacity;
                bool isMiddleColumn = this.Direction is not (eDockInsertionDirection.Left or eDockInsertionDirection.Right);
                bool isMiddleRow = this.Direction is not (eDockInsertionDirection.Top or eDockInsertionDirection.Bottom);
                double width = isMiddleColumn ? DockDragRules.kOverlayCenterColumnWidth : DockDragRules.kOverlayEdgeColumnWidth;
                double height = isMiddleRow ? DockDragRules.kOverlayCenterRowHeight : DockDragRules.kOverlayEdgeRowHeight;

                snapshot.Save();
                _Translate(m_x, m_y);
                snapshot.AppendRoundedSurface(
                    width,
                    height,
                    0.0,
                    ThemedColors.Get(m_isEngaged ? AJutThemeKeys.DockDropInsertionDriverWidget_BackgroundEngagedBrush : AJutThemeKeys.DockDropInsertionDriverWidget_BackgroundIdleBrush).Faded(opacity),
                    ThemedColors.Get(m_isEngaged ? AJutThemeKeys.DockDropInsertionDriverWidget_BorderEngagedBrush : AJutThemeKeys.DockDropInsertionDriverWidget_BorderIdleBrush).Faded(opacity),
                    1.0
                );

                using (Gsk.Path glyph = Gsk.Path.Parse(m_glyph))
                using (Graphene.Rect bounds = _Measure(glyph))
                {
                    _Translate((width - bounds.GetWidth()) / 2.0, (height - bounds.GetHeight()) / 2.0);
                    string glyphKey = m_isEngaged ? AJutThemeKeys.DockDropInsertionDriverWidget_GlyphEngagedBrush : AJutThemeKeys.DockDropInsertionDriverWidget_GlyphIdleBrush;
                    snapshot.AppendSurface(glyph, Gsk.FillRule.Winding, default, ThemedColors.Get(glyphKey).Faded(opacity), kGlyphThickness);
                }

                snapshot.Restore();

                Graphene.Rect _Measure (Gsk.Path path)
                {
                    path.GetBounds(out Graphene.Rect measured);
                    return measured;
                }

                void _Translate (double x, double y)
                {
                    using (Graphene.Point to = SnapshotXT.MakePoint(x, y))
                    {
                        snapshot.Translate(to);
                    }
                }
            }
        }
    }
}
