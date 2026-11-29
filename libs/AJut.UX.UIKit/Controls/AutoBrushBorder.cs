namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using CoreGraphics;
    using ObjCRuntime;
    using UIKit;

    /// <summary>
    /// A container for pills, chips and badges that colors itself from its BackgroundColor: its border and the foreground
    /// of the views inside are derived from the background the way AutoBrushButton derives its resting look
    /// (<see cref="AutoBrushBorderRules.TryDerive"/>), so a pill of any color stays readable. It hosts one view,
    /// <see cref="Content"/>, inset by <see cref="Padding"/>, or a line of text through <see cref="Text"/>, and has the
    /// managed buttons' <see cref="CornerRadius"/> and <see cref="BorderThickness"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// UIKit has no foreground that views inherit, so the derived foreground is written onto the views in the content: the
    /// TextColor of every UILabel and the TintColor of every UIImageView (which colors template images, SF Symbols among
    /// them), overwriting whatever colors they had. A control inside (a button, a switch) keeps its own colors, and so does
    /// a nested AutoBrushBorder, which colors its own content. It re-derives whenever BackgroundColor, Content or Text is
    /// set. A view added deeper inside the content later is reached on the next <see cref="Rederive"/>, so call it after
    /// changing what the content holds.
    /// </para>
    /// <para>
    /// A dynamic (light/dark) background is derived once for each appearance and joined back into dynamic colors, the way
    /// AutoBrushButton derives a dynamic accent, so it follows an appearance switch with nothing to re-derive. With nothing
    /// to derive from (a null or fully transparent background) it draws no border and gives the content the theme's button
    /// text color (ButtonForeground), as WinUI3's AutoBrushBorder falls back to its Foreground. The background defaults to
    /// the AJut accent with the theme loaded, and otherwise the view's TintColor, so an untouched one shows a readable pill.
    /// </para>
    /// </remarks>
    public class AutoBrushBorder : UIView
    {
        // The managed buttons' corner and border, and the padding WinUI3's AutoBrushBorder has
        private const float kDefaultCornerRadius = 4f;
        private const float kDefaultBorderThickness = 1f;
        private const float kDefaultVerticalPadding = 2f;
        private const float kDefaultHorizontalPadding = 8f;

        // ===========[ Instance Fields ]===================================
        private nfloat m_cornerRadius = kDefaultCornerRadius;
        private nfloat m_borderThickness = kDefaultBorderThickness;
        private NSDirectionalEdgeInsets m_padding = new NSDirectionalEdgeInsets(
            kDefaultVerticalPadding,
            kDefaultHorizontalPadding,
            kDefaultVerticalPadding,
            kDefaultHorizontalPadding
        );
        private UIView m_content;
        private UILabel m_textLabel;
        private NSLayoutConstraint[] m_contentConstraints;
        private UIColor m_derivedBorder = UIColor.Clear;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AutoBrushBorder () : base(CGRect.Empty)
        {
            this.ApplyShape();

            // Setting the background derives everything else
            this.BackgroundColor = ThemedColors.Get(ThemedColorKeys.SystemAccentColor)
                ?? this.TintColor
                ?? UIColor.SystemBlue;
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native view.</summary>
        protected AutoBrushBorder (NativeHandle handle) : base(handle)
        {
            this.ApplyShape();
            this.Rederive();
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// The fill, and what the border and the content's foreground are derived from. A dynamic color is derived for
        /// light and dark both. Null or fully transparent leaves nothing to derive from: no border, and the theme's button
        /// text color for the content.
        /// </summary>
        public override UIColor BackgroundColor
        {
            get => base.BackgroundColor;
            set
            {
                base.BackgroundColor = value;
                this.Rederive();
            }
        }

        /// <summary>
        /// The one view the border hosts, inset by <see cref="Padding"/> and sized by its own content, so the border sizes
        /// to it. Setting it re-derives, which overwrites the text and icon colors inside it. Setting it takes the place of
        /// <see cref="Text"/>.
        /// </summary>
        public UIView Content
        {
            get => m_content;
            set
            {
                if (m_content == value)
                {
                    return;
                }

                // Removing a view from its superview drops the constraints between them too
                m_content?.RemoveFromSuperview();
                m_content = value;
                if (m_content != null)
                {
                    m_content.TranslatesAutoresizingMaskIntoConstraints = false;
                    this.AddSubview(m_content);
                }

                this.ArrangeContent();
                this.Rederive();
            }
        }

        /// <summary>
        /// A line of text as the content, the common pill: setting it hosts a UILabel, in the subheadline text style, as
        /// <see cref="Content"/>, and setting null takes that label away. Reads null while Content is some other view. For
        /// text with a font or line count of its own, set Content to a label instead.
        /// </summary>
        public string Text
        {
            get => this.IsShowingTextLabel ? m_textLabel.Text : null;
            set
            {
                if (value == null)
                {
                    if (this.IsShowingTextLabel)
                    {
                        this.Content = null;
                    }

                    return;
                }

                m_textLabel ??= new UILabel
                {
                    Font = UIFont.GetPreferredFontForTextStyle(UIFontTextStyle.Subheadline),
                    AdjustsFontForContentSizeCategory = true,
                };
                m_textLabel.Text = value;
                this.Content = m_textLabel;
            }
        }

        /// <summary>The corner radius, in points. Defaults to 4, as the managed buttons' does.</summary>
        public nfloat CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.ApplyShape();
            }
        }

        /// <summary>The border's thickness, in points. Defaults to 1, as the managed buttons' does.</summary>
        public nfloat BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.ApplyShape();
            }
        }

        /// <summary>
        /// The room between the border and its content, in points, with leading and trailing following the layout
        /// direction. Defaults to 8 on the leading and trailing sides and 2 on the top and bottom, as WinUI3's does.
        /// </summary>
        public NSDirectionalEdgeInsets Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.ArrangeContent();
            }
        }

        private bool IsShowingTextLabel => (m_textLabel != null) && (m_content == m_textLabel);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Derives the border and the foreground from BackgroundColor again, and writes the foreground onto every label and
        /// image view in the content. Setting BackgroundColor, Content or Text runs it already; call it after adding or
        /// replacing views deeper inside the content.
        /// </summary>
        public void Rederive ()
        {
            // How the foreground reaches the content: WinUI3 inherits Foreground from a ContentPresenter down to every
            // TextBlock and icon inside it, which is how its AutoBrushBorder colors content of any depth. UIKit has no such
            // inheritance for text. A UILabel's textColor is its own, labelColor by default whatever its superview is. The
            // one color UIKit does pass down is tintColor, which reaches every subview that has not set its own and colors
            // template images (SF Symbols among them), but never a label's text. Setting this view's TintColor would color
            // the icons and not the text, and would also retint any control inside (a system button's title), whose colors
            // are a choice of its own.
            //
            // So the derived color is written onto the views themselves: TextColor on each UILabel and TintColor on each
            // UIImageView, walking the content tree. The walk stops at a UIControl, whose insides are its own (the way
            // StockControlTint's walk treats them), and at a nested AutoBrushBorder, which colors its own content from its
            // own background. The cost is that a view added deeper inside later is not reached until the next Rederive:
            // UIKit tells a view only about its direct subviews (didAddSubview), so there is no hook for a deeper change,
            // and the app calls Rederive. That suits what a pill holds, a label and an icon or two. A large tree that
            // changes often is better off setting its colors where it is built.
            //
            // A dynamic background is resolved for each appearance and derived separately, then the pairs are joined back
            // into dynamic colors, as AutoBrushButton does with a dynamic accent. A label's TextColor and an image view's
            // TintColor take a UIColor, so they follow the appearance on their own; the border is a CGColor, resolved in
            // LayoutSubviews.
            UIColor fallbackForeground = ThemedColors.Get(ThemedColorKeys.ButtonForeground) ?? UIColor.Label;
            SurfaceStateColors light = _DeriveFor(this.BackgroundColor, fallbackForeground, UIUserInterfaceStyle.Light);
            SurfaceStateColors dark = _DeriveFor(this.BackgroundColor, fallbackForeground, UIUserInterfaceStyle.Dark);

            m_derivedBorder = UIColorXT.FromLightDark(light.Border.ToUIColor(), dark.Border.ToUIColor());
            UIColor foreground = UIColorXT.FromLightDark(light.Foreground.ToUIColor(), dark.Foreground.ToUIColor());
            if (m_content != null)
            {
                ApplyForeground(m_content, foreground);
            }

            this.SetNeedsLayout();

            static SurfaceStateColors _DeriveFor (UIColor background, UIColor fallbackForeground, UIUserInterfaceStyle style)
            {
                if (background != null)
                {
                    ColorArgb resolved = background.ToColorArgb(style);
                    if (AutoBrushBorderRules.TryDerive([resolved], out SurfaceStateColors derived))
                    {
                        return derived;
                    }
                }

                // Nothing to derive from: a see-through border, and the theme's button text
                return new SurfaceStateColors(default, fallbackForeground.ToColorArgb(style), default);
            }
        }

        public override void LayoutSubviews ()
        {
            base.LayoutSubviews();

            // A layer border is a CGColor, which freezes a dynamic color, so it is resolved here: UIKit calls
            // LayoutSubviews again whenever the appearance (light/dark) changes.
            this.Layer.BorderColor = m_derivedBorder.GetResolvedColor(this.TraitCollection).CGColor;
        }

        // ===========[ Helper Methods ]===================================
        private void ApplyShape ()
        {
            this.Layer.CornerRadius = m_cornerRadius;
            this.Layer.BorderWidth = m_borderThickness;
        }

        private void ArrangeContent ()
        {
            if (m_contentConstraints != null)
            {
                NSLayoutConstraint.DeactivateConstraints(m_contentConstraints);
                m_contentConstraints = null;
            }

            if (m_content == null)
            {
                return;
            }

            m_contentConstraints = new[]
            {
                m_content.TopAnchor.ConstraintEqualTo(this.TopAnchor, m_padding.Top),
                m_content.LeadingAnchor.ConstraintEqualTo(this.LeadingAnchor, m_padding.Leading),
                m_content.BottomAnchor.ConstraintEqualTo(this.BottomAnchor, -m_padding.Bottom),
                m_content.TrailingAnchor.ConstraintEqualTo(this.TrailingAnchor, -m_padding.Trailing),
            };
            NSLayoutConstraint.ActivateConstraints(m_contentConstraints);
        }

        private static void ApplyForeground (UIView view, UIColor foreground)
        {
            if ((view is UIControl) || (view is AutoBrushBorder))
            {
                return;
            }

            if (view is UILabel label)
            {
                label.TextColor = foreground;
            }
            else if (view is UIImageView image)
            {
                image.TintColor = foreground;
            }

            foreach (UIView child in view.Subviews)
            {
                ApplyForeground(child, foreground);
            }
        }
    }
}
