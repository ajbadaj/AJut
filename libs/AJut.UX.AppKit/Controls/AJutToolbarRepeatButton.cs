namespace AJut.UX.Controls
{
    using AppKit;
    using CoreGraphics;
    using ObjCRuntime;

    // ===========[ AJutToolbarRepeatButton ]====================================
    // A repeat button on an AJutToolbar: an AJutRepeatButton, ghosted and symbol colored by
    // default, that activates as soon as it is pressed and again and again while it is held, with
    // AJutRepeatButton's timing, keyboard and VoiceOver behavior. It shows its Icon and Label, or
    // only its icon while the bar has made it small (the label then becomes its tooltip). When the
    // bar hides it, its overflow menu lists it by its label, and picking that clicks it once: a
    // menu pick is a single click, with nothing held to repeat.
    public class AJutToolbarRepeatButton : AJutRepeatButton, IAJutToolbarItem
    {
        private readonly AJutToolbarItemCore m_toolbarCore;

        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutToolbarRepeatButton ()
        {
            m_toolbarCore = new AJutToolbarItemCore(this, hasChevron: false);
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone. It only answers
        /// AppKit's calls, with an empty icon and label.
        /// </summary>
        protected AJutToolbarRepeatButton (NativeHandle handle) : base(handle)
        {
            m_toolbarCore = new AJutToolbarItemCore(this, hasChevron: false);
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The icon, shown at full size and when small: an NSImage, fitted into the icon's square (a template image takes
        /// the button's text color, any other draws as it is), or a PathMarkupData, filled in the button's text color
        /// </summary>
        public object Icon
        {
            get => m_toolbarCore.Icon;
            set => m_toolbarCore.Icon = value;
        }

        /// <summary>The label, shown beside the icon at full size, and as the tooltip and overflow menu entry otherwise</summary>
        public string Label
        {
            get => m_toolbarCore.Label;
            set => m_toolbarCore.Label = value;
        }

        /// <summary>Higher stays on the bar longer: the lowest hides first, and among equals the one nearest the bar's end</summary>
        public int Priority
        {
            get => m_toolbarCore.Priority;
            set => m_toolbarCore.Priority = value;
        }

        /// <summary>
        /// The initials shown in place of the label once the bar makes this item small, when it has no icon and the bar's
        /// LabelOnlyShrinkEffect is Initials. Null, the default, takes the first letter of each word of the label.
        /// </summary>
        public string Initials
        {
            get => m_toolbarCore.Initials;
            set => m_toolbarCore.Initials = value;
        }

        /// <summary>Whether the bar has made this repeat button small: icon only, with its label as the tooltip. Set by the bar.</summary>
        public bool IsSmall => m_toolbarCore.IsSmall;

        public override CGSize IntrinsicContentSize => m_toolbarCore.IntrinsicSize;

        protected override string DefaultAccessibilityLabel => m_toolbarCore.Label;

        AJutToolbar IAJutToolbarItem.Toolbar
        {
            get => m_toolbarCore.Toolbar;
            set => m_toolbarCore.Toolbar = value;
        }

        bool IAJutToolbarItem.IsSeparator => false;

        bool IAJutToolbarItem.IsSmall
        {
            get => m_toolbarCore.IsSmall;
            set => m_toolbarCore.IsSmall = value;
        }

        bool IAJutToolbarItem.HasIcon => m_toolbarCore.HasIcon;

        bool IAJutToolbarItem.ReservesIconSlot
        {
            set => m_toolbarCore.ReservesIconSlot = value;
        }

        double IAJutToolbarItem.MinItemSize
        {
            set => m_toolbarCore.MinItemSize = value;
        }

        eToolbarLabelOnlyShrinkEffect IAJutToolbarItem.LabelOnlyShrinkEffect
        {
            set => m_toolbarCore.LabelOnlyShrinkEffect = value;
        }

        // ===========[ Public Interface Methods ]==============================
        AJutToolbarItemSizes IAJutToolbarItem.MeasureSizes () => m_toolbarCore.MeasureSizes();

        // The bar leaves an item the app hides off both the bar and its menu, and an item it has hidden is not its subview,
        //  so hiding and showing are passed on to it here
        public override void ViewDidHide ()
        {
            base.ViewDidHide();
            m_toolbarCore.NotifyLayoutChanged();
        }

        public override void ViewDidUnhide ()
        {
            base.ViewDidUnhide();
            m_toolbarCore.NotifyLayoutChanged();
        }

        internal override void DrawContent (CGRect bounds, NSColor foreground) => m_toolbarCore.DrawContent(bounds, foreground);
    }
}
