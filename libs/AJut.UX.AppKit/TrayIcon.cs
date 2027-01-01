namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AppKit;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;

    // ===========[ TrayIcon ]===================================================
    // An icon in the Mac's menu bar: an NSStatusItem, with AJut.UX's TrayIconBase as its API, the same one WPF's and WinUI3's
    // TrayIcon have.
    //
    // A click raises Activated and a right click (or a click with Control held, the Mac's other way to ask) opens the menu.
    // Giving a status item its Menu makes every click open it, and its action is then never sent, so the menu is given only
    // for as long as it is open. The status item's button sends its action for both mouse buttons, and the event being
    // handled says which it was. An action with no mouse event behind it came from the keyboard or VoiceOver.
    // https://developer.apple.com/documentation/appkit/nsstatusitem/menu
    //
    // The status bar does not keep the status item, so this class does. Hiding removes the item rather than setting its
    // Visible to false, which macOS remembers for the app from one run to the next.
    //
    // The menu bar needs nothing for a change of scale: an image given at several sizes is one NSImage, and AppKit draws the
    // one that suits the display.
    /// <summary>
    /// An icon in the Mac's menu bar, with a tooltip, a menu and click events. It needs no window of the app's. See
    /// <see cref="TrayIconBase"/> for everything it does.
    /// </summary>
    /// <remarks>
    /// An app that is to keep running with no window open returns false from its delegate's
    /// ApplicationShouldTerminateAfterLastWindowClosed. One with no Dock icon either sets its activation policy to Accessory.
    /// </remarks>
    public sealed class TrayIcon : TrayIconBase
    {
        // As tall as a menu bar icon is drawn, in points, on a menu bar of any height
        private const double kMenuBarIconHeight = 18.0;

        private NSStatusItem m_statusItem;
        private NSImage m_nativeImage;
        private eTrayBadgePlacement m_badgePlacement;

        // ===========[ Setup/Construction/Teardown ]===========================
        protected override void OnDispose ()
        {
            this.RemoveStatusItem();
            m_nativeImage = null;
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The icon as an NSImage, which is used rather than <see cref="TrayIconBase.SetImage"/>'s while it is set, at the size
        /// it says it is. An image with Template set is drawn in the menu bar's own color, light or dark. Null by default.
        /// </summary>
        /// <remarks>
        /// Most menu bar icons are templates, and one has to be drawn for the purpose: a simple shape about 18 points tall, of
        /// which only the outline counts. The app's own icon can't be made into one, since a Mac app icon is a picture on a
        /// rounded tile, and its outline is the tile's.
        /// </remarks>
        public NSImage NativeImage
        {
            get => m_nativeImage;
            set
            {
                this.ThrowIfUnusable();
                m_nativeImage = value;
                this.OnImageChanged();
            }
        }

        /// <summary>
        /// Where <see cref="TrayIconBase.BadgeCount"/> shows: in a badge over the icon, the default, or as text beside it. An
        /// image with Template set stays a template beside text, and under a badge is drawn in the menu bar's color by AJut.
        /// </summary>
        public eTrayBadgePlacement BadgePlacement
        {
            get => m_badgePlacement;
            set
            {
                this.ThrowIfUnusable();
                if (m_badgePlacement != value)
                {
                    m_badgePlacement = value;
                    this.OnImageChanged();
                }
            }
        }

        // ===========[ TrayIconBase Implementations ]==========================
        protected override void OnShow ()
        {
            m_statusItem = NSStatusBar.SystemStatusBar.CreateStatusItem(NSStatusItemLength.Variable);
            NSStatusBarButton button = m_statusItem.Button;
            button.Activated += this.OnButtonActivated;

            // The binding's parameter is an NSEventType, but what AppKit takes here is a mask of them
            const NSEventMask kBothButtonsUp = NSEventMask.LeftMouseUp | NSEventMask.RightMouseUp;
            button.SendActionOn((NSEventType)(ulong)kBothButtonsUp);

            this.OnImageChanged();
            this.OnToolTipChanged();
        }

        protected override void OnHide () => this.RemoveStatusItem();

        protected override void OnToolTipChanged ()
        {
            if (m_statusItem != null)
            {
                NSView button = m_statusItem.Button;
                button.ToolTip = this.ToolTip;

                // With no title to go by, VoiceOver reads the label. The binding has only a getter for it on NSButton, and
                //  both on NSView.
                button.AccessibilityLabel = this.ToolTip;
            }
        }

        protected override void OnImageChanged ()
        {
            if (m_statusItem != null)
            {
                NSImage image = m_nativeImage ?? MakeImage(this.Images) ?? MakeAppIcon();
                bool isBeside = m_badgePlacement == eTrayBadgePlacement.BesideIcon;
                bool hasBadge = this.BadgeText.Length > 0;
                NSStatusBarButton button = m_statusItem.Button;
                button.Image = (hasBadge && !isBeside)
                    ? AddBadge(image, this.BadgeText, this.BadgeColor?.ToNSColor() ?? NSColor.SystemRed, this.BadgeTextColor.ToNSColor())
                    : image;
                button.Title = isBeside ? this.BadgeText : String.Empty;
                button.ImagePosition = (hasBadge && isBeside) ? NSCellImagePosition.ImageLeading : NSCellImagePosition.ImageOnly;
            }
        }

        // ===========[ Helper Methods ]========================================
        private void OnButtonActivated (object sender, EventArgs e)
        {
            NSEvent current = NSApplication.SharedApplication.CurrentEvent;
            switch (current?.Type)
            {
                case NSEventType.RightMouseUp:
                    this.OpenMenu();
                    break;

                case NSEventType.LeftMouseUp when current.ModifierFlags.HasFlag(NSEventModifierMask.ControlKeyMask):
                    this.OpenMenu();
                    break;

                case NSEventType.LeftMouseUp:
                    this.RaiseActivated(eTrayIconActivation.Mouse);
                    break;

                default:
                    this.RaiseActivated(eTrayIconActivation.Keyboard);
                    break;
            }
        }

        private void OpenMenu ()
        {
            if (!this.RequestMenu())
            {
                return;
            }

            // A click on a status item that has a menu opens it below the item, with the item drawn pressed, and returns once
            //  the menu has closed. The item may be gone by then, if something hid or disposed this in the meantime.
            NSStatusItem statusItem = m_statusItem;
            statusItem.Menu = PopupMenuButton.CreateMenu(this.MenuItems);
            try
            {
                // AppKit allows a click with no sender, but the .NET binding throws for a null one
                statusItem.Button.PerformClick(statusItem.Button);
            }
            finally
            {
                statusItem.Menu = null;
            }
        }

        private void RemoveStatusItem ()
        {
            if (m_statusItem != null)
            {
                m_statusItem.Button.Activated -= this.OnButtonActivated;
                NSStatusBar.SystemStatusBar.RemoveStatusItem(m_statusItem);
                m_statusItem = null;
            }
        }

        // One image, with each size given as a representation of it. They all say they are the same size in points, which is
        //  how AppKit knows them for one picture at several scales. Null when there are none.
        private static NSImage MakeImage (IReadOnlyList<TrayIconImage> sizes)
        {
            const int kBitsPerChannel = 8;
            const int kBytesPerPixel = 4;

            if (sizes.Count == 0)
            {
                return null;
            }

            CGSize pointSize = FitToMenuBar(sizes[0].PixelWidth, sizes[0].PixelHeight);
            var image = new NSImage(pointSize);
            using CGColorSpace colorSpace = CGColorSpace.CreateSrgb();
            foreach (TrayIconImage size in sizes)
            {
                using var provider = new CGDataProvider(size.Pixels.ToArray());
                using var pixels = new CGImage(
                    size.PixelWidth,
                    size.PixelHeight,
                    kBitsPerChannel,
                    kBitsPerChannel * kBytesPerPixel,
                    size.PixelWidth * kBytesPerPixel,
                    colorSpace,
                    CGBitmapFlags.ByteOrder32Little | CGBitmapFlags.First,
                    provider,
                    null,
                    true,
                    CGColorRenderingIntent.Default
                );
                image.AddRepresentation(new NSBitmapImageRep(pixels) { Size = pointSize });
            }

            return image;
        }

        // A copy, since setting Size on the app's icon itself would resize it wherever else it shows
        private static NSImage MakeAppIcon ()
        {
            var appIcon = (NSImage)NSApplication.SharedApplication.ApplicationIconImage.Copy();
            appIcon.Size = FitToMenuBar((double)appIcon.Size.Width, (double)appIcon.Size.Height);
            return appIcon;
        }

        // The image with a badge in its top right corner, where the Dock puts one. Handed to AppKit as a drawing rather than as
        //  pixels, so it is sharp at any scale, and drawn for a light menu bar or a dark one as the menu bar is.
        private static NSImage AddBadge (NSImage image, string badgeText, NSColor color, NSColor textColor)
        {
            // In points, on an icon kMenuBarIconHeight tall
            const double kBadgeHeight = 10.0;
            const double kFontSize = 8.5;
            const double kTextPadding = 2.0;

            // The image is cleared this far around the badge, so the two stay apart on any menu bar
            const double kGap = 1.0;

            // One narrower than it is tall gets room on its right, or the badge would cover most of it
            CGSize imageSize = image.Size;
            var size = new CGSize(Math.Max((double)imageSize.Width, kMenuBarIconHeight), imageSize.Height);
            var text = new NSAttributedString(
                badgeText,
                new NSStringAttributes { Font = NSFont.BoldSystemFontOfSize((nfloat)kFontSize), ForegroundColor = textColor }
            );
            CGSize textSize = text.Size;
            double width = Math.Min(Math.Max(kBadgeHeight, (double)textSize.Width + (2.0 * kTextPadding)), (double)size.Width);
            var badge = new CGRect(size.Width - width, size.Height - kBadgeHeight, width, kBadgeHeight);
            return NSImage.ImageWithSize(size, false, _Draw);

            bool _Draw (CGRect bounds)
            {
                // In a layer of its own, so that tinting and clearing only touch the image and not what is behind it
                CGContext context = NSGraphicsContext.CurrentContext.CGContext;
                context.BeginTransparencyLayer();
                image.Draw(new CGRect(CGPoint.Empty, imageSize));

                // A template has no color of its own, and with a badge on it the whole can't be a template any more
                if (image.Template)
                {
                    NSColor.Label.Set();
                    NSGraphics.RectFill(bounds, NSCompositingOperation.SourceAtop);
                }

                context.SetBlendMode(CGBlendMode.Clear);
                FillPill(badge.Inset((nfloat)(-kGap), (nfloat)(-kGap)));
                context.SetBlendMode(CGBlendMode.Normal);
                color.Set();
                FillPill(badge);
                text.DrawAtPoint(new CGPoint(badge.GetMidX() - (textSize.Width / 2), badge.GetMidY() - (textSize.Height / 2)));
                context.EndTransparencyLayer();
                return true;
            }
        }

        private static void FillPill (CGRect rect)
        {
            nfloat radius = rect.Height / 2;
            NSBezierPath.FromRoundedRect(rect, radius, radius).Fill();
        }

        private static CGSize FitToMenuBar (double width, double height)
        {
            return (height > 0.0)
                ? new CGSize(width * (kMenuBarIconHeight / height), kMenuBarIconHeight)
                : new CGSize(kMenuBarIconHeight, kMenuBarIconHeight);
        }
    }
}
