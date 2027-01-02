namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.CodeBinding;
    using AJut.UX.PropertyInteraction;
    using AJut.UX.Theming;

    // ===========[ PropertyGridRow ]============================================
    // What is in one row of a PropertyGrid, right of the tree's indent and chevron: the label
    // (PropertyGridRowLabel), then the editor, or a list element's header text, then a remove button
    // for a removable list element.
    //
    // A right click anywhere on it, the editor included, offers "Set to default" where that applies,
    // as do the menu key and Shift+F10 while the row is selected.
    //
    // Every hookup goes through one BindingSet, disposed when the tree drops the row, so a row never
    // keeps listening to its target. GTK holds the rows, so a row holds its grid weakly.
    [GObject.Subclass<CustomWidget>]
    internal partial class PropertyGridRow : CustomWidget, IFlatTreeRowContent
    {
        private const int kColumnSpacing = 6;

        private readonly BindingSet m_bindings = new BindingSet();
        private readonly Gtk.Box m_columns = Gtk.Box.New(Gtk.Orientation.Horizontal, kColumnSpacing);
        private readonly PropertyGridRowLabel m_label = PropertyGridRowLabel.New();
        private WeakReference<PropertyGrid> m_owner;
        private FlatTreeItem m_item;
        private PropertyEditTarget m_target;
        private Gtk.Widget m_editor;
        private AJutButton m_remove;
        private Gtk.Label m_listElementHeader;
        private Gtk.Popover m_menu;
        private Gtk.Button m_setToDefault;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PropertyGridRow New (PropertyGrid owner, FlatTreeItem item)
        {
            PropertyGridRow row = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            row.m_owner = new WeakReference<PropertyGrid>(owner);
            row.m_item = item;
            row.m_target = item.Source as PropertyEditTarget;
            row.Build(owner);
            return row;
        }

        partial void Initialize ()
        {
            m_columns.SetParent(this);

            // On the way down, ahead of the editor: GTK's entry has a menu of its own on a right click
            Gtk.GestureClick rightClick = Gtk.GestureClick.New();
            rightClick.SetButton(Gdk.Constants.BUTTON_SECONDARY);
            rightClick.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            rightClick.OnPressed += WeakRelay.For<PropertyGridRow, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnRightPressed);
            this.AddController(rightClick);
        }

        private void Build (PropertyGrid owner)
        {
            // 1. Label column: name, then subtitle. The grid sets the width of every live row when LabelColumnWidth changes (the
            //  label splitter changes it), so it knows this row from here until Teardown.
            AJutButton.ButtonPadding padding = owner.ElementPadding;
            m_columns.SetMarginStart((int)padding.Left);
            m_columns.SetMarginTop((int)padding.Top);
            m_columns.SetMarginEnd((int)padding.Right);
            m_columns.SetMarginBottom((int)padding.Bottom);
            m_columns.Append(m_label);
            owner.OnRowBuilt(this);
            m_bindings.Watch(m_item, nameof(FlatTreeItem.IndentWidth), this.RefreshLabelWidth);
            m_bindings.Watch(m_item, nameof(FlatTreeItem.IsSelected), this.RefreshSelection);
            if (m_target == null)
            {
                return;
            }

            m_bindings.BindLabel(m_label.NameText, m_target, nameof(PropertyEditTarget.DisplayName), this.ReadDisplayName);
            m_bindings.BindLabel(m_label.SubtitleText, m_target, nameof(PropertyEditTarget.Subtitle), this.ReadSubtitle);
            m_bindings.BindVisible(m_label.SubtitleText, m_target, nameof(PropertyEditTarget.Subtitle), this.HasSubtitle);
            m_bindings.Watch(m_target, nameof(PropertyEditTarget.IsAtDefaultValue), this.RefreshLabelWeight);

            // 2. Editor, or a list element's header, which keeps its room when it has nothing to say so that the remove button stays put
            if (m_target.HasInlineEditor)
            {
                m_editor = owner.CreateEditor(m_target.EffectiveEditorTarget, m_bindings);
                if (m_editor != null)
                {
                    m_editor.SetHexpand(true);
                    m_editor.SetValign(Gtk.Align.Center);
                    m_columns.Append(m_editor);
                }
            }
            else
            {
                m_listElementHeader = CreateText();
                m_listElementHeader.SetOpacity(PropertyGridRowLabel.kSecondaryTextOpacity);
                m_listElementHeader.SetHexpand(true);
                m_bindings.BindLabel(m_listElementHeader, m_target, nameof(PropertyEditTarget.ListElementHeaderText), this.ReadListElementHeader);
                m_bindings.Watch(m_target, nameof(PropertyEditTarget.IsListElementHeaderVisible), this.RefreshListElementHeader);
                m_columns.Append(m_listElementHeader);
            }

            // 3. Remove, for a removable list element: a small AJut button, faded, as WinUI3's is
            if (PropertyGridRowRules.CanRemoveFromList(m_target, owner.IsReadOnly) && (m_target.ListElementRemoveCommand != null))
            {
                const double kRemoveButtonOpacity = 0.7;
                const int kRemoveButtonMinSize = 20;

                m_remove = PropertyGrid.CreateGlyphButton("-", "Remove", kRemoveButtonMinSize);
                m_remove.SetOpacity(kRemoveButtonOpacity);
                m_bindings.BindCommand(m_remove, m_target.ListElementRemoveCommand);
                m_columns.Append(m_remove);
            }

            // 4. Tooltip placement
            string toolTip = m_target.EffectiveToolTip;
            if (PropertyGridRowRules.ShowsToolTipOnName(owner.PropertyToolTipPlacement))
            {
                m_label.SetTooltipText(toolTip);
            }

            if ((m_editor != null) && PropertyGridRowRules.ShowsToolTipOnValue(owner.PropertyToolTipPlacement))
            {
                m_editor.SetTooltipText(toolTip);
            }
        }

        public void Teardown ()
        {
            if (m_item == null)
            {
                return;
            }

            m_bindings.Dispose();
            if (m_owner.TryGetTarget(out PropertyGrid owner))
            {
                owner.OnRowTornDown(this);
            }

            // The target leads to the grid, and GTK can hold a row that has left the tree a little longer: the window keeps what was
            //  last clicked in it
            m_item = null;
            m_target = null;
        }

        // ===========[ Events ]================================================
        private static void OnRightPressed (PropertyGridRow self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            if (self.ShowMenuAt((int)e.X, (int)e.Y))
            {
                click.SetState(Gtk.EventSequenceState.Claimed);
            }
        }

        private static void OnSetToDefaultClicked (PropertyGridRow self, Gtk.Button setToDefault)
        {
            self.m_menu.Popdown();
            self.m_target?.ResetToDefault();
        }

        // ===========[ Properties ]============================================
        /// <summary>The tree's item for the row, or null once it is torn down</summary>
        public FlatTreeItem Item => m_item;

        /// <summary>The property the row shows, or null once it is torn down</summary>
        public PropertyEditTarget Target => m_target;

        public PropertyGridRowLabel Label => m_label;

        /// <summary>The row's editor, or null for a row without one</summary>
        public Gtk.Widget Editor => m_editor;

        /// <summary>The remove button of a list element that can be removed, or null</summary>
        public AJutButton RemoveButton => m_remove;

        /// <summary>The row's menu once it has been opened, and the one thing in it</summary>
        public Gtk.Popover Menu => m_menu;
        public Gtk.Button SetToDefaultButton => m_setToDefault;

        /// <summary>The label column width this row's label has the width of right now</summary>
        public double ShownLabelColumnWidth => this.ToLabelColumnWidth(m_label.GetWidth());

        // ===========[ Public Interface Methods ]==============================
        /// <summary>A line of text in the row's color, cut short with an ellipsis where it doesn't fit</summary>
        public static Gtk.Label CreateText ()
        {
            Gtk.Label text = Gtk.Label.New(String.Empty);
            text.AddCssClass(StockWidgetTheme.kPropertyTextClass);
            text.SetXalign(0.0f);
            text.SetEllipsize(Pango.EllipsizeMode.End);
            return text;
        }

        /// <summary>Sizes the label column for the grid's label column width at this row's depth; NaN sizes it to its text</summary>
        public void ApplyLabelColumnWidth (double labelColumnWidth)
        {
            m_label.FixedWidth = PropertyGridRowRules.ComputeLabelWidth(labelColumnWidth, m_item.IndentWidth, FlatTreeExpander.kSize);
        }

        /// <summary>The boundary between the label and the editor as an x in the grid: the middle of the space between them</summary>
        public double GetLabelBoundary (PropertyGrid grid)
        {
            using (Graphene.Point gapMiddle = SnapshotXT.MakePoint(m_label.GetWidth() + (kColumnSpacing / 2.0), 0.0))
            {
                m_label.ComputePoint(grid, gapMiddle, out Graphene.Point inGrid);
                using (inGrid)
                {
                    return inGrid.X;
                }
            }
        }

        /// <summary>The label column width that would show this row's whole name and subtitle</summary>
        public double MeasureFittingLabelColumnWidth () => this.ToLabelColumnWidth(m_label.MeasureWholeText());

        /// <summary>Whether any of the row is in view. GTK keeps rows ready well past the ends of what shows.</summary>
        public bool IsShownIn (PropertyGrid grid)
        {
            if (!this.GetMapped())
            {
                return false;
            }

            using (Graphene.Point top = SnapshotXT.MakePoint(0.0, 0.0))
            {
                this.ComputePoint(grid, top, out Graphene.Point inGrid);
                using (inGrid)
                {
                    return (inGrid.Y < grid.GetHeight()) && (inGrid.Y + this.GetHeight() > 0);
                }
            }
        }

        /// <summary>Opens the row's menu under its name. False when it has none.</summary>
        public bool ShowMenu () => this.ShowMenuAt(m_columns.GetMarginStart(), this.GetHeight());

        protected override Gtk.SizeRequestMode OnGetRequestMode () => m_columns.GetRequestMode();

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            m_columns.Measure(orientation, forSize, out minimum, out natural, out _, out _);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            m_columns.Allocate(width, height, baseline, null);

            // GTK leaves placing a popover to the widget it hangs off, each time that widget is placed
            m_menu?.Present();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot) => this.SnapshotChild(m_columns, snapshot);

        // ===========[ Helper Methods ]========================================
        private double ToLabelColumnWidth (double labelWidth)
        {
            return PropertyGridRowRules.ToLabelColumnWidth(labelWidth, m_item.IndentWidth, FlatTreeExpander.kSize);
        }

        private bool ShowMenuAt (int x, int y)
        {
            if (!this.CanResetToDefault())
            {
                return false;
            }

            if (m_menu == null)
            {
                m_setToDefault = Gtk.Button.NewWithLabel("Set to default");
                m_setToDefault.AddCssClass("flat");
                m_setToDefault.OnClicked += WeakRelay.For<PropertyGridRow, Gtk.Button>(this, OnSetToDefaultClicked);

                m_menu = Gtk.Popover.New();
                m_menu.SetHasArrow(false);
                m_menu.SetHalign(Gtk.Align.Start);
                m_menu.SetPosition(Gtk.PositionType.Bottom);
                m_menu.SetChild(m_setToDefault);
                m_menu.LetGoOfWindowOnceClosed();
                m_menu.SetParent(this);
            }

            using (var at = new Gdk.Rectangle { X = x, Y = y, Width = 1, Height = 1 })
            {
                m_menu.SetPointingTo(at);
            }

            m_menu.Popup();
            return true;
        }

        // Asked each time the menu is to open, since an edit changes the answer. A row that is torn down has no target.
        private bool CanResetToDefault ()
        {
            return (m_target != null)
                && m_owner.TryGetTarget(out PropertyGrid owner)
                && PropertyGridRowRules.CanResetToDefault(m_target, owner.IsReadOnly);
        }

        private void RefreshLabelWidth ()
        {
            if (m_owner.TryGetTarget(out PropertyGrid owner))
            {
                this.ApplyLabelColumnWidth(owner.LabelColumnWidth);
            }
        }

        private void RefreshSelection () => m_label.IsSelected = m_item.IsSelected;
        private string ReadDisplayName () => m_target.DisplayName;
        private string ReadSubtitle () => m_target.Subtitle;
        private bool HasSubtitle () => !String.IsNullOrEmpty(m_target.Subtitle);
        private void RefreshLabelWeight () => m_label.IsBold = !PropertyGridRowRules.UsesDefaultValueLabel(m_target);
        private string ReadListElementHeader () => m_target.IsListElementHeaderVisible ? m_target.ListElementHeaderText : null;
        private void RefreshListElementHeader () => m_listElementHeader.SetText(this.ReadListElementHeader() ?? String.Empty);
    }
}
