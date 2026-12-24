namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Data;
    using System.Windows.Input;
    using System.Windows.Media;
    using AJut.UX.AttachedProperties;
    using AJut.UX.Converters;
    using DPUtils = DPUtils<ToggleStrip>;

    public class ToggleStrip : Control, IToggleStripHost
    {
        // ================== [ Fields ]================================

        // Matches the Scroll-mode bump button Width (its Height when vertical) in ToggleStrip.xaml; used as content
        // clearance and as the scroll-into-view inset so a selected item lands clear of the bump buttons.
        private const double kScrollButtonClearance = 24.0;
        private const double kScrollStep = 48.0;

        private readonly ToggleStripDragScroll m_dragScroll = new ToggleStripDragScroll();
        private readonly Func<object, string> m_nameFromDisplayPath;
        private bool m_isChangingSelectedItem;
        private SourceListener m_sourceListener;
        private ScrollViewer m_scrollHost;
        private RepeatButton PART_ScrollLeftButton;
        private RepeatButton PART_ScrollRightButton;
        private ItemsControl PART_ItemsHost;

        // ================== [ Dependency Properties ]================================

        public static readonly DependencyProperty ItemsSourceProperty = DPUtils.Register(_ => _.ItemsSource, (d, e) => d.OnItemsSourceChanged(e));

        public static readonly DependencyProperty AllowMultiSelectProperty = DPUtils.Register(_ => _.AllowMultiSelect, (d, e) => d.Items.RefreshChoices());

        public static readonly DependencyProperty SelectedItemProperty = DPUtils.Register(_ => _.SelectedItem, (d, e) => d.OnSelectedItemChanged(e));
        public static readonly DependencyProperty SelectedItemsProperty = DPUtils.Register(_ => _.SelectedItems, (d, e) => d.OnSelectedItemsChanged(e));

        public static readonly DependencyProperty DisplayPropertyPathProperty = DPUtils.Register(_ => _.DisplayPropertyPath, "", (d, e) => d.OnDisplayPropertyPathChanged(e.NewValue));
        public static readonly DependencyProperty ItemTemplateProperty = DPUtils.Register(_ => _.ItemTemplate);
        public static readonly DependencyProperty SeparatorBrushProperty = DPUtils.Register(_ => _.SeparatorBrush);
        public static readonly DependencyProperty SeparatorThicknessProperty = DPUtils.Register(_ => _.SeparatorThickness, 1.0);

        public static readonly DependencyProperty OverflowPopupBackgroundProperty = DPUtils.Register(_ => _.OverflowPopupBackground);
        public static readonly DependencyProperty OverflowPopupBorderBrushProperty = DPUtils.Register(_ => _.OverflowPopupBorderBrush);

        public static readonly DependencyProperty BackgroundPressedColorBaseProperty = DPUtils.Register(_ => _.BackgroundPressedColorBase);
        public static readonly DependencyProperty ForegroundPressedProperty = DPUtils.Register(_ => _.ForegroundPressed);
        public static readonly DependencyProperty BackgroundHoverProperty = DPUtils.Register(_ => _.BackgroundHover);
        public static readonly DependencyProperty BackgroundHoverOverPressedProperty = DPUtils.Register(_ => _.BackgroundHoverOverPressed);
        public static readonly DependencyProperty BackgroundHeldProperty = DPUtils.Register(_ => _.BackgroundHeld);
        public static readonly DependencyProperty BackgroundHeldOverPressedProperty = DPUtils.Register(_ => _.BackgroundHeldOverPressed);
        public static readonly DependencyProperty ForegroundHoverProperty = DPUtils.Register(_ => _.ForegroundHover);
        public static readonly DependencyProperty DisabledBackgroundProperty = DPUtils.Register(_ => _.DisabledBackground);
        public static readonly DependencyProperty DisabledBorderBrushProperty = DPUtils.Register(_ => _.DisabledBorderBrush);
        public static readonly DependencyProperty DisabledForegroundProperty = DPUtils.Register(_ => _.DisabledForeground);
        public static readonly DependencyProperty DisabledSelectedBackgroundProperty = DPUtils.Register(_ => _.DisabledSelectedBackground);
        public static readonly DependencyProperty VerticalButtonBackgroundProperty = DPUtils.Register(_ => _.VerticalButtonBackground);
        public static readonly DependencyProperty VerticalButtonForegroundProperty = DPUtils.Register(_ => _.VerticalButtonForeground);
        public static readonly DependencyProperty VerticalButtonBorderBrushProperty = DPUtils.Register(_ => _.VerticalButtonBorderBrush);

        public static readonly DependencyProperty ItemPaddingProperty = DPUtils.Register(_ => _.ItemPadding, new Thickness(6));
        public static readonly DependencyProperty CornerRadiusProperty = DPUtils.Register(_ => _.CornerRadius, (d, e) => BorderXTA.SetCornerRadius(d, e.NewValue));
        public static readonly DependencyProperty AllowNoSelectionProperty = DPUtils.Register(_ => _.AllowNoSelection, false, (d, e) => d.Items.RefreshChoices());
        public static readonly DependencyProperty AddNoneProperty = DPUtils.Register(_ => _.AddNone, false, (d, e) => d.Items.RefreshChoices());
        public static readonly DependencyProperty AddAllProperty = DPUtils.Register(_ => _.AddAll, false, (d, e) => d.Items.RefreshChoices());
        public static readonly DependencyProperty NoneLabelProperty = DPUtils.Register(_ => _.NoneLabel, IToggleStripHost.kDefaultNoneLabel, (d, e) => d.Items.ResetNames());
        public static readonly DependencyProperty AllLabelProperty = DPUtils.Register(_ => _.AllLabel, IToggleStripHost.kDefaultAllLabel, (d, e) => d.Items.ResetNames());
        public static readonly DependencyProperty NonePlacementProperty = DPUtils.Register(_ => _.NonePlacement, eToggleStripChoicePlacement.First, (d, e) => d.Items.RefreshChoices());
        public static readonly DependencyProperty AllPlacementProperty = DPUtils.Register(_ => _.AllPlacement, eToggleStripChoicePlacement.First, (d, e) => d.Items.RefreshChoices());
        private static readonly DependencyPropertyKey HasItemsPropertyKey = DPUtils.RegisterReadOnly(_ => _.HasItems);
        public static readonly DependencyProperty HasItemsProperty = HasItemsPropertyKey.DependencyProperty;
        private static readonly DependencyPropertyKey ItemsPropertyKey = DPUtils.RegisterReadOnly(_ => _.Items);
        public static readonly DependencyProperty ItemsProperty = ItemsPropertyKey.DependencyProperty;

        public static readonly DependencyProperty EnsureUniformSizeProperty = DPUtils.Register(_ => _.EnsureUniformSize, false, (d, e) => d.OnLayoutModeChanged());
        public static readonly DependencyProperty OverflowBehaviorProperty = DPUtils.Register(_ => _.OverflowBehavior, eToggleStripOverflow.Clip, (d, e) => d.OnLayoutModeChanged());
        public static readonly DependencyProperty OrientationProperty = DPUtils.Register(_ => _.Orientation, Orientation.Horizontal, (d, e) => d.OnOrientationChanged());
        private static readonly DependencyPropertyKey HasOverflowPropertyKey = DPUtils.RegisterReadOnly(_ => _.HasOverflow);
        public static readonly DependencyProperty HasOverflowProperty = HasOverflowPropertyKey.DependencyProperty;

        // ================== [ Construction ]================================

        static ToggleStrip ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(ToggleStrip), new FrameworkPropertyMetadata(typeof(ToggleStrip)));
            BorderThicknessProperty.OverrideMetadata(typeof(ToggleStrip), new FrameworkPropertyMetadata(new Thickness(1)));
            BorderBrushProperty.OverrideMetadata(typeof(ToggleStrip), new FrameworkPropertyMetadata(CoerceUtils.CoerceBrushFrom("#202020")));
        }
        public ToggleStrip ()
        {
            // By default these are linked, feel free to set it to something else
            this.SetBinding(SeparatorBrushProperty, this.CreateBinding(nameof(BorderBrush), BindingMode.OneWay));
            m_nameFromDisplayPath = this.NameFromDisplayPath;
            this.Items = new ToggleItemsCollection(this);
            this.Items.CollectionChanged += this.Items_OnCollectionChanged;
        }

        // ================== [ Template ]================================

        public override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            // Unwire old parts (OnApplyTemplate can run more than once).
            if (m_scrollHost != null)
            {
                m_scrollHost.SizeChanged -= this.OnScrollHostSizeChanged;
                m_scrollHost.ScrollChanged -= this.OnScrollHostScrollChanged;
                m_scrollHost.PreviewMouseLeftButtonDown -= this.OnScrollHostPreviewMouseDown;
                m_scrollHost.PreviewMouseMove -= this.OnScrollHostPreviewMouseMove;
                m_scrollHost.PreviewMouseLeftButtonUp -= this.OnScrollHostPreviewMouseUp;
            }

            if (this.PART_ScrollLeftButton != null)
            {
                this.PART_ScrollLeftButton.Click -= this.OnScrollLeftClick;
            }

            if (this.PART_ScrollRightButton != null)
            {
                this.PART_ScrollRightButton.Click -= this.OnScrollRightClick;
            }

            m_scrollHost = this.GetTemplateChild("PART_ScrollHost") as ScrollViewer;
            this.PART_ScrollLeftButton = this.GetTemplateChild("PART_ScrollLeftButton") as RepeatButton;
            this.PART_ScrollRightButton = this.GetTemplateChild("PART_ScrollRightButton") as RepeatButton;
            this.PART_ItemsHost = this.GetTemplateChild("PART_ItemsHost") as ItemsControl;

            if (m_scrollHost != null)
            {
                m_scrollHost.SizeChanged += this.OnScrollHostSizeChanged;
                m_scrollHost.ScrollChanged += this.OnScrollHostScrollChanged;
                m_scrollHost.PreviewMouseLeftButtonDown += this.OnScrollHostPreviewMouseDown;
                m_scrollHost.PreviewMouseMove += this.OnScrollHostPreviewMouseMove;
                m_scrollHost.PreviewMouseLeftButtonUp += this.OnScrollHostPreviewMouseUp;
            }

            if (this.PART_ScrollLeftButton != null)
            {
                this.PART_ScrollLeftButton.Click += this.OnScrollLeftClick;
            }

            if (this.PART_ScrollRightButton != null)
            {
                this.PART_ScrollRightButton.Click += this.OnScrollRightClick;
            }

            this.ApplyScrollMode();
        }

        private void OnScrollHostSizeChanged (object sender, SizeChangedEventArgs e)
        {
            this.ItemsPanelInstance?.InvalidateMeasure();
            this.UpdateScrollButtons();
        }

        private void OnScrollHostScrollChanged (object sender, ScrollChangedEventArgs e) => this.UpdateScrollButtons();

        // Click-and-drag scrolling in Scroll mode, by AJut.UX's shared ToggleStripDragScroll. The preview events see the
        // press before the item button under it does. Past the threshold the scroll host takes the mouse capture, which
        // takes it from the button, so the button never clicks; the strip then follows the pointer until the release.
        private void OnScrollHostPreviewMouseDown (object sender, MouseButtonEventArgs e)
        {
            if (this.OverflowBehavior == eToggleStripOverflow.Scroll)
            {
                m_dragScroll.Begin(this.PositionAlongStrip(e.GetPosition(m_scrollHost)));
            }
        }

        private void OnScrollHostPreviewMouseMove (object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            double delta = m_dragScroll.Move(this.PositionAlongStrip(e.GetPosition(m_scrollHost)));
            if (!m_dragScroll.IsDragging)
            {
                return;
            }

            if (Mouse.Captured != m_scrollHost)
            {
                m_scrollHost.CaptureMouse();
            }

            this.NudgeScroll(-delta);
            e.Handled = true;
        }

        private void OnScrollHostPreviewMouseUp (object sender, MouseButtonEventArgs e)
        {
            if (m_dragScroll.End())
            {
                m_scrollHost.ReleaseMouseCapture();
                e.Handled = true;
            }
        }

        private double PositionAlongStrip (Point point) => this.IsVertical ? point.Y : point.X;

        private void OnScrollLeftClick (object sender, RoutedEventArgs e) => this.NudgeScroll(-kScrollStep);
        private void OnScrollRightClick (object sender, RoutedEventArgs e) => this.NudgeScroll(kScrollStep);

        // ================== [ Scroll mode (bump buttons) ]================================
        // Bump buttons + scroll are driven from code rather than template triggers: FindAncestor bindings
        // in ControlTemplate.Triggers proved unreliable in this template.
        private void ApplyScrollMode ()
        {
            if (m_scrollHost == null)
            {
                return;
            }

            // Scroll mode hides the scrollbar along the strip (Hidden keeps the content scrollable); other modes
            // clip. Across the strip it is always Disabled, so the items get the strip's real cross size.
            bool scroll = this.OverflowBehavior == eToggleStripOverflow.Scroll;
            ScrollBarVisibility alongStrip = scroll ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
            bool isVertical = this.IsVertical;
            m_scrollHost.HorizontalScrollBarVisibility = isVertical ? ScrollBarVisibility.Disabled : alongStrip;
            m_scrollHost.VerticalScrollBarVisibility = isVertical ? alongStrip : ScrollBarVisibility.Disabled;
            this.UpdateScrollButtons();
        }

        private void UpdateScrollButtons ()
        {
            if (this.PART_ScrollLeftButton == null || this.PART_ScrollRightButton == null)
            {
                return;
            }

            // Everything here runs along the strip: left/right when horizontal, up/down when vertical. The
            // template's Orientation trigger moves the two buttons to the top and bottom edges.
            bool isVertical = this.IsVertical;
            double scrollable = isVertical
                ? (m_scrollHost?.ScrollableHeight ?? 0.0)
                : (m_scrollHost?.ScrollableWidth ?? 0.0);
            bool show = this.OverflowBehavior == eToggleStripOverflow.Scroll && scrollable > 0.5;

            this.PART_ScrollLeftButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            this.PART_ScrollRightButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

            // Inset the items so scrolling to an end parks a button over empty padding, not an item.
            if (this.PART_ItemsHost != null)
            {
                double clearance = show ? kScrollButtonClearance : 0.0;
                this.PART_ItemsHost.Margin = isVertical
                    ? new Thickness(0, clearance, 0, clearance)
                    : new Thickness(clearance, 0, clearance, 0);
            }

            if (show)
            {
                double offset = isVertical ? m_scrollHost.VerticalOffset : m_scrollHost.HorizontalOffset;
                this.PART_ScrollLeftButton.IsEnabled = offset > 0.5;
                this.PART_ScrollRightButton.IsEnabled = offset < scrollable - 0.5;
            }
        }

        private void NudgeScroll (double delta)
        {
            if (m_scrollHost == null)
            {
                return;
            }

            if (this.IsVertical)
            {
                double target = Math.Max(0.0, Math.Min(m_scrollHost.ScrollableHeight, m_scrollHost.VerticalOffset + delta));
                m_scrollHost.ScrollToVerticalOffset(target);
            }
            else
            {
                double target = Math.Max(0.0, Math.Min(m_scrollHost.ScrollableWidth, m_scrollHost.HorizontalOffset + delta));
                m_scrollHost.ScrollToHorizontalOffset(target);
            }
        }

        // ================== [ Events ]================================

        public event EventHandler<ToggleStripSelectionChangedEventArgs> SelectionChanged;

        // ================== [ Properties ]================================

        public IEnumerable ItemsSource
        {
            get => (IEnumerable)this.GetValue(ItemsSourceProperty);
            set => this.SetValue(ItemsSourceProperty, value);
        }
        public bool AllowMultiSelect
        {
            get => (bool)this.GetValue(AllowMultiSelectProperty);
            set => this.SetValue(AllowMultiSelectProperty, value);
        }

        public object SelectedItem
        {
            get { return (object)this.GetValue(SelectedItemProperty); }
            set { this.SetValue(SelectedItemProperty, value); }
        }

        public IList SelectedItems
        {
            get => (IList)this.GetValue(SelectedItemsProperty);
            set => this.SetValue(SelectedItemsProperty, value);
        }

        public string DisplayPropertyPath
        {
            get => (string)this.GetValue(DisplayPropertyPathProperty);
            set => this.SetValue(DisplayPropertyPathProperty, value);
        }
        public DataTemplate ItemTemplate
        {
            get => (DataTemplate)this.GetValue(ItemTemplateProperty);
            set => this.SetValue(ItemTemplateProperty, value);
        }
        public Brush SeparatorBrush
        {
            get => (Brush)this.GetValue(SeparatorBrushProperty);
            set => this.SetValue(SeparatorBrushProperty, value);
        }
        public double SeparatorThickness
        {
            get => (double)this.GetValue(SeparatorThicknessProperty);
            set => this.SetValue(SeparatorThicknessProperty, value);
        }

        public Brush ForegroundPressed
        {
            get => (Brush)this.GetValue(ForegroundPressedProperty);
            set => this.SetValue(ForegroundPressedProperty, value);
        }

        public Brush ForegroundHover
        {
            get => (Brush)this.GetValue(ForegroundHoverProperty);
            set => this.SetValue(ForegroundHoverProperty, value);
        }

        /// <summary>
        /// The strip's surface while it is disabled, in place of its Background. The AJut theme sets the disabled
        /// ComboBox's flat fill.
        /// </summary>
        public Brush DisabledBackground
        {
            get => (Brush)this.GetValue(DisabledBackgroundProperty);
            set => this.SetValue(DisabledBackgroundProperty, value);
        }

        /// <summary>The strip's outline while it is disabled, in place of its BorderBrush.</summary>
        public Brush DisabledBorderBrush
        {
            get => (Brush)this.GetValue(DisabledBorderBrushProperty);
            set => this.SetValue(DisabledBorderBrushProperty, value);
        }

        /// <summary>
        /// Every item's text while the strip is disabled, the selected item's too: a disabled strip keeps its selection
        /// shaded so it still shows, and nothing in it reads as live.
        /// </summary>
        public Brush DisabledForeground
        {
            get => (Brush)this.GetValue(DisabledForegroundProperty);
            set => this.SetValue(DisabledForegroundProperty, value);
        }

        /// <summary>
        /// The selected item's fill while the strip is disabled, in place of its pressed shading: muted, so the selection
        /// still shows without reading as live. The AJut theme sets a faded, desaturated primary.
        /// </summary>
        public Brush DisabledSelectedBackground
        {
            get => (Brush)this.GetValue(DisabledSelectedBackgroundProperty);
            set => this.SetValue(DisabledSelectedBackgroundProperty, value);
        }

        /// <summary>
        /// The scroll and overflow buttons' fill while the strip is vertical. The strip's surface shades top to bottom, so
        /// across a vertical strip's ends those buttons would show a slice of it that reads as part of neither; they take
        /// plain button colors instead. A horizontal strip's buttons sit inside its shading.
        /// </summary>
        public Brush VerticalButtonBackground
        {
            get => (Brush)this.GetValue(VerticalButtonBackgroundProperty);
            set => this.SetValue(VerticalButtonBackgroundProperty, value);
        }

        /// <summary>The scroll and overflow buttons' glyph color while the strip is vertical (see <see cref="VerticalButtonBackground"/>).</summary>
        public Brush VerticalButtonForeground
        {
            get => (Brush)this.GetValue(VerticalButtonForegroundProperty);
            set => this.SetValue(VerticalButtonForegroundProperty, value);
        }

        /// <summary>The scroll and overflow buttons' outline while the strip is vertical (see <see cref="VerticalButtonBackground"/>).</summary>
        public Brush VerticalButtonBorderBrush
        {
            get => (Brush)this.GetValue(VerticalButtonBorderBrushProperty);
            set => this.SetValue(VerticalButtonBorderBrushProperty, value);
        }

        public Brush OverflowPopupBackground
        {
            get => (Brush)this.GetValue(OverflowPopupBackgroundProperty);
            set => this.SetValue(OverflowPopupBackgroundProperty, value);
        }

        public Brush OverflowPopupBorderBrush
        {
            get => (Brush)this.GetValue(OverflowPopupBorderBrushProperty);
            set => this.SetValue(OverflowPopupBorderBrushProperty, value);
        }

        public Color BackgroundPressedColorBase
        {
            get => (Color)this.GetValue(BackgroundPressedColorBaseProperty);
            set => this.SetValue(BackgroundPressedColorBaseProperty, value);
        }

        public Brush BackgroundHover
        {
            get => (Brush)this.GetValue(BackgroundHoverProperty);
            set => this.SetValue(BackgroundHoverProperty, value);
        }

        public Brush BackgroundHoverOverPressed
        {
            get => (Brush)this.GetValue(BackgroundHoverOverPressedProperty);
            set => this.SetValue(BackgroundHoverOverPressedProperty, value);
        }

        /// <summary>
        /// An item's fill while it is held down (the mouse button, or Space, not yet let go) and not selected, so a press
        /// shows before the click lands.
        /// </summary>
        public Brush BackgroundHeld
        {
            get => (Brush)this.GetValue(BackgroundHeldProperty);
            set => this.SetValue(BackgroundHeldProperty, value);
        }

        /// <summary>
        /// A selected ("pressed") item's fill while it is held down, the press that will deselect it; the held look of
        /// <see cref="BackgroundHoverOverPressed"/>.
        /// </summary>
        public Brush BackgroundHeldOverPressed
        {
            get => (Brush)this.GetValue(BackgroundHeldOverPressedProperty);
            set => this.SetValue(BackgroundHeldOverPressedProperty, value);
        }

        public Thickness ItemPadding
        {
            get => (Thickness)this.GetValue(ItemPaddingProperty);
            set => this.SetValue(ItemPaddingProperty, value);
        }

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)this.GetValue(CornerRadiusProperty);
            set => this.SetValue(CornerRadiusProperty, value);
        }

        public bool AllowNoSelection
        {
            get => (bool)this.GetValue(AllowNoSelectionProperty);
            set => this.SetValue(AllowNoSelectionProperty, value);
        }

        /// <summary>
        /// Adds a None choice, lit while nothing is selected, that deselects everything when picked. Ignored unless
        /// <see cref="AllowNoSelection"/> is true, and beside a [Flags] enum's own zero member, which is the None choice
        /// already. Neither choice is ever in <see cref="SelectedItems"/>.
        /// </summary>
        public bool AddNone
        {
            get => (bool)this.GetValue(AddNoneProperty);
            set => this.SetValue(AddNoneProperty, value);
        }

        /// <summary>
        /// Adds an All choice, lit while every item is selected, that selects every item when picked. Ignored unless
        /// <see cref="AllowMultiSelect"/> is true, and beside a [Flags] enum's own member for every shown flag, which is the
        /// All choice already.
        /// </summary>
        public bool AddAll
        {
            get => (bool)this.GetValue(AddAllProperty);
            set => this.SetValue(AddAllProperty, value);
        }

        /// <summary>The added None choice's text, shown as plain text rather than through <see cref="ItemTemplate"/>.</summary>
        public string NoneLabel
        {
            get => (string)this.GetValue(NoneLabelProperty);
            set => this.SetValue(NoneLabelProperty, value);
        }

        /// <summary>The added All choice's text, shown as plain text rather than through <see cref="ItemTemplate"/>.</summary>
        public string AllLabel
        {
            get => (string)this.GetValue(AllLabelProperty);
            set => this.SetValue(AllLabelProperty, value);
        }

        /// <summary>Whether the added None choice goes before the items (First, the default) or after them. None always comes before All.</summary>
        public eToggleStripChoicePlacement NonePlacement
        {
            get => (eToggleStripChoicePlacement)this.GetValue(NonePlacementProperty);
            set => this.SetValue(NonePlacementProperty, value);
        }

        /// <summary>Whether the added All choice goes before the items (First, the default) or after them. None always comes before All.</summary>
        public eToggleStripChoicePlacement AllPlacement
        {
            get => (eToggleStripChoicePlacement)this.GetValue(AllPlacementProperty);
            set => this.SetValue(AllPlacementProperty, value);
        }

        public bool HasItems
        {
            get => (bool)this.GetValue(HasItemsProperty);
            protected set => this.SetValue(HasItemsPropertyKey, value);
        }

        public ToggleItemsCollection Items
        {
            get => (ToggleItemsCollection)this.GetValue(ItemsProperty);
            private set => this.SetValue(ItemsPropertyKey, value);
        }

        /// <summary>
        /// When true every item is grown to the largest item's natural length along the strip (the widest when
        /// horizontal, the tallest when vertical), so the buttons read as an even row or column rather than each
        /// hugging its own content.
        /// </summary>
        public bool EnsureUniformSize
        {
            get => (bool)this.GetValue(EnsureUniformSizeProperty);
            set => this.SetValue(EnsureUniformSizeProperty, value);
        }

        /// <summary>
        /// How the strip reacts when its items do not all fit (default Clip). Scroll and OverflowPopup only do
        /// anything when the strip is constrained along its own axis: a horizontal strip by width
        /// (HorizontalContentAlignment=Stretch or an explicit Width), a vertical one by height
        /// (VerticalContentAlignment=Stretch or an explicit Height). A content sized strip never overflows. Wrap flows the
        /// items that do not fit onto the next row (column, when vertical) against the length the strip is offered (its
        /// Width or MaxWidth, or what its parent offers), and fills every row to the strip's length.
        /// </summary>
        public eToggleStripOverflow OverflowBehavior
        {
            get => (eToggleStripOverflow)this.GetValue(OverflowBehaviorProperty);
            set => this.SetValue(OverflowBehaviorProperty, value);
        }

        /// <summary>
        /// Lays the buttons out left to right (Horizontal, the default) or top to bottom (Vertical). A vertical
        /// strip stretches each button across its width, so it is as wide as its widest button unless sized
        /// otherwise; overflow, scrolling, uniform sizing and stretch fill (VerticalContentAlignment=Stretch) all
        /// work along its height instead of its width.
        /// </summary>
        public Orientation Orientation
        {
            get => (Orientation)this.GetValue(OrientationProperty);
            set => this.SetValue(OrientationProperty, value);
        }

        internal bool IsVertical => this.Orientation == Orientation.Vertical;

        // HasOverflow: true while one or more items are tucked into the overflow popup.
        public bool HasOverflow
        {
            get => (bool)this.GetValue(HasOverflowProperty);
            private set => this.SetValue(HasOverflowPropertyKey, value);
        }

        // Set by ToggleStripPanel when it attaches so layout-affecting changes can re-run the partition.
        internal ToggleStripPanel ItemsPanelInstance { get; set; }

        // ================== [ Public Interface Methods ]================================
        /// <summary>
        /// Shows <paramref name="items"/>, the same as setting <see cref="ItemsSource"/>. It matches the other stacks'
        /// ToggleStrip, where it keeps the public properties of <typeparamref name="T"/> in an app that trims so
        /// <see cref="DisplayPropertyPath"/> still finds the property it names; WPF doesn't support trimming, so here it
        /// only sets ItemsSource.
        /// </summary>
        public void SetItemsSource<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> (IEnumerable<T> items)
        {
            this.ItemsSource = items;
        }

        // ================== [ Private Utility Functions ]================================
        internal void SetHasOverflow (bool value)
        {
            // Guard so writing this during the panel's MeasureOverride does not kick off a redundant
            // layout invalidation when nothing actually changed.
            if (this.HasOverflow != value)
            {
                this.HasOverflow = value;
            }
        }

        private void OnLayoutModeChanged ()
        {
            this.ApplyScrollMode();
            this.ItemsPanelInstance?.InvalidateMeasure();
        }

        // The items panel lays the items out again for the new axis, and gives each item its edges for it
        private void OnOrientationChanged () => this.OnLayoutModeChanged();
        private void OnDisplayPropertyPathChanged (string newPath)
        {
            this.Items.ResetNames();
        }

        private void Items_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            this.HasItems = this.Items.Count > 0;
        }

        private void OnItemsSourceChanged (DependencyPropertyChangedEventArgs<IEnumerable> e)
        {
            // 1. Swap collection-changed subscriptions. The source is listened to weakly: a view model's list outlives each
            //    view that shows it, and a strong subscription let it keep every strip it was ever given alive.
            m_sourceListener?.Detach();
            m_sourceListener = e.NewValue is INotifyCollectionChanged newSource ? new SourceListener(this, newSource) : null;

            // 2. Rebuild the items, selecting what SelectedItems and SelectedItem name by value (so boxed value types
            //    survive the round-trip, and a selection set before the items arrived is kept), else the first item unless
            //    an empty selection is allowed. The change that reports reaches SelectedItem and SelectedItems.
            this.Items.ResetFromSource(e.NewValue, this.SelectedItem);
        }

        // Each change lands where the source made it, by the rules of AJut.UX's ToggleStripItemCollection.ApplySourceChange,
        // which every stack's strip shares.
        private void OnItemsSourceCollectionChanged (NotifyCollectionChangedEventArgs e)
        {
            this.Items.ApplySourceChange(e);
        }

        private void PerformModificationWithBlocker (ref bool blocker, Action action)
        {
            blocker = true;
            try
            {
                action();
            }
            finally
            {
                blocker = false;
            }
        }

        private void OnSelectedItemChanged (DependencyPropertyChangedEventArgs<object> e)
        {
            if (m_isChangingSelectedItem)
            {
                return;
            }

            // Null clears the selection where the strip allows none; a strip that needs one keeps it, and says so.
            if (e.NewValue == null)
            {
                this.Items.SelectOnly(null);
                if (this.Items.SelectedItem != null)
                {
                    this.PerformModificationWithBlocker(ref m_isChangingSelectedItem, () => this.SelectedItem = this.Items.SelectedItem);
                }

                return;
            }

            // Before the items arrive there is nothing to select; ItemsSource selects it once they do.
            this.Items.SelectData(e.NewValue);
        }

        // SelectedItems set from outside, or changed in place when it reports its own changes, selects exactly what it names.
        // What it names that the strip can't select is written back out of it, or the list is replaced when it is fixed.
        private void OnSelectedItemsChanged (DependencyPropertyChangedEventArgs<IList> e)
        {
            if (!this.Items.FollowSelectionList(e.NewValue))
            {
                this.SelectedItems = this.Items.CaptureSelection();
            }
        }

        // The one raiser for the public SelectionChanged event, for the select path and the standalone deselect path alike.
        private void RaiseSelectionChanged (IList previousSelection, IList currentSelection, bool isUserChange)
        {
            this.SelectionChanged?.Invoke(
                this,
                new ToggleStripSelectionChangedEventArgs(previousSelection, currentSelection, isUserChange)
            );
        }

        // A newly selected item is kept in view where it can be, so the overflow partition runs again; in Scroll mode the
        // first selected item is scrolled fully into view.
        private void RefreshForSelection ()
        {
            this.ItemsPanelInstance?.InvalidateMeasure();

            // Deferred to after the layout pass (measure was just invalidated) so the container positions are current when
            // the scroll offset is computed.
            if (this.OverflowBehavior == eToggleStripOverflow.Scroll && m_scrollHost != null)
            {
                ToggleItem firstSelected = this.Items.FirstOrDefault(i => i.IsSelected);
                if (firstSelected != null)
                {
                    this.Dispatcher.BeginInvoke(
                        new Action(() => m_scrollHost.ScrollFirstElementIntoView(fe => fe.DataContext is ToggleItem ti && ReferenceEquals(ti, firstSelected), kScrollButtonClearance, kScrollButtonClearance)),
                        System.Windows.Threading.DispatcherPriority.Loaded
                    );
                }
            }
        }

        // Names an item by DisplayPropertyPath read as a property path, so it can reach into the data (Address.City), which
        // the shared item's own read of a single property can't. Null when there is no path or it reads null, which leaves
        // the item named the shared way.
        private string NameFromDisplayPath (object data)
        {
            string path = this.DisplayPropertyPath;
            return string.IsNullOrEmpty(path) ? null : data?.GetComplexPropertyValue(path)?.ToString();
        }

        // ================== [ IToggleStripHost Implementations ]================================
        Func<object, string> IToggleStripHost.ItemNameSelector => m_nameFromDisplayPath;

        // The items collection worked out the change; this keeps SelectedItem and SelectedItems in step with it and raises
        // SelectionChanged. A select comes with the item that was selected, a standalone deselect without one.
        void IToggleStripHost.OnSelectionChanged (ToggleStripSelectionChange change)
        {
            this.PerformModificationWithBlocker(ref m_isChangingSelectedItem,
                () => this.SelectedItem = change.SelectedItem
            );

            // A SelectedItems list that reports its own changes (a consumer's ObservableCollection, say) is kept and
            // updated in place, so bindings to it hold; any other list is replaced. The items collection fills it, so the
            // list's own change notices are not taken as a selection set from outside.
            if (!(this.SelectedItems is INotifyCollectionChanged)
                || !this.Items.FillSelectionList(this.SelectedItems, change.CurrentSelection))
            {
                this.SelectedItems = change.CurrentSelection;
            }

            this.RaiseSelectionChanged(change.PreviousSelection, change.CurrentSelection, change.IsUserChange);
            if (change.Selected != null)
            {
                this.RefreshForSelection();
            }
        }

        // ================== [ Utility Classes ]================================

        // Hears the items source's changes on the strip's behalf, holding the strip weakly. The source holds this listener
        // through its CollectionChanged, so a strong hold would let a source that outlives the strip (a view model's list,
        // shown again by a rebuilt view) keep every strip it was ever given alive. Once the strip is gone, the listener
        // unhooks itself on the source's next change.
        private sealed class SourceListener
        {
            private readonly WeakReference<ToggleStrip> m_owner;
            private readonly INotifyCollectionChanged m_source;

            public SourceListener (ToggleStrip owner, INotifyCollectionChanged source)
            {
                m_owner = new WeakReference<ToggleStrip>(owner);
                m_source = source;
                m_source.CollectionChanged += this.OnSourceChanged;
            }

            public void Detach () => m_source.CollectionChanged -= this.OnSourceChanged;

            private void OnSourceChanged (object sender, NotifyCollectionChangedEventArgs e)
            {
                if (m_owner.TryGetTarget(out ToggleStrip owner))
                {
                    owner.OnItemsSourceCollectionChanged(e);
                }
                else
                {
                    this.Detach();
                }
            }
        }

        /// <summary>
        /// One option in the strip. The selection rules and naming live in AJut.UX's <see cref="ToggleStripItem"/>, shared
        /// with every toolkit's strip; this adds what WPF's items panel and template read.
        /// </summary>
        public class ToggleItem : ToggleStripItem
        {
            private bool m_isInOverflow;
            private ToggleStripItemEdges m_edges;

            internal ToggleItem (ToggleStrip owner, object data, int index)
                : base(owner, data, index)
            {
                this.Owner = owner;
            }

            /// <summary>The strip this item belongs to.</summary>
            public ToggleStrip Owner { get; }

            /// <summary>True while the item is tucked into the strip's overflow popup rather than shown in the strip.</summary>
            public bool IsInOverflow
            {
                get => m_isInOverflow;
                internal set => this.SetAndRaiseIfChanged(ref m_isInOverflow, value);
            }

            /// <summary>
            /// Which of this item's button edges draw a separator and which corners take the strip's radius, by AJut.UX's
            /// shared <see cref="ToggleStripItemEdges"/>. Set by the strip's items panel each time it lays the items out.
            /// </summary>
            public ToggleStripItemEdges Edges
            {
                get => m_edges;
                internal set => this.SetAndRaiseIfChanged(ref m_edges, value);
            }
        }

        /// <summary>The strip's items. The selection bookkeeping lives in AJut.UX's <see cref="ToggleStripItemCollection{TItem}"/>, shared with every toolkit's strip.</summary>
        public class ToggleItemsCollection : ToggleStripItemCollection<ToggleItem>
        {
            internal ToggleItemsCollection (ToggleStrip owner)
                : base(owner, (data, index) => new ToggleItem(owner, data, index))
            {
            }
        }

        public class ToggleStripSelectionChangedEventArgs : EventArgs
        {
            public ToggleStripSelectionChangedEventArgs (IList previousSelection, IList currentSelection, bool isUserChange = true)
            {
                this.PreviousSelection = previousSelection;
                this.CurrentSelection = currentSelection;
                this.IsUserChange = isUserChange;
            }

            public IList PreviousSelection { get; }
            public IList CurrentSelection { get; }

            /// <summary>
            /// True when the user made the change, by clicking an item or selecting one through assistive technology; false
            /// when code set SelectedItem or SelectedItems, or a change to the items source took selected items away.
            /// </summary>
            public bool IsUserChange { get; }
        }
    }

    // ===========[ ToggleStripPanel ]===========================================
    // The items panel for a ToggleStrip's main row (or column). It owns all the length-aware layout:
    // uniform sizing, stretch-fill (the old UniformGrid behavior), and overflow partitioning. Overflowed
    // items stay as children (so their natural length stays measurable) but are arranged off to a
    // zero rect; the strip's overflow popup mirrors them via ToggleItem.IsInOverflow.
    //
    // Lengths run along the strip: widths when it is horizontal, heights when it is vertical. The cross
    // size is the largest child's, and every visible child is arranged at that full cross size. In Wrap
    // mode it lays the items out in rows instead (columns, when vertical), each row as deep as its
    // deepest item and filled to the strip's length.
    public class ToggleStripPanel : Panel
    {
        // ===========[ Const-like ]===============================================
        // Kept in sync with the overflow button's Width (its Height when vertical) in ToggleStrip.xaml.
        private const double kReservedOverflowLength = 28.0;

        // Lengths that aren't whole numbers round as they are added up, so items that fit exactly can come out over by the last
        // digit of a double, as in a window sized to its content. This is far more than that, and less than anyone can see.
        private const double kRoundingRoom = 0.001;

        private static readonly Size kNoLimit = new Size(double.PositiveInfinity, double.PositiveInfinity);

        // ===========[ Instance fields ]==========================================
        private ToggleStrip m_owner;
        private bool[] m_overflow;
        private double[] m_arrangeLengths;
        private bool m_stretchFill;
        private bool m_isVertical;

        // In Wrap mode, the row each child is on, its length in its row before the fill, and each row's size across the
        // strip; m_wrapRows is null in every other mode.
        private int[] m_wrapRows;
        private double[] m_lengthsInRow;
        private double[] m_rowCrossSizes;

        // ===========[ Layout ]===================================================
        protected override Size MeasureOverride (Size availableSize)
        {
            ToggleStrip owner = this.ResolveOwner();
            int count = this.InternalChildren.Count;
            bool isVertical = owner?.IsVertical == true;
            m_isVertical = isVertical;
            m_wrapRows = null;

            // 1. Measure every child at natural size. The split into rows, or between the strip and its popup, works from
            //    each item's length without its own separators: the split decides the edges, so lengths that include them
            //    would feed back into it, and a strip sized right at the boundary could flip between two layouts.
            var partitionLengths = new double[count];
            double separator = owner?.SeparatorThickness ?? 0.0;
            for (int i = 0; i < count; ++i)
            {
                UIElement child = this.InternalChildren[i];
                child.Measure(kNoLimit);
                partitionLengths[i] = LengthAlongStrip(child, isVertical) - SeparatorLengthAlongStrip(this.GetItem(i), separator, isVertical);
            }

            bool uniform = owner?.EnsureUniformSize == true;
            bool popup = owner?.OverflowBehavior == eToggleStripOverflow.OverflowPopup;
            bool stretch = isVertical
                ? owner?.VerticalContentAlignment == VerticalAlignment.Stretch
                : owner?.HorizontalContentAlignment == HorizontalAlignment.Stretch;

            double availableLength = isVertical ? availableSize.Height : availableSize.Width;
            bool constrained = !double.IsPositiveInfinity(availableLength);

            // 2. Uniform sizing grows every item to the longest natural length.
            if (uniform)
            {
                double longest = partitionLengths.DefaultIfEmpty().Max();
                Array.Fill(partitionLengths, longest);
            }

            // Wrap: every item stays in the strip, in rows, so nothing overflows.
            if (owner?.OverflowBehavior == eToggleStripOverflow.Wrap)
            {
                return this.MeasureInRows(owner, partitionLengths, availableLength, separator, isVertical);
            }

            // 3. Overflow partition - only when in popup mode with a real length to fit into.
            m_overflow = new bool[count];
            bool hasOverflow = false;
            if (popup && constrained && count > 0)
            {
                // The item just picked (the strip's SelectedItem) claims the strip first, so a pick from the popup comes in
                var selected = new bool[count];
                int pickedIndex = -1;
                for (int i = 0; i < count; ++i)
                {
                    ToggleStrip.ToggleItem item = this.GetItem(i);
                    selected[i] = item?.IsSelected == true;
                    if (selected[i] && Equals(item.Data, owner.SelectedItem))
                    {
                        pickedIndex = i;
                    }
                }

                // Each length counts a leading separator. The first item showing has none, so the strip can take that much
                // more; once the overflow button shows, the last item draws one before it, which uses that room up again.
                var splitLengths = new double[count];
                for (int i = 0; i < count; ++i)
                {
                    splitLengths[i] = partitionLengths[i] + separator;
                }

                ToggleStripOverflowResult result = ToggleStripOverflowCalculator.Compute(
                    splitLengths,
                    selected,
                    availableLength + separator + kRoundingRoom,
                    kReservedOverflowLength + separator,
                    pickedIndex
                );
                foreach (int idx in result.OverflowIndices)
                {
                    m_overflow[idx] = true;
                }

                hasOverflow = result.HasOverflow;
            }

            owner?.SetHasOverflow(hasOverflow);

            // Mirror the partition onto the items so the overflow popup can show the hidden ones, and give each item its
            // edges by the shared rules: an item in the strip by its place among the ones showing (the last one showing
            // is separated from the overflow button when there is one), an item in the popup as one of a square list
            // separated top to bottom.
            int overflowCount = 0;
            foreach (bool isInOverflow in m_overflow)
            {
                if (isInOverflow)
                {
                    ++overflowCount;
                }
            }

            int shownCount = count - overflowCount;
            int shownIndex = 0;
            int overflowIndex = 0;
            for (int i = 0; i < count; ++i)
            {
                ToggleStrip.ToggleItem item = this.GetItem(i);
                if (item == null)
                {
                    continue;
                }

                item.IsInOverflow = m_overflow[i];
                this.SetEdges(i, item, m_overflow[i]
                    ? new ToggleStripItemEdges(false, overflowIndex++ > 0, false, false, false, false, false, false)
                    : ToggleStripItemEdges.For(shownIndex++, shownCount, isVertical, hasOverflow)
                );
            }

            // Every item's length and the strip's depth, now that each button is measured with the separators it draws. Uniform
            // items have the same room inside their separators, as they do in Wrap, which is what the split above counted on.
            var lengths = new double[count];
            double maxCross = 0.0;
            for (int i = 0; i < count; ++i)
            {
                UIElement child = this.InternalChildren[i];
                lengths[i] = uniform
                    ? partitionLengths[i] + SeparatorLengthAlongStrip(this.GetItem(i), separator, isVertical)
                    : LengthAlongStrip(child, isVertical);

                // An item in the popup keeps the strip as deep as it would in the strip, but its separator there is across a
                // horizontal strip, and would make the strip deeper than its items
                double cross = isVertical ? child.DesiredSize.Width : child.DesiredSize.Height;
                double popupSeparator = m_overflow[i] ? SeparatorLengthAlongStrip(this.GetItem(i), separator, !isVertical) : 0.0;
                maxCross = Math.Max(maxCross, cross - popupSeparator);
            }

            // 4. Stretch fill (no overflow) splits the row evenly so the items are uniform and fill the
            //    length (the old UniformGrid behavior). The split is done in ArrangeOverride against the
            //    real final length - the panel is often measured at an infinite length (e.g. inside a
            //    stack running the same way), where dividing would be meaningless.
            m_arrangeLengths = lengths;
            m_stretchFill = stretch && !uniform && !popup && count > 0;

            // 5. Desired length is the sum of the visible item lengths.
            double total = 0.0;
            for (int i = 0; i < count; ++i)
            {
                if (!m_overflow[i])
                {
                    total += m_arrangeLengths[i];
                }
            }

            // When overflowing, include the chevron reserve in the desired length. Otherwise a content
            // sized strip (HorizontalContentAlignment=Left, or VerticalContentAlignment=Top when vertical)
            // shrinks the Border down to just the visible items, pulling the trailing-edge overflow chevron
            // on top of the last item.
            double desiredLength = hasOverflow ? total + kReservedOverflowLength : total;
            desiredLength = constrained ? Math.Min(desiredLength, availableLength) : desiredLength;
            return isVertical ? new Size(maxCross, desiredLength) : new Size(desiredLength, maxCross);
        }

        protected override Size ArrangeOverride (Size finalSize)
        {
            if (m_wrapRows != null)
            {
                return this.ArrangeInRows(finalSize);
            }

            int count = this.InternalChildren.Count;
            double finalLength = m_isVertical ? finalSize.Height : finalSize.Width;

            // Stretch fill: every visible item gets an equal share of the real final length (uniform + fills).
            double stretchEach = 0.0;
            if (m_stretchFill)
            {
                int visible = 0;
                for (int i = 0; i < count; ++i)
                {
                    if (m_overflow == null || i >= m_overflow.Length || !m_overflow[i])
                    {
                        ++visible;
                    }
                }

                if (visible > 0)
                {
                    stretchEach = finalLength / visible;
                }
            }

            double position = 0.0;
            for (int i = 0; i < count; ++i)
            {
                UIElement child = this.InternalChildren[i];
                if (m_overflow != null && i < m_overflow.Length && m_overflow[i])
                {
                    // Overflowed - keep it measured but out of the visible row.
                    child.Arrange(new Rect(0, 0, 0, 0));
                    continue;
                }

                double naturalLength = m_isVertical ? child.DesiredSize.Height : child.DesiredSize.Width;
                double length = m_stretchFill
                    ? stretchEach
                    : ((m_arrangeLengths != null && i < m_arrangeLengths.Length) ? m_arrangeLengths[i] : naturalLength);
                child.Arrange(m_isVertical
                    ? new Rect(0, position, finalSize.Width, length)
                    : new Rect(position, 0, length, finalSize.Height)
                );
                position += length;
            }

            return finalSize;
        }

        // ===========[ Helpers ]==================================================
        // Wrap: the items go in rows (columns, on a vertical strip), split by AJut.UX's shared rule against the length offered
        // along the strip. Each length counts a leading separator, whether or not the item has one now: an item's separator
        // follows its place in its row, so a length that included it could move the item to another row, take the separator
        // away, find it fits again, and move it back on the next pass. A row is as deep across the strip as its deepest item,
        // and the strip as deep as its rows together. The rows are filled to the panel's final length in ArrangeInRows,
        // since measure can be offered no length at all.
        private Size MeasureInRows (ToggleStrip owner, double[] partitionLengths, double availableLength, double separator, bool isVertical)
        {
            // 1. Split the rows. The first item in a row won't use its separator's room, so a row can take that much more than
            //    the strip's length.
            int count = partitionLengths.Length;
            var splitLengths = new double[count];
            for (int i = 0; i < count; ++i)
            {
                splitLengths[i] = partitionLengths[i] + separator;
            }

            int[] rows = ToggleStripOverflowCalculator.ComputeWrapRows(splitLengths, availableLength + separator);
            int rowCount = count > 0 ? rows[count - 1] + 1 : 0;

            // 2. Each item's length as it sits in its row, where the first in a row has no leading separator, its place in
            //    its row, and each row's length
            var lengthsInRow = new double[count];
            var indexInRow = new int[count];
            var rowLengths = new double[rowCount];
            var rowCrossSizes = new double[rowCount];
            var countInRow = new int[rowCount];
            for (int i = 0; i < count; ++i)
            {
                int row = rows[i];
                bool isFirstInRow = (i == 0) || (rows[i - 1] != row);
                lengthsInRow[i] = isFirstInRow ? partitionLengths[i] : partitionLengths[i] + separator;
                indexInRow[i] = countInRow[row]++;
                rowLengths[row] += lengthsInRow[i];
            }

            // 3. Every item shows, with its edges by its place in its row, and each row is as deep as its deepest item, the
            //    separator across it included
            for (int i = 0; i < count; ++i)
            {
                ToggleStrip.ToggleItem item = this.GetItem(i);
                if (item != null)
                {
                    item.IsInOverflow = false;
                    this.SetEdges(i, item, ToggleStripItemEdges.ForWrapped(indexInRow[i], countInRow[rows[i]], rows[i], rowCount, isVertical));
                }

                Size desired = this.InternalChildren[i].DesiredSize;
                rowCrossSizes[rows[i]] = Math.Max(rowCrossSizes[rows[i]], isVertical ? desired.Width : desired.Height);
            }

            owner.SetHasOverflow(false);
            m_overflow = new bool[count];
            m_wrapRows = rows;
            m_lengthsInRow = lengthsInRow;
            m_rowCrossSizes = rowCrossSizes;

            // 4. As long as the longest row, and as deep as the rows together
            double desiredLength = rowCount > 0 ? rowLengths.Max() : 0.0;
            if (!double.IsPositiveInfinity(availableLength))
            {
                desiredLength = Math.Min(desiredLength, availableLength);
            }

            double desiredCross = rowCrossSizes.Sum();
            return isVertical ? new Size(desiredCross, desiredLength) : new Size(desiredLength, desiredCross);
        }

        // Lays each row along the strip, one after another across it, filling every row to the final length by AJut.UX's
        // shared fill rule, so no row leaves empty strip after it.
        private Size ArrangeInRows (Size finalSize)
        {
            double finalLength = m_isVertical ? finalSize.Height : finalSize.Width;
            double[] fill = ToggleStripOverflowCalculator.ComputeWrapFill(m_lengthsInRow, m_wrapRows, finalLength);
            int count = Math.Min(this.InternalChildren.Count, m_wrapRows.Length);
            double along = 0.0;
            double across = 0.0;
            for (int i = 0; i < count; ++i)
            {
                if ((i > 0) && (m_wrapRows[i] != m_wrapRows[i - 1]))
                {
                    across += m_rowCrossSizes[m_wrapRows[i - 1]];
                    along = 0.0;
                }

                double length = m_lengthsInRow[i] + fill[i];
                double cross = m_rowCrossSizes[m_wrapRows[i]];
                this.InternalChildren[i].Arrange(m_isVertical
                    ? new Rect(across, along, cross, length)
                    : new Rect(along, across, length, cross)
                );
                along += length;
            }

            return finalSize;
        }

        // Gives an item its edges, and measures its button again if they changed what it draws. A separator is the thickness
        // of a border inside the button's template, bound to the item's edges, so a button measured before it was given its
        // edges is a separator too small, and left alone it stays that way through later layouts. Measuring it again is not
        // enough by itself: only the border is due for a measure, and an element that is not due skips one at the size it was
        // last measured at. So every element from the button down to the border is marked due first.
        //
        // The panel's own measure is where this has to happen, and it happens once: the edges come from lengths that leave
        // the separators out, so the new measure changes no edges, and the same edges again measure nothing.
        private void SetEdges (int index, ToggleStrip.ToggleItem item, ToggleStripItemEdges edges)
        {
            if (item.Edges == edges)
            {
                return;
            }

            item.Edges = edges;
            UIElement button = this.InternalChildren[index];
            if (InvalidateDownToWhatIsDue(button))
            {
                button.Measure(kNoLimit);
            }
        }

        // Marks an element due for a measure if anything inside it is, and says whether it is due
        private static bool InvalidateDownToWhatIsDue (UIElement element)
        {
            bool isDue = !element.IsMeasureValid;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); ++i)
            {
                if ((VisualTreeHelper.GetChild(element, i) is UIElement child) && InvalidateDownToWhatIsDue(child))
                {
                    isDue = true;
                }
            }

            if (isDue)
            {
                element.InvalidateMeasure();
            }

            return isDue;
        }

        private static double LengthAlongStrip (UIElement child, bool isVertical) => isVertical ? child.DesiredSize.Height : child.DesiredSize.Width;

        // How much of an item's length along the strip is its own separators, as its edges stand
        private static double SeparatorLengthAlongStrip (ToggleStrip.ToggleItem item, double separator, bool isVertical)
        {
            if (item == null)
            {
                return 0.0;
            }

            ToggleStripItemEdges edges = item.Edges;
            int separators = isVertical
                ? (edges.SeparatorTop ? 1 : 0) + (edges.SeparatorBottom ? 1 : 0)
                : (edges.SeparatorLeft ? 1 : 0) + (edges.SeparatorRight ? 1 : 0);
            return separators * separator;
        }

        private ToggleStrip.ToggleItem GetItem (int index)
            => (this.InternalChildren[index] as FrameworkElement)?.DataContext as ToggleStrip.ToggleItem;

        private ToggleStrip ResolveOwner ()
        {
            if (m_owner == null)
            {
                DependencyObject d = this;
                while (d != null && !(d is ToggleStrip))
                {
                    d = VisualTreeHelper.GetParent(d);
                }

                m_owner = d as ToggleStrip;
                if (m_owner != null)
                {
                    m_owner.ItemsPanelInstance = this;
                }
            }

            return m_owner;
        }
    }

    // An item button's corners, from the item's Edges: each corner it rounds takes the strip's radius, reduced by
    // ReductionPercent so the button sits inside the strip's own rounded border. An item rounding all four is the only
    // one showing, and takes the strip's corners as they are.
    //
    // A binding to the item itself (no path) runs once, when the button is made, so the template binds this as a
    // MultiBinding: the first value is the item, and the second (its Edges) is only there so the binding runs again
    // when the item's edges change.
    public class ToggleStripCornerRadiusConverter : SimpleValueConverter<ToggleStrip.ToggleItem, CornerRadius>, IMultiValueConverter
    {
        public double ReductionPercent { get; set; }

        object IMultiValueConverter.Convert (object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            return (values.Length > 0) && (values[0] is ToggleStrip.ToggleItem item) ? this.Convert(item) : DependencyProperty.UnsetValue;
        }

        object[] IMultiValueConverter.ConvertBack (object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        protected override CornerRadius Convert (ToggleStrip.ToggleItem value)
        {
            CornerRadius corners = BorderXTA.GetCornerRadius(value.Owner);
            ToggleStripItemEdges edges = value.Edges;
            if (edges.RoundTopLeft && edges.RoundTopRight && edges.RoundBottomRight && edges.RoundBottomLeft)
            {
                return corners;
            }

            return new CornerRadius(
                edges.RoundTopLeft ? _Reduce(corners.TopLeft) : 0,
                edges.RoundTopRight ? _Reduce(corners.TopRight) : 0,
                edges.RoundBottomRight ? _Reduce(corners.BottomRight) : 0,
                edges.RoundBottomLeft ? _Reduce(corners.BottomLeft) : 0
            );

            double _Reduce (double _v)
            {
                return Math.Max(0.0, _v * (1.0 - this.ReductionPercent));
            }
        }
    }

    // An item button's separators, from the item's Edges: the strip's SeparatorThickness on each edge that draws one,
    // which leads every button but the first. The strip's own border is the outline, so the buttons draw nothing of
    // it. Bound as a MultiBinding for the same reason as ToggleStripCornerRadiusConverter.
    public class ToggleStripBorderThicknessConverter : SimpleValueConverter<ToggleStrip.ToggleItem, Thickness>, IMultiValueConverter
    {
        object IMultiValueConverter.Convert (object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            return (values.Length > 0) && (values[0] is ToggleStrip.ToggleItem item) ? this.Convert(item) : DependencyProperty.UnsetValue;
        }

        object[] IMultiValueConverter.ConvertBack (object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        protected override Thickness Convert (ToggleStrip.ToggleItem value)
        {
            ToggleStripItemEdges edges = value.Edges;
            double separator = value.Owner.SeparatorThickness;
            return new Thickness(
                edges.SeparatorLeft ? separator : 0,
                edges.SeparatorTop ? separator : 0,
                edges.SeparatorRight ? separator : 0,
                edges.SeparatorBottom ? separator : 0
            );
        }
    }

    public class ToggleStripItemPressedBackgroundColorAlphatizer : SimpleValueConverter<Color, Color>
    {
        protected override Color Convert (Color value)
        {
            if (value.A == 255)
            {
                value.A = 55;
            }

            return value;
        }
    }

    public class ToggleStripItemPressedHoverBackgroundColorAlphatizer : SimpleValueConverter<Color, Color>
    {
        protected override Color Convert (Color value)
        {
            if (value.A == 255)
            {
                value.A = 55;
            }

            return value;
        }
    }
}
