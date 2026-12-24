namespace AJut.UX.Controls
{
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Shapes;
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
    using Windows.Foundation;
    using DPUtils = AJut.UX.DPUtils<FlatTreeListControl>;

    // ===========[ FlatTreeListControl ]=======================================
    // A tree control backed by an ObservableFlatTreeStore<FlatTreeItem>. Source
    // nodes must implement IObservableTreeNode.
    //
    // Bind Root (single root) or RootItemsSource (multi-root) to populate.
    // The store auto-manages the flat list via ChildInserted/ChildRemoved events
    // from FlatTreeItem, which wraps each IObservableTreeNode source.
    //
    // Each ListView row is a FlatTreeItemRow - a thin wrapper Control with a
    // ContentTemplate DP. FlatTreeListControl pushes its ItemTemplate down to
    // each realized FlatTreeItemRow via ContainerContentChanging (necessary
    // because WinUI3 DataTemplates have no ancestor binding).
    //
    // Template parts:
    //   PART_ListView  - the inner ListView that does the actual rendering

    [TemplatePart(Name = nameof(PART_ListView), Type = typeof(ListView))]
    [TemplatePart(Name = nameof(PART_DragOverlay), Type = typeof(Canvas))]
    [TemplatePart(Name = nameof(PART_InsertionLine), Type = typeof(Rectangle))]
    [TemplatePart(Name = nameof(PART_ParentConnectorLine), Type = typeof(Polyline))]
    [TemplatePart(Name = nameof(PART_DragGhost), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_DragGhostContent), Type = typeof(ContentPresenter))]
    public class FlatTreeListControl : Control
    {
        // ===========[ Constants ]================================================
        private const double kDragThresholdPx = 6.0;
        private const double kInsertionLineHeight = 3.0;
        private const double kParentConnectorWidth = 2.0;
        private const double kGhostOpacity = 0.65;

        // ===========[ Instance fields ]==========================================
        private ListView PART_ListView;
        private Canvas PART_DragOverlay;
        private Rectangle PART_InsertionLine;
        private Polyline PART_ParentConnectorLine;
        private Border PART_DragGhost;
        private ContentPresenter PART_DragGhostContent;

        private readonly ObservableFlatTreeStore<FlatTreeItem> m_store;
        private readonly ObservableCollection<FlatTreeItem> m_selectedItems = new ObservableCollection<FlatTreeItem>();
        private bool m_blockingReentrancy;
        private RootItemsListener m_rootItemsListener;

        // Set while an Enter with nothing selected is held back from the ListView, to be handed back unhandled after it
        private bool m_isPassingEnterOn;

        // Drag state
        private bool m_isDragPending;
        private bool m_isDragging;
        private Point m_dragStartPoint;
        private Pointer m_dragPointer;
        private FlatTreeItem[] m_dragItems;
        private FlatTreeDropTarget m_currentDropTarget;
        private FlatTreeItemRow m_highlightedParentRow;
        private Brush m_highlightedParentOriginalBrush;
        private double m_rowXInOverlay = double.NaN;

        // ===========[ Construction ]=============================================
        public FlatTreeListControl ()
        {
            this.DefaultStyleKey = typeof(FlatTreeListControl);
            m_store = new ObservableFlatTreeStore<FlatTreeItem>();
        }

        // ===========[ Events ]===================================================
        public event EventHandler<SelectionChange<FlatTreeItem>> SelectionChanged;
        public event EventHandler<FlatTreeItem> ItemDoubleClicked;

        /// <summary>
        /// Raised when the user opens a row: Enter (the main key or the keypad's) while a row or the list has focus, which
        /// opens the selected row, or a double click on a row, after <see cref="ItemDoubleClicked"/>. One place to listen
        /// for a row being opened by mouse or keyboard. Enter never selects, expands or collapses; with nothing selected
        /// it does nothing and goes on to whatever is above the tree.
        /// </summary>
        public event EventHandler<FlatTreeItem> ItemActivated;

        /// Fires before a drag/drop reorder is executed. Set Cancel=true to prevent
        /// the default reorder (e.g. to wrap in undo/redo instead).
        public event EventHandler<FlatTreeReorderEventArgs> DragDropReorderRequested;

        /// Fires when an external item is dropped onto the tree (stretch goal hook).
        public event EventHandler<FlatTreeExternalDropEventArgs> ExternalItemDropped;

        /// <summary>
        /// Fires after FlatTreeListControl's own ContainerContentChanging handling (ItemTemplate push).
        /// Consumers (e.g. PropertyGrid) can subscribe to push additional state into each realized row.
        /// </summary>
        public event Windows.Foundation.TypedEventHandler<ListViewBase, ContainerContentChangingEventArgs> ContainerContentChanging;

        // ===========[ Dependency Properties ]=====================================
        public static readonly DependencyProperty RootProperty = DPUtils.Register(_ => _.Root, (d, e) => d.OnRootChanged(e.NewValue));
        public IObservableTreeNode Root
        {
            get => (IObservableTreeNode)this.GetValue(RootProperty);
            set => this.SetValue(RootProperty, value);
        }
        private void OnRootChanged (IObservableTreeNode newRoot)
        {
            m_store.RootNode?.DisposeTree();
            m_store.IncludeRoot = this.IncludeRoot;
            // The store stays Forward even when SiblingDisplayOrder=Reversed - FlatTreeItem
            // absorbs reversal in its own base.Children, so the store sees the visible (reversed)
            // children directly and forward math is correct.
            m_store.RootNode = newRoot == null
                ? null
                : FlatTreeItem.CreateRoot(newRoot, this.TreeDepthIndentSize, this.StartItemsExpanded, this.SiblingDisplayOrder);
        }

        public static readonly DependencyProperty RootItemsSourceProperty = DPUtils.Register(_ => _.RootItemsSource, (d, e) => d.OnRootItemsSourceChanged(e.NewValue));
        public IEnumerable<IObservableTreeNode> RootItemsSource
        {
            get => (IEnumerable<IObservableTreeNode>)this.GetValue(RootItemsSourceProperty);
            set => this.SetValue(RootItemsSourceProperty, value);
        }
        private void OnRootItemsSourceChanged (IEnumerable<IObservableTreeNode> newValue)
        {
            m_store.RootNode?.DisposeTree();
            m_store.IncludeRoot = false;
            m_store.RootNode = FlatTreeItem.CreateUberRoot(
                newValue ?? Enumerable.Empty<IObservableTreeNode>(), this.TreeDepthIndentSize, startExpanded: false, this.SiblingDisplayOrder);

            // Listened to weakly: a view model's collection outlives each view that shows it
            m_rootItemsListener?.Detach();
            m_rootItemsListener = newValue is INotifyCollectionChanged newObservable ? new RootItemsListener(this, newObservable) : null;
        }

        public static readonly DependencyProperty IncludeRootProperty = DPUtils.Register(_ => _.IncludeRoot, true, (d, e) => d.m_store.IncludeRoot = e.NewValue);
        public bool IncludeRoot
        {
            get => (bool)this.GetValue(IncludeRootProperty);
            set => this.SetValue(IncludeRootProperty, value);
        }

        public static readonly DependencyProperty TreeDepthIndentSizeProperty = DPUtils.Register(_ => _.TreeDepthIndentSize, 16.0, (d, e) => d.OnTreeDepthIndentSizeChanged());
        public double TreeDepthIndentSize
        {
            get => (double)this.GetValue(TreeDepthIndentSizeProperty);
            set => this.SetValue(TreeDepthIndentSizeProperty, value);
        }
        private void OnTreeDepthIndentSizeChanged ()
        {
            if (m_store.RootNode == null)
            {
                return;
            }

            double size = this.TreeDepthIndentSize;
            foreach (FlatTreeItem item in TreeTraversal<FlatTreeItem>.All(m_store.RootNode))
            {
                item.TreeDepthIndentSize = size;
            }
        }

        public static readonly DependencyProperty RowSpacingProperty = DPUtils.Register(_ => _.RowSpacing, 2.0, (d, e) => d.OnRowSpacingChanged());
        public double RowSpacing
        {
            get => (double)this.GetValue(RowSpacingProperty);
            set => this.SetValue(RowSpacingProperty, value);
        }
        private void OnRowSpacingChanged ()
        {
            if (this.PART_ListView == null)
            {
                return;
            }

            double spacing = this.RowSpacing;
            for (int i = 0; i < this.PART_ListView.Items.Count; ++i)
            {
                if (this.PART_ListView.ContainerFromIndex(i) is ListViewItem container)
                {
                    container.Margin = new Thickness(0, 0, 0, spacing);
                }
            }
        }

        public static readonly DependencyProperty FixedRowHeightProperty = DPUtils.Register(_ => _.FixedRowHeight, double.NaN, (d, e) => d.OnFixedRowHeightChanged());
        public double FixedRowHeight
        {
            get => (double)this.GetValue(FixedRowHeightProperty);
            set => this.SetValue(FixedRowHeightProperty, value);
        }
        private void OnFixedRowHeightChanged ()
        {
            if (this.PART_ListView == null)
            {
                return;
            }

            double height = this.FixedRowHeight;
            for (int i = 0; i < this.PART_ListView.Items.Count; ++i)
            {
                if (this.PART_ListView.ContainerFromIndex(i) is ListViewItem container)
                {
                    container.Height = double.IsNaN(height) ? double.NaN : height;
                }
            }
        }

        public static readonly DependencyProperty ListViewItemContainerStyleProperty = DPUtils.Register(_ => _.ListViewItemContainerStyle, (d, e) => d.OnListViewItemContainerStyleChanged(e.NewValue));
        public Style ListViewItemContainerStyle
        {
            get => (Style)this.GetValue(ListViewItemContainerStyleProperty);
            set => this.SetValue(ListViewItemContainerStyleProperty, value);
        }
        private void OnListViewItemContainerStyleChanged (Style newStyle)
        {
            if (this.PART_ListView != null)
            {
                this.PART_ListView.ItemContainerStyle = newStyle;
            }
        }

        public static readonly DependencyProperty StartItemsExpandedProperty = DPUtils.Register(_ => _.StartItemsExpanded);
        public bool StartItemsExpanded
        {
            get => (bool)this.GetValue(StartItemsExpandedProperty);
            set => this.SetValue(StartItemsExpandedProperty, value);
        }

        // Per-level sibling iteration order for the visible flat list. Forward is the default - source
        // order top-to-bottom. Reversed makes every parent's children iterate highest-source-index-first
        // (a layers-panel feel). Drag-drop still surfaces source-space InsertIndex values, so consumers
        // don't have to be reverse-aware.
        // Setting this re-creates the store from the current root if one exists.
        public static readonly DependencyProperty SiblingDisplayOrderProperty = DPUtils.Register(_ => _.SiblingDisplayOrder, eSiblingOrder.Forward, (d, e) => d.RebuildStoreFromCurrentRoot());
        public eSiblingOrder SiblingDisplayOrder
        {
            get => (eSiblingOrder)this.GetValue(SiblingDisplayOrderProperty);
            set => this.SetValue(SiblingDisplayOrderProperty, value);
        }

        public static readonly DependencyProperty ItemTemplateProperty = DPUtils.Register(_ => _.ItemTemplate, (d, e) => d.OnItemTemplateChanged());
        public DataTemplate ItemTemplate
        {
            get => (DataTemplate)this.GetValue(ItemTemplateProperty);
            set => this.SetValue(ItemTemplateProperty, value);
        }

        public static readonly DependencyProperty SelectionModeProperty = DPUtils.Register(_ => _.SelectionMode, eFlatTreeSelectionMode.Single, (d, e) => d.ApplySelectionMode());
        public eFlatTreeSelectionMode SelectionMode
        {
            get => (eFlatTreeSelectionMode)this.GetValue(SelectionModeProperty);
            set => this.SetValue(SelectionModeProperty, value);
        }

        public static readonly DependencyProperty SelectedItemProperty = DPUtils.Register(_ => _.SelectedItem, (d, e) => d.OnSelectedItemChanged(e.NewValue));
        public FlatTreeItem SelectedItem
        {
            get => (FlatTreeItem)this.GetValue(SelectedItemProperty);
            set => this.SetValue(SelectedItemProperty, value);
        }

        public ObservableCollection<FlatTreeItem> SelectedItems => m_selectedItems;

        public static readonly DependencyProperty ShouldToggleExpansionOnDoubleClickProperty = DPUtils.Register(_ => _.ShouldToggleExpansionOnDoubleClick, true);
        public bool ShouldToggleExpansionOnDoubleClick
        {
            get => (bool)this.GetValue(ShouldToggleExpansionOnDoubleClickProperty);
            set => this.SetValue(ShouldToggleExpansionOnDoubleClickProperty, value);
        }

        // ExpanderGlyphForeground: foreground brush for each row's expand/collapse glyph.
        // Default is set in the default style (TextFillColorSecondaryBrush). Propagated to
        // each FlatTreeItemRow via ContainerContentChanging so callers can customize the
        // glyph color without requiring the AJut theme to be loaded.
        public static readonly DependencyProperty ExpanderGlyphForegroundProperty = DPUtils.Register(
            _ => _.ExpanderGlyphForeground,
            (d, e) => d.OnExpanderGlyphForegroundChanged());
        public Brush ExpanderGlyphForeground
        {
            get => (Brush)this.GetValue(ExpanderGlyphForegroundProperty);
            set => this.SetValue(ExpanderGlyphForegroundProperty, value);
        }

        // ---- Drag/Drop Reorder DPs ----

        public static readonly DependencyProperty IsDragDropReorderEnabledProperty = DPUtils.Register(_ => _.IsDragDropReorderEnabled);
        public bool IsDragDropReorderEnabled
        {
            get => (bool)this.GetValue(IsDragDropReorderEnabledProperty);
            set => this.SetValue(IsDragDropReorderEnabledProperty, value);
        }

        public static readonly DependencyProperty CanDropItemProperty = DPUtils.Register(_ => _.CanDropItem);
        public Func<IObservableTreeNode, IObservableTreeNode, bool> CanDropItem
        {
            get => (Func<IObservableTreeNode, IObservableTreeNode, bool>)this.GetValue(CanDropItemProperty);
            set => this.SetValue(CanDropItemProperty, value);
        }

        public static readonly DependencyProperty CanDragItemProperty = DPUtils.Register(_ => _.CanDragItem);
        public Func<IObservableTreeNode, bool> CanDragItem
        {
            get => (Func<IObservableTreeNode, bool>)this.GetValue(CanDragItemProperty);
            set => this.SetValue(CanDragItemProperty, value);
        }

        public static readonly DependencyProperty InsertionLineBrushProperty = DPUtils.Register(_ => _.InsertionLineBrush);
        public Brush InsertionLineBrush
        {
            get => (Brush)this.GetValue(InsertionLineBrushProperty);
            set => this.SetValue(InsertionLineBrushProperty, value);
        }

        public static readonly DependencyProperty ParentConnectorBrushProperty = DPUtils.Register(_ => _.ParentConnectorBrush);
        public Brush ParentConnectorBrush
        {
            get => (Brush)this.GetValue(ParentConnectorBrushProperty);
            set => this.SetValue(ParentConnectorBrushProperty, value);
        }

        public static readonly DependencyProperty DragTargetHighlightBrushProperty = DPUtils.Register(_ => _.DragTargetHighlightBrush);
        public Brush DragTargetHighlightBrush
        {
            get => (Brush)this.GetValue(DragTargetHighlightBrushProperty);
            set => this.SetValue(DragTargetHighlightBrushProperty, value);
        }

        /// <summary>
        /// When true, suppresses the default WinUI3 ListView add/delete/reposition
        /// animations by clearing ItemContainerTransitions. Used by PropertyGrid to
        /// prevent distracting transitions during list add/remove/reorder without
        /// affecting other FlatTreeListControl instances.
        /// </summary>
        public static readonly DependencyProperty SuppressItemTransitionsProperty = DPUtils.Register(_ => _.SuppressItemTransitions, false);
        public bool SuppressItemTransitions
        {
            get => (bool)this.GetValue(SuppressItemTransitionsProperty);
            set => this.SetValue(SuppressItemTransitionsProperty, value);
        }

        /// <summary>
        /// DataTemplate for the drag ghost element shown during drag-drop.
        /// DataContext is the source item (IObservableTreeNode). When null,
        /// falls back to Source.ToString(). For multi-item drag shows "N items".
        /// </summary>
        public static readonly DependencyProperty DragGhostTemplateProperty = DPUtils.Register(_ => _.DragGhostTemplate);
        public DataTemplate DragGhostTemplate
        {
            get => (DataTemplate)this.GetValue(DragGhostTemplateProperty);
            set => this.SetValue(DragGhostTemplateProperty, value);
        }

        /// <summary>
        /// Extra horizontal offset (px) added to the drag insertion line X position.
        /// The base formula aligns to the default ListViewItem style (Margin="6,0,0,0").
        /// PropertyGrid uses a no-margin ListViewItem style, so it sets this to compensate.
        /// </summary>
        public static readonly DependencyProperty InsertionLineXOffsetProperty = DPUtils.Register(_ => _.InsertionLineXOffset);
        public double InsertionLineXOffset
        {
            get => (double)this.GetValue(InsertionLineXOffsetProperty);
            set => this.SetValue(InsertionLineXOffsetProperty, value);
        }

        // ===========[ Other Properties ]====================================

        public ObservableFlatTreeStore<FlatTreeItem> Items => m_store;

        // ===========[ Template application ]====================================
        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            if (this.PART_ListView != null)
            {
                this.PART_ListView.SelectionChanged -= this.ListView_OnSelectionChanged;
                this.PART_ListView.DoubleTapped -= this.ListView_OnDoubleTapped;
                this.PART_ListView.KeyUp -= this.ListView_OnKeyUp;
                this.PART_ListView.PreviewKeyDown -= this.ListView_OnPreviewKeyDown;
                this.PART_ListView.RemoveHandler(KeyDownEvent, (KeyEventHandler)this.ListView_OnKeyDown);
                this.PART_ListView.ContainerContentChanging -= this.ListView_OnContainerContentChanging;
                this.PART_ListView.RemoveHandler(PointerPressedEvent, (PointerEventHandler)this.ListView_OnPointerPressed);
                this.PART_ListView.RemoveHandler(PointerMovedEvent, (PointerEventHandler)this.ListView_OnPointerMoved);
                this.PART_ListView.RemoveHandler(PointerReleasedEvent, (PointerEventHandler)this.ListView_OnPointerReleased);
                this.PART_ListView.PointerCaptureLost -= this.ListView_OnPointerCaptureLost;
            }

            this.PART_ListView = (ListView)this.GetTemplateChild(nameof(PART_ListView));
            this.PART_DragOverlay = this.GetTemplateChild(nameof(PART_DragOverlay)) as Canvas;
            this.PART_InsertionLine = this.GetTemplateChild(nameof(PART_InsertionLine)) as Rectangle;
            this.PART_ParentConnectorLine = this.GetTemplateChild(nameof(PART_ParentConnectorLine)) as Polyline;
            this.PART_DragGhost = this.GetTemplateChild(nameof(PART_DragGhost)) as Border;
            this.PART_DragGhostContent = this.GetTemplateChild(nameof(PART_DragGhostContent)) as ContentPresenter;

            if (this.PART_ListView == null)
            {
                return;
            }

            this.PART_ListView.SelectionChanged += this.ListView_OnSelectionChanged;
            this.PART_ListView.DoubleTapped += this.ListView_OnDoubleTapped;
            this.PART_ListView.KeyUp += this.ListView_OnKeyUp;
            this.PART_ListView.PreviewKeyDown += this.ListView_OnPreviewKeyDown;
            this.PART_ListView.ContainerContentChanging += this.ListView_OnContainerContentChanging;
            // Use AddHandler with handledEventsToo so we receive pointer and key events even
            // after the ListView marks them Handled for its own selection/scroll logic.
            this.PART_ListView.AddHandler(KeyDownEvent, (KeyEventHandler)this.ListView_OnKeyDown, true);
            this.PART_ListView.AddHandler(PointerPressedEvent, (PointerEventHandler)this.ListView_OnPointerPressed, true);
            this.PART_ListView.AddHandler(PointerMovedEvent, (PointerEventHandler)this.ListView_OnPointerMoved, true);
            this.PART_ListView.AddHandler(PointerReleasedEvent, (PointerEventHandler)this.ListView_OnPointerReleased, true);
            this.PART_ListView.PointerCaptureLost += this.ListView_OnPointerCaptureLost;

            if (this.ListViewItemContainerStyle != null)
            {
                this.PART_ListView.ItemContainerStyle = this.ListViewItemContainerStyle;
            }

            if (this.SuppressItemTransitions)
            {
                this.PART_ListView.ItemContainerTransitions = new Microsoft.UI.Xaml.Media.Animation.TransitionCollection();
            }

            this.ApplySelectionMode();
            this.PART_ListView.ItemsSource = m_store;
        }

        // ===========[ Public interface ]=========================================
        public void ScrollIntoView (FlatTreeItem item)
        {
            this.PART_ListView?.ScrollIntoView(item);
        }

        public void ExpandAll ()
        {
            if (m_store.RootNode == null)
            {
                return;
            }

            foreach (FlatTreeItem item in TreeTraversal<FlatTreeItem>.All(m_store.RootNode).ToList())
            {
                if (item.IsExpandable && !item.IsExpanded)
                {
                    item.IsExpanded = true;
                }
            }
        }

        public void CollapseAll ()
        {
            if (m_store.RootNode == null)
            {
                return;
            }

            // Collapse bottom-up so children are hidden before parents.
            foreach (FlatTreeItem item in TreeTraversal<FlatTreeItem>.All(m_store.RootNode).Reverse().ToList())
            {
                if (item.IsExpandable && item.IsExpanded)
                {
                    item.IsExpanded = false;
                }
            }
        }

        /// <summary>
        /// Replaces the current selection with the given items in one operation.
        /// Needed for Extended/Multi modes since Add-ing to SelectedItems does not
        /// flow back to the inner ListView, and setting SelectedItem in multi modes
        /// collapses selection to a single item. Fires SelectionChanged once with
        /// the computed add/remove delta.
        /// </summary>
        public void SetSelection (IEnumerable<FlatTreeItem> items)
        {
            if (this.PART_ListView == null)
            {
                return;
            }

            List<FlatTreeItem> desired = items == null
                ? new List<FlatTreeItem>()
                : items.Where(i => i != null).ToList();

            FlatTreeItem[] previous = m_selectedItems.ToArray();

            // In Single/None modes only the first requested item is honored.
            bool isMulti = (this.SelectionMode != eFlatTreeSelectionMode.Single
                            && this.SelectionMode != eFlatTreeSelectionMode.None);

            m_blockingReentrancy = true;
            try
            {
                // WinUI3 throws a COMException if ListView.SelectedItems is mutated (Clear/Add) while
                // SelectionMode is Single or None - there the selection runs through SelectedItem instead.
                // Only touch SelectedItems in the multi-select modes.
                if (isMulti)
                {
                    this.PART_ListView.SelectedItems.Clear();
                }
                else
                {
                    this.PART_ListView.SelectedItem = null;
                }

                foreach (FlatTreeItem stale in previous)
                {
                    stale.IsSelected = false;
                }
                m_selectedItems.Clear();

                FlatTreeItem primary = null;
                if (isMulti)
                {
                    foreach (FlatTreeItem item in desired)
                    {
                        this.PART_ListView.SelectedItems.Add(item);
                        item.IsSelected = true;
                        m_selectedItems.Add(item);
                        primary ??= item;
                    }

                    // Do NOT set PART_ListView.SelectedItem in Multi/Extended - in Extended mode
                    // the setter clears SelectedItems and sets just that one, and in Multiple mode
                    // the setter toggles. Either way it collapses the multi-selection we just built.
                    // The items are already anchored by being in SelectedItems; the getter returns
                    // the first of those for keyboard/context-menu behaviour.
                }
                else
                {
                    primary = desired.FirstOrDefault();
                    if (primary != null)
                    {
                        primary.IsSelected = true;
                        m_selectedItems.Add(primary);
                        this.PART_ListView.SelectedItem = primary;
                    }
                }

                this.SelectedItem = primary;
            }
            finally
            {
                m_blockingReentrancy = false;
            }

            // Compute delta against previous selection and fire once.
            var previousSet = new HashSet<FlatTreeItem>(previous);
            var currentSet = new HashSet<FlatTreeItem>(m_selectedItems);
            FlatTreeItem[] added = m_selectedItems.Where(i => !previousSet.Contains(i)).ToArray();
            FlatTreeItem[] removed = previous.Where(i => !currentSet.Contains(i)).ToArray();
            if (added.Length > 0 || removed.Length > 0)
            {
                this.FireSelectionChanged(added, removed);
            }
        }

        /// <summary>
        /// Finds the row (visible or collapsed) that wraps the given source node, or null when no row
        /// currently represents it. Searches the full tree, not just the realized/expanded rows.
        /// </summary>
        public FlatTreeItem FindItemForSource (IObservableTreeNode source)
        {
            if (source == null || m_store.RootNode == null)
            {
                return null;
            }

            return _FindItemForSource(m_store.RootNode, source);
        }

        // Recurse via AllChildren (visible + collapsed) rather than TreeTraversal so the search reaches
        // rows parked inside collapsed parents - which is exactly what programmatic selection must expand to.
        private static FlatTreeItem _FindItemForSource (FlatTreeItem node, IObservableTreeNode source)
        {
            if (node.Source == source)
            {
                return node;
            }

            foreach (FlatTreeItem child in node.AllChildren)
            {
                FlatTreeItem found = _FindItemForSource(child, source);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// Selects the row wrapping the given source node, expanding any collapsed ancestors first so the
        /// row is realized, and optionally scrolling it into view. Returns false when no row matches the
        /// source or the control isn't ready to take a selection yet.
        /// </summary>
        public bool TrySelectItemForSource (IObservableTreeNode source, bool scrollIntoView = true)
        {
            if (this.PART_ListView == null)
            {
                return false;
            }

            FlatTreeItem item = this.FindItemForSource(source);
            if (item == null)
            {
                return false;
            }

            // Expand collapsed ancestors top-down so the target row moves out of its parents'
            // hidden-children lists and into the visible store before we select / scroll to it.
            var ancestry = new List<FlatTreeItem>();
            for (FlatTreeItem ancestor = item.Parent; ancestor != null; ancestor = ancestor.Parent)
            {
                ancestry.Add(ancestor);
            }

            for (int i = ancestry.Count - 1; i >= 0; --i)
            {
                if (ancestry[i].IsExpandable && !ancestry[i].IsExpanded)
                {
                    ancestry[i].IsExpanded = true;
                }
            }

            // Defer the select + scroll. Expanding a collapsed ancestor above reveals rows whose
            // containers aren't realized until the next layout pass, so selecting / scrolling in the
            // same synchronous beat silently no-ops. Posting to the dispatcher lets layout catch up
            // first, and also decouples this from callers that invoke it from inside a pointer/input event.
            void SelectAndScroll ()
            {
                this.SetSelection(new[] { item });
                if (scrollIntoView)
                {
                    this.ScrollIntoView(item);
                }
            }

            var dispatcher = this.DispatcherQueue;
            if (dispatcher != null)
            {
                dispatcher.TryEnqueue(SelectAndScroll);
            }
            else
            {
                SelectAndScroll();
            }

            return true;
        }

        // ===========[ ListView event handlers ]==================================
        private void ListView_OnSelectionChanged (object sender, SelectionChangedEventArgs e)
        {
            if (m_blockingReentrancy)
            {
                return;
            }

            FlatTreeItem[] added = e.AddedItems.OfType<FlatTreeItem>().ToArray();
            FlatTreeItem[] removed = e.RemovedItems.OfType<FlatTreeItem>().ToArray();
            m_blockingReentrancy = true;
            try
            {
                if (this.SelectionMode == eFlatTreeSelectionMode.Single)
                {
                    // In Single mode, always fully replace selection. After tree restructures
                    // (e.g. reparenting via drag-drop), items can become orphaned in SelectedItems
                    // because the ListView silently drops them without firing SelectionChanged.
                    // A full clear prevents stale multi-selection.
                    foreach (FlatTreeItem item in m_selectedItems)
                    {
                        item.IsSelected = false;
                    }

                    m_selectedItems.Clear();
                }
                else
                {
                    foreach (FlatTreeItem item in removed)
                    {
                        item.IsSelected = false;
                        this.SelectedItems.Remove(item);
                    }
                }

                foreach (FlatTreeItem item in added)
                {
                    item.IsSelected = true;
                    if (!this.SelectedItems.Contains(item))
                    {
                        this.SelectedItems.Add(item);
                    }
                }

                this.SelectedItem = this.PART_ListView.SelectedItem as FlatTreeItem;
            }
            finally
            {
                m_blockingReentrancy = false;
            }

            // Raised once the change is finished, as SetSelection does, so a handler can set SelectedItem to send the
            //  selection elsewhere. While the block is up, that would change the property and nothing else.
            this.FireSelectionChanged(added, removed);
        }

        private void ListView_OnDoubleTapped (object sender, DoubleTappedRoutedEventArgs e)
        {
            // Determine the actual tapped FlatTreeItem by walking up from OriginalSource
            // to find the ListViewItem container. Using SelectedItem instead would cause
            // double-tapping any interactive editor (TextBox, Button, etc.) inside a row
            // to toggle whichever item happens to be selected, not the actually-tapped row.
            FlatTreeItem tappedItem = null;
            if (e.OriginalSource is DependencyObject source)
            {
                DependencyObject current = source;
                while (current != null)
                {
                    if (current is ListViewItem lvi && this.PART_ListView.ItemFromContainer(lvi) is FlatTreeItem flatItem)
                    {
                        tappedItem = flatItem;
                        break;
                    }

                    current = VisualTreeHelper.GetParent(current);
                }
            }

            if (tappedItem != null && IsPressForTheRow(e.OriginalSource as DependencyObject))
            {
                this.OnRowDoubleClicked(tappedItem);
            }
        }

        /// <summary>
        /// Whether a press or double click that landed on <paramref name="source"/> is the row's, to drag or open it by. One
        /// inside a button, an editor, or anything else in the row with its own use for a press or a drag (selecting text,
        /// moving a slider) is left to that.
        /// </summary>
        internal static bool IsPressForTheRow (DependencyObject source)
        {
            for (DependencyObject current = source; current != null && current is not ListViewItem; current = VisualTreeHelper.GetParent(current))
            {
                // The editors of this library count whole, rims and all, not only the text boxes and buttons inside them
                bool hasItsOwnUseForIt = current is IUserEditNotifier
                    || current is NumericEditor
                    || current is ButtonBase
                    || current is TextBox
                    || current is PasswordBox
                    || current is RichEditBox
                    || current is Slider
                    || current is ScrollBar
                    || current is Thumb
                    || current is GridSplitter
                    || current is ComboBox
                    || current is ToggleSwitch
                    || (current is TextBlock text && text.IsTextSelectionEnabled)
                    || (current is RichTextBlock richText && richText.IsTextSelectionEnabled);

                if (hasItsOwnUseForIt)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// A double click landed on a row: toggles its expansion when that is on, then raises
        /// <see cref="ItemDoubleClicked"/> and <see cref="ItemActivated"/> for it
        /// </summary>
        internal void OnRowDoubleClicked (FlatTreeItem item)
        {
            if (this.ShouldToggleExpansionOnDoubleClick && item.IsExpandable)
            {
                item.IsExpanded = !item.IsExpanded;
            }

            this.ItemDoubleClicked?.Invoke(this, item);
            this.ItemActivated?.Invoke(this, item);
        }

        private void ListView_OnPreviewKeyDown (object sender, KeyRoutedEventArgs e)
        {
            // Enter only ever opens the selected row here: it never selects or expands. The ListView has its own use for
            //  Enter, which has to be headed off. ListViewBase::OnKeyDown treats Enter on a focused ListViewItem as the
            //  item's primary gesture and selects it (OnItemPrimaryInteractionGesture), but it skips a KeyDown that arrives
            //  already handled, and so does ListViewBaseItem::OnKeyDown. See ListViewBase_Partial_Interaction.cpp and
            //  ListViewBaseItem_Partial.cpp in microsoft/microsoft-ui-xaml (dxaml/xcp/dxaml/lib). So Enter is decided here,
            //  in the tunneling PreviewKeyDown, before either sees it:
            //  - A row is selected: open it (once for a held key) and take the key.
            //  - Nothing is selected: the key is handled only for as long as it takes to pass the ListView, so the
            //    focused row is not selected, and ListView_OnKeyDown, which runs after the ListView's own handling, hands
            //    it back unhandled so it bubbles on to whatever is above the tree.
            //  Only Enter on a row itself (or the list, when it holds focus) counts. An editor or button inside a row takes
            //  Enter for its own use, so its source is left alone.
            m_isPassingEnterOn = false;
            bool isFromRowOrList = e.OriginalSource is ListViewItem || e.OriginalSource == this.PART_ListView;
            if (!isFromRowOrList || e.Key != Windows.System.VirtualKey.Enter)
            {
                return;
            }

            if (!this.HandleActivationKey(e.Key, e.KeyStatus.WasKeyDown))
            {
                m_isPassingEnterOn = true;
            }

            e.Handled = true;
        }

        private void ListView_OnKeyDown (object sender, KeyRoutedEventArgs e)
        {
            // The other half of ListView_OnPreviewKeyDown: Enter with nothing selected was only held back from the ListView
            if (m_isPassingEnterOn && e.Key == Windows.System.VirtualKey.Enter)
            {
                m_isPassingEnterOn = false;
                e.Handled = false;
            }
        }

        /// <summary>
        /// Enter (the main key or the keypad's, which Windows reports as the same key) opens the selected row, once for a
        /// key held down: its repeats are taken without opening it again. Returns whether the key was taken, which it is
        /// not with nothing selected.
        /// </summary>
        internal bool HandleActivationKey (Windows.System.VirtualKey key, bool isRepeat)
        {
            FlatTreeItem selected = this.SelectedItem;
            if (key != Windows.System.VirtualKey.Enter || selected == null)
            {
                return false;
            }

            if (!isRepeat)
            {
                this.ItemActivated?.Invoke(this, selected);
            }

            return true;
        }

        private void ListView_OnKeyUp (object sender, KeyRoutedEventArgs e)
        {
            // Don't intercept arrow keys when focus is inside an editor (TextBox, etc.)
            // - those keys belong to the editor for cursor movement or value nudging.
            var focused = FocusManager.GetFocusedElement(this.XamlRoot);
            if (focused is TextBox || focused is PasswordBox || focused is RichEditBox)
            {
                return;
            }

            if (e.Key == Windows.System.VirtualKey.Left || e.Key == Windows.System.VirtualKey.Right)
            {
                this.HandleExpansionKey(isLeft: e.Key == Windows.System.VirtualKey.Left);
                e.Handled = true;
            }
        }

        /// <summary>
        /// Left collapses each selected row that is expanded with children showing, or else (collapsed, or with no
        /// children) moves the selection to its parent; Right expands each selected row that is collapsed, or moves the
        /// selection to its first child. Returns the selection the key leaves, in order, the first being the primary.
        /// </summary>
        internal List<FlatTreeItem> HandleExpansionKey (bool isLeft)
        {
            // 1. Expand or collapse in place, and work out where each selected row's selection goes
            var newSelection = new List<FlatTreeItem>();
            bool didSelectionMove = false;
            foreach (FlatTreeItem item in this.SelectedItems.ToList())
            {
                FlatTreeItem target = item;
                if (isLeft)
                {
                    // A row with no children can still say it is expanded (a tree built with StartItemsExpanded starts
                    //  every row expanded), so only a row with children showing collapses
                    if (item.IsExpanded && item.Children.Count > 0)
                    {
                        item.IsExpanded = false;
                    }
                    else if (item.Parent != null && m_store.Contains(item.Parent))
                    {
                        target = item.Parent;
                    }
                }
                else if (item.IsExpandable && !item.IsExpanded)
                {
                    item.IsExpanded = true;
                }
                else if (item.IsExpanded && item.Children.Count > 0)
                {
                    target = (FlatTreeItem)item.Children[0];
                }

                didSelectionMove |= target != item;
                if (!newSelection.Contains(target))
                {
                    newSelection.Add(target);
                }
            }

            // 2. Move the selection through SetSelection, which keeps SelectedItems, each row's IsSelected and the
            //  ListView in step. Setting SelectedItem alone changes the ListView with its SelectionChanged blocked, so
            //  SelectedItems kept the row the selection left, and the next Left acted on that row again: it selected the
            //  same parent over and over and never collapsed it.
            if (didSelectionMove && this.PART_ListView != null)
            {
                this.SetSelection(newSelection);
                this.PART_ListView.ScrollIntoView(newSelection[0]);
            }

            return newSelection;
        }

        private void ListView_OnContainerContentChanging (ListViewBase sender, ContainerContentChangingEventArgs e)
        {
            if (e.ItemContainer?.ContentTemplateRoot is FlatTreeItemRow row)
            {
                // WinUI3 ContentPresenter does not update the content tree's DataContext when Content
                // changes but ContentTemplate stays the same object. Null-reset forces a real template
                // change (null -> template) so the presenter re-inflates with the new item's DataContext.
                // Note: with StackPanel ItemsPanel (no virtualization) this path is never hit on first
                // load - FlatTreeItemRow.OnLoaded handles that case instead.
                row.ContentTemplate = null;
                row.ContentTemplate = this.ItemTemplate;
                row.ExpanderGlyphForeground = this.ExpanderGlyphForeground;
            }

            if (e.ItemContainer != null)
            {
                e.ItemContainer.Margin = new Thickness(0, 0, 0, this.RowSpacing);
                if (!double.IsNaN(this.FixedRowHeight))
                {
                    e.ItemContainer.Height = this.FixedRowHeight;
                }
            }

            // Fire passthrough so consumers (e.g. PropertyGrid) can push additional state.
            this.ContainerContentChanging?.Invoke(sender, e);
        }

        // ===========[ Property change handlers ]=================================
        private void OnItemTemplateChanged ()
        {
            if (this.PART_ListView == null)
            {
                return;
            }

            for (int i = 0; i < this.PART_ListView.Items.Count; ++i)
            {
                if (this.PART_ListView.ContainerFromIndex(i) is ListViewItem container
                    && container.ContentTemplateRoot is FlatTreeItemRow row)
                {
                    row.ContentTemplate = this.ItemTemplate;
                }
            }
        }

        private void OnExpanderGlyphForegroundChanged ()
        {
            if (this.PART_ListView == null)
            {
                return;
            }

            for (int i = 0; i < this.PART_ListView.Items.Count; ++i)
            {
                if (this.PART_ListView.ContainerFromIndex(i) is ListViewItem container
                    && container.ContentTemplateRoot is FlatTreeItemRow row)
                {
                    row.ExpanderGlyphForeground = this.ExpanderGlyphForeground;
                }
            }
        }

        private void OnSelectedItemChanged (FlatTreeItem newItem)
        {
            if (m_blockingReentrancy || this.PART_ListView == null)
            {
                return;
            }

            // SelectedItem set from code replaces the selection with that one row (none for null). SetSelection does the
            //  whole job: it keeps SelectedItems, each row's IsSelected and the ListView in step, sets SelectedItem back to
            //  the same row under the reentrancy block, and raises SelectionChanged once when the selection changed, as
            //  the WPF control does. Setting the ListView's SelectedItem here instead blocked ListView_OnSelectionChanged,
            //  the only other thing that keeps SelectedItems in step, so SelectedItems kept the rows it held before.
            this.SetSelection(newItem == null ? Array.Empty<FlatTreeItem>() : new[] { newItem });
        }

        private void RebuildFromRootItems ()
        {
            // ObservableFlatTreeStore does not observe (subscribe to) the uber root when IncludeRoot=false,
            // so InsertChild/RemoveChild on the uber root fires events no one hears. Rebuild from the
            // current full state of RootItemsSource on every change instead.
            m_store.RootNode?.DisposeTree();
            m_store.RootNode = FlatTreeItem.CreateUberRoot(
                this.RootItemsSource ?? Enumerable.Empty<IObservableTreeNode>(), this.TreeDepthIndentSize, startExpanded: false, this.SiblingDisplayOrder);
        }

        private void RebuildStoreFromCurrentRoot ()
        {
            // SiblingDisplayOrder is captured into FlatTreeItem at construction; the only safe response
            // to a live change is a full rebuild of the current root (or uber root) so the new mode
            // applies consistently.
            if (this.RootItemsSource != null)
            {
                this.OnRootItemsSourceChanged(this.RootItemsSource);
                return;
            }

            if (this.Root != null)
            {
                this.OnRootChanged(this.Root);
            }
        }

        // ===========[ Apply helpers ]============================================
        private void ApplySelectionMode ()
        {
            if (this.PART_ListView == null)
            {
                return;
            }

            this.PART_ListView.SelectionMode = this.SelectionMode switch
            {
                eFlatTreeSelectionMode.None     => ListViewSelectionMode.None,
                eFlatTreeSelectionMode.Multi    => ListViewSelectionMode.Multiple,
                eFlatTreeSelectionMode.Extended => ListViewSelectionMode.Extended,
                _                               => ListViewSelectionMode.Single,
            };
        }

        private void FireSelectionChanged (FlatTreeItem[] added, FlatTreeItem[] removed)
        {
            bool isClear = this.SelectedItems.Count == 0;
            this.SelectionChanged?.Invoke(this, new SelectionChange<FlatTreeItem>(added, removed, isClear));
        }

        // ===========[ Drag/Drop Pointer Handlers ]================================

        private void ListView_OnPointerPressed (object sender, PointerRoutedEventArgs e)
        {
            if (!this.IsDragDropReorderEnabled || m_isDragging)
            {
                return;
            }

            // Only start drag from left button
            if (!e.GetCurrentPoint(this.PART_ListView).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (!IsPressForTheRow(e.OriginalSource as DependencyObject))
            {
                return;
            }

            // Find the FlatTreeItem under the pointer
            FlatTreeItem pressedItem = this.FindFlatTreeItemAtPoint(e.GetCurrentPoint(this.PART_ListView).Position);
            if (pressedItem == null || pressedItem.TreeDepth <= 0 || pressedItem.IsFalseRoot)
            {
                return;
            }

            m_isDragPending = true;
            m_dragStartPoint = e.GetCurrentPoint(this.PART_ListView).Position;
            m_dragPointer = e.Pointer;
            // Don't capture yet - let the ListView handle selection normally.
            // We'll capture once the drag threshold is exceeded in PointerMoved.
        }

        private void ListView_OnPointerMoved (object sender, PointerRoutedEventArgs e)
        {
            if (!this.IsDragDropReorderEnabled)
            {
                return;
            }

            Point currentPoint = e.GetCurrentPoint(this.PART_ListView).Position;

            if (m_isDragPending && !m_isDragging)
            {
                // Check if we've moved past the drag threshold
                double dx = currentPoint.X - m_dragStartPoint.X;
                double dy = currentPoint.Y - m_dragStartPoint.Y;
                if (Math.Sqrt(dx * dx + dy * dy) >= kDragThresholdPx)
                {
                    this.BeginDrag();
                }
                else
                {
                    return;
                }
            }

            if (!m_isDragging)
            {
                return;
            }

            // Update drag visuals
            this.UpdateDragVisuals(currentPoint);
            e.Handled = true;
        }

        private void ListView_OnPointerReleased (object sender, PointerRoutedEventArgs e)
        {
            if (m_isDragging)
            {
                this.CompleteDrag();
                e.Handled = true;
            }

            this.CancelDragPending(e.Pointer);
        }

        private void ListView_OnPointerCaptureLost (object sender, PointerRoutedEventArgs e)
        {
            if (m_isDragging)
            {
                this.CancelDrag();
            }

            m_isDragPending = false;
        }

        // ===========[ Drag/Drop Logic ]==========================================

        private void BeginDrag ()
        {
            // Reset measured row position (will be lazily computed in UpdateDragVisuals)
            m_rowXInOverlay = double.NaN;

            // Find the item directly under the press point
            FlatTreeItem pressedItem = this.FindFlatTreeItemAtPoint(m_dragStartPoint);

            if (pressedItem != null && pressedItem.IsSelected && m_selectedItems.Count > 0)
            {
                // Pressed item is part of the current selection - drag all selected items
                // (supports multi-select drag where you select several, then drag one)
                m_dragItems = m_selectedItems
                    .Where(i => i.TreeDepth > 0 && !i.IsFalseRoot)
                    .ToArray();
            }
            else if (pressedItem != null && pressedItem.TreeDepth > 0 && !pressedItem.IsFalseRoot)
            {
                // Pressed item is NOT selected - drag just this single item.
                // Allows click-hold-drag without requiring prior selection.
                m_dragItems = new[] { pressedItem };
            }

            if (m_dragItems == null || m_dragItems.Length == 0)
            {
                m_isDragPending = false;
                return;
            }

            // Apply CanDragItem filter
            if (this.CanDragItem != null)
            {
                m_dragItems = m_dragItems.Where(i => this.CanDragItem(i.Source)).ToArray();
                if (m_dragItems.Length == 0)
                {
                    m_isDragPending = false;
                    return;
                }
            }

            m_isDragging = true;
            m_isDragPending = false;

            // Now capture the pointer so we receive all subsequent move/release events
            if (m_dragPointer != null)
            {
                this.PART_ListView.CapturePointer(m_dragPointer);
            }

            // Show the overlay
            if (this.PART_DragOverlay != null)
            {
                this.PART_DragOverlay.Visibility = Visibility.Visible;
            }

            // Setup ghost content
            if (this.PART_DragGhostContent != null)
            {
                if (m_dragItems.Length == 1 && this.DragGhostTemplate != null)
                {
                    // Use the template with the source item as DataContext
                    this.PART_DragGhostContent.ContentTemplate = this.DragGhostTemplate;
                    this.PART_DragGhostContent.Content = m_dragItems[0].Source;
                }
                else
                {
                    // Fallback: plain text label, in the ghost's foreground (the presenter's, which it inherits)
                    string label = m_dragItems.Length == 1
                        ? (m_dragItems[0].Source?.ToString() ?? "Item")
                        : $"{m_dragItems.Length} items";
                    this.PART_DragGhostContent.ContentTemplate = null;
                    this.PART_DragGhostContent.Content = new TextBlock { Text = label, FontSize = 11 };
                }

                this.PART_DragGhost.Visibility = Visibility.Visible;
            }
        }

        private void UpdateDragVisuals (Point cursorInListView)
        {
            if (m_dragItems == null || this.PART_DragOverlay == null)
            {
                return;
            }

            // Position the ghost at the cursor
            if (this.PART_DragGhost != null)
            {
                // Convert cursor from ListView space to overlay space
                var transform = this.PART_ListView.TransformToVisual(this.PART_DragOverlay);
                Point cursorInOverlay = transform.TransformPoint(cursorInListView);
                Canvas.SetLeft(this.PART_DragGhost, cursorInOverlay.X + 12);
                Canvas.SetTop(this.PART_DragGhost, cursorInOverlay.Y + 17);
            }

            // Determine which row the cursor is over and compute the drop target
            int hoverIndex = -1;
            double cursorYFraction = 0.5;
            double rowTopInOverlay = 0;
            double rowHeight = 0;

            for (int i = 0; i < this.PART_ListView.Items.Count; ++i)
            {
                if (this.PART_ListView.ContainerFromIndex(i) is ListViewItem container)
                {
                    var containerTransform = container.TransformToVisual(this.PART_ListView);
                    Point containerOrigin = containerTransform.TransformPoint(new Point(0, 0));
                    double containerBottom = containerOrigin.Y + container.ActualHeight;

                    if (cursorInListView.Y >= containerOrigin.Y && cursorInListView.Y < containerBottom)
                    {
                        hoverIndex = i;
                        cursorYFraction = (cursorInListView.Y - containerOrigin.Y) / container.ActualHeight;
                        rowHeight = container.ActualHeight;

                        // Convert container position to overlay space
                        var overlayTransform = container.TransformToVisual(this.PART_DragOverlay);
                        rowTopInOverlay = overlayTransform.TransformPoint(new Point(0, 0)).Y;
                        break;
                    }
                }
            }

            // If cursor is below all items, treat as end-of-list
            if (hoverIndex < 0 && m_store.Count > 0)
            {
                hoverIndex = m_store.Count - 1;
                cursorYFraction = 1.0;
                if (this.PART_ListView.ContainerFromIndex(hoverIndex) is ListViewItem lastContainer)
                {
                    rowHeight = lastContainer.ActualHeight;
                    var overlayTransform = lastContainer.TransformToVisual(this.PART_DragOverlay);
                    rowTopInOverlay = overlayTransform.TransformPoint(new Point(0, 0)).Y;
                }
            }

            if (hoverIndex < 0)
            {
                this.HideDragIndicators();
                return;
            }

            // Compute drop target. Sibling order is threaded in so the returned InsertIndex stays
            // source-space even when the visual list is reversed.
            double indentSize = this.TreeDepthIndentSize;
            var dropTarget = FlatTreeDragDropManager.ComputeDropTarget(
                m_store, m_dragItems, hoverIndex, cursorYFraction, cursorInListView.X, indentSize,
                this.SiblingDisplayOrder
            );

            // Validate
            if (dropTarget == null
                || !FlatTreeDragDropManager.ValidateDropTarget(m_dragItems, dropTarget, this.CanDropItem))
            {
                this.HideDragIndicators();
                m_currentDropTarget = null;
                return;
            }

            m_currentDropTarget = dropTarget;

            // Lazily measure the row content X position in overlay coords. This captures
            // the ListViewItem container's ContentPresenter margin (6px in the default
            // AJut_FlatTree_ListViewItemStyle, 0 in PropertyGrid's no-chrome style) and
            // any ListView internal chrome offset, so all line positions are calculated
            // correctly regardless of container style.
            if (double.IsNaN(m_rowXInOverlay))
            {
                if (this.PART_ListView.ContainerFromIndex(hoverIndex) is ListViewItem measureContainer)
                {
                    FlatTreeItemRow measureRow = FindDescendant<FlatTreeItemRow>(measureContainer);
                    if (measureRow != null)
                    {
                        m_rowXInOverlay = measureRow.TransformToVisual(this.PART_DragOverlay)
                            .TransformPoint(new Point(0, 0)).X;
                    }
                }

                if (double.IsNaN(m_rowXInOverlay))
                {
                    m_rowXInOverlay = 6.0;
                }
            }

            // Compute shared line Y (gap between rows) and insertion line X (content column start).
            // When hovering in the top half of the first row, clamp to the bottom edge so the
            // insertion indicator never appears above the root of the tree.
            double lineY;
            if (hoverIndex == 0 && cursorYFraction < 0.5)
            {
                lineY = rowTopInOverlay + rowHeight;
            }
            else
            {
                lineY = cursorYFraction < 0.5 ? rowTopInOverlay : rowTopInOverlay + rowHeight;
            }
            const double kExpanderColumnWidth = 18.0;
            double lineX = m_rowXInOverlay + dropTarget.TargetDepth * indentSize + kExpanderColumnWidth + this.InsertionLineXOffset;

            // Position the insertion line at the content column start for the target depth
            if (this.PART_InsertionLine != null)
            {
                Canvas.SetLeft(this.PART_InsertionLine, lineX);
                Canvas.SetTop(this.PART_InsertionLine, lineY - kInsertionLineHeight / 2.0);
                this.PART_InsertionLine.Width = Math.Max(0, this.PART_DragOverlay.ActualWidth - lineX - 4.0);
                this.PART_InsertionLine.Height = kInsertionLineHeight;
                this.PART_InsertionLine.Visibility = Visibility.Visible;

                if (this.InsertionLineBrush != null)
                {
                    this.PART_InsertionLine.Fill = this.InsertionLineBrush;
                }
            }

            // Position the parent connector L-shape and highlight the parent's chevron
            this.ClearParentHighlight();

            int parentStoreIndex = FlatTreeDragDropManager.FindParentStoreIndex(m_store, dropTarget);
            if (parentStoreIndex >= 0 && this.PART_ListView.ContainerFromIndex(parentStoreIndex) is ListViewItem parentContainer)
            {
                // Highlight the parent's chevron
                FlatTreeItemRow parentRow = FindDescendant<FlatTreeItemRow>(parentContainer);
                if (parentRow != null)
                {
                    m_highlightedParentOriginalBrush = parentRow.ExpanderGlyphForeground;
                    m_highlightedParentRow = parentRow;
                    Brush highlightBrush = this.DragTargetHighlightBrush ?? this.InsertionLineBrush;
                    if (highlightBrush != null)
                    {
                        parentRow.ExpanderGlyphForeground = highlightBrush;
                    }
                }

                // Draw an L-shape: vertical from parent's chevron down, then horizontal to insertion line
                if (this.PART_ParentConnectorLine != null)
                {
                    var parentTransform = parentContainer.TransformToVisual(this.PART_DragOverlay);
                    double parentCenterY = parentTransform.TransformPoint(new Point(0, 0)).Y
                                         + parentContainer.ActualHeight / 2.0;

                    // Chevron center X in overlay space (9 = half of 18px expander column)
                    int parentDepth = dropTarget.TargetDepth - 1;
                    double chevronX = m_rowXInOverlay + parentDepth * indentSize + 9.0;

                    // L-shape: top of vertical, corner, end of horizontal
                    double topY = Math.Min(parentCenterY, lineY) + 5.0;
                    double bottomY = Math.Max(parentCenterY, lineY);

                    var points = new PointCollection
                    {
                        new Point(chevronX, topY),
                        new Point(chevronX, bottomY),
                        new Point(lineX, bottomY),
                    };
                    this.PART_ParentConnectorLine.Points = points;
                    this.PART_ParentConnectorLine.Visibility = Visibility.Visible;

                    if (this.ParentConnectorBrush != null)
                    {
                        this.PART_ParentConnectorLine.Stroke = this.ParentConnectorBrush;
                    }
                }
            }
            else
            {
                if (this.PART_ParentConnectorLine != null)
                {
                    this.PART_ParentConnectorLine.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void CompleteDrag ()
        {
            if (m_dragItems != null && m_currentDropTarget != null && m_currentDropTarget.IsValid)
            {
                IObservableTreeNode[] sourceNodes = m_dragItems.Select(i => i.Source).ToArray();

                // Fire the event so consumers can cancel or handle it themselves
                var args = new FlatTreeReorderEventArgs(sourceNodes, m_currentDropTarget.TargetParent, m_currentDropTarget.InsertIndex);
                this.DragDropReorderRequested?.Invoke(this, args);

                if (!args.Cancel)
                {
                    FlatTreeDragDropManager.ExecuteReorder(sourceNodes, m_currentDropTarget);
                }
            }

            this.CancelDrag();
        }

        private void CancelDrag ()
        {
            m_isDragging = false;
            m_isDragPending = false;
            m_dragItems = null;
            m_currentDropTarget = null;

            // Release pointer capture
            if (m_dragPointer != null && this.PART_ListView != null)
            {
                this.PART_ListView.ReleasePointerCapture(m_dragPointer);
                m_dragPointer = null;
            }

            this.HideDragIndicators();

            if (this.PART_DragOverlay != null)
            {
                this.PART_DragOverlay.Visibility = Visibility.Collapsed;
            }

            if (this.PART_DragGhost != null)
            {
                this.PART_DragGhost.Visibility = Visibility.Collapsed;
            }
        }

        private void CancelDragPending (Pointer pointer)
        {
            if (m_isDragPending)
            {
                m_isDragPending = false;
            }
        }

        private void HideDragIndicators ()
        {
            if (this.PART_InsertionLine != null)
            {
                this.PART_InsertionLine.Visibility = Visibility.Collapsed;
            }

            if (this.PART_ParentConnectorLine != null)
            {
                this.PART_ParentConnectorLine.Visibility = Visibility.Collapsed;
            }

            this.ClearParentHighlight();
        }

        private void ClearParentHighlight ()
        {
            if (m_highlightedParentRow != null)
            {
                m_highlightedParentRow.ExpanderGlyphForeground = m_highlightedParentOriginalBrush;
                m_highlightedParentRow = null;
                m_highlightedParentOriginalBrush = null;
            }
        }

        private static T FindDescendant<T> (DependencyObject parent) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; ++i)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match)
                {
                    return match;
                }

                T descendant = FindDescendant<T>(child);
                if (descendant != null)
                {
                    return descendant;
                }
            }

            return null;
        }

        private FlatTreeItem FindFlatTreeItemAtPoint (Point pointInListView)
        {
            if (this.PART_ListView == null)
            {
                return null;
            }

            for (int i = 0; i < this.PART_ListView.Items.Count; ++i)
            {
                if (this.PART_ListView.ContainerFromIndex(i) is ListViewItem container)
                {
                    var transform = container.TransformToVisual(this.PART_ListView);
                    Point origin = transform.TransformPoint(new Point(0, 0));
                    if (pointInListView.Y >= origin.Y
                        && pointInListView.Y < origin.Y + container.ActualHeight)
                    {
                        return this.PART_ListView.ItemFromContainer(container) as FlatTreeItem;
                    }
                }
            }

            return null;
        }

        // ===========[ Subclasses/structs ]=======================================
        // Hears RootItemsSource's changes on the tree control's behalf, holding the control weakly. The source holds this
        // listener through its CollectionChanged, so a strong hold would let a source that outlives the control keep it alive
        // (the rows follow their own nodes the same way, see FlatTreeItem). Once the control is gone, the listener unhooks
        // itself on the source's next change.
        private sealed class RootItemsListener
        {
            private readonly WeakReference<FlatTreeListControl> m_owner;
            private readonly INotifyCollectionChanged m_rootItems;

            public RootItemsListener (FlatTreeListControl owner, INotifyCollectionChanged rootItems)
            {
                m_owner = new WeakReference<FlatTreeListControl>(owner);
                m_rootItems = rootItems;
                m_rootItems.CollectionChanged += this.OnRootItemsChanged;
            }

            public void Detach () => m_rootItems.CollectionChanged -= this.OnRootItemsChanged;

            private void OnRootItemsChanged (object sender, NotifyCollectionChangedEventArgs e)
            {
                if (m_owner.TryGetTarget(out FlatTreeListControl owner))
                {
                    owner.RebuildFromRootItems();
                }
                else
                {
                    this.Detach();
                }
            }
        }
    }

    // ===========[ eFlatTreeSelectionMode ]=====================================
    public enum eFlatTreeSelectionMode
    {
        None,
        Single,
        Multi,
        Extended,   // click = replace selection; Ctrl+click = add to selection
    }
}
