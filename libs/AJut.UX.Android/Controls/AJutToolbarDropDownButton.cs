namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// A drop down on an <see cref="AJutToolbar"/>: a <see cref="PopupMenuButton"/>, ghosted and symbol colored by default,
    /// that shows its <see cref="Icon"/>, <see cref="Label"/> and chevron, or only its icon and chevron while the bar has made
    /// it small (the label then becomes its tooltip). When the bar hides it, its overflow menu lists it as a submenu of its
    /// <see cref="PopupMenuButton.MenuItems"/>. In a layout, ajutIcon, ajutLabel, ajutInitials and ajutPriority set the matching
    /// properties.
    /// </summary>
    [Register("ajut.ux.controls.AJutToolbarDropDownButton")]
    public class AJutToolbarDropDownButton : PopupMenuButton, IAJutToolbarItem
    {
        private AJutToolbarItemCore? m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarDropDownButton (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AJutToolbarDropDownButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AJutToolbarDropDownButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        /// <summary>Used by the Android runtime to wrap a Java instance that already exists: the core is made, with nothing read or set.</summary>
        protected AJutToolbarDropDownButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
            m_toolbarCore = new AJutToolbarItemCore(this, null);
        }

        // ===========[ Properties ]===================================
        // Null only while Android's own constructor runs; every property is read after construction
        private AJutToolbarItemCore ToolbarCore => m_toolbarCore!;

        /// <summary>
        /// The icon, shown at full size and when small: a Drawable, drawn as it is, or a PathMarkupData, filled in the
        /// drop down's text color. ajutIcon sets it from a layout, as a drawable resource or a string of path markup.
        /// </summary>
        public object? Icon
        {
            get => this.ToolbarCore.Icon;
            set => this.ToolbarCore.Icon = value;
        }

        /// <summary>The label, shown beside the icon at full size, and as the tooltip and overflow submenu otherwise</summary>
        public string? Label
        {
            get => this.ToolbarCore.Label;
            set => this.ToolbarCore.Label = value;
        }

        /// <summary>Higher stays on the bar longer: the lowest hides first, and among equals the one nearest the bar's end</summary>
        public int Priority
        {
            get => this.ToolbarCore.Priority;
            set => this.ToolbarCore.Priority = value;
        }

        /// <summary>
        /// The initials shown in place of the label once the bar makes this item small, when it has no icon and the bar's
        /// LabelOnlyShrinkEffect is Initials. Null, the default, takes the first letter of each word of the label.
        /// ajutInitials sets it from a layout.
        /// </summary>
        public string? Initials
        {
            get => this.ToolbarCore.Initials;
            set => this.ToolbarCore.Initials = value;
        }

        /// <summary>Whether the bar has made this drop down small: icon and chevron, with its label as the tooltip. Set by the bar.</summary>
        public bool IsSmall => this.ToolbarCore.IsSmall;

        // The bar leaves an item the app makes Gone off both the bar and its menu, so it lays out again for a change. An item
        //  it has hidden is not its child and is in no window, and Android calls OnVisibilityChanged only on a view that is
        //  in one, so the change is passed on from here.
        public override ViewStates Visibility
        {
            get => base.Visibility;
            set
            {
                bool isChange = base.Visibility != value;
                base.Visibility = value;
                if (isChange)
                {
                    m_toolbarCore?.NotifyLayoutChanged();
                }
            }
        }

        AJutToolbar? IAJutToolbarItem.Toolbar
        {
            get => this.ToolbarCore.Toolbar;
            set => this.ToolbarCore.Toolbar = value;
        }

        bool IAJutToolbarItem.IsSeparator => false;
        bool IAJutToolbarItem.HasIcon => this.ToolbarCore.HasIcon;

        bool IAJutToolbarItem.KeepsIconSlot
        {
            get => this.ToolbarCore.KeepsIconSlot;
            set => this.ToolbarCore.KeepsIconSlot = value;
        }

        int IAJutToolbarItem.MinItemSize
        {
            set => this.ToolbarCore.MinItemSize = value;
        }

        eToolbarLabelOnlyShrinkEffect IAJutToolbarItem.LabelOnlyShrinkEffect
        {
            set => this.ToolbarCore.LabelOnlyShrinkEffect = value;
        }

        bool IAJutToolbarItem.IsSmall
        {
            get => this.ToolbarCore.IsSmall;
            set => this.ToolbarCore.IsSmall = value;
        }

        bool IAJutToolbarItem.IsLabelShrunk => this.ToolbarCore.IsLabelShrunk;

        // ===========[ Public Interface Methods ]===================================
        AJutToolbarItemSizes IAJutToolbarItem.MeasureSizes () => this.ToolbarCore.MeasureSizes();

        // A toolbar drop down looks like the bar's other items, the symbol button's look, rather than a PopupMenuButton's own
        protected override ThemedColor? GetOwnThemeDefault (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => null;

        // ===========[ Helper Methods ]===================================
        // The chevron PopupMenuButton draws is its own color; this one takes the drop down's text color, as the bar's other
        //  glyphs do, so it reads on the symbol look's filled pointer over and pressed states
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            float density = context.Resources?.DisplayMetrics?.Density ?? 1f;
            int chevronWidth = (int)Math.Round(MobileLook.PopupMenuButton.ChevronWidth * density);
            AJutToolbarGlyphDrawable chevron = AJutToolbarGlyphDrawable.ForChevron(this, MobileLook.PopupMenuButton.ChevronThickness * density);
            chevron.SetBounds(0, 0, chevronWidth, chevronWidth / 2);

            m_toolbarCore = new AJutToolbarItemCore(this, chevron);
            m_toolbarCore.Initialize(context, attrs, _SetIsGhost, _SetIsSymbolColored);

            void _SetIsGhost (bool value) => this.IsGhost = value;
            void _SetIsSymbolColored (bool value) => this.IsSymbolColored = value;
        }
    }
}
