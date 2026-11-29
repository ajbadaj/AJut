namespace AJutShowRoomUIKit.UI.Controls
{
    using AJut.UX.Controls;
    using UIKit;

    public sealed class AutoBrushPage : ShowroomPageController
    {
        private const float kPillIconSpacing = 4f;
        private static readonly UIColor kDarkRed = UIColor.FromRGB(0x8B, 0x00, 0x00);

        public AutoBrushPage () : base("Auto Brush")
        {
        }

        protected override void BuildPage ()
        {
            this.AddText("Everything here comes from one color. The derivation is in AJut.UX, toolkit free: InteractiveSurfaceColors.BuildFromAccent derives every state from one accent, AJutColorHelper holds the color math under it (PickReadableForeground, Lighten, Darken, AdjustLightness, IsDark, GetContrastRatio), and AutoBrushBorderRules.TryDerive is the resting look AutoBrushBorder takes. An AJut button runs the same derivation through its PropagatedAccentColor, shown on the AJutButton page.");

            this.AddHeading("AutoBrushBorder");
            this.AddText("A pill that derives its border and its content's text and icon colors from its BackgroundColor, so a pill of any color stays readable. The labels and image views inside take the derived color; a dynamic color is derived for light and dark both.");

            var iconAndText = new UIStackView(new UIView[]
            {
                new UIImageView(UIImage.GetSystemImage("checkmark")),
                new UILabel
                {
                    Text = "Icon and text",
                    Font = UIFont.GetPreferredFontForTextStyle(UIFontTextStyle.Subheadline),
                },
            })
            {
                Axis = UILayoutConstraintAxis.Horizontal,
                Alignment = UIStackViewAlignment.Center,
                Spacing = kPillIconSpacing,
            };

            this.AddDemoRow(
                new AutoBrushBorder { Text = "Default" },
                new AutoBrushBorder { Text = "Dark Red", BackgroundColor = kDarkRed },
                new AutoBrushBorder { Text = "Gold", BackgroundColor = UIColor.FromRGB(0xFF, 0xD7, 0x00) },
                new AutoBrushBorder { Content = iconAndText, BackgroundColor = UIColor.FromRGB(0x18, 0x6E, 0x11) }
            );
        }
    }
}
