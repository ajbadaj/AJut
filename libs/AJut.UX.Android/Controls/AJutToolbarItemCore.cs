namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;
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

        /// <summary>Whether the bar has made the item small, set by the bar</summary>
        bool IsSmall { get; set; }

        /// <summary>Measures the item with nothing limiting it, and gives its width with its label and when small, and its height</summary>
        AJutToolbarItemSizes MeasureSizes ();
    }

    /// <summary>An AJutToolbar item's natural size, in pixels: its width with its label and when small (icon only), and its height, which is the same either way</summary>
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
        /// it measures. The slot shows, empty, full or small.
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

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Gives the item the toolbar look: ghosted and symbol colored unless the layout says otherwise, the toolbar's
        /// padding, no minimum size (a stock Button is at least 88 x 48 dp), mixed case, one line, its content at its start,
        /// and the icon, label and priority the layout gave it.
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
        /// and a bar that switched every item's look on each measure would lay itself out again forever.
        /// </summary>
        public AJutToolbarItemSizes MeasureSizes ()
        {
            int unlimited = View.MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);
            m_owner.Measure(unlimited, unlimited);
            int width = m_owner.MeasuredWidth;
            int labelShare = this.LabelShare();
            return m_isSmall
                ? new AJutToolbarItemSizes(width + labelShare, width, m_owner.MeasuredHeight)
                : new AJutToolbarItemSizes(width, width - labelShare, m_owner.MeasuredHeight);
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

            int textWidth = (int)Math.Ceiling(m_owner.Paint!.MeasureText(m_label));
            return m_endDrawable != null ? textWidth : textWidth + m_gap;
        }

        private void OnLookChanged ()
        {
            this.ShowCurrentLook();
            this.NotifyLayoutChanged();
        }

        // Small is icon only, and an item with no icon keeps its label either way, after an empty icon slot while it keeps
        //  one. Each part is set only when it changed, since every set asks for another layout pass.
        private void ShowCurrentLook ()
        {
            bool showsIcon = m_iconDrawable != null;
            bool showsLabel = !showsIcon || (!m_isSmall && !string.IsNullOrEmpty(m_label));
            Drawable? startDrawable = m_iconDrawable;
            if (!showsIcon && m_keepsIconSlot)
            {
                startDrawable = m_emptyIconSlot ??= this.MakeEmptyIconSlot();
            }

            string text = showsLabel ? (m_label ?? string.Empty) : string.Empty;
            int drawablePadding = ((m_endDrawable != null) || ((startDrawable != null) && showsLabel)) ? m_gap : 0;

            if (m_owner.Text != text)
            {
                m_owner.Text = text;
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

            this.UpdateLabelStandIns(showsIcon);
        }

        private Drawable MakeEmptyIconSlot ()
        {
            var slot = new ColorDrawable(Android.Graphics.Color.Transparent);
            slot.SetBounds(0, 0, m_iconSize, m_iconSize);
            return slot;
        }

        // While the label is hidden it is the item's tooltip, and it is always its content description, since an item
        //  showing only its icon has no text for a screen reader; either is left alone when the app set its own
        private void UpdateLabelStandIns (bool showsIcon)
        {
            // 1. The tooltip: the label while it is hidden, and nothing of ours otherwise
            string? currentTooltip = m_owner.TooltipText;
            if (string.IsNullOrEmpty(currentTooltip) || (currentTooltip == m_appliedTooltip))
            {
                bool isLabelHidden = m_isSmall && showsIcon && !string.IsNullOrEmpty(m_label);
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
