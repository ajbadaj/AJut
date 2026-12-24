namespace AJut.UX.Controls
{
    using System;
    using System.ComponentModel;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ FlatTreeRow ]================================================
    // One row on show in a FlatTreeListView: the indent, the chevron, then the row's own content,
    // over the row's hover and selection. GTK makes a few more of these than fit the list and moves
    // them from item to item as it scrolls. The content isn't moved along: it is built for an item
    // when the row takes the item on, and torn down when the row lets the item go.
    //
    // GTK holds the rows, so a row holds its tree weakly.
    [GObject.Subclass<CustomWidget>]
    internal partial class FlatTreeRow : CustomWidget
    {
        private const Gdk.ModifierType kSelectionModifiers = Gdk.ModifierType.ControlMask | Gdk.ModifierType.ShiftMask;

        private readonly FlatTreeExpander m_expander = FlatTreeExpander.New();
        private WeakReference<FlatTreeListView> m_owner;
        private FlatTreeItem m_item;
        private Gtk.Widget m_content;
        private bool m_isDoublePress;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static FlatTreeRow New (FlatTreeListView owner)
        {
            FlatTreeRow row = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            row.m_owner = new WeakReference<FlatTreeListView>(owner);
            return row;
        }

        partial void Initialize ()
        {
            // Content taller than a fixed row height is cut off at the row's edge
            this.SetOverflow(Gtk.Overflow.Hidden);
            m_expander.SetParent(this);

            Gtk.GestureClick click = Gtk.GestureClick.New();
            click.OnPressed += WeakRelay.For<FlatTreeRow, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPointerPressed);
            click.OnReleased += WeakRelay.For<FlatTreeRow, Gtk.GestureClick, Gtk.GestureClick.ReleasedSignalArgs>(this, OnPointerReleased);
            this.AddController(click);

            // GTK only tells a widget the pointer is over it when something on the widget listens for the pointer
            this.AddController(Gtk.EventControllerMotion.New());
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
        }

        /// <summary>Shows an item: builds its content and follows it</summary>
        public void Bind (FlatTreeItem item)
        {
            this.Unbind();
            m_item = item;
            m_item.PropertyChanged += this.OnItemPropertyChanged;
            m_content = m_owner.TryGetTarget(out FlatTreeListView owner) ? owner.MakeRowContent(item) : null;
            m_content?.SetParent(this);
            this.RefreshExpander();
            this.QueueResize();
        }

        /// <summary>Lets the item go, and tears its content down</summary>
        public void Unbind ()
        {
            if (m_item == null)
            {
                return;
            }

            m_item.PropertyChanged -= this.OnItemPropertyChanged;
            m_item = null;
            m_expander.IsHighlighted = false;

            Gtk.Widget content = m_content;
            m_content = null;
            (content as IFlatTreeRowContent)?.Teardown();
            content?.Unparent();
        }

        // ===========[ Events ]================================================
        // Something in the row's content that takes presses for itself (an entry, a button) has claimed this one by now if it was
        //  pressed, and it never gets here
        private static void OnPointerPressed (FlatTreeRow self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            self.m_isDoublePress = false;
            if ((self.m_item == null) || !self.m_owner.TryGetTarget(out FlatTreeListView owner))
            {
                return;
            }

            // GTK counts presses for each row by itself, so back on this one quickly after a press on another still says two
            self.m_isDoublePress = (e.NPress == 2) && (owner.LastPressedItem == self.m_item);
            owner.LastPressedItem = self.m_item;
            if (self.m_isDoublePress)
            {
                click.SetState(Gtk.EventSequenceState.Claimed);
                owner.OnRowDoubleClicked(self.m_item);
            }
        }

        // GTK's list selects on the release. It knows one way to select several, where a plain click selects one row alone, so in
        //  Multi a plain click is taken here, ahead of it. Clicks with Control or Shift already do what Multi wants.
        private static void OnPointerReleased (FlatTreeRow self, Gtk.GestureClick click, Gtk.GestureClick.ReleasedSignalArgs e)
        {
            if (!self.m_isDoublePress
                && (self.m_item != null)
                && self.m_owner.TryGetTarget(out FlatTreeListView owner)
                && (owner.SelectionMode == eFlatTreeSelectionMode.Multi)
                && ((click.GetCurrentEventState() & kSelectionModifiers) == 0))
            {
                click.SetState(Gtk.EventSequenceState.Claimed);
                owner.ToggleSelected(self.m_item);
            }
        }

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e) => this.QueueDraw();

        private void OnItemPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(FlatTreeItem.IsExpanded):
                case nameof(FlatTreeItem.IsExpandable):
                    this.RefreshExpander();
                    break;

                case nameof(FlatTreeItem.IndentWidth):
                    this.QueueResize();
                    break;

                case nameof(FlatTreeItem.IsSelected):
                    this.QueueDraw();
                    break;
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>The item the row shows, or null between items</summary>
        public FlatTreeItem Item => m_item;

        public FlatTreeExpander Expander => m_expander;

        /// <summary>The row's content, right of its chevron</summary>
        public Gtk.Widget Content => m_content;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Opens the row, or closes it</summary>
        public void ToggleExpanded ()
        {
            if (m_item != null)
            {
                m_item.IsExpanded = !m_item.IsExpanded;
            }
        }

        // Content that wraps is taller when it is narrower, and then so is the row
        protected override Gtk.SizeRequestMode OnGetRequestMode ()
        {
            return (m_content != null) && (m_content.GetRequestMode() == Gtk.SizeRequestMode.HeightForWidth)
                ? Gtk.SizeRequestMode.HeightForWidth
                : Gtk.SizeRequestMode.ConstantSize;
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
            m_owner.TryGetTarget(out FlatTreeListView owner);
            double fixedHeight = owner?.FixedRowHeight ?? Double.NaN;
            bool isVertical = orientation == Gtk.Orientation.Vertical;
            int contentX = this.GetExpanderX(owner) + FlatTreeExpander.kSize;
            if (isVertical && !Double.IsNaN(fixedHeight))
            {
                minimum = (int)Math.Ceiling(fixedHeight);
                natural = minimum;
            }
            else
            {
                if (m_content != null && m_content.ShouldLayout())
                {
                    int contentForSize = -1;
                    if (isVertical && (forSize >= 0))
                    {
                        // Asking how tall it is at less than its own least width is a mistake GTK warns about
                        m_content.Measure(Gtk.Orientation.Horizontal, -1, out int leastWidth, out _, out _, out _);
                        contentForSize = Math.Max(leastWidth, forSize - contentX);
                    }

                    m_content.Measure(orientation, contentForSize, out minimum, out natural, out _, out _);
                }

                if (isVertical)
                {
                    minimum = Math.Max(minimum, FlatTreeExpander.kSize);
                    natural = Math.Max(natural, minimum);
                }
            }

            int around = isVertical ? GetSpacing(owner) : contentX;
            minimum += around;
            natural += around;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            m_owner.TryGetTarget(out FlatTreeListView owner);
            int expanderX = this.GetExpanderX(owner);
            if (m_expander.ShouldLayout())
            {
                Place(m_expander, expanderX, FlatTreeExpander.kSize, FlatTreeExpander.kSize, height);
            }

            if (m_content == null || !m_content.ShouldLayout())
            {
                return;
            }

            // The content has the rest of the row, and more than that only where it can't be smaller
            int contentX = expanderX + FlatTreeExpander.kSize;
            m_content.Measure(Gtk.Orientation.Horizontal, -1, out int leastWidth, out _, out _, out _);
            int contentWidth = Math.Max(leastWidth, width - contentX);
            m_content.Measure(Gtk.Orientation.Vertical, contentWidth, out int leastHeight, out _, out _, out _);
            Place(m_content, contentX, contentWidth, Math.Max(leastHeight, height - GetSpacing(owner)), height);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kSelectionStripWidth = 4.0;
            const double kOutlineThickness = 1.0;

            if (m_item != null && m_owner.TryGetTarget(out FlatTreeListView owner))
            {
                // The space between two rows is half in each, so that there is always a row under the pointer
                double spacing = GetSpacing(owner);
                double height = this.GetHeight() - spacing;
                double width = this.GetWidth();
                bool isPointerOver = (this.GetStateFlags() & Gtk.StateFlags.Prelight) != 0;

                using (Graphene.Point top = SnapshotXT.MakePoint(0.0, spacing / 2.0))
                {
                    snapshot.Save();
                    snapshot.Translate(top);
                    if (m_item.IsSelected && owner.DrawsRowSelection)
                    {
                        // Under the pointer the strip and the outline take the hover color, and the fill stays
                        ColorArgb accent = ThemedColors.Get(
                            isPointerOver ? AJutThemeKeys.FlatTree_SelectionPointerOverBrush
                            : owner.HasKeyboard ? AJutThemeKeys.FlatTree_SelectionBrush
                            : AJutThemeKeys.FlatTree_SelectionBrushUnfocused
                        );
                        snapshot.AppendRoundedSurface(width, height, 0.0, ThemedColors.Get(AJutThemeKeys.FlatTree_SelectionBackground), accent, kOutlineThickness);
                        snapshot.AppendRoundedSurface(kSelectionStripWidth, height, 0.0, accent, default, 0.0);
                    }
                    else if (isPointerOver)
                    {
                        snapshot.AppendRoundedSurface(width, height, 0.0, ThemedColors.Get(AJutThemeKeys.FlatTree_HoverBackground), ThemedColors.Get(AJutThemeKeys.FlatTree_HoverBorderBrush), kOutlineThickness);
                    }

                    snapshot.Restore();
                }
            }

            this.SnapshotChild(m_expander, snapshot);
            if (m_content != null)
            {
                this.SnapshotChild(m_content, snapshot);
            }
        }

        // ===========[ Helper Methods ]========================================
        private static int GetSpacing (FlatTreeListView owner) => (int)Math.Round(owner?.RowSpacing ?? 0.0);

        private int GetExpanderX (FlatTreeListView owner) => (int)Math.Round((owner?.RowContentInset ?? 0.0) + (m_item?.IndentWidth ?? 0.0));

        // At x, and halfway down the row
        private static void Place (Gtk.Widget child, int x, int width, int height, int rowHeight)
        {
            using (Graphene.Point corner = SnapshotXT.MakePoint(x, Math.Floor((rowHeight - height) / 2.0)))
            {
                child.Allocate(width, height, -1, Gsk.Transform.New().Translate(corner));
            }
        }

        private void RefreshExpander ()
        {
            m_expander.SetChildVisible(m_item.IsExpandable);
            m_expander.IsExpanded = m_item.IsExpanded;
        }
    }
}
