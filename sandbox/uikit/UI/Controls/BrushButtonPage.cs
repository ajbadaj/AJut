namespace AJutShowRoomUIKit.UI.Controls
{
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using UIKit;

    public sealed class BrushButtonPage : ShowroomPageController
    {
        private const float kPillIconSpacing = 4f;

        // The shapes the custom shape demos draw, the same strings as on the other stacks
        private const string kNotchedShape = "M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z";
        private const string kPlayShape = "M0,0 L10,6 L0,12 Z";
        private const string kArrowShape = "M 0,0 L 80,0 100,25 80,50 0,50 Z";
        private const string kCircleShape = "M 50,0 A 50,50 0 1 1 49.99,0 Z";
        private const string kWaveShape = "M 0,20 C 30,-10 70,50 100,20 L 100,80 C 70,110 30,50 0,80 Z";
        private const string kClippedCornerShape = "M 10,0 H 90 L 100,10 V 40 L 90,50 H 10 L 0,40 V 10 Z";
        private static readonly UIColor kDarkRed = UIColor.FromRGB(0x8B, 0x00, 0x00);

        public BrushButtonPage () : base("Brush Buttons")
        {
        }

        protected override void BuildPage ()
        {
            // 1. AJutButton
            this.AddHeading("AJutButton");
            this.AddText("Every state's background, foreground and border is its own property. An untouched AJutButton looks like a bordered system button; set only the slots you care about.");

            AJutButton plain = Titled(new AJutButton(), "Default");
            AJutButton red = Titled(new AJutButton
            {
                NormalBackground = UIColor.FromRGB(0xC0, 0x39, 0x2B),
                PointerOverBackground = UIColor.FromRGB(0xE0, 0x4A, 0x3A),
                PressedBackground = UIColor.FromRGB(0x96, 0x28, 0x1B),
                NormalForeground = UIColor.White,
                PointerOverForeground = UIColor.White,
                PressedForeground = UIColor.White,
            }, "Stays red");
            this.AddDemoRow(plain, red);
            this.AddCode(@"
var red = new AJutButton
{
    NormalBackground = UIColor.FromRGB(0xC0, 0x39, 0x2B),
    PressedBackground = UIColor.FromRGB(0x96, 0x28, 0x1B),
    NormalForeground = UIColor.White,
    PressedForeground = UIColor.White,
};
red.SetTitle(""Stays red"", UIControlState.Normal);");

            // 2. The accent
            this.AddHeading("PropagatedAccentColor");
            this.AddText("One accent color, and the rest is derived: a readable foreground, a visible border, and the pressed, pointer over and disabled variants. A slot set by hand still wins.");
            AJutButton disabledAccent = Accented("Disabled", UIColor.SystemIndigo);
            disabledAccent.Enabled = false;
            this.AddDemoRow(
                Accented("Kick", UIColor.FromRGB(0x18, 0x6E, 0x11)),
                Accented("Delete", UIColor.SystemRed),
                Accented("Pale", UIColor.FromRGB(0xF4, 0xE1, 0x9C)),
                disabledAccent
            );

            // 3. IsGhost and IsSymbolColored
            this.AddHeading("IsGhost and IsSymbolColored");
            this.AddText("A ghost paints no background and no border until pressed, or pointed at on iPad, then the theme's own button looks. An accented ghost rests in the theme's button text color, with no accent behind it. IsSymbolColored takes the symbol button look: only the content shows at rest, and pressed or checked it fills with the highlight.");
            AJutButton ghost = Titled(new AJutButton { IsGhost = true }, "Ghost");
            AJutButton ghostedAccent = Accented("Ghosted accent", kDarkRed);
            ghostedAccent.IsGhost = true;
            AJutButton symbol = Titled(new AJutButton { IsSymbolColored = true }, "Symbol");
            AJutToggleButton symbolToggle = Titled(new AJutToggleButton { IsSymbolColored = true }, "Pin");
            this.AddDemoRow(ghost, ghostedAccent, symbol, symbolToggle);

            // 4. AJutToggleButton and AJutRepeatButton
            this.AddHeading("AJutToggleButton and AJutRepeatButton");
            this.AddText("A toggle flips IsChecked (UIKit's own selection) on each tap. Its accent colors only its checked look. A repeat button clicks on the press, again after a delay, then steadily while held; sliding off pauses it, and a held Space on a hardware keyboard repeats too.");
            AJutToggleButton accentToggle = Titled(new AJutToggleButton { PropagatedAccentColor = kDarkRed, IsChecked = true }, "Checked look only");
            this.AddDemoRow(
                Titled(new AJutToggleButton(), "Word wrap"),
                accentToggle,
                Titled(new AJutRepeatButton(), "Hold me")
            );

            // 5. AutoBrushBorder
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

            // 6. CustomShape
            this.AddHeading("CustomShape");
            this.AddText("A shape for a face. CustomShape takes the XAML path mini-language through PathMarkup.Parse, the background slots fill it and the border slots outline it (CustomShapeOutlineThickness, the border thickness by default), and CustomShapeStretch fits it to the button. With nothing sizing it, as here, the button is the shape's own size.");
            this.AddDemo(Titled(new AJutButton { CustomShape = PathMarkup.Parse(kNotchedShape) }, "Unsized"));

            this.AddText("A shape big enough for a finger takes taps only inside itself; one smaller than 44 points across lets its whole button take them.");
            AJutButton accent = Shaped(new AJutButton(), "Dark red accent", kNotchedShape, ePathStretch.Fill, 180f, 110f);
            accent.PropagatedAccentColor = kDarkRed;
            AJutButton ghostShape = Shaped(new AJutButton(), "Ghosted", kNotchedShape, ePathStretch.Fill, 180f, 110f);
            ghostShape.IsGhost = true;
            this.AddDemoRow(accent, ghostShape);

            AJutToggleButton toggle = Shaped(new AJutToggleButton(), "Toggle", kCircleShape, ePathStretch.Uniform, 110f, 110f);
            toggle.CustomShapeOutlineThickness = 2;
            AJutToggleButton accentShapeToggle = Shaped(new AJutToggleButton(), "Accent", kCircleShape, ePathStretch.Uniform, 110f, 110f);
            accentShapeToggle.CustomShapeOutlineThickness = 2;
            accentShapeToggle.PropagatedAccentColor = kDarkRed;
            AJutRepeatButton repeat = Shaped(new AJutRepeatButton(), "Hold me", kArrowShape, ePathStretch.Fill, 120f, 60f);
            this.AddDemoRow(toggle, accentShapeToggle, repeat);

            this.AddText("Uniform keeps an arc's circle round inside a square button. Fill stretches a wave of cubic curves to the button's shape. A symbol colored shape shows only its title until pressed. The last is disabled, a clipped corner shape drawn with H, V and L.");
            AJutButton wave = Shaped(new AJutButton(), "Fill", kWaveShape, ePathStretch.Fill, 160f, 110f);
            wave.CustomShapeOutlineThickness = 2;
            AJutButton symbolShape = Shaped(new AJutButton(), "Play", kPlayShape, ePathStretch.Uniform, 80f, 80f);
            symbolShape.IsSymbolColored = true;
            AJutButton disabledShape = Shaped(new AJutButton(), "Disabled", kClippedCornerShape, ePathStretch.Fill, 220f, 60f);
            disabledShape.Enabled = false;
            this.AddDemoRow(wave, symbolShape, disabledShape);
            this.AddCode(@"
var button = new AJutToggleButton
{
    CustomShape = PathMarkup.Parse(""M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z""),
    CustomShapeStretch = ePathStretch.Fill,
    PropagatedAccentColor = UIColor.FromRGB(0x8B, 0x00, 0x00),
};
button.SetTitle(""Geometry Button"", UIControlState.Normal);");

            // 7. The shipped buttons, which still build and look as they did
            this.AddHeading("BrushButton, AutoBrushButton and GeometryButton");
            this.AddText("Kept so existing code builds and looks the same, each now an AJutButton underneath, and each marked obsolete with its replacement named. They go at the next major version.");
#pragma warning disable CS0618 // Shown on purpose: the obsolete buttons still work
            var shippedGeometry = new GeometryButton { BackgroundGeometry = PathMarkup.Parse(kNotchedShape), TraceThickness = 1, GeometryStretch = ePathStretch.Fill };
            shippedGeometry.TranslatesAutoresizingMaskIntoConstraints = false;
            shippedGeometry.WidthAnchor.ConstraintEqualTo(150f).Active = true;
            shippedGeometry.HeightAnchor.ConstraintEqualTo(90f).Active = true;
            this.AddDemoRow(
                Titled(new BrushButton(), "BrushButton"),
                Titled(new AutoBrushButton(), "AutoBrushButton, the tint"),
                Titled(shippedGeometry, "GeometryButton")
            );
#pragma warning restore CS0618
        }

        private static T Titled<T> (T button, string title) where T : UIButton
        {
            button.SetTitle(title, UIControlState.Normal);
            return button;
        }

        private static AJutButton Accented (string title, UIColor accent)
        {
            return Titled(new AJutButton { PropagatedAccentColor = accent }, title);
        }

        private static T Shaped<T> (T button, string title, string geometry, ePathStretch stretch, float width, float height) where T : AJutButton
        {
            button.CustomShape = PathMarkup.Parse(geometry);
            button.CustomShapeStretch = stretch;
            button.SetTitle(title, UIControlState.Normal);
            button.TranslatesAutoresizingMaskIntoConstraints = false;
            button.WidthAnchor.ConstraintEqualTo(width).Active = true;
            button.HeightAnchor.ConstraintEqualTo(height).Active = true;
            return button;
        }
    }
}
