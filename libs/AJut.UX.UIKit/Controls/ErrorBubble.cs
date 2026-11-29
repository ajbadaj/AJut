namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using CoreGraphics;
    using Foundation;
    using UIKit;

    // ===========[ ErrorBubble ]================================================
    // The message behind a control's warning glyph, for a finger. A pointer shows that message as the glyph's tooltip
    // (UIToolTipInteraction), but UIKit shows tooltips only under a pointer: on a touch screen, a tap or a long press on
    // the glyph shows nothing. So a long press on the glyph shows the message in this bubble instead, as Android's long
    // press tooltip does. NumericEditor and DateTimeEditIngressControl share it, in NumericEditor's tooltip keys and
    // sizes, so the two read the same.
    //
    // The bubble is the text in a rounded, outlined fill. It goes in the window, over everything, above the glyph
    // (below it when there's no room above), kept inside the safe area. It takes no touches, so a touch under it carries
    // on as usual, VoiceOver skips it (the glyph already reads the message), and it takes itself away after
    // ErrorBubbleDuration. The border is a CGColor, resolved for the appearance it is shown in, which it lives too
    // briefly to see change.
    internal sealed class ErrorBubble : UIView
    {
        private const float kScreenMargin = 8f;

        private readonly UILabel m_text;

        // ===========[ Setup/Construction/Teardown ]===================================
        private ErrorBubble (string message, UITraitCollection traits) : base(CGRect.Empty)
        {
            this.UserInteractionEnabled = false;
            this.AccessibilityElementsHidden = true;
            UIColor border = ThemedColors.Get(MobileLook.NumericEditor.ErrorBubbleBorder) ?? UIColor.Separator;
            this.BackgroundColor = ThemedColors.Get(MobileLook.NumericEditor.ErrorBubbleBackground)
                ?? UIColor.SecondarySystemBackground;
            this.Layer.CornerRadius = MobileLook.NumericEditor.ErrorBubbleCornerRadius;
            this.Layer.BorderWidth = MobileLook.NumericEditor.BorderThickness;
            this.Layer.BorderColor = border.GetResolvedColor(traits).CGColor;

            m_text = new UILabel
            {
                Text = message,
                Lines = 0,
                Font = UIFont.PreferredFootnote,
                TextColor = ThemedColors.Get(MobileLook.NumericEditor.ErrorBubbleText) ?? UIColor.Label,
            };

            this.AddSubview(m_text);
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Shows <paramref name="message"/> in a bubble over <paramref name="glyph"/>, in the glyph's window, and returns
        /// it so the caller can take it away early; null, showing nothing, when the glyph is in no window or there is no
        /// message
        /// </summary>
        public static ErrorBubble ShowOver (UIView glyph, string message)
        {
            UIWindow window = glyph.Window;
            if ((window == null) || (message == null))
            {
                return null;
            }

            var bubble = new ErrorBubble(message, glyph.TraitCollection);
            CGSize size = bubble.Fit(MobileLook.NumericEditor.ErrorBubbleMaxWidth);
            CGRect glyphRect = glyph.ConvertRectToView(glyph.Bounds, window);
            CGRect safe = window.SafeAreaLayoutGuide.LayoutFrame;

            double xMin = (double)(safe.Left + kScreenMargin);
            double xMax = (double)(safe.Right - kScreenMargin - size.Width);
            var x = (nfloat)Math.Max(xMin, Math.Min((double)(glyphRect.GetMidX() - (size.Width / 2f)), xMax));
            nfloat y = glyphRect.Top - MobileLook.NumericEditor.ErrorBubbleGap - size.Height;
            if (y < safe.Top + kScreenMargin)
            {
                y = glyphRect.Bottom + MobileLook.NumericEditor.ErrorBubbleGap;
            }

            bubble.Frame = new CGRect(x, y, size.Width, size.Height);
            window.AddSubview(bubble);
            NSTimer.CreateScheduledTimer(MobileLook.NumericEditor.ErrorBubbleDuration, new BubbleExpiry(bubble).Expire);
            return bubble;
        }

        // Wraps the text within maxWidth and returns the bubble's size around it
        private CGSize Fit (nfloat maxWidth)
        {
            nfloat padding = MobileLook.NumericEditor.ErrorBubblePadding;
            CGSize text = m_text.SizeThatFits(new CGSize(maxWidth - (2f * padding), nfloat.MaxValue));
            m_text.Frame = new CGRect(padding, padding, text.Width, text.Height);
            return new CGSize(text.Width + (2f * padding), text.Height + (2f * padding));
        }

        // ===========[ Subclasses/structs ]===================================
        // Removes a bubble when its time is up. It holds the bubble weakly, so the timer pins nothing, and a bubble
        // already hidden or replaced is only removed again, which does nothing.
        private sealed class BubbleExpiry
        {
            private readonly WeakReference<UIView> m_bubble;

            public BubbleExpiry (UIView bubble)
            {
                m_bubble = new WeakReference<UIView>(bubble);
            }

            public void Expire (NSTimer timer)
            {
                if (m_bubble.TryGetTarget(out UIView bubble))
                {
                    bubble.RemoveFromSuperview();
                }
            }
        }
    }
}
