namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using CoreGraphics;
    using Foundation;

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

        /// <summary>The item's width with its label and when small, and its height, which is the same either way</summary>
        AJutToolbarItemSizes MeasureSizes ();
    }

    /// <summary>An AJutToolbar item's natural size, in points: its width with its label and when small (icon only), and its height, which is the same either way</summary>
    internal readonly record struct AJutToolbarItemSizes (double FullWidth, double SmallWidth, double Height);

    /// <summary>
    /// The part of an AJutToolbar item every button kind shares: the bar it is on, its icon, label and priority, which
    /// look it shows (icon and label, icon only, or label only), its natural sizes in each look, how it draws its content,
    /// and the label standing in as its tooltip.
    /// </summary>
    /// <remarks>
    /// The item draws its own content (icon, then label, then a drop down's chevron, from its leading edge), so both looks'
    /// sizes are worked out from the icon size and the label's text width, with nothing switched to measure. Sizes are
    /// desktop sizes: a 16 point icon, as WinUI3's and WPF's toolbars draw, rather than MobileLook's 20 point touch icon.
    /// The rest of MobileLook.AJutToolbar (item padding, the gap, separator sizes) is the same on every stack.
    ///
    /// The bar is held weakly. The item is the bar's subview, so AppKit holds it natively for as long as it is on the bar,
    /// which keeps its managed peer alive too; a strong reference from there back to the bar would tie the two into a
    /// cycle the GC never breaks.
    /// </remarks>
    internal sealed class AJutToolbarItemCore
    {
        /// <summary>The icon's square, in points: a desktop icon, the size WinUI3's and WPF's toolbars draw</summary>
        internal const double kIconSize = 16.0;

        /// <summary>An item's corner, the corner every AJut button has, rather than PopupMenuButton's own for the drop downs</summary>
        internal const double kCornerRadius = 4.0;

        // The chevron as AppKit's PopupMenuButton draws its own: 8 points wide, half as tall
        private const double kChevronWidth = 8.0;
        private const double kChevronThickness = 1.5;

        // How a non template image draws while its item is disabled, as AppKit's own buttons dim theirs
        private const double kDisabledImageOpacity = 0.5;

        private readonly AJutButton m_owner;
        private readonly bool m_hasChevron;
        private WeakReference<AJutToolbar> m_toolbar;
        private object m_icon;
        private NSImage m_iconImage;
        private PathMarkupData m_iconPath;
        private NSBezierPath m_fittedIconPath;
        private string m_label;
        private int m_priority;
        private bool m_isSmall;
        private bool m_reservesIconSlot;

        // The tooltip this core set, so a tooltip the app set is told apart and left alone
        private string m_appliedToolTip;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="owner">The item: an AJutToolbarButton, AJutToolbarRepeatButton, AJutToolbarToggleButton or AJutToolbarDropDownButton, or the bar's overflow button</param>
        /// <param name="hasChevron">True for a drop down, which draws a chevron after its label</param>
        public AJutToolbarItemCore (AJutButton owner, bool hasChevron)
        {
            m_owner = owner;
            m_hasChevron = hasChevron;
            owner.IsGhost = true;
            owner.IsSymbolColored = true;
        }

        // ===========[ Properties ]===================================
        /// <summary>The bar the item is on, or null</summary>
        public AJutToolbar Toolbar
        {
            get => (m_toolbar != null) && m_toolbar.TryGetTarget(out AJutToolbar toolbar) ? toolbar : null;
            set => m_toolbar = (value != null) ? new WeakReference<AJutToolbar>(value) : null;
        }

        /// <summary>The icon as it was given: an NSImage, a PathMarkupData, or null</summary>
        public object Icon
        {
            get => m_icon;
            set
            {
                m_icon = value;
                m_iconImage = value as NSImage;
                m_iconPath = value as PathMarkupData;
                m_fittedIconPath = null;
                if ((value != null) && (m_iconImage == null) && (m_iconPath == null))
                {
                    Logger.LogError($"{m_owner.GetType().Name} cannot show a {value.GetType().Name} as its icon: an icon is an NSImage or a PathMarkupData");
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
                    this.UpdateToolTip();
                    m_owner.InvalidateIntrinsicContentSize();
                    m_owner.NeedsDisplay = true;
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

        /// <summary>Whether the item shows an icon: an image, or path markup with something in it</summary>
        public bool HasIcon => (m_iconImage != null) || ((m_iconPath != null) && !m_iconPath.Bounds.IsEmpty);

        /// <summary>
        /// Whether an item with no icon keeps an icon-sized slot before its label, so its label lines up with the labels of
        /// items that have one. Set by a vertical bar where any item has an icon; a horizontal bar never sets it.
        /// </summary>
        public bool ReservesIconSlot
        {
            get => m_reservesIconSlot;
            set
            {
                // Only the item redraws and resizes: the bar sets this as it measures, and asking it for another layout here
                //  would lay it out again for nothing
                if (m_reservesIconSlot != value)
                {
                    m_reservesIconSlot = value;
                    m_owner.InvalidateIntrinsicContentSize();
                    m_owner.NeedsDisplay = true;
                }
            }
        }

        // The icon's square, whether an icon fills it or it is kept empty to line the label up
        private bool HasIconSlot => this.HasIcon || m_reservesIconSlot;

        private bool HasLabel => !String.IsNullOrEmpty(m_label);

        private double Inset => m_owner.BorderThickness + MobileLook.AJutToolbar.ItemPaddingHorizontal;

        private double InsetVertical => m_owner.BorderThickness + MobileLook.AJutToolbar.ItemPaddingVertical;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// The item's widths with its label and small, and its height, from the icon size and the label's text width.
        /// Small is icon only; an item with no icon keeps its label, so its two widths are the same.
        /// </summary>
        public AJutToolbarItemSizes MeasureSizes ()
        {
            double fullWidth = (2.0 * this.Inset) + this.ContentWidth(showsLabel: this.HasLabel || !this.HasIcon);
            double smallWidth = (2.0 * this.Inset) + this.ContentWidth(showsLabel: !this.HasIcon);

            // The height is the same in either look, so the bar never changes height as its labels go
            double contentHeight = 0.0;
            if (this.HasIconSlot)
            {
                contentHeight = kIconSize;
            }

            if (this.HasLabel || !this.HasIcon)
            {
                contentHeight = Math.Max(contentHeight, this.LineHeight());
            }

            if (m_hasChevron)
            {
                contentHeight = Math.Max(contentHeight, kChevronWidth / 2.0);
            }

            return new AJutToolbarItemSizes(fullWidth, smallWidth, (2.0 * this.InsetVertical) + contentHeight);
        }

        /// <summary>Tells the bar the item's size or priority may have changed, whether or not the item is on the bar now</summary>
        public void NotifyLayoutChanged ()
        {
            AJutToolbar toolbar = this.Toolbar;
            if (toolbar != null)
            {
                toolbar.InvalidateIntrinsicContentSize();
                toolbar.NeedsLayout = true;
            }
        }

        /// <summary>
        /// Draws the item's content in the state's foreground, from its leading edge: the icon, the label unless small, and a
        /// drop down's chevron. Path markup fills in the foreground, and so does a template image (as AppKit tints a template
        /// image in a stock button); any other image draws as it is, dimmed while the item is disabled.
        /// </summary>
        public void DrawContent (CGRect bounds, NSColor foreground)
        {
            bool showsIcon = this.HasIcon;
            bool hasIconSlot = this.HasIconSlot;
            bool showsLabel = !showsIcon || (!m_isSmall && this.HasLabel);
            double left = this.Inset;
            double centerY = (double)bounds.Height / 2.0;

            // 1. The icon, in its square
            if (showsIcon)
            {
                var iconRect = new CGRect(left, centerY - (kIconSize / 2.0), kIconSize, kIconSize);
                if (m_iconImage != null)
                {
                    DrawImage(m_iconImage, iconRect, foreground, m_owner.Enabled ? 1.0 : kDisabledImageOpacity);
                }
                else
                {
                    this.DrawIconPath(iconRect, foreground);
                }

                left += kIconSize;
            }
            else if (hasIconSlot)
            {
                // An empty slot, so the label starts where the other items' labels do
                left += kIconSize;
            }

            // 2. The label
            if (showsLabel && this.HasLabel)
            {
                if (hasIconSlot)
                {
                    left += MobileLook.AJutToolbar.IconLabelGap;
                }

                NSAttributedString label = this.MakeLabel(foreground);
                label.DrawAtPoint(new CGPoint(left, centerY - ((double)label.Size.Height / 2.0)));
                left += Math.Ceiling((double)label.Size.Width);
            }

            // 3. A drop down's chevron, downward. This view is flipped, so a smaller y is higher up.
            if (m_hasChevron)
            {
                if (hasIconSlot || (showsLabel && this.HasLabel))
                {
                    left += MobileLook.AJutToolbar.IconLabelGap;
                }

                double halfHeight = kChevronWidth / 4.0;
                var chevron = new NSBezierPath
                {
                    LineWidth = (nfloat)kChevronThickness,
                    LineCapStyle = NSLineCapStyle.Round,
                    LineJoinStyle = NSLineJoinStyle.Round,
                };
                chevron.MoveTo(new CGPoint(left, centerY - halfHeight));
                chevron.LineTo(new CGPoint(left + (kChevronWidth / 2.0), centerY + halfHeight));
                chevron.LineTo(new CGPoint(left + kChevronWidth, centerY - halfHeight));
                foreground.SetStroke();
                chevron.Stroke();
            }
        }

        /// <summary>
        /// Draws an image into a square, fitted inside it at its own aspect: a template image filled in
        /// <paramref name="tint"/>, the way AppKit tints a template image in a stock control, and any other image as it is.
        /// </summary>
        /// <remarks>
        /// A template image is only an alpha mask, so it is drawn into a transparency layer and the tint is filled over it
        /// with source atop, which keeps the tint only where the image drew. The layer keeps the fill from landing on
        /// anything already drawn under the icon.
        /// </remarks>
        internal static void DrawImage (NSImage image, CGRect square, NSColor tint, double opacity)
        {
            CGRect rect = FitInside(image.Size, square);
            if (rect.IsEmpty)
            {
                return;
            }

            if (!image.Template)
            {
                image.Draw(rect, CGRect.Empty, NSCompositingOperation.SourceOver, (nfloat)opacity, true, null);
                return;
            }

            NSGraphicsContext context = NSGraphicsContext.CurrentContext;
            context.SaveGraphicsState();
            CGContext cg = context.CGContext;
            cg.BeginTransparencyLayer(rect, null);
            image.Draw(rect, CGRect.Empty, NSCompositingOperation.SourceOver, 1, true, null);
            context.CompositingOperation = NSComposite.SourceAtop;
            tint.SetFill();
            NSBezierPath.FillRect(rect);
            cg.EndTransparencyLayer();
            context.RestoreGraphicsState();
        }

        // ===========[ Helper Methods ]===================================
        // The image's size fitted inside the square at its own aspect, centered; an image with no size fills the square
        private static CGRect FitInside (CGSize imageSize, CGRect square)
        {
            if ((imageSize.Width <= 0) || (imageSize.Height <= 0))
            {
                return square;
            }

            double scale = Math.Min((double)square.Width / (double)imageSize.Width, (double)square.Height / (double)imageSize.Height);
            double width = (double)imageSize.Width * scale;
            double height = (double)imageSize.Height * scale;
            return new CGRect(
                (double)square.X + (((double)square.Width - width) / 2.0),
                (double)square.Y + (((double)square.Height - height) / 2.0),
                width,
                height
            );
        }

        // The icon (or its empty slot), the label and the chevron, with a gap between each two that show
        private double ContentWidth (bool showsLabel)
        {
            double width = 0.0;
            int parts = 0;
            if (this.HasIconSlot)
            {
                width += kIconSize;
                ++parts;
            }

            if (showsLabel && this.HasLabel)
            {
                width += Math.Ceiling((double)this.MakeLabel(NSColor.Black).Size.Width);
                ++parts;
            }

            if (m_hasChevron)
            {
                width += kChevronWidth;
                ++parts;
            }

            return width + (Math.Max(0, parts - 1) * MobileLook.AJutToolbar.IconLabelGap);
        }

        private double LineHeight ()
        {
            NSFont font = m_owner.TitleFont;
            return Math.Ceiling((double)(font.Ascender - font.Descender + font.Leading));
        }

        private NSAttributedString MakeLabel (NSColor foreground)
        {
            return new NSAttributedString(m_label ?? String.Empty, new NSStringAttributes { Font = m_owner.TitleFont, ForegroundColor = foreground });
        }

        // Path markup fitted uniformly into the icon's square once per square, and filled. The view is flipped, so y-down
        //  path data draws the right way up.
        private void DrawIconPath (CGRect square, NSColor foreground)
        {
            if (m_fittedIconPath == null)
            {
                PathFit fit = PathFit.Compute(m_iconPath.Bounds, kIconSize, kIconSize, ePathStretch.Uniform);
                m_fittedIconPath = m_iconPath.ToBezierPath(fit);
            }

            NSGraphicsContext context = NSGraphicsContext.CurrentContext;
            context.SaveGraphicsState();
            var offset = new NSAffineTransform();
            offset.Translate(square.X, square.Y);
            offset.Concat();
            foreground.SetFill();
            m_fittedIconPath.Fill();
            context.RestoreGraphicsState();
        }

        private void OnLookChanged ()
        {
            this.UpdateToolTip();
            m_owner.InvalidateIntrinsicContentSize();
            m_owner.NeedsDisplay = true;
            this.NotifyLayoutChanged();
        }

        // While the label is hidden it is the item's tooltip; a tooltip the app set is left alone
        private void UpdateToolTip ()
        {
            string current = m_owner.ToolTip;
            if (String.IsNullOrEmpty(current) || (current == m_appliedToolTip))
            {
                bool isLabelHidden = m_isSmall && this.HasIcon && this.HasLabel;
                m_appliedToolTip = isLabelHidden ? m_label : null;
                m_owner.ToolTip = m_appliedToolTip;
            }
        }
    }
}
