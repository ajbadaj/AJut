namespace AJutShowRoomAppKit.UI.Controls
{
    using System;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AppKit;

    public sealed class AutoBrushPage : ShowroomPage
    {
        // The colors the WinUI3 showroom shows these same samples in
        private static readonly NSColor kDarkRed = new ColorArgb(0xFF, 0x8B, 0x00, 0x00).ToNSColor();
        private static readonly NSColor kGold = new ColorArgb(0xFF, 0xFF, 0xD7, 0x00).ToNSColor();
        private static readonly NSColor kForestGreen = new ColorArgb(0xFF, 0x18, 0x6E, 0x11).ToNSColor();

        public AutoBrushPage ()
            : base("Auto Brush", "Everything here comes from one color. The derivation is in AJut.UX, toolkit free: InteractiveSurfaceColors.BuildFromAccent derives every state from one accent, AJutColorHelper holds the color math under it (PickReadableForeground, Lighten, Darken, AdjustLightness, IsDark, GetContrastRatio), and AutoBrushBorderRules.TryDerive is the resting look AutoBrushBorder takes. An AJut button runs the same derivation through its PropagatedAccentColor, shown on the AJutButton page.")
        {
            const double kPillSpacing = 12.0;
            const double kIconSpacing = 6.0;

            this.AddHeading("AutoBrushBorder");
            this.AddText("A pill that derives its border color and its content's text color from its background. Every label and template image inside takes the derived color. The default background is the AJut accent with the theme loaded, and the system accent without it.");

            var icon = new NSImageView { Image = NSImage.GetSystemSymbol("checkmark", null) };
            NSTextField iconLabel = NSTextField.CreateLabel("Icon and text");
            NSStackView iconAndText = NSStackView.FromViews(new NSView[] { icon, iconLabel });
            iconAndText.Orientation = NSUserInterfaceLayoutOrientation.Horizontal;
            iconAndText.Spacing = (nfloat)kIconSpacing;

            var pills = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, kPillSpacing);
            pills.Add(new AutoBrushBorder { Text = "Default" }, alignment: eFillStackCrossAlignment.Center);
            pills.Add(new AutoBrushBorder { Text = "Dark Red", BackgroundColor = kDarkRed }, alignment: eFillStackCrossAlignment.Center);
            pills.Add(new AutoBrushBorder { Text = "Gold", BackgroundColor = kGold }, alignment: eFillStackCrossAlignment.Center);
            pills.Add(new AutoBrushBorder { Content = iconAndText, BackgroundColor = kForestGreen }, alignment: eFillStackCrossAlignment.Center);
            this.AddDemo(pills, eFillStackCrossAlignment.Start);
        }
    }
}
