namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using Orientation = Android.Widget.Orientation;

    /// <summary>
    /// A strip of toggle buttons, one per item of <see cref="ItemsSource"/>, left to right or (with <see cref="Orientation"/>)
    /// top to bottom. One item is selected at a time
    /// unless <see cref="AllowMultiSelect"/>, and the last selected item stays selected unless
    /// <see cref="AllowNoSelection"/>. The selection rules are AJut.UX's <see cref="ToggleStripItemCollection{TItem}"/>,
    /// the same ones every AJut toolkit's ToggleStrip runs on; this view draws the items and keeps
    /// <see cref="SelectedItem"/> and <see cref="SelectedItems"/> in step.
    /// </summary>
    /// <remarks>
    /// The strip follows an ItemsSource that raises collection changes while it is attached to a window, and catches up
    /// when it is attached again, so a long-lived source never holds on to a strip that has gone. In a layout,
    /// ajutAllowMultiSelect, ajutAllowNoSelection, ajutAddNone, ajutAddAll, ajutNoneLabel, ajutAllLabel, ajutNonePlacement,
    /// ajutAllPlacement, ajutEnsureUniformSize, ajutOverflowBehavior and ajutOrientation set the switches,
    /// ajutCornerRadius, ajutSeparatorThickness, ajutItemPadding, ajutItemPaddingHorizontal and ajutItemPaddingVertical
    /// the look, android:enabled disables the strip, and ajutItems takes a string array resource
    /// as the items.
    ///
    /// In Wrap mode the buttons leave the scroller's row for a view of their own, which lays them out in rows by AJut.UX's
    /// <see cref="ToggleStripWrapLayout"/>, the same rows, edges and fill as every stack's, and draws the separators
    /// itself, since the row's dividers only run between the buttons of one row.
    /// </remarks>
    [Register("ajut.ux.controls.ToggleStrip")]
    public class ToggleStrip : FrameLayout, IToggleStripHost
    {
        // The look is MobileLook.ToggleStrip's, which UIKit's ToggleStrip draws too: the keys, sizes and which key each
        // state takes come from there, and only the colors each key falls back to with no theme loaded are Android's own.
        // Unthemed, the strip is WinUI3's stock control fill and stroke, and the state fills WinUI3's unthemed washes.
        private static readonly ThemedGradient kStripBackground = new ThemedGradient(
            MobileLook.ToggleStrip.StripSurface,
            new[] { ThemedGradient.Stop(0.0, 0xFFFDFDFD) },
            new[] { ThemedGradient.Stop(0.0, 0xFF2B2B2B) }
        );
        private static readonly ThemedColor kStripBorder = ThemedColor.FromArgb(MobileLook.ToggleStrip.StripBorder, 0xFFD1D1D1, 0xFF454545);

        // Disabled, the strip takes a disabled ComboBox's flat fill and border. Unthemed, WinUI3's stock disabled control
        // fill, which barely changes the surface, and the same stroke as at rest, so there the dimmed text says it.
        private static readonly ThemedGradient kStripDisabledBackground = new ThemedGradient(
            MobileLook.ToggleStrip.StripDisabledSurface,
            new[] { ThemedGradient.Stop(0.0, 0x4DF9F9F9) },
            new[] { ThemedGradient.Stop(0.0, 0x0BFFFFFF) }
        );
        private static readonly ThemedColor kStripDisabledBorder = ThemedColor.FromArgb(MobileLook.ToggleStrip.StripDisabledBorder, 0xFFD1D1D1, 0xFF454545);

        // Every text an item can take, by the key MobileLook.ToggleStrip.ItemTextFor picks for its state. Unthemed, the
        // disabled text is WinUI3's stock disabled text, the same literal a read-only NumericEditor's number dims to.
        private static readonly Dictionary<string, ThemedColor> kItemTexts = new Dictionary<string, ThemedColor>
        {
            [MobileLook.ToggleStrip.ItemText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.ItemText, 0xE4000000, 0xFFFFFFFF),
            [MobileLook.ToggleStrip.ItemHighlightText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.ItemHighlightText, 0xE4000000, 0xFFFFFFFF),
            [MobileLook.ToggleStrip.ItemDisabledText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.ItemDisabledText, 0x5C000000, 0x5DFFFFFF),
        };

        // Every fill an item can take, by the key MobileLook.ToggleStrip.ItemFill picks for its state
        private static readonly Dictionary<string, ThemedGradient> kItemFills = new Dictionary<string, ThemedGradient>
        {
            [MobileLook.ToggleStrip.ItemPressedFill] = new ThemedGradient(
                MobileLook.ToggleStrip.ItemPressedFill,
                new[] { ThemedGradient.Stop(0.0, 0x26000000) },
                new[] { ThemedGradient.Stop(0.0, 0x40000000) }
            ),
            [MobileLook.ToggleStrip.ItemPointerOverFill] = new ThemedGradient(
                MobileLook.ToggleStrip.ItemPointerOverFill,
                new[] { ThemedGradient.Stop(0.0, 0x14000000) },
                new[] { ThemedGradient.Stop(0.0, 0x20FFFFFF) }
            ),
            [MobileLook.ToggleStrip.ItemSelectedFill] = new ThemedGradient(
                MobileLook.ToggleStrip.ItemSelectedFill,
                new[] { ThemedGradient.Stop(0.0, 0x59000000), ThemedGradient.Stop(0.2, 0x38000000), ThemedGradient.Stop(1.0, 0x1A000000) },
                new[] { ThemedGradient.Stop(0.0, 0xCC000000), ThemedGradient.Stop(0.2, 0x80000000), ThemedGradient.Stop(1.0, 0x33000000) }
            ),
            [MobileLook.ToggleStrip.ItemSelectedPointerOverFill] = new ThemedGradient(
                MobileLook.ToggleStrip.ItemSelectedPointerOverFill,
                new[] { ThemedGradient.Stop(0.0, 0x59000000), ThemedGradient.Stop(0.2, 0x43000000), ThemedGradient.Stop(1.0, 0x26000000) },
                new[] { ThemedGradient.Stop(0.0, 0xCC000000), ThemedGradient.Stop(0.2, 0x99000000), ThemedGradient.Stop(1.0, 0x55000000) }
            ),
            [MobileLook.ToggleStrip.ItemSelectedPressedFill] = new ThemedGradient(
                MobileLook.ToggleStrip.ItemSelectedPressedFill,
                new[] { ThemedGradient.Stop(0.0, 0x73000000), ThemedGradient.Stop(0.2, 0x4D000000), ThemedGradient.Stop(1.0, 0x2E000000) },
                new[] { ThemedGradient.Stop(0.0, 0xEE000000), ThemedGradient.Stop(0.2, 0xAA000000), ThemedGradient.Stop(1.0, 0x66000000) }
            ),

            // Unthemed, WinUI3's flat #26000000, a quieter shade than the live selection's
            [MobileLook.ToggleStrip.ItemSelectedDisabledFill] = new ThemedGradient(
                MobileLook.ToggleStrip.ItemSelectedDisabledFill,
                new[] { ThemedGradient.Stop(0.0, 0x26000000) },
                new[] { ThemedGradient.Stop(0.0, 0x26000000) }
            ),
        };

        // The Scroll strip's end dots: the AJut symbol color themed, and Android's secondary text color unthemed.
        private static readonly ThemedColor kScrollIndicator = ThemedColor.FromArgb(MobileLook.ToggleStrip.ScrollIndicator, 0x8A000000, 0xB3FFFFFF);

        // Every fill and text the overflow button can take, by the key MobileLook.ToggleStrip.OverflowFill or
        // OverflowTextFor picks for its state. Unthemed, WinUI3's stock button fills and text.
        private static readonly Dictionary<string, ThemedColor> kOverflowColors = new Dictionary<string, ThemedColor>
        {
            [MobileLook.ToggleStrip.OverflowVerticalFill] = ThemedColor.FromArgb(MobileLook.ToggleStrip.OverflowVerticalFill, 0xB3FFFFFF, 0x0FFFFFFF),
            [MobileLook.ToggleStrip.OverflowPointerOverFill] = ThemedColor.FromArgb(MobileLook.ToggleStrip.OverflowPointerOverFill, 0x80F9F9F9, 0x15FFFFFF),
            [MobileLook.ToggleStrip.OverflowPressedFill] = ThemedColor.FromArgb(MobileLook.ToggleStrip.OverflowPressedFill, 0x4DF9F9F9, 0x08FFFFFF),
            [MobileLook.ToggleStrip.OverflowText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.OverflowText, 0xE4000000, 0xFFFFFFFF),
            [MobileLook.ToggleStrip.OverflowPointerOverText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.OverflowPointerOverText, 0xE4000000, 0xFFFFFFFF),
            [MobileLook.ToggleStrip.OverflowPressedText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.OverflowPressedText, 0x9E000000, 0xC5FFFFFF),
            [MobileLook.ToggleStrip.ItemDisabledText] = ThemedColor.FromArgb(MobileLook.ToggleStrip.ItemDisabledText, 0x5C000000, 0x5DFFFFFF),
        };

        // The overflow button's states, in the order a StateListDrawable or ColorStateList matches them (the first match
        // wins): a press outranks a pointer resting over it
        private static readonly int[] kPressedState = { Android.Resource.Attribute.StatePressed };
        private static readonly int[] kHoveredState = { Android.Resource.Attribute.StateHovered };
        private static readonly int[] kAnyState = Array.Empty<int>();

        private readonly ToggleStripItemCollection m_items;
        private readonly List<ItemButton> m_buttons = new List<ItemButton>();
        private readonly GradientDrawable m_backDot = new GradientDrawable();
        private readonly GradientDrawable m_forwardDot = new GradientDrawable();
        private readonly Rect m_itemPadding = new Rect();
        private ViewOverlay? m_dotOverlay;
        private DotPlacement m_backDotPlacement;
        private DotPlacement m_forwardDotPlacement;
        private FrameLayout m_scroll = null!;
        private LinearLayout m_row = null!;
        private TextView m_overflowButton = null!;
        private WrapHost m_wrapHost = null!;
        private IEnumerable? m_itemsSource;
        private INotifyCollectionChanged? m_observedSource;
        private object? m_selectedItem;
        private IList m_selectedItems = new List<object>();
        private bool m_allowMultiSelect;
        private bool m_allowNoSelection;
        private bool m_addNone;
        private bool m_addAll;
        private string m_noneLabel = IToggleStripHost.kDefaultNoneLabel;
        private string m_allLabel = IToggleStripHost.kDefaultAllLabel;
        private eToggleStripChoicePlacement m_nonePlacement = eToggleStripChoicePlacement.First;
        private eToggleStripChoicePlacement m_allPlacement = eToggleStripChoicePlacement.First;
        private bool m_ensureUniformSize;
        private eToggleStripOverflow m_overflowBehavior = eToggleStripOverflow.Clip;
        private Orientation m_orientation = Orientation.Horizontal;
        private string? m_displayPropertyPath;
        private Func<object, string?>? m_itemNameSelector;
        private bool m_isApplyingSelection;
        private bool m_isLayingOutOverflow;
        private bool m_isLengthSetByParent;
        private float m_density = 1f;
        private float m_cornerRadius;
        private int m_separatorThickness;

        // ===========[ Setup/Construction/Teardown ]===================================
        public ToggleStrip (Context context) : base(context)
        {
            m_items = new ToggleStripItemCollection(this);
            this.Initialize(context, null);
        }

        public ToggleStrip (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            m_items = new ToggleStripItemCollection(this);
            this.Initialize(context, attrs);
        }

        public ToggleStrip (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            m_items = new ToggleStripItemCollection(this);
            this.Initialize(context, attrs);
        }

        protected ToggleStrip (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
            m_items = new ToggleStripItemCollection(this);
        }

        protected override void OnAttachedToWindow ()
        {
            base.OnAttachedToWindow();
            m_items.CollectionChanged -= this.OnItemsChanged;
            m_items.CollectionChanged += this.OnItemsChanged;
            m_overflowButton.Click -= this.OnOverflowButtonClicked;
            m_overflowButton.Click += this.OnOverflowButtonClicked;

            // Changes the source made while the strip was detached were not heard, so catch up before listening again.
            if (m_observedSource == null && m_itemsSource is INotifyCollectionChanged observable)
            {
                this.RebuildFromSource();
                m_observedSource = observable;
                m_observedSource.CollectionChanged += this.OnItemsSourceCollectionChanged;
            }

            // The items may have changed while the strip was detached and its buttons were not listening.
            this.RebuildButtons();

            // A Scroll strip's end dots sit just past its ends, outside its bounds, where the parent would clip anything
            // the strip drew itself. So they go in the parent's overlay, which draws over the parent's children in the
            // parent's own space, takes no layout space and no input, and is left alone otherwise.
            m_dotOverlay = (this.Parent as ViewGroup)?.Overlay;
            if (m_dotOverlay != null)
            {
                m_dotOverlay.Add(m_backDot);
                m_dotOverlay.Add(m_forwardDot);
                this.UpdateScrollIndicators();
            }
        }

        // A source that outlives the strip must not keep it alive through the strip's subscription, and the buttons let
        // go of their items.
        protected override void OnDetachedFromWindow ()
        {
            if (m_dotOverlay != null)
            {
                m_dotOverlay.Remove(m_backDot);
                m_dotOverlay.Remove(m_forwardDot);
                m_dotOverlay = null;
            }

            this.StopObservingSource();
            m_items.CollectionChanged -= this.OnItemsChanged;
            m_overflowButton.Click -= this.OnOverflowButtonClicked;
            foreach (ItemButton button in m_buttons)
            {
                button.Unbind();
            }

            base.OnDetachedFromWindow();
        }

        // ===========[ Events ]===================================
        /// <summary>Raised once for each change to the selection, after <see cref="SelectedItem"/> and <see cref="SelectedItems"/> have been updated.</summary>
        public event EventHandler<ToggleStripSelectionChange>? SelectionChanged;

        // ===========[ Properties ]===================================
        /// <summary>The items, one toggle button each. An ObservableCollection is followed as it changes.</summary>
        public IEnumerable? ItemsSource
        {
            get => m_itemsSource;
            set
            {
                if (ReferenceEquals(m_itemsSource, value))
                {
                    return;
                }

                this.StopObservingSource();
                m_itemsSource = value;
                this.RebuildFromSource();
                if (this.IsAttachedToWindow && (m_itemsSource is INotifyCollectionChanged observable))
                {
                    m_observedSource = observable;
                    m_observedSource.CollectionChanged += this.OnItemsSourceCollectionChanged;
                }
            }
        }

        /// <summary>The strip's items, with each one's selection. Read-only from outside; set ItemsSource to change them.</summary>
        public IReadOnlyList<ToggleStripItem> Items => m_items;

        /// <summary>
        /// The most recently selected item's data. Setting it selects the item with that data, the way a tap would, or once
        /// that item arrives when there is none yet; null clears the selection where the strip allows none.
        /// </summary>
        public object? SelectedItem
        {
            get => m_selectedItem;
            set
            {
                if (m_isApplyingSelection)
                {
                    return;
                }

                if (value == null)
                {
                    m_items.SelectOnly(null);
                    m_selectedItem = m_items.SelectedItem;
                    return;
                }

                // Kept for the items to select once they arrive, when none of them has it yet
                if (!m_items.SelectData(value))
                {
                    m_selectedItem = value;
                }
            }
        }

        /// <summary>
        /// The data of every selected item, in strip order. Setting it selects exactly the items it names, and an observable
        /// list changed in place selects what it then names, so a view that rebuilds the strip can hand it back what was
        /// selected. A list set before the items arrive is selected once they do. Each change after that hands out a new list.
        /// </summary>
        public IList SelectedItems
        {
            get => m_selectedItems;
            set
            {
                if (m_isApplyingSelection)
                {
                    return;
                }

                m_selectedItems = value ?? new List<object>();
                if (!m_items.FollowSelectionList(value))
                {
                    m_selectedItems = m_items.CaptureSelection();
                    m_items.FollowSelectionList(m_selectedItems);
                }
            }
        }

        /// <summary>Whether more than one item can be selected at once.</summary>
        public bool AllowMultiSelect
        {
            get => m_allowMultiSelect;
            set
            {
                if (m_allowMultiSelect != value)
                {
                    m_allowMultiSelect = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>Whether the last selected item can be deselected, leaving nothing selected.</summary>
        public bool AllowNoSelection
        {
            get => m_allowNoSelection;
            set
            {
                if (m_allowNoSelection != value)
                {
                    m_allowNoSelection = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>
        /// Adds a None choice, lit while nothing is selected, that deselects everything when picked. Ignored unless
        /// <see cref="AllowNoSelection"/> is true, and beside a [Flags] enum's own zero member, which is the None choice
        /// already. Neither choice is ever in <see cref="SelectedItems"/>.
        /// </summary>
        public bool AddNone
        {
            get => m_addNone;
            set
            {
                if (m_addNone != value)
                {
                    m_addNone = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>
        /// Adds an All choice, lit while every item is selected, that selects every item when picked. Ignored unless
        /// <see cref="AllowMultiSelect"/> is true, and beside a [Flags] enum's own member for every shown flag, which is the
        /// All choice already.
        /// </summary>
        public bool AddAll
        {
            get => m_addAll;
            set
            {
                if (m_addAll != value)
                {
                    m_addAll = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>The added None choice's text, shown as plain text.</summary>
        public string NoneLabel
        {
            get => m_noneLabel;
            set
            {
                if (m_noneLabel != value)
                {
                    m_noneLabel = value;
                    m_items.ResetNames();
                }
            }
        }

        /// <summary>The added All choice's text, shown as plain text.</summary>
        public string AllLabel
        {
            get => m_allLabel;
            set
            {
                if (m_allLabel != value)
                {
                    m_allLabel = value;
                    m_items.ResetNames();
                }
            }
        }

        /// <summary>Whether the added None choice goes before the items (First, the default) or after them. None always comes before All.</summary>
        public eToggleStripChoicePlacement NonePlacement
        {
            get => m_nonePlacement;
            set
            {
                if (m_nonePlacement != value)
                {
                    m_nonePlacement = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>Whether the added All choice goes before the items (First, the default) or after them. None always comes before All.</summary>
        public eToggleStripChoicePlacement AllPlacement
        {
            get => m_allPlacement;
            set
            {
                if (m_allPlacement != value)
                {
                    m_allPlacement = value;
                    m_items.RefreshChoices();
                }
            }
        }

        /// <summary>The property of each item to show as its name. Empty shows each item's ToString.</summary>
        public string? DisplayPropertyPath
        {
            get => m_displayPropertyPath;
            set
            {
                m_displayPropertyPath = value;
                m_items.ResetNames();
            }
        }

        /// <summary>Names each item from its data, winning over <see cref="DisplayPropertyPath"/>; needs no reflection, so it suits a trimmed build.</summary>
        public Func<object, string?>? ItemNameSelector
        {
            get => m_itemNameSelector;
            set
            {
                m_itemNameSelector = value;
                m_items.ResetNames();
            }
        }

        /// <summary>
        /// When true every button is as long along the strip as the longest one (as wide as the widest when horizontal,
        /// as tall as the tallest when vertical), so the strip reads as an even row or column.
        /// </summary>
        public bool EnsureUniformSize
        {
            get => m_ensureUniformSize;
            set
            {
                m_ensureUniformSize = value;
                this.RebuildButtons();
            }
        }

        /// <summary>
        /// What the strip does when its buttons do not fit its length (its width, or its height when vertical): clip them
        /// (the default), scroll them, move the ones that do not fit into a popup behind a trailing button, keeping
        /// selected items in the strip where it can, or wrap them onto the next row (column, when vertical), every row
        /// filled to the strip's length. A strip sized to its content never overflows, and in Wrap mode it wraps at the
        /// length its parent offers it, keeping one row where it is offered no limit.
        /// </summary>
        /// <remarks>
        /// Scrolling, the strip shows a small dot just past each end it can still scroll toward, by AJut.UX's
        /// <see cref="ToggleStripScrollIndicators"/>, since it has no scroll bar. The dots draw in the parent's overlay,
        /// about 10dp past the strip's ends, so a parent that ends right at the strip clips them.
        /// </remarks>
        public eToggleStripOverflow OverflowBehavior
        {
            get => m_overflowBehavior;
            set
            {
                // A Wrap strip holds its buttons in the wrap host and every other mode in the row, so moving between the
                // two makes the buttons again in the other
                bool isMovingHost = (m_overflowBehavior == eToggleStripOverflow.Wrap) != (value == eToggleStripOverflow.Wrap);
                m_overflowBehavior = value;
                if (isMovingHost)
                {
                    this.RebuildButtons();
                }

                this.RequestLayout();
                this.UpdateScrollIndicators();
            }
        }

        /// <summary>
        /// Lays the buttons out left to right (Horizontal, the default) or top to bottom (Vertical). A vertical strip
        /// stretches each button across its width, scrolls up and down, and puts the overflow button along its bottom
        /// edge; uniform sizing and overflow work along its height.
        /// </summary>
        public Orientation Orientation
        {
            get => m_orientation;
            set
            {
                if (m_orientation != value)
                {
                    m_orientation = value;
                    this.ApplyOrientation();
                }
            }
        }

        /// <summary>
        /// Whether the strip takes taps. Disabled, it looks like a disabled ComboBox: the flat disabled fill and its border.
        /// Its item buttons and its overflow button are disabled with it, and their text dims while their fills stay, so the
        /// selection still shows. android:enabled sets it from a layout.
        /// </summary>
        public override bool Enabled
        {
            get => base.Enabled;
            set
            {
                base.Enabled = value;

                // A ViewGroup's Enabled does not reach its children, so the buttons are set here, and RebuildButtons
                // makes new ones to match. The overflow button and the row are made in Initialize, so they are not there
                // yet when the base constructor runs, and Initialize paints the surface itself.
                foreach (ItemButton button in m_buttons)
                {
                    button.Enabled = value;
                }

                if (m_overflowButton != null)
                {
                    m_overflowButton.Enabled = value;
                }

                if ((m_row != null) && (m_overflowButton != null) && (m_wrapHost != null))
                {
                    this.PaintSurface();
                }
            }
        }

        /// <summary>
        /// How round the strip's outer corners are, in pixels: the end items round with it and the ones between stay
        /// square. Defaults to 4dp; the ajutCornerRadius attribute sets it from a layout.
        /// </summary>
        public float CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.PaintSurface();
                foreach (ItemButton button in m_buttons)
                {
                    button.Repaint();
                }
            }
        }

        /// <summary>The thickness of the line between items, in pixels. Defaults to 1dp; the ajutSeparatorThickness attribute sets it from a layout.</summary>
        public int SeparatorThickness
        {
            get => m_separatorThickness;
            set
            {
                m_separatorThickness = value;
                this.PaintSurface();

                // The wrap host leaves room for each separator, so its rows are measured again
                m_wrapHost.RequestLayout();
            }
        }

        /// <summary>
        /// The padding inside each item, in pixels, as a Rect's left, top, right and bottom (the way Drawable.GetPadding
        /// hands one back); the overflow button takes the same along the strip. Reading it gives a copy, so set a whole
        /// Rect to change it. Defaults to 12dp across and 8dp up and down; the ajutItemPadding, ajutItemPaddingHorizontal
        /// and ajutItemPaddingVertical attributes set it from a layout.
        /// </summary>
        public Rect ItemPadding
        {
            get => new Rect(m_itemPadding);
            set
            {
                m_itemPadding.Set(value);
                foreach (ItemButton button in m_buttons)
                {
                    button.SetPadding(m_itemPadding.Left, m_itemPadding.Top, m_itemPadding.Right, m_itemPadding.Bottom);
                }

                this.PlaceOverflowButton();
                this.ApplyUniformSize();
                this.Post(this.ApplyOverflowLayout);
            }
        }

        private bool IsVertical => m_orientation == Orientation.Vertical;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Shows <paramref name="items"/>, the same as setting <see cref="ItemsSource"/>, and keeps the public properties of
        /// <typeparamref name="T"/> in an app that trims, so <see cref="DisplayPropertyPath"/> still finds the property it
        /// names. ItemsSource takes an IEnumerable, so the trimmer can't tell which type the path is read from, and under full
        /// trimming it removes a property nothing else reads: the items are then named from their data, even with
        /// [DynamicallyAccessedMembers] on the type. An item of a type derived from T isn't covered by T; name those with
        /// <see cref="ItemNameSelector"/>, or keep the property with
        /// [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(...))] on the method that calls this.
        /// </summary>
        public void SetItemsSource<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> (IEnumerable<T> items)
        {
            this.ItemsSource = items;
        }

        // A strip splits its items against its length only when its parent sets that length exactly (a fixed size,
        // match_parent in a parent with room, or a layout weight). A wrap_content strip is as long as the items it shows,
        // so splitting against that length hid an item, which shortened the strip, which split again on the next size
        // change, until one item was left (AJut.UX's ToggleStripOverflowCalculator.IsLengthSetByLayout, the same rule
        // WinUI3 uses). Such a strip shows every item.
        protected override void OnMeasure (int widthMeasureSpec, int heightMeasureSpec)
        {
            int lengthSpec = this.IsVertical ? heightMeasureSpec : widthMeasureSpec;
            m_isLengthSetByParent = MeasureSpec.GetMode(lengthSpec) == MeasureSpecMode.Exactly;
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        }

        protected override void OnSizeChanged (int w, int h, int oldw, int oldh)
        {
            base.OnSizeChanged(w, h, oldw, oldh);
            this.Post(this.ApplyOverflowLayout);
        }

        // A move or a new content length moves or changes the dots
        protected override void OnLayout (bool changed, int left, int top, int right, int bottom)
        {
            base.OnLayout(changed, left, top, right, bottom);

            // A padding set during layout asks for a second pass, which Android warns about, so a changed one is set just
            // after, as the overflow layout is
            if (!this.HasScrollDotRoom())
            {
                this.Post(this.ApplyScrollDotRoom);
            }

            this.UpdateScrollIndicators();
        }

        protected override void OnVisibilityChanged (View changedView, ViewStates visibility)
        {
            base.OnVisibilityChanged(changedView, visibility);
            this.UpdateScrollIndicators();
        }

        // ===========[ IToggleStripHost Implementations ]===================================
        void IToggleStripHost.OnSelectionChanged (ToggleStripSelectionChange change)
        {
            m_isApplyingSelection = true;
            try
            {
                m_selectedItem = change.SelectedItem;
                m_selectedItems = change.CurrentSelection;

                // The new list is what SelectedItems hands out now, so a list set from outside before it is no longer followed
                m_items.FollowSelectionList(m_selectedItems);
            }
            finally
            {
                m_isApplyingSelection = false;
            }

            this.SelectionChanged?.Invoke(this, change);
            if ((change.Selected != null) && (m_overflowBehavior != eToggleStripOverflow.Clip))
            {
                this.Post(this.ApplyOverflowLayout);
            }
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            m_density = context.Resources?.DisplayMetrics?.Density ?? 1f;

            // 1. MobileLook's sizes, until the properties or the layout attributes below change them
            m_cornerRadius = MobileLook.ToggleStrip.CornerRadius * m_density;
            m_separatorThickness = (int)Math.Max(1f, MobileLook.ToggleStrip.SeparatorThickness * m_density);
            int horizontalPadding = (int)(MobileLook.ToggleStrip.ItemPaddingHorizontal * m_density);
            int verticalPadding = (int)(MobileLook.ToggleStrip.ItemPaddingVertical * m_density);
            m_itemPadding.Set(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding);

            // 2. The buttons clip to the surface's rounded corners (PaintSurface makes the surface); and the Scroll mode end dots
            this.ClipToOutline = true;
            m_backDot.SetShape(ShapeType.Oval);
            m_forwardDot.SetShape(ShapeType.Oval);

            // 3. A scroller (enabled only in Scroll mode) around the row of buttons, and the overflow button on top
            m_row = new LinearLayout(context) { Orientation = m_orientation };
            m_row.ShowDividers = ShowDividers.Middle;
            this.BuildScrollHost();

            m_overflowButton = new TextView(context) { Text = "...", Gravity = GravityFlags.Center, Visibility = ViewStates.Gone };
            this.AddView(m_overflowButton);
            this.PlaceOverflowButton();

            // Wrap mode's host, which holds the buttons in rows in place of the scroller. It fills the strip, so a strip
            // sized by its content is measured again at its rows' length, and every row fills to it.
            m_wrapHost = new WrapHost(this) { Visibility = ViewStates.Gone };
            this.AddView(m_wrapHost, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            this.PaintSurface();

            // 4. Layout attributes
            string[]? layoutItems = null;
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutToggleStrip);
                m_allowMultiSelect = values.GetBoolean(Resource.Styleable.AJutToggleStrip_ajutAllowMultiSelect, false);
                m_allowNoSelection = values.GetBoolean(Resource.Styleable.AJutToggleStrip_ajutAllowNoSelection, false);
                m_ensureUniformSize = values.GetBoolean(Resource.Styleable.AJutToggleStrip_ajutEnsureUniformSize, false);
                m_overflowBehavior = (eToggleStripOverflow)values.GetInt(Resource.Styleable.AJutToggleStrip_ajutOverflowBehavior, (int)eToggleStripOverflow.Clip);
                m_addNone = values.GetBoolean(Resource.Styleable.AJutToggleStrip_ajutAddNone, false);
                m_addAll = values.GetBoolean(Resource.Styleable.AJutToggleStrip_ajutAddAll, false);
                m_noneLabel = values.GetString(Resource.Styleable.AJutToggleStrip_ajutNoneLabel) ?? IToggleStripHost.kDefaultNoneLabel;
                m_allLabel = values.GetString(Resource.Styleable.AJutToggleStrip_ajutAllLabel) ?? IToggleStripHost.kDefaultAllLabel;
                m_nonePlacement = (eToggleStripChoicePlacement)values.GetInt(Resource.Styleable.AJutToggleStrip_ajutNonePlacement, (int)eToggleStripChoicePlacement.First);
                m_allPlacement = (eToggleStripChoicePlacement)values.GetInt(Resource.Styleable.AJutToggleStrip_ajutAllPlacement, (int)eToggleStripChoicePlacement.First);
                this.Orientation = (Orientation)values.GetInt(Resource.Styleable.AJutToggleStrip_ajutOrientation, (int)Orientation.Horizontal);

                // Android reads android:enabled in TextView and the widgets built on it, and a ViewGroup ignores it, so the
                // strip reads it itself, the way a widget would
                this.Enabled = values.GetBoolean(Resource.Styleable.AJutToggleStrip_android_enabled, true);
                this.CornerRadius = values.GetDimension(Resource.Styleable.AJutToggleStrip_ajutCornerRadius, m_cornerRadius);
                this.SeparatorThickness = values.GetDimensionPixelSize(Resource.Styleable.AJutToggleStrip_ajutSeparatorThickness, m_separatorThickness);
                this.ItemPadding = ReadItemPadding(
                    values,
                    Resource.Styleable.AJutToggleStrip_ajutItemPadding,
                    Resource.Styleable.AJutToggleStrip_ajutItemPaddingHorizontal,
                    Resource.Styleable.AJutToggleStrip_ajutItemPaddingVertical,
                    m_itemPadding
                );
                if (values.HasValue(Resource.Styleable.AJutToggleStrip_ajutItems))
                {
                    layoutItems = values.GetTextArray(Resource.Styleable.AJutToggleStrip_ajutItems) is { } texts
                        ? Array.ConvertAll(texts, text => text?.ToString() ?? string.Empty)
                        : null;
                }

                values.Recycle();
            }

            if (layoutItems != null)
            {
                this.ItemsSource = layoutItems;
            }
        }

        private void PaintSurface ()
        {
            Context context = this.Context!;

            // The surface is made anew each time, since themed it is a gradient and unthemed a solid color: rounded,
            // and bordered with the outline. Disabled, both are a disabled ComboBox's, and so is the divider.
            ThemedGradient background = this.Enabled ? kStripBackground : kStripDisabledBackground;
            ThemedColor border = this.Enabled ? kStripBorder : kStripDisabledBorder;
            GradientDrawable surface = ThemeColors.ToDrawable(ThemeColors.Resolve(context, background));
            surface.SetCornerRadius(m_cornerRadius);
            surface.SetStroke((int)Math.Max(1f, MobileLook.ToggleStrip.BorderThickness * m_density), ThemeColors.Resolve(context, border).ToAndroidColor());
            this.Background = surface;

            // The divider is a line across the strip: as thick as the border along the strip, and stretched by the row
            // across it.
            var divider = new GradientDrawable();
            divider.SetColor(ThemeColors.Resolve(context, border).ToAndroidColor());
            if (this.IsVertical)
            {
                divider.SetSize(1, m_separatorThickness);
            }
            else
            {
                divider.SetSize(m_separatorThickness, 1);
            }

            m_row.SetDividerDrawable(divider);
            m_wrapHost.SetSeparatorColor(ThemeColors.Resolve(context, border).ToAndroidColor());
            this.PaintOverflowButton(context, ThemeColors.Resolve(context, border).ToAndroidColor());

            // The shared dot opacity applies over the indicator color's own
            ColorArgb indicator = ThemeColors.Resolve(context, kScrollIndicator);
            var dotColor = new ColorArgb(
                (byte)Math.Round(indicator.A * ToggleStripScrollIndicators.kDotOpacity),
                indicator.R, indicator.G, indicator.B
            );
            m_backDot.SetColor(dotColor.ToAndroidColor());
            m_forwardDot.SetColor(dotColor.ToAndroidColor());
        }

        // The overflow button takes MobileLook's overflow look, painted again with the strip whenever its orientation or
        // Enabled changes, so only the press and the pointer are left to its own state. The row's dividers only run
        // between items, so the button draws the line that sets it off from the last one, along its leading edge.
        private void PaintOverflowButton (Context context, Android.Graphics.Color borderColor)
        {
            bool isEnabled = this.Enabled;
            bool isVertical = this.IsVertical;
            var fills = new StateListDrawable();
            fills.AddState(kPressedState, MakeOverflowFill(context, MobileLook.ToggleStrip.OverflowFill(isEnabled, isVertical, true, false)));
            fills.AddState(kHoveredState, MakeOverflowFill(context, MobileLook.ToggleStrip.OverflowFill(isEnabled, isVertical, false, true)));
            fills.AddState(kAnyState, MakeOverflowFill(context, MobileLook.ToggleStrip.OverflowFill(isEnabled, isVertical, false, false)));

            var separator = new GradientDrawable();
            separator.SetColor(borderColor);
            const int kSeparatorLayer = 1;
            var layers = new LayerDrawable(new Drawable[] { fills, separator });
            if (isVertical)
            {
                layers.SetLayerHeight(kSeparatorLayer, m_separatorThickness);
                layers.SetLayerGravity(kSeparatorLayer, GravityFlags.Top | GravityFlags.FillHorizontal);
            }
            else
            {
                layers.SetLayerWidth(kSeparatorLayer, m_separatorThickness);
                layers.SetLayerGravity(kSeparatorLayer, GravityFlags.Start | GravityFlags.FillVertical);
            }

            m_overflowButton.Background = layers;
            FocusVisual.Apply(m_overflowButton);
            m_overflowButton.SetTextColor(new ColorStateList(
                new[] { kPressedState, kHoveredState, kAnyState },
                new[]
                {
                    ResolveOverflowColor(context, MobileLook.ToggleStrip.OverflowTextFor(isEnabled, true, false)).ToArgb(),
                    ResolveOverflowColor(context, MobileLook.ToggleStrip.OverflowTextFor(isEnabled, false, true)).ToArgb(),
                    ResolveOverflowColor(context, MobileLook.ToggleStrip.OverflowTextFor(isEnabled, false, false)).ToArgb(),
                }
            ));
        }

        private static ColorDrawable MakeOverflowFill (Context context, string? key)
        {
            return new ColorDrawable(key == null ? Android.Graphics.Color.Transparent : ResolveOverflowColor(context, key));
        }

        private static Android.Graphics.Color ResolveOverflowColor (Context context, string key) => ThemeColors.Resolve(context, kOverflowColors[key]).ToAndroidColor();

        // A new orientation turns the row, swaps in the scroller for that axis, moves the overflow button and resizes the
        // divider, then makes the buttons again so none keeps a size or layout from the old axis.
        private void ApplyOrientation ()
        {
            m_row.Orientation = m_orientation;
            this.BuildScrollHost();
            this.PlaceOverflowButton();
            this.PaintSurface();
            this.RebuildButtons();
        }

        // Android scrolls sideways and up and down with two different views (HorizontalScrollView and ScrollView), so the
        // host around the row is the one for the strip's axis, made again when the orientation changes. The row runs the
        // host's length and fills it across, so a vertical strip's buttons can stretch to its width.
        private void BuildScrollHost ()
        {
            if (m_scroll != null)
            {
                m_scroll.RemoveView(m_row);
                this.RemoveView(m_scroll);
            }

            if (this.IsVertical)
            {
                m_scroll = new VerticalScrollToggleHost(this) { VerticalScrollBarEnabled = false, FillViewport = false };
                m_scroll.AddView(m_row, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
                this.AddView(m_scroll, 0, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            }
            else
            {
                m_scroll = new ScrollToggleHost(this) { HorizontalScrollBarEnabled = false, FillViewport = false };
                m_scroll.AddView(m_row, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.MatchParent));
                this.AddView(m_scroll, 0, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            }
        }

        // The overflow button sits on the strip's trailing edge: the right end, full height, when horizontal, and along the
        // bottom, full width, when vertical. It is padded along the strip the way the items are. Its popup menu opens
        // below it either way.
        private void PlaceOverflowButton ()
        {
            if (this.IsVertical)
            {
                m_overflowButton.SetPadding(0, m_itemPadding.Top, 0, m_itemPadding.Bottom);
                m_overflowButton.LayoutParameters = new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Bottom);
            }
            else
            {
                m_overflowButton.SetPadding(m_itemPadding.Left, 0, m_itemPadding.Right, 0);
                m_overflowButton.LayoutParameters = new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.MatchParent, GravityFlags.End);
            }
        }

        /// <summary>
        /// The item padding a layout gives, over <paramref name="fallback"/>: ajutItemPadding sets all four sides, then
        /// ajutItemPaddingHorizontal and ajutItemPaddingVertical one pair each, the way android:padding and
        /// paddingHorizontal do. The indices are the styleable's being read, so EnumToggleStrip reads the same three.
        /// </summary>
        internal static Rect ReadItemPadding (TypedArray values, int allIndex, int horizontalIndex, int verticalIndex, Rect fallback)
        {
            var padding = new Rect(fallback);
            if (values.HasValue(allIndex))
            {
                int all = values.GetDimensionPixelSize(allIndex, 0);
                padding.Set(all, all, all, all);
            }

            if (values.HasValue(horizontalIndex))
            {
                int horizontal = values.GetDimensionPixelSize(horizontalIndex, 0);
                padding.Left = horizontal;
                padding.Right = horizontal;
            }

            if (values.HasValue(verticalIndex))
            {
                int vertical = values.GetDimensionPixelSize(verticalIndex, 0);
                padding.Top = vertical;
                padding.Bottom = vertical;
            }

            return padding;
        }

        // Hearing nothing back means the selection is what it was, so it is left alone here
        private void RebuildFromSource () => m_items.ResetFromSource(m_itemsSource, m_selectedItem);

        private void StopObservingSource ()
        {
            if (m_observedSource != null)
            {
                m_observedSource.CollectionChanged -= this.OnItemsSourceCollectionChanged;
                m_observedSource = null;
            }
        }

        // One button per item, rebuilt whenever the items change. Each button listens to its item, so the old ones are
        // unhooked first.
        private void RebuildButtons ()
        {
            foreach (ItemButton button in m_buttons)
            {
                button.Unbind();
            }

            m_buttons.Clear();
            m_row.RemoveAllViews();
            m_wrapHost.RemoveAllViews();
            bool isVertical = this.IsVertical;
            bool isWrapped = m_overflowBehavior == eToggleStripOverflow.Wrap;
            foreach (ToggleStripItem item in m_items)
            {
                var button = new ItemButton(this, item) { Enabled = this.Enabled };
                m_buttons.Add(button);
                if (isWrapped)
                {
                    // The wrap host sizes and places its buttons itself
                    m_wrapHost.AddView(button);
                }
                else
                {
                    m_row.AddView(button, isVertical
                        ? new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                        : new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.MatchParent)
                    );
                }
            }

            m_scroll.Visibility = isWrapped ? ViewStates.Gone : ViewStates.Visible;
            m_wrapHost.Visibility = isWrapped ? ViewStates.Visible : ViewStates.Gone;
            this.ApplyUniformSize();
            this.Post(this.ApplyOverflowLayout);
        }

        // Uniform sizing works along the strip: every button as wide as the widest when horizontal, as tall as the tallest
        // when vertical. Each starts from its own natural size (no minimum width, the standard minimum height).
        private void ApplyUniformSize ()
        {
            bool isVertical = this.IsVertical;
            int baseMinHeight = (int)(MobileLook.ToggleStrip.ItemMinHeight * m_density);
            int longest = 0;
            foreach (ItemButton button in m_buttons)
            {
                button.SetMinWidth(0);
                button.SetMinHeight(baseMinHeight);
                button.Measure(MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified), MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
                longest = Math.Max(longest, isVertical ? button.MeasuredHeight : button.MeasuredWidth);
            }

            if (m_ensureUniformSize)
            {
                foreach (ItemButton button in m_buttons)
                {
                    if (isVertical)
                    {
                        button.SetMinHeight(longest);
                    }
                    else
                    {
                        button.SetMinWidth(longest);
                    }
                }
            }
        }

        // Clip and Scroll show every button (the scroller only scrolls in Scroll mode); OverflowPopup moves the buttons
        // that do not fit behind the trailing "..." button, through AJut.UX's shared overflow calculator.
        private void ApplyOverflowLayout ()
        {
            if (m_isLayingOutOverflow || (m_row == null))
            {
                return;
            }

            m_isLayingOutOverflow = true;
            try
            {
                ((IScrollToggleHost)m_scroll).IsScrollingEnabled = m_overflowBehavior == eToggleStripOverflow.Scroll;
                foreach (ItemButton button in m_buttons)
                {
                    button.Visibility = ViewStates.Visible;
                }

                // Lengths run along the strip: widths when horizontal, heights when vertical.
                bool isVertical = this.IsVertical;
                int stripLength = isVertical ? this.Height : this.Width;
                m_overflowButton.Visibility = ViewStates.Gone;
                if ((m_overflowBehavior != eToggleStripOverflow.OverflowPopup)
                    || (stripLength <= 0)
                    || (m_buttons.Count == 0)
                    || !m_isLengthSetByParent)
                {
                    this.ApplyCorners();
                    return;
                }

                // The item just picked (SelectedItem) claims the strip first, so a pick from the menu comes in
                var lengths = new double[m_buttons.Count];
                var selected = new bool[m_buttons.Count];
                int pickedIndex = -1;
                for (int index = 0; index < m_buttons.Count; ++index)
                {
                    m_buttons[index].Measure(MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified), MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
                    lengths[index] = isVertical ? m_buttons[index].MeasuredHeight : m_buttons[index].MeasuredWidth;
                    selected[index] = m_items[index].IsSelected;
                    if (selected[index] && Equals(m_items[index].Data, m_selectedItem))
                    {
                        pickedIndex = index;
                    }
                }

                m_overflowButton.Measure(MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified), MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
                double available = isVertical
                    ? stripLength - this.PaddingTop - this.PaddingBottom
                    : stripLength - this.PaddingLeft - this.PaddingRight;
                double reserved = isVertical ? m_overflowButton.MeasuredHeight : m_overflowButton.MeasuredWidth;
                ToggleStripOverflowResult result = ToggleStripOverflowCalculator.Compute(lengths, selected, available, reserved, pickedIndex);
                foreach (int index in result.OverflowIndices)
                {
                    m_buttons[index].Visibility = ViewStates.Gone;
                }

                m_overflowButton.Visibility = result.HasOverflow ? ViewStates.Visible : ViewStates.Gone;
                this.ApplyCorners();
            }
            finally
            {
                m_isLayingOutOverflow = false;
            }
        }

        // Shows a dot past each end a Scroll strip can still scroll toward, by AJut.UX's shared rule, centered across the
        // strip just outside that end, in the parent's space (the overlay is the parent's). A parent clips its overlay to
        // its own bounds, so where it has no room past an end (a match_parent strip), the dot goes just inside the end
        // instead. Any other strip shows none.
        private void UpdateScrollIndicators ()
        {
            if ((m_dotOverlay == null) || (m_scroll == null) || (m_row == null) || !(this.Parent is View host))
            {
                return;
            }

            ToggleStripScrollIndicators indicators = default;
            bool isVertical = this.IsVertical;
            if ((m_overflowBehavior == eToggleStripOverflow.Scroll) && (this.Visibility == ViewStates.Visible))
            {
                // The items scroll inside the scroller's padding (ApplyScrollDotRoom), so that is the length that shows them
                indicators = isVertical
                    ? ToggleStripScrollIndicators.For(m_scroll.ScrollY, m_row.Height, m_scroll.Height - m_scroll.PaddingTop - m_scroll.PaddingBottom)
                    : ToggleStripScrollIndicators.For(m_scroll.ScrollX, m_row.Width, m_scroll.Width - m_scroll.PaddingLeft - m_scroll.PaddingRight);
            }

            int radius = (int)Math.Round(ToggleStripScrollIndicators.kDotDiameter * m_density / 2.0);
            int centerX = this.Left + (this.Width / 2);
            int centerY = this.Top + (this.Height / 2);
            int hostLength = isVertical ? host.Height : host.Width;
            int backAt = (int)Math.Round(ToggleStripScrollIndicators.DotCenterFor(isVertical ? this.Top : this.Left, false, hostLength, m_density));
            int forwardAt = (int)Math.Round(ToggleStripScrollIndicators.DotCenterFor(isVertical ? this.Bottom : this.Right, true, hostLength, m_density));
            DotPlacement back = indicators.ShowBack
                ? new DotPlacement(isVertical ? centerX : backAt, isVertical ? backAt : centerY, radius)
                : default;
            DotPlacement forward = indicators.ShowForward
                ? new DotPlacement(isVertical ? centerX : forwardAt, isVertical ? forwardAt : centerY, radius)
                : default;
            _PlaceDot(m_backDot, ref m_backDotPlacement, back);
            _PlaceDot(m_forwardDot, ref m_forwardDotPlacement, forward);
        }

        // Where the host has no room past an end, that end's dot goes just inside it (DotCenterFor), which would sit over
        // the items. So the scroller is padded in at that end by the dot's room, and the items scroll clear of the dot; the
        // scroller clips to its padding. The padding goes by the host's room, not by whether the dot shows, so the items
        // don't shift as dots come and go. A changed padding lays the strip out again, which finds the same padding, so it
        // settles there.
        private void ApplyScrollDotRoom ()
        {
            if ((m_scroll != null) && (this.WantedScrollDotRoom() is Rect wanted) && !this.HasScrollDotRoom(wanted))
            {
                m_scroll.SetPadding(wanted.Left, wanted.Top, wanted.Right, wanted.Bottom);
            }
        }

        private bool HasScrollDotRoom () => (this.WantedScrollDotRoom() is not Rect wanted) || this.HasScrollDotRoom(wanted);

        private bool HasScrollDotRoom (Rect wanted)
        {
            return (m_scroll == null)
                || ((m_scroll.PaddingLeft == wanted.Left) && (m_scroll.PaddingTop == wanted.Top) && (m_scroll.PaddingRight == wanted.Right) && (m_scroll.PaddingBottom == wanted.Bottom));
        }

        // The scroller's padding the host's room asks for, or null with no scroller or no host yet
        private Rect? WantedScrollDotRoom ()
        {
            if ((m_scroll == null) || !(this.Parent is View host))
            {
                return null;
            }

            bool isVertical = this.IsVertical;
            int backRoom = 0;
            int forwardRoom = 0;
            if (m_overflowBehavior == eToggleStripOverflow.Scroll)
            {
                int start = isVertical ? this.Top : this.Left;
                int end = isVertical ? this.Bottom : this.Right;
                int hostLength = isVertical ? host.Height : host.Width;
                int room = (int)Math.Round(MobileLook.ToggleStrip.ScrollIndicatorInsideRoom * m_density);
                backRoom = (ToggleStripScrollIndicators.DotCenterFor(start, false, hostLength, m_density) > start) ? room : 0;
                forwardRoom = (ToggleStripScrollIndicators.DotCenterFor(end, true, hostLength, m_density) < end) ? room : 0;
            }

            return isVertical
                ? new Rect(0, backRoom, 0, forwardRoom)
                : new Rect(backRoom, 0, forwardRoom, 0);
        }

        // This runs on every scroll step, so a dot is only moved when its placement changes. A hidden dot (the default
        // placement) gets empty bounds, which draws nothing. A drawable only invalidates its old bounds when they change,
        // so the new ones are invalidated here too.
        private static void _PlaceDot (GradientDrawable dot, ref DotPlacement current, DotPlacement wanted)
        {
            if (current == wanted)
            {
                return;
            }

            current = wanted;
            dot.SetBounds(
                wanted.CenterX - wanted.Radius, wanted.CenterY - wanted.Radius,
                wanted.CenterX + wanted.Radius, wanted.CenterY + wanted.Radius
            );
            dot.InvalidateSelf();
        }

        // The visible buttons round their outer corners to match the strip, by AJut.UX's shared ToggleStripItemEdges: the
        // first rounds the strip's leading corners, the last its trailing ones unless the overflow button follows it. The
        // separators are the row's dividers, so only the corners are taken from it here. A Wrap strip's buttons take
        // their edges from their place in their row, which the wrap host gives them as it measures.
        private void ApplyCorners ()
        {
            if (m_overflowBehavior == eToggleStripOverflow.Wrap)
            {
                return;
            }

            int visibleCount = 0;
            foreach (ItemButton button in m_buttons)
            {
                if (button.Visibility == ViewStates.Visible)
                {
                    ++visibleCount;
                }
            }

            bool isVertical = this.IsVertical;
            bool overflowShown = m_overflowButton.Visibility == ViewStates.Visible;
            int visibleIndex = 0;
            foreach (ItemButton button in m_buttons)
            {
                if (button.Visibility == ViewStates.Visible)
                {
                    button.SetEdges(ToggleStripItemEdges.For(visibleIndex++, visibleCount, isVertical, overflowShown));
                }
                else
                {
                    button.SetEdges(default);
                }
            }
        }

        private void OnItemsChanged (object? sender, NotifyCollectionChangedEventArgs e) => this.RebuildButtons();

        private void OnItemsSourceCollectionChanged (object? sender, NotifyCollectionChangedEventArgs e) => m_items.ApplySourceChange(e);

        private void OnOverflowButtonClicked (object? sender, EventArgs e)
        {
            var menu = new PopupMenu(this.Context!, m_overflowButton);
            for (int index = 0; index < m_buttons.Count; ++index)
            {
                if (m_buttons[index].Visibility != ViewStates.Visible)
                {
                    IMenuItem entry = menu.Menu!.Add(0, index, index, m_items[index].Name ?? string.Empty)!;
                    entry.SetCheckable(true);
                    entry.SetChecked(m_items[index].IsSelected);
                }
            }

            menu.MenuItemClick += this.OnOverflowMenuItemClicked;
            menu.DismissEvent += this.OnOverflowMenuDismissed;
            menu.Show();
        }

        private void OnOverflowMenuItemClicked (object? sender, PopupMenu.MenuItemClickEventArgs e)
        {
            int index = e.Item!.ItemId;
            if ((index >= 0) && (index < m_items.Count))
            {
                m_items[index].IsSelected = !m_items[index].IsSelected;
            }
        }

        private void OnOverflowMenuDismissed (object? sender, PopupMenu.DismissEventArgs e)
        {
            if (sender is PopupMenu menu)
            {
                menu.MenuItemClick -= this.OnOverflowMenuItemClicked;
                menu.DismissEvent -= this.OnOverflowMenuDismissed;
            }
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>One item's toggle: shows the item's name, flips its selection on a tap, and paints its state.</summary>
        private sealed class ItemButton : TextView
        {
            private readonly ToggleStrip m_owner;
            private readonly ToggleStripItem m_item;
            private ToggleStripItemEdges m_edges;

            public ItemButton (ToggleStrip owner, ToggleStripItem item) : base(owner.Context)
            {
                m_owner = owner;
                m_item = item;
                Rect padding = owner.m_itemPadding;
                this.Gravity = GravityFlags.Center;
                this.SetMinHeight((int)(MobileLook.ToggleStrip.ItemMinHeight * owner.m_density));
                this.SetPadding(padding.Left, padding.Top, padding.Right, padding.Bottom);
                this.Clickable = true;
                this.Focusable = true;
                this.Text = item.Name;
                m_item.PropertyChanged += this.OnItemPropertyChanged;
                this.Click += this.OnClicked;
                this.PaintState();
                FocusVisual.Apply(this);
            }

            // Safe to call more than once: a detach unbinds, and the next rebuild unbinds again before replacing it.
            public void Unbind ()
            {
                m_item.PropertyChanged -= this.OnItemPropertyChanged;
                this.Click -= this.OnClicked;
            }

            public void SetEdges (ToggleStripItemEdges edges)
            {
                if (m_edges != edges)
                {
                    m_edges = edges;
                    this.PaintState();
                }
            }

            /// <summary>Paints the item again, and its focus look, for a change to the strip's look (its corner radius, or the theme).</summary>
            public void Repaint ()
            {
                this.PaintState();
                FocusVisual.Apply(this);
            }

            protected override void DrawableStateChanged ()
            {
                base.DrawableStateChanged();
                if (m_item != null)
                {
                    this.PaintState();
                }
            }

            private void PaintState ()
            {
                Context context = m_owner.Context!;
                float radius = m_owner.m_cornerRadius;
                // GradientDrawable takes an x and y radius per corner, clockwise from the top left
                float topLeft = m_edges.RoundTopLeft ? radius : 0f;
                float topRight = m_edges.RoundTopRight ? radius : 0f;
                float bottomRight = m_edges.RoundBottomRight ? radius : 0f;
                float bottomLeft = m_edges.RoundBottomLeft ? radius : 0f;
                float[] radii = new[] { topLeft, topLeft, topRight, topRight, bottomRight, bottomRight, bottomLeft, bottomLeft };

                // Which fill and text the item's state takes is MobileLook's call, shared with UIKit
                string? fillKey = MobileLook.ToggleStrip.ItemFill(this.Enabled, m_item.IsSelected, this.Pressed, this.Hovered);
                IReadOnlyList<AJutGradientStop> stops = (fillKey != null)
                    ? ThemeColors.Resolve(context, kItemFills[fillKey])
                    : new[] { new AJutGradientStop(0.0, new ColorArgb(0, 0, 0, 0)) };

                this.Background = ThemeColors.ToDrawable(stops, radii);
                string textKey = MobileLook.ToggleStrip.ItemTextFor(this.Enabled, this.Pressed, this.Hovered);
                this.SetTextColor(ThemeColors.Resolve(context, kItemTexts[textKey]).ToAndroidColor());
            }

            private void OnItemPropertyChanged (object? sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(ToggleStripItem.Name))
                {
                    this.Text = m_item.Name;
                }
                else if (e.PropertyName == nameof(ToggleStripItem.IsSelected))
                {
                    this.PaintState();
                }
            }

            // A tap flips the item, the way a toggle button does; the model refuses a deselect it does not allow.
            private void OnClicked (object? sender, EventArgs e) => m_item.IsSelected = !m_item.IsSelected;
        }

        /// <summary>
        /// Holds the buttons in Wrap mode, in place of the scroller and its row, and lays them out in rows by AJut.UX's
        /// <see cref="ToggleStripWrapLayout"/>: split against the length it is measured with, every row filled to that
        /// length, and a separator drawn in the room the layout leaves before each button that follows another in its row,
        /// and under every row but the last.
        /// </summary>
        /// <remarks>
        /// Android's measure pass offers a length, so the rows split against it: an exact length (match_parent, a fixed
        /// size, a weight) or a limit (wrap_content under a parent) wraps there, and no limit keeps one row. Offered a
        /// limit, it is as long as its longest row. The host fills the strip (match_parent both ways), so a strip sized by
        /// its content is measured again at exactly its rows' length (FrameLayout's second pass for its match_parent
        /// children), which splits into the same rows and fills every one to it.
        /// </remarks>
        private sealed class WrapHost : ViewGroup
        {
            private readonly ToggleStrip m_owner;
            private readonly Paint m_separatorPaint = new Paint();

            // Reused for every slot's bounds, since DispatchDraw runs every frame
            private readonly Rect m_bounds = new Rect();
            private ToggleStripWrapLayout? m_layout;
            private bool m_isVertical;

            public WrapHost (ToggleStrip owner) : base(owner.Context)
            {
                m_owner = owner;
            }

            public void SetSeparatorColor (Android.Graphics.Color color)
            {
                m_separatorPaint.Color = color;
                this.Invalidate();
            }

            protected override void OnMeasure (int widthMeasureSpec, int heightMeasureSpec)
            {
                // 1. Each button at its natural size; ApplyUniformSize already set the least length uniform sizing needs.
                //    Each length counts a leading separator, which the layout takes back off the first in a row, so a
                //    separator can't move a button between rows.
                m_isVertical = m_owner.IsVertical;
                int separator = m_owner.m_separatorThickness;
                int count = this.ChildCount;
                var lengths = new double[count];
                var crossLengths = new double[count];
                int unspecified = MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);
                for (int index = 0; index < count; ++index)
                {
                    View child = this.GetChildAt(index)!;
                    child.Measure(unspecified, unspecified);
                    lengths[index] = (m_isVertical ? child.MeasuredHeight : child.MeasuredWidth) + separator;
                    crossLengths[index] = m_isVertical ? child.MeasuredWidth : child.MeasuredHeight;
                }

                // 2. Split against the length offered, and fill to it when it is exact
                int lengthSpec = m_isVertical ? heightMeasureSpec : widthMeasureSpec;
                MeasureSpecMode mode = MeasureSpec.GetMode(lengthSpec);
                int offered = MeasureSpec.GetSize(lengthSpec);
                m_layout = ToggleStripWrapLayout.Compute(
                    lengths,
                    crossLengths,
                    separator,
                    (mode == MeasureSpecMode.Unspecified) ? double.PositiveInfinity : offered,
                    (mode == MeasureSpecMode.Exactly) ? offered : double.NaN,
                    m_isVertical
                );

                // 3. Each button takes its edges, and the size its slot leaves it past its separators
                for (int index = 0; index < count; ++index)
                {
                    View child = this.GetChildAt(index)!;
                    ToggleStripWrapLayout.Slot slot = m_layout.Slots[index];
                    (child as ItemButton)?.SetEdges(slot.Edges);
                    this.FillButtonBounds(slot);
                    child.Measure(
                        MeasureSpec.MakeMeasureSpec(m_bounds.Width(), MeasureSpecMode.Exactly),
                        MeasureSpec.MakeMeasureSpec(m_bounds.Height(), MeasureSpecMode.Exactly)
                    );
                }

                int length = (int)Math.Ceiling(m_layout.Length);
                int crossLength = (int)Math.Ceiling(m_layout.CrossLength);
                this.SetMeasuredDimension(
                    ResolveSize(m_isVertical ? crossLength : length, widthMeasureSpec),
                    ResolveSize(m_isVertical ? length : crossLength, heightMeasureSpec)
                );
            }

            protected override void OnLayout (bool changed, int l, int t, int r, int b)
            {
                if (m_layout == null)
                {
                    return;
                }

                int count = Math.Min(this.ChildCount, m_layout.Slots.Count);
                for (int index = 0; index < count; ++index)
                {
                    this.FillButtonBounds(m_layout.Slots[index]);
                    this.GetChildAt(index)!.Layout(m_bounds.Left, m_bounds.Top, m_bounds.Right, m_bounds.Bottom);
                }
            }

            // The separators go in the room each slot leaves past its button, on the edges its separators are on
            protected override void DispatchDraw (Canvas canvas)
            {
                base.DispatchDraw(canvas);
                int separator = m_owner.m_separatorThickness;
                if ((m_layout == null) || (separator <= 0))
                {
                    return;
                }

                foreach (ToggleStripWrapLayout.Slot slot in m_layout.Slots)
                {
                    this.FillSlotBounds(slot);
                    ToggleStripItemEdges edges = slot.Edges;
                    if (edges.SeparatorLeft)
                    {
                        canvas.DrawRect(m_bounds.Left, m_bounds.Top, m_bounds.Left + separator, m_bounds.Bottom, m_separatorPaint);
                    }

                    if (edges.SeparatorTop)
                    {
                        canvas.DrawRect(m_bounds.Left, m_bounds.Top, m_bounds.Right, m_bounds.Top + separator, m_separatorPaint);
                    }

                    if (edges.SeparatorRight)
                    {
                        canvas.DrawRect(m_bounds.Right - separator, m_bounds.Top, m_bounds.Right, m_bounds.Bottom, m_separatorPaint);
                    }

                    if (edges.SeparatorBottom)
                    {
                        canvas.DrawRect(m_bounds.Left, m_bounds.Bottom - separator, m_bounds.Right, m_bounds.Bottom, m_separatorPaint);
                    }
                }
            }

            // A slot's whole bounds, separators included, in whole pixels. Each edge is rounded on its own, so slots that
            // meet share an edge and leave no gap.
            private void FillSlotBounds (ToggleStripWrapLayout.Slot slot)
            {
                int alongStart = (int)Math.Round(slot.Along);
                int alongEnd = (int)Math.Round(slot.Along + slot.Length);
                int acrossStart = (int)Math.Round(slot.Across);
                int acrossEnd = (int)Math.Round(slot.Across + slot.CrossLength);
                if (m_isVertical)
                {
                    m_bounds.Set(acrossStart, alongStart, acrossEnd, alongEnd);
                }
                else
                {
                    m_bounds.Set(alongStart, acrossStart, alongEnd, acrossEnd);
                }
            }

            // A slot's bounds less the room for its separators, which is where its button goes
            private void FillButtonBounds (ToggleStripWrapLayout.Slot slot)
            {
                this.FillSlotBounds(slot);
                int separator = m_owner.m_separatorThickness;
                ToggleStripItemEdges edges = slot.Edges;
                m_bounds.Set(
                    m_bounds.Left + (edges.SeparatorLeft ? separator : 0),
                    m_bounds.Top + (edges.SeparatorTop ? separator : 0),
                    m_bounds.Right - (edges.SeparatorRight ? separator : 0),
                    m_bounds.Bottom - (edges.SeparatorBottom ? separator : 0)
                );
            }
        }

        /// <summary>The scroller around the row, one for each axis: it only scrolls when the strip is in Scroll mode, and otherwise just clips.</summary>
        private interface IScrollToggleHost
        {
            bool IsScrollingEnabled { get; set; }
        }

        /// <summary>The horizontal strip's scroller. It tells the strip when it scrolls, for the end dots.</summary>
        private sealed class ScrollToggleHost : HorizontalScrollView, IScrollToggleHost
        {
            private readonly ToggleStrip m_owner;

            public ScrollToggleHost (ToggleStrip owner) : base(owner.Context)
            {
                m_owner = owner;

                // See VerticalScrollToggleHost: the same for a page that scrolls sideways
                this.NestedScrollingEnabled = true;
            }

            public bool IsScrollingEnabled { get; set; }

            public override bool OnInterceptTouchEvent (MotionEvent? ev) => this.IsScrollingEnabled && base.OnInterceptTouchEvent(ev);

            public override bool OnTouchEvent (MotionEvent? e) => this.IsScrollingEnabled && base.OnTouchEvent(e);

            protected override void OnScrollChanged (int l, int t, int oldl, int oldt)
            {
                base.OnScrollChanged(l, t, oldl, oldt);
                m_owner.UpdateScrollIndicators();
            }
        }

        /// <summary>The vertical strip's scroller. It tells the strip when it scrolls, for the end dots.</summary>
        private sealed class VerticalScrollToggleHost : ScrollView, IScrollToggleHost
        {
            private readonly ToggleStrip m_owner;

            public VerticalScrollToggleHost (ToggleStrip owner) : base(owner.Context)
            {
                m_owner = owner;

                // On a page that scrolls the same way, the page is asked about a drag before the strip is, and takes it
                // once it passes the touch slop, so the strip never scrolled. As a nested scrolling child the strip
                // starts a nested scroll as the press goes down, a ScrollView page then leaves the drag to it, and what
                // the strip can't take at its end goes on to the page.
                this.NestedScrollingEnabled = true;
            }

            public bool IsScrollingEnabled { get; set; }

            public override bool OnInterceptTouchEvent (MotionEvent? ev) => this.IsScrollingEnabled && base.OnInterceptTouchEvent(ev);

            public override bool OnTouchEvent (MotionEvent? e) => this.IsScrollingEnabled && base.OnTouchEvent(e);

            protected override void OnScrollChanged (int l, int t, int oldl, int oldt)
            {
                base.OnScrollChanged(l, t, oldl, oldt);
                m_owner.UpdateScrollIndicators();
            }
        }

        /// <summary>Where one end dot sits, in the parent's space; the default is hidden.</summary>
        private readonly record struct DotPlacement (int CenterX, int CenterY, int Radius);
    }
}
