namespace AJut.UX.Controls
{
    using AJut.Tree;
    using AJut.UX.Docking;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Linq;
    using Windows.Foundation;
    using APUtils = AJut.UX.APUtils<DockZone>;
    using DPUtils = AJut.UX.DPUtils<DockZone>;

    // ===========[ DockZone ]====================================================
    // WinUI3 docking zone control. Backed by a DockZoneViewModel which drives
    // the layout: Empty / Single / Tabbed / Horizontal-split / Vertical-split.
    //
    // Implements IDockZoneUI so DockZoneViewModel can be platform-agnostic:
    //   RenderSize       -> ActualWidth / ActualHeight
    //   SetTargetSizeAsync -> schedules SetTargetSize on the DispatcherQueue
    //
    // The template contains only PART_Root (a Grid). All structural children
    // (DockLeafLayout, child DockZones, GridSplitters) are built in code-behind
    // via RebuildLayout() whenever the ViewModel's Orientation or DockedContent changes.
    //
    // Leaf layout (Single / Tabbed orientations) is delegated to DockLeafLayout, a
    // proper WinUI3 Control with its own ControlTemplate in DockLeafLayout.xaml. This
    // gives the 3-row structure (header / content / tab strip) a real XAML home so
    // theming, border overlap, and padding live in markup rather than code.
    //
    // Drags (a header or tab torn off, a tab reordered) start here, and DockingManager runs them.
    //
    // Template part:
    //   PART_Root - Grid populated by code-behind

    [TemplatePart(Name = nameof(PART_Root), Type = typeof(Grid))]
    [TemplatePart(Name = nameof(PART_EmptyPlaceholder), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_EmptyLabel), Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_DragGhost), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_DragGhostLabel), Type = typeof(TextBlock))]
    [TemplatePart(Name = nameof(PART_DragInsertLine), Type = typeof(Border))]
    public sealed class DockZone : Control, IDockZoneUI
    {
        // ===========[ Fields ]===============================================
        private Grid m_dropOverlay;
        private DockDropInsertionDriverWidget m_overlayLeft, m_overlayTop, m_overlayRight, m_overlayBottom, m_overlayCenter;
        private readonly ObservableCollection<DockZone> m_childZones = new();
        private Size m_lastArrangedSize;

        // Header-drag threshold state (reset at each RebuildLayout)
        private bool m_headerDragPending;
        private Point m_headerDragLocalPressPt;
        private Point m_headerDragScreenPressPt;
        private DockZone m_headerDragZone;   // zone to pass to InitiateDrag

        // Tab strip state - valid during BuildTabNavContent lifetime
        private StackPanel m_tabPanel;
        private ScrollViewer m_tabScrollViewer;
        private DockTabScrollButton m_tabLeftScrollBtn;
        private DockTabScrollButton m_tabRightScrollBtn;
        private DockTabItem m_tabReorderDragItem;
        private int m_tabReorderSourceIdx = -1;
        private int m_tabReorderTargetIdx = -1;
        private readonly List<double> m_tabReorderWidths = new List<double>();

        // Close buttons built per-rebuild inside the leaf header and each tab. Tracked so their Click
        // (and the tab button's PointerPressed AddHandler) get unhooked in DetachLayoutSubscriptions -
        // otherwise each one lingers holding a delegate back to this DockZone after every rebuild.
        private readonly List<DockCloseButton> m_activeCloseButtons = new();
        private static readonly PointerEventHandler g_suppressPointerPressedHandler = SuppressPointerPressed;

        // The panel titles built per-rebuild in the same places. Each follows its panel's adapter, which outlives it, so they
        // are released in DetachLayoutSubscriptions too.
        private readonly List<DockPanelTitle> m_activeTitles = new();

        // Whether this zone's window is active, as its DockingManager last reported it. Focus stays put when a WinUI
        // window deactivates, so this is what lets the panel header stop showing it is the panel being typed into.
        private bool m_isWindowActive = true;

        // ===========[ Construction ]=========================================
        static DockZone()
        {
            // Allow DockingManager.FindFirstAvailableDockZone / CloseAll to walk the zone tree.
            TreeTraversal<DockZone>.SetupDefaults(
                z => (z?.ViewModel == null || z.ViewModel.Orientation == eDockOrientation.Tabbed)
                    ? Enumerable.Empty<DockZone>()
                    : (IEnumerable<DockZone>)z.ChildZones,
                z => z.ViewModel?.Parent?.UI as DockZone
            );
        }

        public DockZone()
        {
            this.DefaultStyleKey = typeof(DockZone);
            this.ChildZones = new ReadOnlyObservableCollection<DockZone>(m_childZones);
            m_childZones.CollectionChanged += OnChildZonesCollectionChanged;

            // Create a detached ViewModel (no manager). DockingManager will
            // replace this once the zone is registered.
            this.ViewModel = new DockZoneViewModel(manager: null);
        }

        // ===========[ IDockZoneUI ]==========================================

        DockZoneSize IDockZoneUI.RenderSize => new DockZoneSize(this.ActualWidth, this.ActualHeight);

        void IDockZoneUI.SetTargetSizeAsync(List<double> sizes)
        {
            this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                if (this.XamlRoot == null) { return; }
                this.SetTargetSize(sizes);
            });
        }

        // ===========[ Template ]=============================================
        // A zone's size is part of what a layout saves, so each new size this is arranged at goes to its manager, which
        // saves once the change settles when it auto-saves. Arrange is where a new size lands, and overriding it needs no
        // subscription to this zone's own events.
        protected override Size ArrangeOverride(Size finalSize)
        {
            Size arrangedSize = base.ArrangeOverride(finalSize);
            if (arrangedSize != m_lastArrangedSize)
            {
                m_lastArrangedSize = arrangedSize;
                (m_manager as DockingManager)?.OnZoneSizeChanged();
            }

            return arrangedSize;
        }

        protected override void OnApplyTemplate()
        {
            // Unsubscribe old empty placeholder events
            if (this.PART_EmptyPlaceholder != null)
            {
                this.PART_EmptyPlaceholder.PointerEntered -= this.OnEmptyPlaceholderPointerEntered;
                this.PART_EmptyPlaceholder.PointerExited -= this.OnEmptyPlaceholderPointerExited;
            }

            base.OnApplyTemplate();
            this.PART_Root = this.GetTemplateChild(nameof(this.PART_Root)) as Grid;
            this.PART_EmptyPlaceholder = this.GetTemplateChild(nameof(this.PART_EmptyPlaceholder)) as Border;
            this.PART_EmptyLabel = this.GetTemplateChild(nameof(this.PART_EmptyLabel)) as TextBlock;
            this.PART_DragGhost = this.GetTemplateChild(nameof(this.PART_DragGhost)) as Border;
            this.PART_DragGhostLabel = this.GetTemplateChild(nameof(this.PART_DragGhostLabel)) as TextBlock;
            this.PART_DragInsertLine = this.GetTemplateChild(nameof(this.PART_DragInsertLine)) as Border;

            // Subscribe empty placeholder pointer events
            if (this.PART_EmptyPlaceholder != null)
            {
                this.PART_EmptyPlaceholder.PointerEntered += this.OnEmptyPlaceholderPointerEntered;
                this.PART_EmptyPlaceholder.PointerExited += this.OnEmptyPlaceholderPointerExited;
            }

            this.BuildDropOverlay();

            // Add the drop overlay to the outer template Grid (PART_Root's parent) so it
            // renders above PART_EmptyPlaceholder and other template siblings.
            if (m_dropOverlay != null && this.PART_Root?.Parent is Grid outerGrid)
            {
                outerGrid.Children.Add(m_dropOverlay);
            }

            this.RebuildLayout();
        }
        public Grid PART_Root { get; private set; }
        private Border PART_EmptyPlaceholder { get; set; }
        private TextBlock PART_EmptyLabel { get; set; }
        private Border PART_DragGhost { get; set; }
        private TextBlock PART_DragGhostLabel { get; set; }
        private Border PART_DragInsertLine { get; set; }

        // ===========[ Dependency Properties - ViewModel / Manager ]=========

        public static readonly DependencyProperty ViewModelProperty = DPUtils.Register(_ => _.ViewModel, (d, e) => d.OnViewModelChanged(e));
        public DockZoneViewModel ViewModel
        {
            get => (DockZoneViewModel)this.GetValue(ViewModelProperty);
            set => this.SetValue(ViewModelProperty, value);
        }

        private IDockingManager m_manager;
        public IDockingManager Manager
        {
            get => m_manager;
            internal set
            {
                if (m_manager != value)
                {
                    m_manager = value;
                    if (this.ViewModel != null && this.ViewModel.Manager == null)
                    {
                        this.ViewModel.Manager = m_manager;
                    }

                    this.OnResetIsSetup();
                }
            }
        }

        // ===========[ Dependency Properties - State ]========================

        // IsSetup: true when both ViewModel and Manager are non-null.
        public static readonly DependencyProperty IsSetupProperty = DPUtils.Register(_ => _.IsSetup);
        public bool IsSetup
        {
            get => (bool)this.GetValue(IsSetupProperty);
            private set => this.SetValue(IsSetupProperty, value);
        }

        // IsEmpty: true when ViewModel is null or Orientation == Empty.
        public static readonly DependencyProperty IsEmptyProperty = DPUtils.Register(_ => _.IsEmpty);
        public bool IsEmpty
        {
            get => (bool)this.GetValue(IsEmptyProperty);
            private set => this.SetValue(IsEmptyProperty, value);
        }

        public ReadOnlyObservableCollection<DockZone> ChildZones { get; }

        // ===========[ Attached Properties - GroupId ]========================

        // Identifies a root zone within a DockingManager (used for serialization mapping).
        // Mirrors WPF DockZone.GroupId. Set explicitly or auto-assigned from Name in RegisterRootDockZones.
        public static readonly DependencyProperty GroupIdProperty = APUtils.Register(GetGroupId, SetGroupId);
        public static string GetGroupId(DependencyObject obj) => (string)obj.GetValue(GroupIdProperty);
        public static void SetGroupId(DependencyObject obj, string value) => obj.SetValue(GroupIdProperty, value);

        // ===========[ Dependency Properties - Drag Feedback ]================

        // IsDirectDropTarget: true while a drag-search is hovering over this zone.
        // DockingManager sets/clears this; triggers the drop overlay to show/hide.
        public static readonly DependencyProperty IsDirectDropTargetProperty = DPUtils.Register(
            _ => _.IsDirectDropTarget,
            (d, e) => d.OnIsDirectDropTargetChanged(e)
        );
        public bool IsDirectDropTarget
        {
            get => (bool)this.GetValue(IsDirectDropTargetProperty);
            internal set => this.SetValue(IsDirectDropTargetProperty, value);
        }

        // SeparationSize: pixel width/height of the GridSplitter columns/rows.
        public static readonly DependencyProperty SeparationSizeProperty = DPUtils.Register(_ => _.SeparationSize, 4.0);
        public double SeparationSize
        {
            get => (double)this.GetValue(SeparationSizeProperty);
            set => this.SetValue(SeparationSizeProperty, value);
        }

        // ===========[ Layout Building ]======================================

        private void RebuildLayout()
        {
            if (this.PART_Root == null)
            {
                return;
            }

            // WinUI3 does not auto-detach UIElements from their old parent when a new
            // parent tries to claim them (unlike WPF). Display UIElements are reused
            // across rebuilds, so if a DockLeafLayout's ContentPresenter still holds the
            // display element when we try to reparent it to a NEW ContentPresenter, WinUI3
            // throws a WinRT COM exception. Null out PanelContent on all outgoing leaf
            // layouts BEFORE the Children.Clear() so the display element is detached from
            // its old ContentPresenter while the layout is still properly in the visual tree.
            //
            // Same pass also unhooks the events DockZone subscribed against each old leaf,
            // tab item, scroll button, scroll viewer, and tab panel. The transient targets
            // would normally be garbage on their own, but rebuilds run hot - leaving stale
            // subs around makes every cycle do more work and slows things down over time.
            this.DetachLayoutSubscriptions();

            this.PART_Root.Children.Clear();
            this.PART_Root.RowDefinitions.Clear();
            this.PART_Root.ColumnDefinitions.Clear();
            this.HideEmptyPlaceholder();

            if (this.ViewModel == null)
            {
                return;
            }

            switch (this.ViewModel.Orientation)
            {
                case eDockOrientation.Empty:
                    this.BuildEmptyLayout();
                    break;

                case eDockOrientation.Single:
                    this.BuildLeafLayout(tabbed: false);
                    break;

                case eDockOrientation.Tabbed:
                    this.BuildLeafLayout(tabbed: true);
                    break;

                case eDockOrientation.Horizontal:
                case eDockOrientation.Vertical:
                    this.BuildSplitLayout();
                    break;
            }

        }

        // Walks the existing layout from the previous build and unhooks every event this
        // DockZone subscribed against transient children (leaf, tab items, scroll buttons,
        // scroll viewer, tab panel, per-tab close button, header close button). Called at
        // the top of RebuildLayout before Children.Clear so the symmetric -= happens while
        // the references are still in hand.
        private void DetachLayoutSubscriptions()
        {
            if (this.PART_Root == null)
            {
                return;
            }

            foreach (var oldLeaf in this.PART_Root.Children.OfType<DockLeafLayout>().ToList())
            {
                oldLeaf.HeaderPointerPressed -= this.OnHeaderPointerPressed;
                oldLeaf.HeaderPointerMoved -= this.OnHeaderPointerMoved;
                oldLeaf.HeaderPointerReleased -= this.OnHeaderPointerReleased;
                oldLeaf.HeaderPointerCaptureLost -= this.OnHeaderPointerCaptureLost;
                oldLeaf.HeaderRightTapped -= this.OnHeaderRightTapped;

                // Detach the display element from its ContentPresenter before any reparenting -
                // see the comment in RebuildLayout for why this matters in WinUI3.
                oldLeaf.PanelContent = null;
            }

            if (m_tabPanel != null)
            {
                m_tabPanel.SizeChanged -= this.OnTabPanelSizeChanged;
                foreach (var oldTab in m_tabPanel.Children.OfType<DockTabItem>().ToList())
                {
                    oldTab.TabSelectionRequested        -= this.OnTabSelectionRequested;
                    oldTab.TabMiddleClickCloseRequested -= this.OnTabMiddleClickCloseRequested;
                    oldTab.TabTearoffDragInitiated      -= this.OnTabTearoffDragInitiated;
                    oldTab.TabReorderDragMoved          -= this.OnTabReorderDragMoved;
                    oldTab.TabReorderDropped            -= this.OnTabReorderDropped;
                    oldTab.TabDragCancelled             -= this.OnTabDragCancelled;
                    oldTab.TabRightTapped               -= this.OnTabRightTapped;
                    oldTab.Adapter = null;
                }
            }

            if (m_tabScrollViewer != null)
            {
                m_tabScrollViewer.ViewChanged -= this.OnTabScrollViewerViewChanged;
                m_tabScrollViewer.SizeChanged -= this.OnTabScrollViewerSizeChanged;
            }

            if (m_tabLeftScrollBtn != null)
            {
                m_tabLeftScrollBtn.Click -= this.OnTabScrollLeft;
            }

            if (m_tabRightScrollBtn != null)
            {
                m_tabRightScrollBtn.Click -= this.OnTabScrollRight;
            }

            // Unhook the per-rebuild close buttons (leaf header + each tab). Removing both possible
            // Click handlers and the tab button's PointerPressed handler is safe - a remove for a
            // handler a given button never had is a no-op.
            foreach (var closeBtn in m_activeCloseButtons)
            {
                closeBtn.Click -= this.OnHeaderPanelCloseBtnClicked;
                closeBtn.Click -= this.OnTabCloseBtnClicked;
                closeBtn.RemoveHandler(UIElement.PointerPressedEvent, g_suppressPointerPressedHandler);
            }

            m_activeCloseButtons.Clear();

            foreach (DockPanelTitle title in m_activeTitles)
            {
                title.Release();
            }

            m_activeTitles.Clear();
        }

        private void BuildEmptyLayout()
        {
            if (this.PART_EmptyPlaceholder != null)
            {
                this.PART_EmptyPlaceholder.Visibility = Visibility.Visible;
            }

            if (this.PART_EmptyLabel != null)
            {
                this.PART_EmptyLabel.Visibility = Visibility.Collapsed;
            }
        }

        private void HideEmptyPlaceholder()
        {
            if (this.PART_EmptyPlaceholder != null)
            {
                this.PART_EmptyPlaceholder.Visibility = Visibility.Collapsed;
            }
        }

        private void OnEmptyPlaceholderPointerEntered(object sender, PointerRoutedEventArgs e)
        {
            if (this.PART_EmptyLabel != null)
            {
                this.PART_EmptyLabel.Visibility = Visibility.Visible;
            }
        }

        private void OnEmptyPlaceholderPointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (this.PART_EmptyLabel != null)
            {
                this.PART_EmptyLabel.Visibility = Visibility.Collapsed;
            }
        }

        private void BuildLeafLayout(bool tabbed)
        {
            // Cancel any in-progress header drag (the old leaf layout is being replaced).
            m_headerDragPending = false;

            int selectedIndex = this.ViewModel.SelectedIndex;
            var selectedAdapter = (selectedIndex >= 0 && selectedIndex < this.ViewModel.DockedContent.Count)
                ? this.ViewModel.DockedContent[selectedIndex]
                : this.ViewModel.DockedContent.FirstOrDefault();

            // Header content UIElement: the selected panel's title + optional close button.
            // Foreground is NOT set here - it inherits from DockLeafLayout.Foreground (set via Style).
            FrameworkElement headerTitle = null;
            if (selectedAdapter != null)
            {
                headerTitle = this.BuildTitle(selectedAdapter, untitledText: string.Empty);
                headerTitle.Margin = new Thickness(6, 4, 6, 4);
            }

            var dockingManager = m_manager as DockingManager;
            var hostWindow = dockingManager?.GetWindowForZone(this);

            // Show the panel-level close button when the docking manager allows it and the
            // adapter is closable. Hide only when this is the last panel in the root zone
            // of a tearoff window (can't leave an empty root zone).
            bool isLastPanelInTearoffRoot = dockingManager != null
                && hostWindow != null
                && hostWindow != dockingManager.RootWindow
                && dockingManager.GetRootDockZoneForWindow(hostWindow) == this
                && this.ViewModel.DockedContent.Count <= 1;

            UIElement headerContent;
            if (!isLastPanelInTearoffRoot && dockingManager?.ShowPanelClose == true && selectedAdapter != null && selectedAdapter.IsClosable)
            {
                var headerCloseBtn = new DockCloseButton
                {
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(2, 2, 2, 2),
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Tag = selectedAdapter,
                };
                headerCloseBtn.Click += this.OnHeaderPanelCloseBtnClicked;
                m_activeCloseButtons.Add(headerCloseBtn);

                var hGrid = new Grid();
                hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(headerTitle, 0);
                Grid.SetColumn(headerCloseBtn, 1);
                hGrid.Children.Add(headerTitle);
                hGrid.Children.Add(headerCloseBtn);
                headerContent = hGrid;
            }
            else
            {
                headerContent = headerTitle;
            }

            // WinUI3 does not auto-detach UIElements from their old parent (unlike WPF).
            // If the display element is still hosted in a ContentPresenter from the tearoff
            // that triggered this drop, explicitly detach it before claiming it here.
            var displayElement = selectedAdapter?.Display as UIElement;
            if (displayElement != null)
            {
                if (VisualTreeHelper.GetParent(displayElement) is ContentPresenter existingCp)
                {
                    existingCp.Content = null;
                }
            }

            // DockLeafLayout owns the 3-row visual structure (header / content / tab strip).
            // All visual DPs are pushed directly - WinUI3 TemplateBinding does not backfill.
            var leaf = new DockLeafLayout
            {
                IsTabbed = tabbed,
                HeaderContent = headerContent,
                PanelContent = displayElement,
            };

            if (tabbed)
            {
                leaf.TabNavContent = this.BuildTabNavContent(selectedAdapter);
            }

            // Forward header pointer events to this DockZone's handlers.
            // DockLeafLayout passes this.PART_HeaderBar (a Border) as the event sender,
            // so existing handler casts - (Border)sender - remain valid.
            leaf.HeaderPointerPressed += this.OnHeaderPointerPressed;
            leaf.HeaderPointerMoved += this.OnHeaderPointerMoved;
            leaf.HeaderPointerReleased += this.OnHeaderPointerReleased;
            leaf.HeaderPointerCaptureLost += this.OnHeaderPointerCaptureLost;
            leaf.HeaderRightTapped += this.OnHeaderRightTapped;

            this.PART_Root.Children.Add(leaf);

            // A rebuilt leaf starts unfocused; the focus may well still be within this zone
            this.RefreshPanelFocus();
        }

        // Returns the tab-navigation Grid (left scroll btn + ScrollViewer + right scroll btn).
        // The outer wrapper Border (background, top border, padding) lives in DockLeafLayout's
        // this.PART_TabStripWrapper template part - only the inner content is built here.
        //
        // All per-tab drag logic lives in DockTabItem (events surfaced as high-level named
        // handlers). No anonymous closures - fields m_tab* hold the current strip objects
        // so named handlers can reference them without captures.
        private FrameworkElement BuildTabNavContent(DockingContentAdapterModel selectedAdapter)
        {
            m_tabPanel = new StackPanel { Orientation = Orientation.Horizontal };
            m_tabReorderTargetIdx = -1;
            var dockingManager = m_manager as DockingManager;

            for (int i = 0; i < this.ViewModel.DockedContent.Count; i++)
            {
                var adapter = this.ViewModel.DockedContent[i];
                bool isSelected = adapter == selectedAdapter;

                // Tab border logic:
                //   Left  : first tab and selected tab get a left border (outer edge + selected outline)
                //   Top   : never - the selected tab's open top joins the content panel above, and the
                //           unselected tabs sit just under the content panel's bottom border, which is their top edge
                //   Right : every tab except those immediately left of a selected tab (selected provides its own left)
                //   Bottom: always - visible outline at the bottom of the tab strip
                bool nextIsSelected = (i + 1 < this.ViewModel.DockedContent.Count)
                    && (this.ViewModel.DockedContent[i + 1] == selectedAdapter);

                int leftBorder = (i == 0 || isSelected) ? 1 : 0;
                int rightBorder = nextIsSelected ? 0 : 1;

                var tabItem = new DockTabItem
                {
                    Index = i,
                    Adapter = adapter,
                    IsSelected = isSelected,
                    BorderThickness = new Thickness(leftBorder, 0, rightBorder, 1),
                    DragThresholdPixels = dockingManager?.DragThresholdPixels ?? DockTabItem.kDefaultDragThresholdPixels,
                };
                tabItem.Content = this.BuildTabContent(adapter, tabItem, dockingManager);

                tabItem.TabSelectionRequested        += this.OnTabSelectionRequested;
                tabItem.TabMiddleClickCloseRequested += this.OnTabMiddleClickCloseRequested;
                tabItem.TabTearoffDragInitiated      += this.OnTabTearoffDragInitiated;
                tabItem.TabReorderDragMoved          += this.OnTabReorderDragMoved;
                tabItem.TabReorderDropped            += this.OnTabReorderDropped;
                tabItem.TabDragCancelled             += this.OnTabDragCancelled;
                tabItem.TabRightTapped               += this.OnTabRightTapped;

                m_tabPanel.Children.Add(tabItem);
            }

            // Trailing spacer: when fully scrolled right, the right scroll button disappears.
            // Without a spacer the cursor lands on the last tab's X button. The spacer adds
            // dead empty space so there is nothing clickable under the vanishing right button.
            m_tabPanel.Children.Add(new Border { Width = 32 });

            m_tabScrollViewer = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Enabled,
                VerticalScrollMode = ScrollMode.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = m_tabPanel,
            };

            m_tabLeftScrollBtn = new DockTabScrollButton
            {
                Content = "◂",
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            m_tabLeftScrollBtn.Click += this.OnTabScrollLeft;

            m_tabRightScrollBtn = new DockTabScrollButton
            {
                Content = "▸",
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            m_tabRightScrollBtn.Click += this.OnTabScrollRight;

            m_tabScrollViewer.ViewChanged   += this.OnTabScrollViewerViewChanged;
            m_tabPanel.SizeChanged          += this.OnTabPanelSizeChanged;
            m_tabScrollViewer.SizeChanged   += this.OnTabScrollViewerSizeChanged;

            var navGrid = new Grid();
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(m_tabLeftScrollBtn, 0);
            Grid.SetColumn(m_tabScrollViewer, 1);
            Grid.SetColumn(m_tabRightScrollBtn, 2);
            navGrid.Children.Add(m_tabLeftScrollBtn);
            navGrid.Children.Add(m_tabScrollViewer);
            navGrid.Children.Add(m_tabRightScrollBtn);

            // Return only the inner nav grid. The outer wrapper (background, top border, padding)
            // is this.PART_TabStripWrapper in DockLeafLayout's ControlTemplate - see DockLeafLayout.xaml.
            return navGrid;
        }

        // Builds a panel's title for the header or a tab, tracked so the next rebuild has it let go of the panel.
        private DockPanelTitle BuildTitle(DockingContentAdapterModel adapter, string untitledText, FrameworkElement tooltipOwner = null)
        {
            var title = new DockPanelTitle(adapter, untitledText, tooltipOwner);
            m_activeTitles.Add(title);
            return title;
        }

        // Builds the content UIElement for a single tab (label + optional close button). The whole tab shows the tooltip.
        private UIElement BuildTabContent(DockingContentAdapterModel adapter, DockTabItem tabItem, DockingManager dockingManager)
        {
            DockPanelTitle tabLabel = this.BuildTitle(adapter, untitledText: $"Tab {tabItem.Index + 1}", tooltipOwner: tabItem);
            tabLabel.Padding = new Thickness(6, 3, 6, 3);

            if (dockingManager?.ShowTabHeaderClose != true || !adapter.IsClosable)
            {
                return tabLabel;
            }

            var tabCloseBtn = new DockCloseButton
            {
                Padding = new Thickness(3, 1, 3, 1),
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 10,
                Margin = new Thickness(2),
                Tag = adapter,
            };

            // Stop PointerPressed from bubbling to DockTabItem's OnPointerPressed so the
            // drag-start handler is not triggered when clicking the close button.
            tabCloseBtn.AddHandler(
                UIElement.PointerPressedEvent,
                g_suppressPointerPressedHandler,
                handledEventsToo: false
            );
            tabCloseBtn.Click += this.OnTabCloseBtnClicked;
            m_activeCloseButtons.Add(tabCloseBtn);

            var tabInner = new StackPanel { Orientation = Orientation.Horizontal };
            tabInner.Children.Add(tabLabel);
            tabInner.Children.Add(tabCloseBtn);
            return tabInner;
        }

        // Fills widths with the widths of the tabs in the strip, in order, skipping the spacer and anything else that
        // isn't a tab. The list is reused across a reorder drag's pointer moves rather than made on each.
        private static void FillTabWidths(StackPanel panel, List<double> widths)
        {
            widths.Clear();
            foreach (UIElement child in panel.Children)
            {
                if (child is DockTabItem tab)
                {
                    widths.Add(tab.ActualWidth);
                }
            }
        }

        // ===========[ Tab Strip Event Handlers ]================================

        private void OnTabSelectionRequested(object sender, int tabIndex)
        {
            if (this.ViewModel != null
                && tabIndex >= 0
                && tabIndex < this.ViewModel.DockedContent.Count)
            {
                this.ViewModel.SelectedIndex = tabIndex;
            }
        }

        private void OnTabMiddleClickCloseRequested(object sender, int tabIndex)
        {
            if ((m_manager as DockingManager)?.AllowMiddleMouseClose != true)
            {
                return;
            }

            var adapter = this.ViewModel?.DockedContent.ElementAtOrDefault(tabIndex);
            adapter?.Location?.RequestCloseAndRemoveDockedContent(adapter);
        }

        private async void OnTabTearoffDragInitiated(object sender, EventArgs e)
        {
            var tabItem = (DockTabItem)sender;
            var adapter = this.ViewModel?.DockedContent.ElementAtOrDefault(tabItem.Index);
            var mgr = m_manager as DockingManager;
            if (mgr != null && adapter?.Display != null)
            {
                await mgr.InitiateDragForContent(adapter.Display);
            }
        }

        private void OnTabReorderDragMoved(object sender, PointerRoutedEventArgs e)
        {
            if (m_tabPanel == null || this.PART_Root == null
                || this.PART_DragGhost == null || this.PART_DragInsertLine == null)
            {
                return;
            }

            var tabItem = (DockTabItem)sender;

            // First move: configure ghost and insertion indicator from template parts
            if (m_tabReorderDragItem == null)
            {
                m_tabReorderDragItem = tabItem;
                m_tabReorderDragItem.IsDragging = true;
                m_tabReorderSourceIdx = tabItem.Index;
                m_tabReorderTargetIdx = tabItem.Index;

                var adapter = this.ViewModel?.DockedContent.ElementAtOrDefault(tabItem.Index);
                string title = adapter?.TitleContent?.ToString() ?? $"Tab {tabItem.Index + 1}";

                // Configure ghost sizing from source tab (structural, not visual)
                // Background/BorderBrush/BorderThickness come from the XAML template
                this.PART_DragGhost.Height = tabItem.ActualHeight;
                this.PART_DragGhost.MinWidth = tabItem.ActualWidth;
                this.PART_DragGhost.Visibility = Visibility.Visible;
                Canvas.SetZIndex(this.PART_DragGhost, 1000);

                if (this.PART_DragGhostLabel != null)
                {
                    this.PART_DragGhostLabel.Text = title;
                }

                // Configure insertion line
                this.PART_DragInsertLine.Height = tabItem.ActualHeight;
                Canvas.SetZIndex(this.PART_DragInsertLine, 999);
            }

            // Position ghost at cursor
            double cursorXInPanel = e.GetCurrentPoint(m_tabPanel).Position.X;
            var panelToRoot = m_tabPanel.TransformToVisual(this.PART_DragGhost.Parent as UIElement ?? this.PART_Root);
            Point panelOrigin = panelToRoot.TransformPoint(new Point(0, 0));

            var ghostTransform = (TranslateTransform)this.PART_DragGhost.RenderTransform;
            ghostTransform.X = panelOrigin.X + cursorXInPanel - this.PART_DragGhost.MinWidth / 2.0;
            ghostTransform.Y = panelOrigin.Y;

            // Find target index and position insertion indicator
            FillTabWidths(m_tabPanel, m_tabReorderWidths);
            int targetIdx = DockDragRules.FindTabIndexAtX(m_tabReorderWidths, cursorXInPanel);
            m_tabReorderTargetIdx = targetIdx;

            double? lineX = DockDragRules.FindInsertLineX(m_tabReorderWidths, m_tabReorderSourceIdx, targetIdx);
            if (lineX == null)
            {
                this.PART_DragInsertLine.Visibility = Visibility.Collapsed;
            }
            else
            {
                var lineTransform = (TranslateTransform)this.PART_DragInsertLine.RenderTransform;
                lineTransform.X = panelOrigin.X + lineX.Value - 1;
                lineTransform.Y = panelOrigin.Y;
                this.PART_DragInsertLine.Visibility = Visibility.Visible;
            }
        }

        private void OnTabReorderDropped(object sender, int sourceIndex)
        {
            int targetIdx = m_tabReorderTargetIdx;
            int sourceIdx = m_tabReorderSourceIdx;
            this.ClearTabReorderDragState();

            if ((this.ViewModel != null)
                && DockDragRules.ShouldCommitTabReorder(sourceIdx, targetIdx, this.ViewModel.DockedContent.Count))
            {
                this.ViewModel.SwapDockedContentOrder(sourceIdx, targetIdx);
                this.ViewModel.SelectedIndex = targetIdx;
            }
        }

        private void OnTabDragCancelled(object sender, EventArgs e)
        {
            this.ClearTabReorderDragState();
        }

        private void ClearTabReorderDragState()
        {
            if (m_tabReorderDragItem != null)
            {
                m_tabReorderDragItem.IsDragging = false;
                m_tabReorderDragItem = null;
            }

            if (this.PART_DragGhost != null)
            {
                this.PART_DragGhost.Visibility = Visibility.Collapsed;
            }

            if (this.PART_DragInsertLine != null)
            {
                this.PART_DragInsertLine.Visibility = Visibility.Collapsed;
            }

            m_tabReorderSourceIdx = -1;
            m_tabReorderTargetIdx = -1;
        }

        private void OnTabCloseBtnClicked(object sender, RoutedEventArgs e)
        {
            if (sender is DockCloseButton btn && btn.Tag is DockingContentAdapterModel adapter)
            {
                adapter.Location?.RequestCloseAndRemoveDockedContent(adapter);
            }
        }

        private void OnHeaderPanelCloseBtnClicked(object sender, RoutedEventArgs e)
        {
            if (sender is DockCloseButton btn && btn.Tag is DockingContentAdapterModel adapter)
            {
                adapter.Location?.RequestCloseAndRemoveDockedContent(adapter);
            }
        }

        private static void SuppressPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
        }

        // ===========[ Context Menu ]=========================================

        private void OnHeaderRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            // Header bar right-click applies to the selected adapter
            DockingContentAdapterModel adapter = this.ViewModel?.SelectedIndex >= 0
                ? this.ViewModel.DockedContent.ElementAtOrDefault(this.ViewModel.SelectedIndex)
                : null;
            if (adapter != null)
            {
                this.ShowHeaderContextMenu(sender as FrameworkElement, e.GetPosition(sender as UIElement), adapter);
                e.Handled = true;
            }
        }

        private void OnTabRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var tabItem = (DockTabItem)sender;
            DockingContentAdapterModel adapter = this.ViewModel?.DockedContent.ElementAtOrDefault(tabItem.Index);
            if (adapter != null)
            {
                this.ShowHeaderContextMenu(tabItem, e.GetPosition(tabItem), adapter);
                e.Handled = true;
            }
        }

        private void ShowHeaderContextMenu(FrameworkElement anchor, Point position, DockingContentAdapterModel adapter)
        {
            var menu = new MenuFlyout();
            var mgr = m_manager as DockingManager;

            // 1. Custom items from the adapter
            if (adapter.AdditionalContextMenuItems != null)
            {
                foreach (DockPanelMenuOption option in adapter.AdditionalContextMenuItems)
                {
                    if (option.IsSeparator)
                    {
                        menu.Items.Add(new MenuFlyoutSeparator());
                    }
                    else
                    {
                        var item = new MenuFlyoutItem { Text = option.Title };
                        var capturedAction = option.Action;
                        var capturedAdapter = adapter;
                        item.Click += this.CreateContextMenuClickHandler(capturedAction, capturedAdapter);
                        menu.Items.Add(item);
                    }
                }

                if (adapter.AdditionalContextMenuItems.Count > 0)
                {
                    menu.Items.Add(new MenuFlyoutSeparator());
                }
            }

            // 2. Tear Off (if allowed)
            if (adapter.CanTearoff)
            {
                var tearoffItem = new MenuFlyoutItem { Text = "Tear Off Panel" };
                tearoffItem.Click += this.OnContextMenuTearoffClicked;
                tearoffItem.Tag = adapter;
                menu.Items.Add(tearoffItem);
            }

            // 3. Close / Hide
            if (adapter.IsClosable)
            {
                string closeText = adapter.HideDontClose ? "Hide Panel" : "Close Panel";
                var closeItem = new MenuFlyoutItem { Text = closeText };
                closeItem.Tag = adapter;
                closeItem.Click += this.OnContextMenuCloseClicked;
                menu.Items.Add(closeItem);
            }

            if (menu.Items.Count > 0 && anchor != null)
            {
                menu.ShowAt(anchor, position);
            }
        }

        private RoutedEventHandler CreateContextMenuClickHandler(Action<DockingContentAdapterModel> action, DockingContentAdapterModel adapter)
        {
            void Handler(object sender, RoutedEventArgs e)
            {
                action?.Invoke(adapter);
            }

            return Handler;
        }

        private async void OnContextMenuTearoffClicked(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item
                && item.Tag is DockingContentAdapterModel adapter
                && adapter.Display != null)
            {
                var mgr = m_manager as DockingManager;
                if (mgr != null)
                {
                    await mgr.InitiateDragForContent(adapter.Display);
                }
            }
        }

        private void OnContextMenuCloseClicked(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item
                && item.Tag is DockingContentAdapterModel adapter)
            {
                var mgr = m_manager as DockingManager;
                if (mgr != null)
                {
                    mgr.RemoveOrHidePanel(adapter);
                }
                else
                {
                    adapter.Location?.RequestCloseAndRemoveDockedContent(adapter);
                }
            }
        }

        private void OnTabScrollLeft(object sender, RoutedEventArgs e)
        {
            m_tabScrollViewer?.ChangeView(m_tabScrollViewer.HorizontalOffset - 80, null, null);
        }

        private void OnTabScrollRight(object sender, RoutedEventArgs e)
        {
            m_tabScrollViewer?.ChangeView(m_tabScrollViewer.HorizontalOffset + 80, null, null);
        }

        private void OnTabScrollViewerViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            this.UpdateTabScrollButtons();
        }

        private void OnTabPanelSizeChanged(object sender, SizeChangedEventArgs e)
        {
            this.UpdateTabScrollButtons();
        }

        private void OnTabScrollViewerSizeChanged(object sender, SizeChangedEventArgs e)
        {
            this.UpdateTabScrollButtons();
        }

        private void UpdateTabScrollButtons()
        {
            if (m_tabPanel == null || m_tabScrollViewer == null
                || m_tabLeftScrollBtn == null || m_tabRightScrollBtn == null)
            {
                return;
            }

            double offset = m_tabScrollViewer.HorizontalOffset;
            bool needsScroll = m_tabPanel.ActualWidth > m_tabScrollViewer.ActualWidth;
            m_tabLeftScrollBtn.Visibility = (needsScroll && offset > 0)
                ? Visibility.Visible : Visibility.Collapsed;
            m_tabRightScrollBtn.Visibility = (needsScroll && offset < m_tabScrollViewer.ScrollableWidth)
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BuildSplitLayout()
        {
            bool isHorizontal = this.ViewModel.Orientation == eDockOrientation.Horizontal;
            double separationSize = this.SeparationSize;

            for (int i = 0; i < m_childZones.Count; i++)
            {
                var child = m_childZones[i];

                if (isHorizontal)
                {
                    this.PART_Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    Grid.SetColumn(child, i * 2);
                    this.PART_Root.Children.Add(child);

                    if (i < m_childZones.Count - 1)
                    {
                        this.PART_Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(separationSize) });
                        var splitter = new GridSplitter { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
                        Grid.SetColumn(splitter, i * 2 + 1);
                        this.PART_Root.Children.Add(splitter);
                        splitter.DetectAndApply(eGridSplitterOrientation.Columns);
                    }
                }
                else // Vertical
                {
                    this.PART_Root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    Grid.SetRow(child, i * 2);
                    this.PART_Root.Children.Add(child);

                    if (i < m_childZones.Count - 1)
                    {
                        this.PART_Root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(separationSize) });
                        var splitter = new GridSplitter { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
                        Grid.SetRow(splitter, i * 2 + 1);
                        this.PART_Root.Children.Add(splitter);
                        splitter.DetectAndApply(eGridSplitterOrientation.Rows);
                    }
                }
            }

            // After a layout pass, apply stored pass-along sizes (e.g. from serialization).
            Logger.LogInfo($"[DOCK-SIZE] BuildSplitLayout on [{this.ViewModel?.DebugZoneId()}]: enqueueing HandleNewChildZonesAdded for {m_childZones.Count} children", eLogVerbosity.Verbose);
            this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                if (this.XamlRoot == null) { return; }
                this.HandleNewChildZonesAdded(m_childZones);
            });
        }

        private void HandleNewChildZonesAdded(IEnumerable<DockZone> added)
        {
            if (added == null || !added.Any() || this.PART_Root == null || this.ViewModel == null)
            {
                return;
            }

            DockZoneSize rootSize = ((IDockZoneUI)this).RenderSize;
            Logger.LogInfo($"[DOCK-SIZE] HandleNewChildZonesAdded on [{this.ViewModel.DebugZoneId()}] orientation={this.ViewModel.Orientation}, rootSize={rootSize.Width:F0}x{rootSize.Height:F0}, childCount={this.ChildZones.Count}", eLogVerbosity.Verbose);

            bool anyPassAlongTaken = false;
            var sizes = new List<DockZoneSize>();
            foreach (DockZone z in this.ChildZones)
            {
                if (z.ViewModel.TakePassAlongUISize(out DockZoneSize stored))
                {
                    anyPassAlongTaken = true;
                    sizes.Add(stored);
                    Logger.LogInfo($"[DOCK-SIZE]   child [{z.ViewModel.DebugZoneId()}]: TOOK pass-along {stored.Width:F0}x{stored.Height:F0}", eLogVerbosity.Verbose);
                }
                else
                {
                    var rs = ((IDockZoneUI)z).RenderSize;
                    sizes.Add(rs);
                    Logger.LogInfo($"[DOCK-SIZE]   child [{z.ViewModel.DebugZoneId()}]: fallback RenderSize {rs.Width:F0}x{rs.Height:F0}", eLogVerbosity.Verbose);
                }
            }

            // If no child had a stored pass-along size, skip - a previous dispatch already
            // handled this batch or no proportional sizing was requested
            if (!anyPassAlongTaken)
            {
                Logger.LogInfo($"[DOCK-SIZE]   => NO pass-along taken, skipping", eLogVerbosity.Verbose);
                return;
            }

            double minDim = (m_manager as DockingManager)?.MinPanelDimension ?? 50.0;

            if (this.ViewModel.Orientation == eDockOrientation.Horizontal)
            {
                double full = sizes.Sum(s => s.Width);
                if (full > 0 && rootSize.Width > 0)
                {
                    var pixelSizes = sizes.Select(s => rootSize.Width * (s.Width / full)).ToList();
                    Logger.LogInfo($"[DOCK-SIZE]   => Horizontal: full={full:F0}, pixelSizes=[{string.Join(", ", pixelSizes.Select(p => p.ToString("F0")))}]", eLogVerbosity.Detailed);
                    DockZoneViewModel.EnforceMinPanelDimensions(pixelSizes, rootSize.Width, minDim);
                    Logger.LogInfo($"[DOCK-SIZE]   => After enforce: [{string.Join(", ", pixelSizes.Select(p => p.ToString("F0")))}]", eLogVerbosity.Detailed);
                    this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
                    {
                        if (this.XamlRoot == null) { return; }
                        Logger.LogInfo($"[DOCK-SIZE]   => SetTargetSize (H): [{string.Join(", ", pixelSizes.Select(p => p.ToString("F0")))}]", eLogVerbosity.Verbose);
                        this.SetTargetSize(pixelSizes);
                    });
                }
            }
            else if (this.ViewModel.Orientation == eDockOrientation.Vertical)
            {
                double full = sizes.Sum(s => s.Height);
                if (full > 0 && rootSize.Height > 0)
                {
                    var pixelSizes = sizes.Select(s => rootSize.Height * (s.Height / full)).ToList();
                    Logger.LogInfo($"[DOCK-SIZE]   => Vertical: full={full:F0}, pixelSizes=[{string.Join(", ", pixelSizes.Select(p => p.ToString("F0")))}]", eLogVerbosity.Detailed);
                    DockZoneViewModel.EnforceMinPanelDimensions(pixelSizes, rootSize.Height, minDim);
                    Logger.LogInfo($"[DOCK-SIZE]   => After enforce: [{string.Join(", ", pixelSizes.Select(p => p.ToString("F0")))}]", eLogVerbosity.Detailed);
                    this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
                    {
                        if (this.XamlRoot == null) { return; }
                        Logger.LogInfo($"[DOCK-SIZE]   => SetTargetSize (V): [{string.Join(", ", pixelSizes.Select(p => p.ToString("F0")))}]", eLogVerbosity.Verbose);
                        this.SetTargetSize(pixelSizes);
                    });
                }
            }
        }

        internal void SetTargetSize(List<double> sizes)
        {
            if (this.PART_Root == null || this.ViewModel == null)
            {
                return;
            }

            bool isHorizontal = this.ViewModel.Orientation == eDockOrientation.Horizontal;
            int count = Math.Min(m_childZones.Count, sizes.Count);

            for (int i = 0; i < count; i++)
            {
                int defIndex = i * 2;
                if (isHorizontal && defIndex < this.PART_Root.ColumnDefinitions.Count)
                {
                    this.PART_Root.ColumnDefinitions[defIndex].Width = new GridLength(sizes[i], GridUnitType.Star);
                }
                else if (!isHorizontal && defIndex < this.PART_Root.RowDefinitions.Count)
                {
                    this.PART_Root.RowDefinitions[defIndex].Height = new GridLength(sizes[i], GridUnitType.Star);
                }
            }
        }

        // ===========[ ViewModel Change Handling ]============================

        private void OnViewModelChanged(DependencyPropertyChangedEventArgs<DockZoneViewModel> e)
        {
            if (e.HasOldValue)
            {
                if (e.OldValue.UI == (IDockZoneUI)this)
                {
                    e.OldValue.UI = null;
                }

                ((INotifyCollectionChanged)e.OldValue.Children).CollectionChanged -= OnViewModelChildrenChanged;
                ((INotifyCollectionChanged)e.OldValue.DockedContent).CollectionChanged -= OnViewModelDockedContentChanged;
                e.OldValue.PropertyChanged -= OnViewModelPropertyChanged;

                // Remove any child zones that were created for the old ViewModel
                var oldChildren = m_childZones.ToList();
                m_childZones.Clear();
                foreach (var rm in oldChildren)
                {
                    rm.ViewModel?.DestroyUIReference();
                }
            }

            if (e.HasNewValue)
            {
                this.Manager = e.NewValue.Manager;
                e.NewValue.UI = this;

                ((INotifyCollectionChanged)e.NewValue.Children).CollectionChanged -= OnViewModelChildrenChanged;
                ((INotifyCollectionChanged)e.NewValue.Children).CollectionChanged += OnViewModelChildrenChanged;
                ((INotifyCollectionChanged)e.NewValue.DockedContent).CollectionChanged -= OnViewModelDockedContentChanged;
                ((INotifyCollectionChanged)e.NewValue.DockedContent).CollectionChanged += OnViewModelDockedContentChanged;
                e.NewValue.PropertyChanged -= OnViewModelPropertyChanged;
                e.NewValue.PropertyChanged += OnViewModelPropertyChanged;

                // Populate initial child zones for existing split hierarchies
                int idx = 0;
                foreach (DockZoneViewModel child in e.NewValue.Children)
                {
                    var newDZ = new DockZone { ViewModel = child };
                    m_childZones.Insert(idx++, newDZ);
                }
            }
            else
            {
                this.Manager = null;
            }

            this.IsEmpty = this.ViewModel == null || this.ViewModel.Orientation == eDockOrientation.Empty;
            this.OnResetIsSetup();
            this.RebuildLayout();
        }

        private void OnViewModelChildrenChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            // Multiple DockZone instances can exist for the same ViewModel (created by
            // parent DockZone OnViewModelChanged + OnViewModelChildrenChanged cascades).
            // Only the "active" instance (the one the VM references as UI) should react.
            if (this.ViewModel?.UI != (IDockZoneUI)this)
            {
                return;
            }

            if (e.OldItems != null)
            {
                var toRemove = m_childZones.Where(c => e.OldItems.Contains(c.ViewModel)).ToList();
                foreach (var rm in toRemove)
                {
                    m_childZones.Remove(rm);
                    rm.ViewModel?.DestroyUIReference();
                }
            }

            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                var copy = m_childZones.ToList();
                m_childZones.Clear();
                foreach (var rm in copy)
                {
                    rm.ViewModel?.DestroyUIReference();
                }
            }

            if (e.NewItems != null)
            {
                int index = e.NewStartingIndex;
                foreach (DockZoneViewModel child in e.NewItems)
                {
                    var newDZ = new DockZone { ViewModel = child };
                    m_childZones.Insert(index++, newDZ);
                }
            }
        }

        private void OnViewModelDockedContentChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (this.ViewModel?.UI != (IDockZoneUI)this)
            {
                return;
            }

            this.RebuildLayout();
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (this.ViewModel?.UI != (IDockZoneUI)this)
            {
                return;
            }

            this.IsEmpty = this.ViewModel == null || this.ViewModel.Orientation == eDockOrientation.Empty;

            if (e.PropertyName == nameof(DockZoneViewModel.Orientation)
                || e.PropertyName == nameof(DockZoneViewModel.SelectedIndex))
            {
                this.RebuildLayout();
            }
        }

        private void OnChildZonesCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (this.ViewModel?.UI != (IDockZoneUI)this)
            {
                return;
            }

            // When split-layout children change at runtime, rebuild the split structure.
            if (this.PART_Root != null && this.ViewModel != null
                && (this.ViewModel.Orientation & eDockOrientation.AnySplitOrientation) != 0)
            {
                Logger.LogInfo($"[DOCK-SIZE] OnChildZonesCC on [{this.ViewModel.DebugZoneId()}] action={e.Action}, childCount={m_childZones.Count}", eLogVerbosity.Verbose);

                // Snapshot remaining children's current sizes before clearing the grid.
                // This allows HandleNewChildZonesAdded to preserve proportional sizing
                // when zones are added or removed (e.g. after tearoff or panel close).
                foreach (DockZone child in m_childZones)
                {
                    if (child.ViewModel != null && !child.ViewModel.HasPassAlongUISize)
                    {
                        var rs = ((IDockZoneUI)child).RenderSize;
                        Logger.LogInfo($"[DOCK-SIZE]   snapshot [{child.ViewModel.DebugZoneId()}]: {rs.Width:F0}x{rs.Height:F0}", eLogVerbosity.Verbose);
                        child.ViewModel.StorePassAlongUISize(rs);
                    }
                    else if (child.ViewModel != null)
                    {
                        Logger.LogInfo($"[DOCK-SIZE]   skip [{child.ViewModel.DebugZoneId()}]: already has pass-along", eLogVerbosity.Verbose);
                    }
                }

                this.PART_Root.Children.Clear();
                this.PART_Root.RowDefinitions.Clear();
                this.PART_Root.ColumnDefinitions.Clear();
                this.BuildSplitLayout();
            }
        }

        private void OnResetIsSetup()
        {
            this.IsSetup = this.ViewModel != null && this.Manager != null;
        }

        // Called by DockingManager after a zone is fully registered in m_dockZoneMapping
        // so that GetWindowForZone resolves correctly during layout (fixes close-button
        // visibility and header-drag suppression for tearoff root zones).
        internal void TriggerLayoutRebuild() => this.RebuildLayout();

        // ===========[ Drop Overlay ]=========================================

        private void BuildDropOverlay()
        {
            // 3x3 grid (84x60 px) centered over the zone - shown when IsDirectDropTarget=true
            //   Col layout: 20 | 44 | 20
            //   Row layout: 19 | 22 | 19
            //   [1,0]=Left  [0,1]=Top  [1,2]=Right  [2,1]=Bottom  [1,1]=Center(AddToTabbed)
            m_overlayLeft = new DockDropInsertionDriverWidget { Direction = eDockInsertionDirection.Left, InsertionZone = this };
            m_overlayTop = new DockDropInsertionDriverWidget { Direction = eDockInsertionDirection.Top, InsertionZone = this };
            m_overlayRight = new DockDropInsertionDriverWidget { Direction = eDockInsertionDirection.Right, InsertionZone = this };
            m_overlayBottom = new DockDropInsertionDriverWidget { Direction = eDockInsertionDirection.Bottom, InsertionZone = this };
            m_overlayCenter = new DockDropInsertionDriverWidget { Direction = eDockInsertionDirection.AddToTabbedDisplay, InsertionZone = this };
            var left = m_overlayLeft;
            var top = m_overlayTop;
            var right = m_overlayRight;
            var bottom = m_overlayBottom;
            var center = m_overlayCenter;

            var grid = new Grid
            {
                Width = DockDragRules.kOverlayWidth,
                Height = DockDragRules.kOverlayHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
            };

            // Span all rows/columns so the grid centers over the full DockZone
            Grid.SetRowSpan(grid, 99);
            Grid.SetColumnSpan(grid, 99);

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(DockDragRules.kOverlayEdgeColumnWidth) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(DockDragRules.kOverlayCenterColumnWidth) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(DockDragRules.kOverlayEdgeColumnWidth) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(DockDragRules.kOverlayEdgeRowHeight) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(DockDragRules.kOverlayCenterRowHeight) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(DockDragRules.kOverlayEdgeRowHeight) });

            Grid.SetRow(left, 1); Grid.SetColumn(left, 0);
            Grid.SetRow(top, 0); Grid.SetColumn(top, 1);
            Grid.SetRow(right, 1); Grid.SetColumn(right, 2);
            Grid.SetRow(bottom, 2); Grid.SetColumn(bottom, 1);
            Grid.SetRow(center, 1); Grid.SetColumn(center, 1);

            grid.Children.Add(left);
            grid.Children.Add(top);
            grid.Children.Add(right);
            grid.Children.Add(bottom);
            grid.Children.Add(center);

            m_dropOverlay = grid;
        }

        // Severs the drop-overlay back-references so a driver widget that lingers (its native
        // peer can outlive the logical tree) can no longer root this DockZone and, through it,
        // everything docked in it. Called from DockingManager.Dispose. Safe to call while content
        // is still docked - the overlay is only used mid-drag, never at teardown - and idempotent.
        internal void ReleaseDropOverlay()
        {
            foreach (var widget in new[] { m_overlayLeft, m_overlayTop, m_overlayRight, m_overlayBottom, m_overlayCenter })
            {
                if (widget != null)
                {
                    widget.InsertionZone = null;
                }
            }

            if (m_dropOverlay != null)
            {
                m_dropOverlay.Children.Clear();
                if (this.PART_Root?.Parent is Grid outerGrid)
                {
                    outerGrid.Children.Remove(m_dropOverlay);
                }
            }

            m_overlayLeft = m_overlayTop = m_overlayRight = m_overlayBottom = m_overlayCenter = null;
            m_dropOverlay = null;
        }

        private void OnIsDirectDropTargetChanged(DependencyPropertyChangedEventArgs<bool> e)
        {
            if (m_dropOverlay == null)
            {
                return;
            }

            if (!e.NewValue)
            {
                m_dropOverlay.Visibility = Visibility.Collapsed;
                return;
            }

            m_dropOverlay.Visibility = Visibility.Visible;

            // Empty zones can only accept content to fill them; they can't be split.
            // Leaf zones (Single/Tabbed) support both directional splits and tab-insertion.
            // Split zones (Horizontal/Vertical) support only directional splits - they cannot
            // accept direct tab content alongside their child zones.
            // The center "+" stays visible for all orientations but is disabled (50% opacity)
            // for split zones so users can see it exists without being able to misuse it.
            var orientation = this.ViewModel?.Orientation ?? eDockOrientation.Empty;
            bool centerEnabled = DockDragRules.IsCenterWidgetEnabled(orientation);
            var splitVis = DockDragRules.ShowsSplitWidgets(orientation) ? Visibility.Visible : Visibility.Collapsed;
            m_overlayLeft.Visibility   = splitVis;
            m_overlayTop.Visibility    = splitVis;
            m_overlayRight.Visibility  = splitVis;
            m_overlayBottom.Visibility = splitVis;
            m_overlayCenter.Visibility = Visibility.Visible;
            m_overlayCenter.IsEnabled  = centerEnabled;
            m_overlayCenter.Opacity    = centerEnabled ? 1.0 : 0.5;

            m_dropOverlay.Visibility = Visibility.Visible;
        }

        // ===========[ Panel focus ]==========================================
        // A panel's header shows it is the one being typed into (DockLeafLayout.IsPanelFocused) while keyboard focus is
        // within its zone and its window is active, as WPF's does. WinUI has no focus-within property, so the zone works it
        // out from the focused element whenever focus moves through it, and its DockingManager reports window activation.
        // A press only moves focus when it lands on something that takes focus itself, like a button, so a press on a
        // panel's text, empty space, tabs or header would leave focus, and the header's highlight, in another panel. A
        // press inside a panel that does not hold focus therefore gives the zone focus; anything focusable under the
        // press has already taken it by the time the press bubbles here.

        /// <summary>
        /// Works out again whether this zone's panel is the one being typed into, and shows it on the panel header. Pass
        /// <paramref name="isWindowActive"/> when the window's activation changed; the DockingManager does.
        /// </summary>
        internal void RefreshPanelFocus (bool? isWindowActive = null)
        {
            if (isWindowActive.HasValue)
            {
                m_isWindowActive = isWindowActive.Value;
            }

            if (this.PART_Root?.Children.OfType<DockLeafLayout>().FirstOrDefault() is DockLeafLayout leaf)
            {
                leaf.IsPanelFocused = m_isWindowActive && this.HasKeyboardFocusWithin();
            }
        }

        // GotFocus and LostFocus bubble, so these run whenever focus moves into, out of or within this zone. Both are raised
        // after focus has moved, so the focused element is already the new one.
        protected override void OnGotFocus (RoutedEventArgs e)
        {
            base.OnGotFocus(e);
            this.RefreshPanelFocus();
        }

        protected override void OnLostFocus (RoutedEventArgs e)
        {
            base.OnLostFocus(e);
            this.RefreshPanelFocus();
        }

        // Called for a press nothing under it handled. The header's press handler marks its press handled to start a drag,
        // so it takes focus itself (OnHeaderPointerPressed).
        protected override void OnPointerPressed (PointerRoutedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (this.TakeFocusForPress())
            {
                // The press stops at the panel. It bubbles on otherwise, and a control further out that takes focus for a
                // press nothing handled takes focus straight back from the panel, so its header only flashes.
                e.Handled = true;
            }
        }

        // Gives this zone focus for a press inside its panel, unless focus is already within it, and says whether the
        // press was inside a panel at all. A split zone leaves this to the panel zones inside it, and an empty zone has
        // nothing to type into.
        private bool TakeFocusForPress ()
        {
            if (this.ViewModel?.Orientation is not (eDockOrientation.Single or eDockOrientation.Tabbed))
            {
                return false;
            }

            if (!this.HasKeyboardFocusWithin())
            {
                this.Focus(FocusState.Pointer);
            }

            return true;
        }

        private bool HasKeyboardFocusWithin ()
        {
            if (this.XamlRoot == null)
            {
                return false;
            }

            var element = FocusManager.GetFocusedElement(this.XamlRoot) as DependencyObject;
            while (element != null)
            {
                if (element == this)
                {
                    return true;
                }

                element = VisualTreeHelper.GetParent(element);
            }

            return false;
        }

        // ===========[ Header drag (threshold-based) ]========================

        // On pointer-press: record the press point and determine which zone to drag.
        // Actual drag is not initiated until PointerMoved crosses DragThresholdPixels.
        private void OnHeaderPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            this.TakeFocusForPress();

            var manager = m_manager as DockingManager;
            if ((manager == null) || (this.ViewModel == null))
            {
                return;
            }

            // In the root window, dragging tears this zone off. In a tearoff, the tearoff's own root zone leaves
            // dragging to the title bar; any other zone tears off when the root is a split (its siblings keep the
            // root from emptying), and otherwise the whole tearoff window moves. A zone holding a panel that can't
            // tear off doesn't tear off at all, so its header drags nothing.
            var hostWindow = manager.GetWindowForZone(this);
            bool isInTearoff = hostWindow != manager.RootWindow;
            DockZone tearoffRootZone = isInTearoff ? manager.GetRootDockZoneForWindow(hostWindow) : null;
            switch (DockDragRules.ChooseHeaderDragSubject(this.ViewModel, isInTearoff, tearoffRootZone?.ViewModel))
            {
                case eHeaderDragSubject.ThisZone:
                    m_headerDragZone = this;
                    break;

                case eHeaderDragSubject.TearoffRoot:
                    m_headerDragZone = tearoffRootZone;
                    break;

                default:
                    return;
            }

            var border = (Border)sender;
            border.CapturePointer(e.Pointer);
            m_headerDragLocalPressPt = e.GetCurrentPoint(border).Position;
            manager.TryGetCursorScreenPos(out m_headerDragScreenPressPt);
            m_headerDragPending = true;
            e.Handled = true;
        }

        // On pointer-move: initiate drag once threshold is crossed.
        private void OnHeaderPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!m_headerDragPending)
            {
                return;
            }

            var border = (Border)sender;
            var cur = e.GetCurrentPoint(border).Position;
            double dx = cur.X - m_headerDragLocalPressPt.X;
            double dy = cur.Y - m_headerDragLocalPressPt.Y;

            var manager = m_manager as DockingManager;
            double threshold = manager?.DragThresholdPixels ?? DockDragRules.kDefaultDragThreshold;

            if (DockDragRules.HasMovedPastThreshold(dx, dy, threshold))
            {
                m_headerDragPending = false;
                border.ReleasePointerCapture(e.Pointer);
                e.Handled = true;

                if (manager == null || m_headerDragZone == null)
                {
                    return;
                }

                // Pass the screen press position so the window appears with the cursor
                // at the same relative position. The header is inside the DockZone which
                // sits at row 1 (after the 30 px custom title bar) of the tearoff window,
                // so add 30 to the Y component - but only when we're tearing off from the
                // root window (creating a brand-new tearoff). For moves of an existing
                // tearoff (m_headerDragZone != this) the tearoff window already exists
                // and we don't have a reliable offset, so fall back to default centering.
                Point? windowOffset = (m_headerDragZone == this)
                    ? new Point(m_headerDragLocalPressPt.X, 30.0 + m_headerDragLocalPressPt.Y)
                    : (Point?)null;

                _ = manager.InitiateDrag(m_headerDragZone, m_headerDragScreenPressPt, windowOffset);
            }
        }

        private void OnHeaderPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            m_headerDragPending = false;
            ((Border)sender).ReleasePointerCapture(e.Pointer);
        }

        private void OnHeaderPointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            m_headerDragPending = false;
        }
    }
}
