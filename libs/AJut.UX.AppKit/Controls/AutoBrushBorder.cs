namespace AJut.UX.Controls
{
    using System;
    using System.Threading;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using CoreAnimation;
    using CoreGraphics;
    using ObjCRuntime;

    /// <summary>
    /// A container that colors itself from its background, for pills, chips and badges: the border color and the color of
    /// the text and icons inside are derived from <see cref="BackgroundColor"/> the way AutoBrushButton derives its resting
    /// look (<see cref="AutoBrushBorderRules.TryDerive"/>), so a pill of any color stays readable. It hosts one
    /// <see cref="Content"/> view, or a single label through <see cref="Text"/>, inside its <see cref="Padding"/>, with
    /// the managed buttons' <see cref="CornerRadius"/> and <see cref="BorderThickness"/>.
    /// </summary>
    /// <remarks>
    /// AppKit has no foreground that a view's subviews inherit, so the derived color is set on the views in the content:
    /// the TextColor of every NSTextField and the ContentTintColor of every NSImageView (which tints template images, such
    /// as SF Symbols). Whatever those were set to before is overwritten. A nested AutoBrushBorder is left to color its own
    /// content. A view added deeper inside the content later is reached on the next re-derive: when the border moves into
    /// a window, when its background, foreground or content changes, or on a call to <see cref="Rederive"/>.
    ///
    /// The derived text color follows light and dark, and the AJut theme loading or unloading, by itself: it is a dynamic
    /// color that derives again under whatever appearance the text is drawn in. The border and the background are layer
    /// colors, pushed each time the view updates its layer, which it does whenever its appearance changes or a theme loads.
    ///
    /// With nothing to derive from (a null background, or one fully transparent under the current appearance) it draws no
    /// border, and the content takes <see cref="Foreground"/>, the themed button text color by default.
    ///
    /// The content is pinned inside the padding and the border by auto layout, with its
    /// TranslatesAutoresizingMaskIntoConstraints turned off, so the border takes its size from the content: a label's
    /// intrinsic size, or the views a stack view arranges.
    /// </remarks>
    public class AutoBrushBorder : NSView
    {
        private const double kDefaultCornerRadius = 4.0;
        private const double kDefaultBorderThickness = 1.0;
        private const double kDefaultPaddingX = 8.0;
        private const double kDefaultPaddingY = 2.0;

        private readonly ColorArgb[] m_backgroundSample = new ColorArgb[1];
        private NSColor m_backgroundColor = ThemedColors.Get(ThemedColorKeys.AutoBrushButton_Accent);
        private NSColor m_foreground = ThemedColors.Get(ThemedColorKeys.BrushButton_NormalForeground);
        private NSColor m_contentForeground;
        private double m_cornerRadius = kDefaultCornerRadius;
        private double m_borderThickness = kDefaultBorderThickness;
        private NSEdgeInsets m_padding = new NSEdgeInsets((nfloat)kDefaultPaddingY, (nfloat)kDefaultPaddingX, (nfloat)kDefaultPaddingY, (nfloat)kDefaultPaddingX);
        private NSView m_content;
        private NSTextField m_textLabel;
        private NSLayoutConstraint m_topInset;
        private NSLayoutConstraint m_leftInset;
        private NSLayoutConstraint m_bottomInset;
        private NSLayoutConstraint m_rightInset;

        // ===========[ Setup/Construction/Teardown ]===========================
        public AutoBrushBorder ()
        {
            this.WantsLayer = true;
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native view whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls: the native view keeps the layer and content it has.
        /// None of its managed state survives a dispose, so a call that needs that state can still fail: dispose it only
        /// once AppKit is done with it.
        /// </summary>
        protected AutoBrushBorder (NativeHandle handle) : base(handle)
        {
        }

        // ===========[ Properties ]============================================
        /// <summary>Top-left origin, which is what every AJut layout assumes</summary>
        public override bool IsFlipped => true;

        /// <summary>The layer colors are pushed in UpdateLayer, so AppKit calls that instead of DrawRect</summary>
        public override bool WantsUpdateLayer => true;

        /// <summary>
        /// The color the border fills with, and derives its border color and its content's text color from. By default
        /// the AutoBrushButton accent: the AJut accent with the theme loaded, and the system accent color without it. Null,
        /// or a fully transparent color, leaves nothing to derive from: no border, and the content takes
        /// <see cref="Foreground"/>. A dynamic color is resolved for each appearance it is shown in.
        /// </summary>
        public NSColor BackgroundColor
        {
            get => m_backgroundColor;
            set
            {
                m_backgroundColor = value;
                m_contentForeground = null;
                this.Rederive();
            }
        }

        /// <summary>
        /// The color the content's text and icons take when there is nothing to derive from (see
        /// <see cref="BackgroundColor"/>). By default, and when set to null, the themed button text color, the one
        /// BrushButton's NormalForeground starts as.
        /// </summary>
        public NSColor Foreground
        {
            get => m_foreground;
            set
            {
                m_foreground = value ?? ThemedColors.Get(ThemedColorKeys.BrushButton_NormalForeground);
                m_contentForeground = null;
                this.Rederive();
            }
        }

        /// <summary>Corner radius of the background and the border in points</summary>
        public double CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.NeedsDisplay = true;
            }
        }

        /// <summary>Border width in points, drawn inside the bounds. The content sits inside it.</summary>
        public double BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.UpdateContentInsets();
                this.NeedsDisplay = true;
            }
        }

        /// <summary>Space between the border and the content</summary>
        public NSEdgeInsets Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.UpdateContentInsets();
            }
        }

        /// <summary>
        /// The one view the border hosts, pinned inside the padding by auto layout, or null for none. Its text and icons
        /// take the derived color (see the class remarks). Setting it removes the view it replaces from the border.
        /// </summary>
        public NSView Content
        {
            get => m_content;
            set => this.SetContent(value);
        }

        /// <summary>
        /// Text shown as the content, on a label the border makes: the common pill. Setting it while the content is some
        /// other view replaces that view with the label. Null when the content is not the border's own label.
        /// </summary>
        public string Text
        {
            get => m_textLabel?.StringValue;
            set
            {
                if (m_textLabel != null)
                {
                    m_textLabel.StringValue = value ?? String.Empty;
                    return;
                }

                m_textLabel = NSTextField.CreateLabel(value ?? String.Empty);
                m_textLabel.Alignment = NSTextAlignment.Center;
                this.SetContent(m_textLabel);
            }
        }

        /// <summary>The label <see cref="Text"/> shows on, for styling its font; null while the content is some other view</summary>
        public NSTextField TextLabel => m_textLabel;

        /// <summary>None of its own with content, which sizes the border through its constraints; with none, just the padding and border</summary>
        public override CGSize IntrinsicContentSize
        {
            get
            {
                if (m_content != null)
                {
                    return new CGSize(NSView.NoIntrinsicMetric, NSView.NoIntrinsicMetric);
                }

                return new CGSize(
                    (nfloat)((double)m_padding.Left + (double)m_padding.Right + (2.0 * m_borderThickness)),
                    (nfloat)((double)m_padding.Top + (double)m_padding.Bottom + (2.0 * m_borderThickness))
                );
            }
        }

        // The text color handed to the content, made again only once the background or the foreground changes
        private NSColor ContentForeground => m_contentForeground ??= this.BuildContentForeground();

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Sets the derived text color on every text and image view in the content again, and redraws the border. For a
        /// view added deeper inside the content after the border last re-derived, which it has no way of hearing about.
        /// </summary>
        public void Rederive ()
        {
            this.ApplyContentForeground();
            this.NeedsDisplay = true;
        }

        public override void UpdateLayer ()
        {
            CALayer layer = this.Layer;
            if (layer == null)
            {
                return;
            }

            // AppKit makes this view's appearance the drawing appearance around UpdateLayer, so the background resolves
            //  here to what this view shows, and the CGColors taken from it are right for it (see ThemedView)
            layer.BackgroundColor = m_backgroundColor?.CGColor;
            if (TryDeriveNow(m_backgroundColor, m_backgroundSample, out SurfaceStateColors derived))
            {
                layer.BorderColor = derived.Border.ToNSColor().CGColor;
                layer.BorderWidth = (nfloat)m_borderThickness;
            }
            else
            {
                layer.BorderColor = null;
                layer.BorderWidth = (nfloat)0.0;
            }

            layer.CornerRadius = (nfloat)m_cornerRadius;
        }

        public override void ViewDidChangeEffectiveAppearance ()
        {
            base.ViewDidChangeEffectiveAppearance();
            this.NeedsDisplay = true;
        }

        // Moving into a window is the last chance to reach views added deep inside the content since the last re-derive
        //  before anyone sees them
        public override void ViewDidMoveToWindow ()
        {
            base.ViewDidMoveToWindow();
            if (this.Window != null)
            {
                this.ApplyContentForeground();
            }
        }

        // The content taken out some other way than through Content (RemoveFromSuperview on it) is forgotten too, so the
        //  border does not keep coloring a view it no longer hosts. AppKit drops the inset constraints with it.
        public override void WillRemoveSubview (NSView subview)
        {
            base.WillRemoveSubview(subview);
            if (ReferenceEquals(subview, m_content))
            {
                this.ForgetContent();
            }
        }

        // ===========[ Helper Methods ]========================================
        private void SetContent (NSView content)
        {
            if (ReferenceEquals(content, m_content))
            {
                return;
            }

            // Removing it forgets it, through WillRemoveSubview
            m_content?.RemoveFromSuperview();

            m_content = content;
            if (content != null)
            {
                content.TranslatesAutoresizingMaskIntoConstraints = false;
                this.AddSubview(content);

                m_topInset = content.TopAnchor.ConstraintEqualTo(this.TopAnchor);
                m_leftInset = content.LeftAnchor.ConstraintEqualTo(this.LeftAnchor);
                m_bottomInset = this.BottomAnchor.ConstraintEqualTo(content.BottomAnchor);
                m_rightInset = this.RightAnchor.ConstraintEqualTo(content.RightAnchor);
                this.UpdateContentInsets();
                NSLayoutConstraint.ActivateConstraints(new[] { m_topInset, m_leftInset, m_bottomInset, m_rightInset });
                this.ApplyContentForeground();
            }

            this.InvalidateIntrinsicContentSize();
        }

        private void ForgetContent ()
        {
            if (ReferenceEquals(m_content, m_textLabel))
            {
                m_textLabel = null;
            }

            m_content = null;
            m_topInset = null;
            m_leftInset = null;
            m_bottomInset = null;
            m_rightInset = null;
            this.InvalidateIntrinsicContentSize();
        }

        private void UpdateContentInsets ()
        {
            this.InvalidateIntrinsicContentSize();
            if (m_topInset == null)
            {
                return;
            }

            m_topInset.Constant = (nfloat)((double)m_padding.Top + m_borderThickness);
            m_leftInset.Constant = (nfloat)((double)m_padding.Left + m_borderThickness);
            m_bottomInset.Constant = (nfloat)((double)m_padding.Bottom + m_borderThickness);
            m_rightInset.Constant = (nfloat)((double)m_padding.Right + m_borderThickness);
        }

        private NSColor BuildContentForeground ()
        {
            return (m_backgroundColor == null) ? m_foreground : new DerivedForeground(m_backgroundColor, m_foreground).Create();
        }

        private void ApplyContentForeground ()
        {
            // How the derived color reaches the content: WinUI3's AutoBrushBorder sets it as the Foreground of its content
            //  presenter, and every TextBlock and icon inside inherits it. AppKit has no inherited foreground; each text
            //  and image view holds its own color. So the border walks its content and sets the color on each NSTextField
            //  (TextColor) and NSImageView (ContentTintColor, which only tints template images, SF Symbols among them).
            //  The cost is that it overwrites whatever color those views had, and reaches only the views that are there
            //  when it walks, hence Rederive.
            //
            // The color set is a dynamic NSColor (colorWithName:dynamicProvider:), not the derived color itself. AppKit
            //  calls a dynamic color's provider each time the color is used, under the appearance it is being drawn in, so
            //  each label derives its color at draw time under its own appearance, the same way AutoBrushButton derives
            //  its palette at draw time. That is what makes light and dark, a window with an appearance of its own, and
            //  the AJut theme loading or unloading (which only marks every view for redisplay) all come out right with no
            //  hook of the border's own. The alternatives were worse: setting a fixed derived color whenever the
            //  appearance changes misses theme loads, which raise no appearance change, and setting it from UpdateLayer,
            //  where the appearance is known, changes subviews while AppKit is partway through displaying them.
            //  https://developer.apple.com/documentation/appkit/nscolor/init(name:dynamicprovider:)
            //
            // When there is no background at all there is nothing to derive, so the content takes Foreground directly.
            if (m_content != null)
            {
                ApplyForegroundTo(m_content, this.ContentForeground);
            }
        }

        private static void ApplyForegroundTo (NSView view, NSColor foreground)
        {
            switch (view)
            {
                // A nested border colors its own content from its own background
                case AutoBrushBorder _:
                    return;

                case NSTextField textField:
                    textField.TextColor = foreground;
                    break;

                case NSImageView imageView:
                    imageView.ContentTintColor = foreground;
                    break;
            }

            foreach (NSView subview in view.Subviews)
            {
                ApplyForegroundTo(subview, foreground);
            }
        }

        // Resolves the background under the current drawing appearance, so it is only called while drawing, or from a
        //  dynamic color's provider under the appearance it was asked about. A color with no sRGB form (a pattern) is
        //  treated as nothing to derive from.
        private static bool TryDeriveNow (NSColor background, ColorArgb[] sample, out SurfaceStateColors derived)
        {
            if ((background == null) || !background.TryToColorArgb(out sample[0]))
            {
                derived = default;
                return false;
            }

            return AutoBrushBorderRules.TryDerive(sample, out derived);
        }

        // ===========[ Subclasses/structs ]====================================
        // The provider behind the content's dynamic text color, held through a named instance method rather than a lambda
        //  capture. It holds the colors it derives from and never the border: the labels inside the border hold the color,
        //  so a reference back to the border would be a cycle through native code, keeping the border alive after it is
        //  gone from its window.
        private sealed class DerivedForeground
        {
            private static int g_nextColorId;

            private readonly object m_lock = new object();
            private readonly ColorArgb[] m_sample = new ColorArgb[1];
            private readonly NSColor m_background;
            private readonly NSColor m_fallback;
            private NSColor m_resolved;

            public DerivedForeground (NSColor background, NSColor fallback)
            {
                m_background = background;
                m_fallback = fallback;
            }

            // Each one is named on its own, so a view handed a new one never takes it for the one it already has
            public NSColor Create () => NSColor.GetColor($"AJut_AutoBrushBorder_Foreground_{Interlocked.Increment(ref g_nextColorId)}", this.Provide);

            // The appearance asked about is made the drawing appearance while deriving, rather than trusting it already
            //  is, since the background is itself usually a dynamic color and resolves under the drawing appearance
            private NSColor Provide (NSAppearance appearance)
            {
                lock (m_lock)
                {
                    if (appearance != null)
                    {
                        appearance.PerformAsCurrentDrawingAppearance(this.ResolveUnderAppearance);
                    }
                    else
                    {
                        this.ResolveUnderAppearance();
                    }

                    return m_resolved;
                }
            }

            private void ResolveUnderAppearance ()
            {
                m_resolved = TryDeriveNow(m_background, m_sample, out SurfaceStateColors derived)
                    ? derived.Foreground.ToNSColor()
                    : m_fallback;
            }
        }
    }
}
