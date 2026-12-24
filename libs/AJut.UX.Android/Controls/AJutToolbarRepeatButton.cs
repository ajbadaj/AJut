namespace AJut.UX.Controls
{
    using System;
    using Android.Content;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;

    /// <summary>
    /// A repeat button on an <see cref="AJutToolbar"/>: an <see cref="AJutRepeatButton"/>, which clicks on the press and
    /// again and again while it is held, ghosted and symbol colored by default. It shows its <see cref="Icon"/> and
    /// <see cref="Label"/>, or only its icon while the bar has made it small (the label then becomes its tooltip), the way
    /// <see cref="AJutToolbarButton"/> does. When the bar hides it, its overflow menu lists it by its label, and picking that
    /// entry clicks it once, since a menu entry cannot be held. In a layout, ajutIcon, ajutLabel, ajutInitials and ajutPriority set the
    /// matching properties, and ajutRepeatDelay and ajutRepeatInterval its timing.
    /// </summary>
    [Register("ajut.ux.controls.AJutToolbarRepeatButton")]
    public class AJutToolbarRepeatButton : AJutRepeatButton, IAJutToolbarItem
    {
        private AJutToolbarItemCore? m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarRepeatButton (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AJutToolbarRepeatButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AJutToolbarRepeatButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        /// <summary>Used by the Android runtime to wrap a Java instance that already exists: the core is made, with nothing read or set.</summary>
        protected AJutToolbarRepeatButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
            m_toolbarCore = new AJutToolbarItemCore(this, null);
        }

        // ===========[ Properties ]===================================
        // Null only while Android's own constructor runs; every property is read after construction
        private AJutToolbarItemCore ToolbarCore => m_toolbarCore!;

        /// <summary>
        /// The icon, shown at full size and when small: a Drawable, drawn as it is, or a PathMarkupData, filled in the
        /// button's text color. ajutIcon sets it from a layout, as a drawable resource or a string of path markup.
        /// </summary>
        public object? Icon
        {
            get => this.ToolbarCore.Icon;
            set => this.ToolbarCore.Icon = value;
        }

        /// <summary>The label, shown beside the icon at full size, and as the tooltip and overflow menu entry otherwise</summary>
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

        /// <summary>Whether the bar has made this button small: icon only, with its label as the tooltip. Set by the bar.</summary>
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

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            m_toolbarCore = new AJutToolbarItemCore(this, null);
            m_toolbarCore.Initialize(context, attrs, _SetIsGhost, _SetIsSymbolColored);

            void _SetIsGhost (bool value) => this.IsGhost = value;
            void _SetIsSymbolColored (bool value) => this.IsSymbolColored = value;
        }
    }
}
