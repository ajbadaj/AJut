namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using CoreGraphics;
    using Foundation;
    using UIKit;

    /// <summary>
    /// What an <see cref="AJutToolbar"/> needs from each of its items, whatever AJut button the item is built on
    /// </summary>
    internal interface IAJutToolbarItem
    {
        /// <summary>The bar the item is on, or null</summary>
        AJutToolbar Toolbar { get; set; }

        /// <summary>Higher stays on the bar longer; always 0 for a separator</summary>
        int Priority { get; }

        /// <summary>True for a separator, which has no small look</summary>
        bool IsSeparator { get; }

        /// <summary>Whether the bar has made the item small, set by the bar</summary>
        bool IsSmall { get; set; }

        /// <summary>Whether the item shows an icon; never for a separator</summary>
        bool HasIcon { get; }

        /// <summary>
        /// Set by the bar before it measures: whether an item with no icon keeps an icon-sized slot before its label, which a
        /// vertical bar asks of every item once any of them has an icon, so all its labels start in one column
        /// </summary>
        bool ReservesIconSlot { set; }

        /// <summary>Set by the bar before it measures: the least the item is across and along the bar</summary>
        double MinItemSize { set; }

        /// <summary>Set by the bar before it measures: how the item's label shrinks when it has no icon and the bar makes it small</summary>
        eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect { set; }

        /// <summary>The item's width with its label and when small, and its height, which is the same either way</summary>
        AJutToolbarItemSizes MeasureSizes ();
    }

    /// <summary>
    /// An AJutToolbar item's natural size, in points: its width with its label and when small (icon only, or a label-only
    /// item's shrunk label), and its height, which is the same either way. None is under the bar's MinItemSize.
    /// </summary>
    internal readonly record struct AJutToolbarItemSizes (double FullWidth, double SmallWidth, double Height);

    /// <summary>
    /// The part of an AJutToolbar item every button kind shares: the bar it is on, its icon, label and priority, which
    /// look it shows (icon and label, icon only, or label only), its natural sizes in each look, and the label standing in
    /// as its tooltip and accessibility label.
    /// </summary>
    /// <remarks>
    /// The item shows its content in views of its own over the button (an image view for the icon, a label, and an image
    /// view for a drop down's chevron) rather than through its UIButtonConfiguration, which has room for one image only. So
    /// both looks' sizes are worked out from the icon size and the label's text width, with nothing switched to measure:
    /// switching a button's configuration to measure the other look asks UIKit for another layout pass, and a bar that did
    /// that for every item on every pass would lay itself out forever (the trap Android's MeasureSizes avoids). An item with a
    /// label and no icon has no icon to fall back on when small, so its label shrinks instead, as the bar's
    /// LabelOnlyShrinkEffect says, into the icon column, and its whole label becomes its tooltip where the platform shows
    /// one. No text ever crosses the item's padding. Every size is at least the bar's MinItemSize, across and along. The views
    /// take the button's foreground color, which AJutButton works out per state, each time the button updates its
    /// configuration, and none of them takes touches, so the button under them does.
    ///
    /// The bar is held weakly. The item is the bar's subview, so UIKit holds it natively for as long as it is on the bar,
    /// which keeps its managed peer alive too; a strong reference from there back to the bar would tie the two into a
    /// cycle the GC never breaks.
    /// </remarks>
    internal sealed class AJutToolbarItemCore
    {
        // How a full color image shows while its item is disabled, as a disabled UIKit button dims its own
        private const float kDisabledImageOpacity = 0.5f;

        // The content views draw over the configuration's own background, whatever order UIKit adds that in
        private const float kOverBackground = 1f;

        // The configuration's background fills the whole button, so two checked or pressed neighbors would meet edge to
        //  edge; insetting it a point all round leaves them two points apart, in either orientation, without changing the
        //  layout. AppKit's items get their gap from drawing their face inset by half the border.
        private const float kBackgroundInset = 1f;

        private readonly AJutButton m_owner;
        private readonly UIImageView m_iconView;
        private readonly UILabel m_labelView;
        private readonly UIImageView m_chevronView;
        private WeakReference<AJutToolbar> m_toolbar;
        private object m_icon;
        private string m_label;
        private int m_priority;
        private bool m_isSmall;
        private bool m_reservesIconSlot;
        private string m_initials;
        private double m_minItemSize = MobileLook.AJutToolbar.MinItemSize;
        private eToolbarLabelOnlyShrinkEffect m_labelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;

        // The tooltip and accessibility label this core set, so values the app set are told apart and left alone
        private string m_appliedToolTip;
        private string m_appliedAccessibilityLabel;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="owner">The item: an AJutToolbarButton, AJutToolbarRepeatButton, AJutToolbarToggleButton or AJutToolbarDropDownButton, or the bar's overflow button</param>
        /// <param name="hasChevron">True for a drop down, which shows a chevron after its label</param>
        public AJutToolbarItemCore (AJutButton owner, bool hasChevron)
        {
            m_owner = owner;
            owner.IsGhost = true;
            owner.IsSymbolColored = true;

            // The configuration shows nothing of its own: a PopupMenuButton's chevron and title are this core's to show
            UIButtonConfiguration configuration = owner.Configuration;
            if (configuration != null)
            {
                configuration.Title = null;
                configuration.Image = null;
                configuration.ImageColorTransformer = null;
                UIBackgroundConfiguration background = configuration.Background;
                background.BackgroundInsets = new NSDirectionalEdgeInsets(kBackgroundInset, kBackgroundInset, kBackgroundInset, kBackgroundInset);
                configuration.Background = background;
                owner.Configuration = configuration;
            }

            m_iconView = new UIImageView
            {
                ContentMode = UIViewContentMode.ScaleAspectFit,
                UserInteractionEnabled = false,
                Hidden = true,
            };
            m_labelView = new UILabel
            {
                Font = UIFont.GetPreferredFontForTextStyle(UIFontTextStyle.Body),
                Lines = 1,
                UserInteractionEnabled = false,
                Hidden = true,
            };

            if (hasChevron)
            {
                var chevronSymbol = UIImageSymbolConfiguration.Create(MobileLook.PopupMenuButton.ChevronWidth, UIImageSymbolWeight.Semibold);
                m_chevronView = new UIImageView(UIImage.GetSystemImage("chevron.down", chevronSymbol))
                {
                    ContentMode = UIViewContentMode.Center,
                    UserInteractionEnabled = false,
                };
            }

            foreach (UIView part in new UIView[] { m_iconView, m_labelView, m_chevronView })
            {
                if (part != null)
                {
                    part.Layer.ZPosition = kOverBackground;
                    owner.AddSubview(part);
                }
            }
        }

        // ===========[ Properties ]===================================
        /// <summary>The bar the item is on, or null</summary>
        public AJutToolbar Toolbar
        {
            get => (m_toolbar != null) && m_toolbar.TryGetTarget(out AJutToolbar toolbar) ? toolbar : null;
            set => m_toolbar = (value != null) ? new WeakReference<AJutToolbar>(value) : null;
        }

        /// <summary>The icon as it was given: a UIImage, a PathMarkupData, or null</summary>
        public object Icon
        {
            get => m_icon;
            set
            {
                m_icon = value;
                m_iconView.Image = value switch
                {
                    null => null,
                    UIImage image => image,
                    PathMarkupData path => path.ToTemplateImage(MobileLook.AJutToolbar.IconSize),
                    _ => null,
                };

                if ((value != null) && !(value is UIImage) && !(value is PathMarkupData))
                {
                    Logger.LogError($"{m_owner.GetType().Name} cannot show a {value.GetType().Name} as its icon: an icon is a UIImage or a PathMarkupData");
                }

                this.OnLookChanged();
            }
        }

        public string Label
        {
            get => m_label;
            set
            {
                m_label = value;
                m_labelView.Text = value;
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
                    this.UpdateStandIns();
                    m_owner.InvalidateIntrinsicContentSize();
                    m_owner.SetNeedsLayout();
                }
            }
        }

        /// <summary>The item's size in the look it shows now</summary>
        public CGSize IntrinsicSize
        {
            get
            {
                AJutToolbarItemSizes sizes = this.MeasureSizes();
                return new CGSize((nfloat)(m_isSmall ? sizes.SmallWidth : sizes.FullWidth), (nfloat)sizes.Height);
            }
        }

        /// <summary>Whether the item shows an icon</summary>
        public bool HasIcon => m_iconView.Image != null;

        /// <summary>
        /// Whether an item with no icon keeps an icon-sized slot before its label, so its label lines up with the labels of
        /// items that have one. Set by a vertical bar where any item has an icon; a horizontal bar never sets it.
        /// </summary>
        public bool ReservesIconSlot
        {
            get => m_reservesIconSlot;
            set
            {
                // Only the item resizes and lays out again: the bar sets this as it measures, and asking it for another
                //  layout here would lay it out again for nothing
                if (m_reservesIconSlot != value)
                {
                    m_reservesIconSlot = value;
                    m_owner.InvalidateIntrinsicContentSize();
                    m_owner.SetNeedsLayout();
                }
            }
        }

        // The icon's square, whether an icon fills it or it is kept empty to line the label up
        private bool HasIconSlot => (this.HasIcon || m_reservesIconSlot) && !this.IsCollapsed;

        /// <summary>The initials a label-only item shows once small, under Initials; null works them out from the label</summary>
        public string Initials
        {
            get => m_initials;
            set
            {
                m_initials = value;
                this.OnLookChanged();
            }
        }

        /// <summary>The least the item is across and along the bar, set by the bar as it measures</summary>
        public double MinItemSize
        {
            get => m_minItemSize;
            set
            {
                if (m_minItemSize != value)
                {
                    m_minItemSize = value;
                    m_owner.InvalidateIntrinsicContentSize();
                    m_owner.SetNeedsLayout();
                }
            }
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
                    m_owner.InvalidateIntrinsicContentSize();
                    m_owner.SetNeedsLayout();
                }
            }
        }

        // A label with no icon: when small it shrinks its label rather than losing it, into the icon column
        private bool IsLabelOnly => !this.HasIcon && this.HasLabel;

        private bool IsCollapsed => m_isSmall && this.IsLabelOnly;

        // The initials it shows once collapsed under Initials: its own, or those of its label
        private string InitialsShown => m_initials ?? AJutToolbarRules.InitialsOf(m_label);

        private bool ShrinksToInitials => m_labelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Initials;

        // The least of its text a shrunk label-only item keeps, which sets its small width: its initials, its first letter
        //  and an ellipsis (an ellipsis alone would read as the overflow button), or under Clip nothing past its padding
        private string ShrunkTextFloor => m_labelOnlyShrinkEffect switch
        {
            eToolbarLabelOnlyShrinkEffect.Initials => this.InitialsShown,
            eToolbarLabelOnlyShrinkEffect.Ellipsis => AJutToolbarRules.ShortestEllipsisOf(m_label),
            _ => null,
        };

        // The text the item shows: its label, or once collapsed under Initials, its initials
        private string ShownText => (this.IsCollapsed && this.ShrinksToInitials) ? this.InitialsShown : m_label;

        private bool HasLabel => !String.IsNullOrEmpty(m_label);

        private bool ShowsLabel => this.HasLabel && (!this.HasIcon || !m_isSmall);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// The item's widths with its label and small, and its height, from the icon size and the label's text width.
        /// Small is icon only; an item with no icon keeps its label, so its two widths are the same.
        /// </summary>
        public AJutToolbarItemSizes MeasureSizes ()
        {
            double inset = 2.0 * MobileLook.AJutToolbar.ItemPaddingHorizontal;
            bool reservesSlot = this.HasIcon || m_reservesIconSlot;
            double fullWidth = inset + this.ContentWidth(reservesSlot, m_label);
            double smallWidth = inset + (this.IsLabelOnly
                ? this.ContentWidth(false, this.ShrunkTextFloor)
                : this.ContentWidth(reservesSlot, null));

            // The height is the same in either look, so the bar never changes height as its labels go
            double contentHeight = reservesSlot ? MobileLook.AJutToolbar.IconSize : 0.0;
            if (this.HasLabel || !this.HasIcon)
            {
                contentHeight = Math.Max(contentHeight, Math.Ceiling((double)m_labelView.Font.LineHeight));
            }

            if (m_chevronView != null)
            {
                contentHeight = Math.Max(contentHeight, (double)m_chevronView.Image.Size.Height);
            }

            return new AJutToolbarItemSizes(
                Math.Max(fullWidth, m_minItemSize),
                Math.Max(smallWidth, m_minItemSize),
                Math.Max((2.0 * MobileLook.AJutToolbar.ItemPaddingVertical) + contentHeight, m_minItemSize)
            );
        }

        /// <summary>Tells the bar the item's size or priority may have changed, whether or not the item is on the bar now</summary>
        public void NotifyLayoutChanged ()
        {
            AJutToolbar toolbar = this.Toolbar;
            if (toolbar != null)
            {
                toolbar.InvalidateIntrinsicContentSize();
                toolbar.SetNeedsLayout();
            }
        }

        /// <summary>Places the icon, the label unless small, and a drop down's chevron, from the item's leading edge, centered top to bottom</summary>
        public void LayOutContent (CGRect bounds)
        {
            bool showsIcon = this.HasIcon;
            bool hasIconSlot = this.HasIconSlot;
            bool showsLabel = this.ShowsLabel;
            bool isRightToLeft = m_owner.EffectiveUserInterfaceLayoutDirection == UIUserInterfaceLayoutDirection.RightToLeft;
            double width = (double)bounds.Width;
            double centerY = (double)bounds.Height / 2.0;
            double offset = MobileLook.AJutToolbar.ItemPaddingHorizontal;
            double textEnd = width - MobileLook.AJutToolbar.ItemPaddingHorizontal
                - ((m_chevronView != null) ? (double)m_chevronView.Image.Size.Width + MobileLook.AJutToolbar.IconLabelGap : 0.0);

            m_iconView.Hidden = !showsIcon;
            if (showsIcon)
            {
                double iconSize = MobileLook.AJutToolbar.IconSize;
                m_iconView.Frame = _Place(iconSize, iconSize);
                offset += iconSize;
            }
            else if (hasIconSlot)
            {
                // An empty slot, so the label starts where the other items' labels do
                offset += MobileLook.AJutToolbar.IconSize;
            }

            m_labelView.Hidden = !showsLabel;
            if (showsLabel)
            {
                if (hasIconSlot)
                {
                    offset += MobileLook.AJutToolbar.IconLabelGap;
                }

                // The label's frame ends at the padding, so a label that does not fit is cut off or trimmed there
                string text = this.ShownText;
                if (m_labelView.Text != text)
                {
                    m_labelView.Text = text;
                }

                m_labelView.LineBreakMode = (this.IsCollapsed && (m_labelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Ellipsis))
                    ? UILineBreakMode.TailTruncation
                    : UILineBreakMode.Clip;
                double labelWidth = Math.Min(this.TextWidth(text), Math.Max(0.0, textEnd - offset));
                m_labelView.Frame = _Place(labelWidth, Math.Ceiling((double)m_labelView.Font.LineHeight));
                offset += labelWidth;
            }

            if (m_chevronView != null)
            {
                if (hasIconSlot || showsLabel)
                {
                    offset += MobileLook.AJutToolbar.IconLabelGap;
                }

                CGSize chevronSize = m_chevronView.Image.Size;
                m_chevronView.Frame = _Place((double)chevronSize.Width, (double)chevronSize.Height);
            }

            CGRect _Place (double partWidth, double partHeight)
            {
                double left = isRightToLeft ? width - offset - partWidth : offset;
                return new CGRect(left, centerY - (partHeight / 2.0), partWidth, partHeight);
            }
        }

        /// <summary>
        /// Shows the content in the button's current foreground: the label, path markup and any template image (a system
        /// symbol, say) take it; any other image shows as it is, dimmed while the item is disabled
        /// </summary>
        public void ApplyForeground (UIColor foreground)
        {
            UIColor color = foreground ?? UIColor.Label;
            m_labelView.TextColor = color;
            m_iconView.TintColor = color;
            if (m_chevronView != null)
            {
                m_chevronView.TintColor = color;
            }

            UIImage image = m_iconView.Image;
            bool isTinted = (image != null)
                && ((image.RenderingMode == UIImageRenderingMode.AlwaysTemplate)
                    || ((image.RenderingMode == UIImageRenderingMode.Automatic) && image.SymbolImage));
            m_iconView.Alpha = (m_owner.Enabled || isTinted) ? 1f : kDisabledImageOpacity;
        }

        // ===========[ Helper Methods ]===================================
        // The icon (or its empty slot), the label and the chevron, with a gap between each two that show
        private double ContentWidth (bool hasIconSlot, string text)
        {
            double width = 0.0;
            int parts = 0;
            if (hasIconSlot)
            {
                width += MobileLook.AJutToolbar.IconSize;
                ++parts;
            }

            if (!String.IsNullOrEmpty(text))
            {
                width += this.TextWidth(text);
                ++parts;
            }

            if (m_chevronView != null)
            {
                width += (double)m_chevronView.Image.Size.Width;
                ++parts;
            }

            return width + (Math.Max(0, parts - 1) * MobileLook.AJutToolbar.IconLabelGap);
        }

        private double TextWidth (string text)
        {
            if (String.IsNullOrEmpty(text))
            {
                return 0.0;
            }

            CGSize size = new NSString(text).GetSizeUsingAttributes(new UIStringAttributes { Font = m_labelView.Font });
            return Math.Ceiling((double)size.Width);
        }

        private void OnLookChanged ()
        {
            this.UpdateStandIns();
            m_owner.InvalidateIntrinsicContentSize();
            m_owner.SetNeedsLayout();
            this.NotifyLayoutChanged();
        }

        // While the label is hidden it is the item's tooltip (shown under a pointer), and it is always its accessibility
        //  label, since an item showing only its icon has no text for VoiceOver; either is left alone when the app set its own
        private void UpdateStandIns ()
        {
            string currentToolTip = m_owner.ToolTip;
            if (String.IsNullOrEmpty(currentToolTip) || (currentToolTip == m_appliedToolTip))
            {
                // Small, an item with an icon hides its label and a label-only item shrinks it, so either way the label
                //  becomes the tooltip
                bool isLabelHidden = m_isSmall && this.HasLabel;
                m_appliedToolTip = isLabelHidden ? m_label : null;
                m_owner.ToolTip = m_appliedToolTip;
            }

            string currentLabel = m_owner.AccessibilityLabel;
            if (String.IsNullOrEmpty(currentLabel) || (currentLabel == m_appliedAccessibilityLabel))
            {
                m_appliedAccessibilityLabel = this.HasLabel ? m_label : null;
                m_owner.AccessibilityLabel = m_appliedAccessibilityLabel;
            }
        }
    }
}
