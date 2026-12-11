namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;
    using Android.Text;
    using Android.Util;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// What an <see cref="AJutToolbar"/> needs from each of its items, whatever stock view the item is built on
    /// </summary>
    internal interface IAJutToolbarItem
    {
        /// <summary>The bar the item is on, or null</summary>
        AJutToolbar? Toolbar { get; set; }

        /// <summary>Higher stays on the bar longer; always 0 for a separator</summary>
        int Priority { get; }

        /// <summary>True for a separator, which has no small look</summary>
        bool IsSeparator { get; }

        /// <summary>Whether the item has an icon to show; a separator has none</summary>
        bool HasIcon { get; }

        /// <summary>
        /// Whether the item keeps an icon-sized slot before its label when it has no icon of its own, set by the bar before
        /// it measures: a vertical bar with any icon on it has every item keep one, so all its labels start in one column
        /// </summary>
        bool KeepsIconSlot { get; set; }

        /// <summary>Set by the bar before it measures: the least the item is across and along the bar, in pixels</summary>
        int MinItemSize { set; }

        /// <summary>Set by the bar before it measures: how the item's label shrinks when it has no icon and the bar makes it small</summary>
        eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect { set; }

        /// <summary>Whether the bar has made the item small, set by the bar</summary>
        bool IsSmall { get; set; }

        /// <summary>
        /// Whether the item is small with a label and no icon, so it shows its label shrunk to the room the bar gives it.
        /// Always false for a separator.
        /// </summary>
        bool IsLabelShrunk { get; }

        /// <summary>Measures the item with nothing limiting it, and gives its width with its label and when small, and its height</summary>
        AJutToolbarItemSizes MeasureSizes ();
    }

    /// <summary>
    /// An AJutToolbar item's natural size, in pixels: its width with its label and when small (icon only, or a label-only
    /// item's shrunk label), and its height, which is the same either way. None is under the bar's MinItemSize.
    /// </summary>
    internal readonly record struct AJutToolbarItemSizes (int FullWidth, int SmallWidth, int Height);

    /// <summary>
    /// The part of an AJutToolbar item every button kind shares: the bar it is on, its icon, label and priority, which
    /// look it shows (icon and label, icon only, or label only), its natural sizes in each look, and the label standing in
    /// as its tooltip and content description.
    /// </summary>
    /// <remarks>
    /// The item is a Button, so its look is its text and its compound drawables: the icon at its start, the label as its
    /// text, and a drop down's chevron at its end. Small, the text is empty. A TextView puts its drawable padding between
    /// each drawable and the text, so a button keeps that gap only while its label shows, and a drop down always, between
    /// its icon or label and its chevron.
    ///
    /// An item with a label and no icon has no icon to fall back on when small, so its label shrinks instead, as the bar's
    /// LabelOnlyShrinkEffect says: into the icon column (no slot before it), as its initials, or as its label trimmed with
    /// an ellipsis or cut off at the item's padding. The bar gives such an item an exact width, its small width on a
    /// horizontal bar and the bar's width on a vertical one, and the TextView trims or cuts the label to it. Small with a
    /// label, any item takes its label as its tooltip. Every size is at least the bar's MinItemSize, across and along.
    /// </remarks>
    internal sealed class AJutToolbarItemCore
    {
        private readonly TextView m_owner;
        private readonly Drawable? m_endDrawable;
        private readonly int m_iconSize;
        private readonly int m_gap;
        private object? m_icon;
        private Drawable? m_iconDrawable;
        private string? m_label;
        private int m_priority;
        private bool m_isSmall;
        private bool m_keepsIconSlot;
        private string? m_initials;
        private int m_minItemSize;
        private eToolbarLabelOnlyShrinkEffect m_labelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;

        // Whether the TextView lays its text out on one line of any length, which a shrunk label needs so it is trimmed or
        //  cut where the item ends rather than wrapped at a word. Kept here since the TextView asks for a layout on every set.
        private bool m_isHorizontallyScrolling;

        // Drawn in the icon's place while the item keeps an icon slot with no icon: transparent, an icon's size
        private Drawable? m_emptyIconSlot;

        // The tooltip and content description this core set, so a value the app set is told apart and left alone
        private string? m_appliedTooltip;
        private string? m_appliedDescription;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="owner">The item: an AJutToolbarButton, AJutToolbarRepeatButton, AJutToolbarToggleButton or AJutToolbarDropDownButton</param>
        /// <param name="endDrawable">A drop down's chevron, drawn after the label, or null for a button</param>
        public AJutToolbarItemCore (TextView owner, Drawable? endDrawable)
        {
            m_owner = owner;
            m_endDrawable = endDrawable;
            float density = owner.Resources?.DisplayMetrics?.Density ?? 1f;
            m_iconSize = (int)Math.Round(MobileLook.AJutToolbar.IconSize * density);
            m_gap = (int)Math.Round(MobileLook.AJutToolbar.IconLabelGap * density);
            m_minItemSize = (int)Math.Round(MobileLook.AJutToolbar.MinItemSize * density);
        }

        // ===========[ Properties ]===================================
        /// <summary>The bar the item is on, or null</summary>
        public AJutToolbar? Toolbar { get; set; }

        /// <summary>The icon as it was given: a Drawable, a PathMarkupData, or null</summary>
        public object? Icon
        {
            get => m_icon;
            set
            {
                m_icon = value;
                m_iconDrawable = this.ResolveIcon(value);
                this.OnLookChanged();
            }
        }

        public string? Label
        {
            get => m_label;
            set
            {
                m_label = value;
                this.OnLookChanged();
            }
        }

        public int Priority
        {
            get => m_priority;
            set
            {
                m_priority = value;
                this.NotifyLayoutChanged();
            }
        }

        public bool IsSmall
        {
            get => m_isSmall;
            set
            {
                if (m_isSmall != value)
                {
                    m_isSmall = value;
                    this.ShowCurrentLook();
                }
            }
        }

        /// <summary>Whether the item has an icon it can show</summary>
        public bool HasIcon => m_iconDrawable != null;

        /// <summary>
        /// Whether the item keeps an icon-sized slot before its label when it has no icon of its own, set by the bar before
        /// it measures. The slot shows, empty, while the label shows whole; a shrunk label takes its place.
        /// </summary>
        public bool KeepsIconSlot
        {
            get => m_keepsIconSlot;
            set
            {
                if (m_keepsIconSlot != value)
                {
                    m_keepsIconSlot = value;
                    this.ShowCurrentLook();
                }
            }
        }

        /// <summary>The initials a label-only item shows once small, under Initials; null works them out from the label</summary>
        public string? Initials
        {
            get => m_initials;
            set
            {
                m_initials = value;
                this.OnLookChanged();
            }
        }

        /// <summary>The least the item is across and along the bar, in pixels, set by the bar as it measures</summary>
        public int MinItemSize
        {
            get => m_minItemSize;
            set => m_minItemSize = Math.Max(0, value);
        }

        /// <summary>How a label-only item's label shrinks once small, set by the bar as it measures</summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect
        {
            get => m_labelOnlyShrinkEffect;
            set
            {
                if (m_labelOnlyShrinkEffect != value)
                {
                    m_labelOnlyShrinkEffect = value;
                    this.ShowCurrentLook();
                }
            }
        }

        /// <summary>Whether the item is small with a label and no icon, so it shows its label shrunk</summary>
        public bool IsLabelShrunk => m_isSmall && this.IsLabelOnly;

        // A label with no icon: when small it shrinks its label rather than losing it, into the icon column
        private bool IsLabelOnly => (m_iconDrawable == null) && !string.IsNullOrEmpty(m_label);

        // The initials it shows once shrunk under Initials: its own, or those of its label
        private string InitialsShown => m_initials ?? AJutToolbarRules.InitialsOf(m_label);

        // The least of its text a shrunk label-only item keeps, which sets its small width: its initials, its first letter
        //  and an ellipsis (an ellipsis alone would read as the overflow button), or under Clip nothing past its padding
        private string ShrunkTextFloor => m_labelOnlyShrinkEffect switch
        {
            eToolbarLabelOnlyShrinkEffect.Initials => this.InitialsShown,
            eToolbarLabelOnlyShrinkEffect.Ellipsis => AJutToolbarRules.ShortestEllipsisOf(m_label),
            _ => string.Empty,
        };

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Gives the item the toolbar look: ghosted and symbol colored unless the layout says otherwise, the toolbar's
        /// padding, no minimum size (a stock Button is at least 88 x 48 dp), mixed case, one line, its content at its start,
        /// and the icon, label, initials and priority the layout gave it.
        /// </summary>
        public void Initialize (Context context, IAttributeSet? attrs, Action<bool> setIsGhost, Action<bool> setIsSymbolColored)
        {
            bool isGhost = true;
            bool isSymbolColored = true;
            if (attrs != null)
            {
                using TypedArray buttonValues = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutButton);
                isGhost = buttonValues.GetBoolean(Resource.Styleable.AJutButton_ajutIsGhost, true);
                isSymbolColored = buttonValues.GetBoolean(Resource.Styleable.AJutButton_ajutIsSymbolColored, true);
                buttonValues.Recycle();

                using TypedArray itemValues = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutToolbarItem);
                m_label = itemValues.GetString(Resource.Styleable.AJutToolbarItem_ajutLabel);
                m_initials = itemValues.GetString(Resource.Styleable.AJutToolbarItem_ajutInitials);
                m_priority = itemValues.GetInt(Resource.Styleable.AJutToolbarItem_ajutPriority, 0);
                m_icon = ReadIcon(itemValues, Resource.Styleable.AJutToolbarItem_ajutIcon, m_owner.GetType().Name);
                m_iconDrawable = this.ResolveIcon(m_icon);
                itemValues.Recycle();
            }

            setIsGhost(isGhost);
            setIsSymbolColored(isSymbolColored);

            float density = context.Resources?.DisplayMetrics?.Density ?? 1f;
            int paddingHorizontal = (int)Math.Round(MobileLook.AJutToolbar.ItemPaddingHorizontal * density);
            int paddingVertical = (int)Math.Round(MobileLook.AJutToolbar.ItemPaddingVertical * density);
            m_owner.SetPaddingRelative(paddingHorizontal, paddingVertical, paddingHorizontal, paddingVertical);
            m_owner.SetMinWidth(0);
            m_owner.SetMinimumWidth(0);
            m_owner.SetMinHeight(0);
            m_owner.SetMinimumHeight(0);
            m_owner.SetAllCaps(false);
            m_owner.SetMaxLines(1);
            m_owner.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
            this.ShowCurrentLook();
        }

        /// <summary>
        /// Measures the item as it is, with nothing limiting it, and works out its width in the other look from its
        /// label's width, rather than switching looks to measure: changing a TextView's text asks for another layout pass,
        /// and a bar that switched every item's look on each measure would lay itself out again forever. Every size is at
        /// least <see cref="MinItemSize"/>.
        /// </summary>
        /// <remarks>
        /// A label-only item's two looks differ in more than its label: full, it may keep an icon slot; small, it drops the
        /// slot and keeps only its initials, or as much of its label as its room holds. So both are worked out from its
        /// chrome, what it measures with no text and no start drawable: its padding, and a drop down's chevron and the gap
        /// before it. That is its measured width less the text it shows now, and less the slot and its gap while one shows.
        /// </remarks>
        public AJutToolbarItemSizes MeasureSizes ()
        {
            int unlimited = View.MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);
            m_owner.Measure(unlimited, unlimited);
            int width = m_owner.MeasuredWidth;
            int fullWidth;
            int smallWidth;
            if (this.IsLabelOnly)
            {
                // 1. The chrome: the width less the text shown now, and less the start drawable and its gap while one shows
                Drawable?[] shown = m_owner.GetCompoundDrawablesRelative();
                int startShare = (shown[0] != null) ? m_iconSize + m_owner.CompoundDrawablePadding : 0;
                int chrome = width - this.TextWidth(m_owner.Text) - startShare;

                // 2. Full is the whole label, after the slot and its gap while it keeps one; small is the least text it keeps
                fullWidth = chrome + (m_keepsIconSlot ? m_iconSize + m_gap : 0) + this.TextWidth(m_label);
                smallWidth = chrome + this.TextWidth(this.ShrunkTextFloor);
            }
            else
            {
                int labelShare = this.LabelShare();
                fullWidth = m_isSmall ? width + labelShare : width;
                smallWidth = m_isSmall ? width : width - labelShare;
            }

            return new AJutToolbarItemSizes(
                Math.Max(fullWidth, m_minItemSize),
                Math.Max(smallWidth, m_minItemSize),
                Math.Max(m_owner.MeasuredHeight, m_minItemSize)
            );
        }

        /// <summary>Tells the bar the item's size or priority may have changed, whether or not the item is on the bar now</summary>
        public void NotifyLayoutChanged () => this.Toolbar?.RequestLayout();

        /// <summary>
        /// Reads an item's icon from a layout attribute: a drawable resource, or a string of path markup. Markup that does
        /// not parse is no icon, and is logged.
        /// </summary>
        public static object? ReadIcon (TypedArray values, int index, string owner)
        {
            if (!values.HasValue(index))
            {
                return null;
            }

            TypedValue? value = values.PeekValue(index);
            if (value?.Type == DataType.String)
            {
                return AJutButtonCore.ParseShape(values.GetString(index), owner);
            }

            return values.GetDrawable(index);
        }

        // ===========[ Helper Methods ]===================================
        // A Drawable is drawn as it is; path markup is filled in the item's text color. Anything else is no icon.
        private Drawable? ResolveIcon (object? icon)
        {
            Drawable? drawable = icon switch
            {
                null => null,
                Drawable given => given,
                PathMarkupData path => AJutToolbarGlyphDrawable.ForPath(m_owner, path),
                _ => null,
            };

            if ((drawable == null) && (icon != null))
            {
                Logger.LogError($"{m_owner.GetType().Name} cannot show a {icon.GetType().Name} as its icon: an icon is a Drawable or a PathMarkupData");
            }

            drawable?.SetBounds(0, 0, m_iconSize, m_iconSize);
            return drawable;
        }

        // What the label adds to the item's width: its text, and the gap before it when the chevron is not keeping that gap
        //  anyway. With no icon the label always shows, so it adds nothing between the two looks.
        private int LabelShare ()
        {
            if ((m_iconDrawable == null) || string.IsNullOrEmpty(m_label))
            {
                return 0;
            }

            int textWidth = this.TextWidth(m_label);
            return m_endDrawable != null ? textWidth : textWidth + m_gap;
        }

        private int TextWidth (string? text)
        {
            return string.IsNullOrEmpty(text) ? 0 : (int)Math.Ceiling(m_owner.Paint!.MeasureText(text));
        }

        private void OnLookChanged ()
        {
            this.ShowCurrentLook();
            this.NotifyLayoutChanged();
        }

        // Small is icon only, and an item with no icon keeps its label, after an empty icon slot while it keeps one. Small,
        //  a label-only item shrinks its label into the icon column instead: its initials, or its label trimmed with an
        //  ellipsis or cut off where the item ends, laid out on one line so it is never wrapped at a word. Each part is set
        //  only when it changed, since every set asks for another layout pass.
        private void ShowCurrentLook ()
        {
            bool showsIcon = m_iconDrawable != null;
            bool showsLabel = !showsIcon || (!m_isSmall && !string.IsNullOrEmpty(m_label));
            bool isShrunk = this.IsLabelShrunk;
            Drawable? startDrawable = m_iconDrawable;
            if (!showsIcon && m_keepsIconSlot && !isShrunk)
            {
                startDrawable = m_emptyIconSlot ??= this.MakeEmptyIconSlot();
            }

            string text = showsLabel ? (m_label ?? string.Empty) : string.Empty;
            if (isShrunk && (m_labelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Initials))
            {
                text = this.InitialsShown;
            }

            int drawablePadding = ((m_endDrawable != null) || ((startDrawable != null) && showsLabel)) ? m_gap : 0;
            bool isTrimmed = isShrunk && (m_labelOnlyShrinkEffect != eToolbarLabelOnlyShrinkEffect.Initials);
            TextUtils.TruncateAt? ellipsize = (isShrunk && (m_labelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Ellipsis))
                ? TextUtils.TruncateAt.End
                : null;

            if (m_owner.Text != text)
            {
                m_owner.Text = text;
            }

            if (m_isHorizontallyScrolling != isTrimmed)
            {
                m_isHorizontallyScrolling = isTrimmed;
                m_owner.SetHorizontallyScrolling(isTrimmed);
            }

            if (!Equals(m_owner.Ellipsize, ellipsize))
            {
                m_owner.Ellipsize = ellipsize;
            }

            if (m_owner.CompoundDrawablePadding != drawablePadding)
            {
                m_owner.CompoundDrawablePadding = drawablePadding;
            }

            Drawable?[] shown = m_owner.GetCompoundDrawablesRelative();
            if (!ReferenceEquals(shown[0], startDrawable) || !ReferenceEquals(shown[2], m_endDrawable))
            {
                m_owner.SetCompoundDrawablesRelative(startDrawable, null, m_endDrawable, null);
            }

            this.UpdateLabelStandIns();
        }

        private Drawable MakeEmptyIconSlot ()
        {
            var slot = new ColorDrawable(Android.Graphics.Color.Transparent);
            slot.SetBounds(0, 0, m_iconSize, m_iconSize);
            return slot;
        }

        // While the item is small its label is its tooltip, hidden behind its icon or shrunk, and the label is always its
        //  content description, since an item showing only its icon has no text for a screen reader; either is left alone
        //  when the app set its own
        private void UpdateLabelStandIns ()
        {
            // 1. The tooltip: the label while small, and nothing of ours otherwise
            string? currentTooltip = m_owner.TooltipText;
            if (string.IsNullOrEmpty(currentTooltip) || (currentTooltip == m_appliedTooltip))
            {
                bool isLabelHidden = m_isSmall && !string.IsNullOrEmpty(m_label);
                m_appliedTooltip = isLabelHidden ? m_label : null;
                m_owner.TooltipText = m_appliedTooltip;
            }

            // 2. The content description: the label
            string? currentDescription = m_owner.ContentDescription;
            if (string.IsNullOrEmpty(currentDescription) || (currentDescription == m_appliedDescription))
            {
                m_appliedDescription = string.IsNullOrEmpty(m_label) ? null : m_label;
                m_owner.ContentDescription = m_appliedDescription;
            }
        }
    }
}
