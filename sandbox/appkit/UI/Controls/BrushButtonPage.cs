namespace AJutShowRoomAppKit.UI.Controls
{
    using System;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AppKit;
    using ObjCRuntime;

    public sealed class BrushButtonPage : ShowroomPage
    {
        // The colors the WinUI3 showroom shows these same samples in
        private static readonly NSColor kDarkRed = new ColorArgb(0xFF, 0x8B, 0x00, 0x00).ToNSColor();
        private static readonly NSColor kGold = new ColorArgb(0xFF, 0xFF, 0xD7, 0x00).ToNSColor();
        private static readonly NSColor kForestGreen = new ColorArgb(0xFF, 0x18, 0x6E, 0x11).ToNSColor();
        private static readonly NSColor kGhostRedPointerOver = new ColorArgb(0xFF, 0xE0, 0x4A, 0x3A).ToNSColor();
        private static readonly NSColor kGhostRedPressed = new ColorArgb(0xFF, 0x96, 0x28, 0x1B).ToNSColor();

        // The shapes the custom shape demos draw, the same strings as on the other stacks
        private const string kNotchedShape = "M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z";
        private const string kPlayShape = "M0,0 L10,6 L0,12 Z";
        private const string kArrowShape = "M 0,0 L 80,0 100,25 80,50 0,50 Z";
        private const string kCircleShape = "M 50,0 A 50,50 0 1 1 49.99,0 Z";
        private const string kWaveShape = "M 0,20 C 30,-10 70,50 100,20 L 100,80 C 70,110 30,50 0,80 Z";
        private const string kClippedCornerShape = "M 10,0 H 90 L 100,10 V 40 L 90,50 H 10 L 0,40 V 10 Z";

        private readonly AJutButton m_notched;
        private readonly AJutRepeatButton m_repeat;
        private readonly AJutRepeatButton m_repeatShape;
        private readonly NSTextField m_clickCount;
        private readonly NSTextField m_repeatCount;
        private int m_clicks;
        private int m_repeats;

        public BrushButtonPage ()
            : base("BrushButton", "AJut's buttons: AJutButton, AJutToggleButton and AJutRepeatButton. Every state's background, foreground and border is its own color, PropagatedAccentColor derives the rest from one accent, IsGhost leaves the surface undrawn until the button is pointed at, IsSymbolColored takes the symbol button look, and CustomShape draws a shape instead of the box. BrushButton, AutoBrushButton and GeometryButton still work, and are now AJutButton underneath.")
        {
            const double kPillSpacing = 12.0;
            const double kIconSpacing = 6.0;
            const double kSymbolFontSize = 18.0;

            // 1. AJutButton
            this.AddHeading("AJutButton");
            this.AddLabeledDemo("Defaults", new AJutButton { Title = "Themed defaults" });
            this.AddLabeledDemo("Restyled", new AJutButton
            {
                Title = "Warning colors",
                NormalBackground = NSColor.SystemRed,
                NormalForeground = NSColor.White,
                PointerOverBackground = NSColor.SystemOrange,
                PointerOverForeground = NSColor.White,
                PressedBackground = NSColor.SystemBrown,
                PressedForeground = NSColor.White,
            });
            this.AddLabeledDemo("No border", new AJutButton { Title = "Borderless", BorderThickness = 0 });
            this.AddLabeledDemo("Disabled", new AJutButton { Title = "Disabled", Enabled = false });

            // With no target, the action goes up the responder chain, the AppKit way, to the application, which shows its
            //  About panel
            this.AddLabeledDemo("Up the responder chain", new AJutButton { Title = "About this app", Action = new Selector("orderFrontStandardAboutPanel:") });

            // 2. The accent
            this.AddHeading("PropagatedAccentColor");
            this.AddText("One accent color, and every state is derived from it, with the text kept readable on it. A slot set by hand still wins.");
            this.AddLabeledDemo("Green accent", new AJutButton { Title = "Green", PropagatedAccentColor = NSColor.SystemGreen });
            this.AddLabeledDemo("Yellow accent", new AJutButton { Title = "Dark text on light", PropagatedAccentColor = NSColor.SystemYellow });
            this.AddLabeledDemo("System accent", new AJutButton { Title = "Follows System Settings", PropagatedAccentColor = NSColor.ControlAccent });
            this.AddLabeledDemo("Disabled", new AJutButton { Title = "Disabled", PropagatedAccentColor = NSColor.SystemPurple, Enabled = false });

            // 3. IsGhost
            this.AddHeading("IsGhost");
            this.AddText("No background and no border until pointed at or pressed, then the button's own pointer over and pressed looks. An accented ghost rests in the themed button text color, since its accent is not behind it.");
            this.AddLabeledDemo("Ghost", new AJutButton { Title = "Ghost", IsGhost = true });
            this.AddLabeledDemo("Disabled", new AJutButton { Title = "Disabled ghost", IsGhost = true, Enabled = false });
            this.AddLabeledDemo("Ghosted red", new AJutButton
            {
                Title = "Ghosted red",
                IsGhost = true,
                PointerOverBackground = kGhostRedPointerOver,
                PointerOverForeground = NSColor.White,
                PressedBackground = kGhostRedPressed,
                PressedForeground = NSColor.White,
            });
            this.AddLabeledDemo("Ghosted accent", new AJutButton { Title = "Dark red accent", PropagatedAccentColor = kDarkRed, IsGhost = true });

            // 4. IsSymbolColored
            this.AddHeading("IsSymbolColored");
            this.AddText("The symbol button look: only the content shows at rest, and pointed at, pressed or checked it fills with the highlight.");
            this.AddLabeledDemo("Symbol", new AJutButton { Title = "+", TitleFont = NSFont.SystemFontOfSize((nfloat)kSymbolFontSize), IsSymbolColored = true, ToolTip = "Add" });
            this.AddLabeledDemo("Symbol toggle", new AJutToggleButton { Title = "Pin", IsSymbolColored = true });

            // 5. AJutToggleButton and AJutRepeatButton
            this.AddHeading("AJutToggleButton and AJutRepeatButton");
            this.AddText("A toggle flips IsChecked on each click, before its action is sent. On a toggle the accent colors only its checked look, so checked and unchecked stay apart. A repeat button activates on the press, again after a delay, then steadily while held; sliding off pauses it, and holding Space repeats too.");
            this.AddLabeledDemo("Toggle", new AJutToggleButton { Title = "Word wrap" });
            this.AddLabeledDemo("Accent toggle", new AJutToggleButton { Title = "Checked look only", PropagatedAccentColor = kDarkRed, IsChecked = true });

            m_repeat = new AJutRepeatButton { Title = "Hold me" };
            m_repeat.Activated += this.OnRepeatActivated;
            this.AddLabeledDemo("Repeat", m_repeat);
            m_repeatCount = ShowroomStyle.Understated("0");
            this.AddLabeledDemo("Repeats", m_repeatCount);

            // 6. AutoBrushBorder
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

            // 7. CustomShape
            this.AddHeading("CustomShape");
            this.AddText("A shape for a face. CustomShape takes parsed path mini-language (PathMarkup.Parse), the background slots fill it and the border slots outline it (CustomShapeOutlineThickness, the border thickness by default), and CustomShapeStretch fits it to the button. Clicks land inside the shape only. With nothing sizing it, the button is the shape's own size.");

            m_notched = new AJutButton { CustomShape = PathMarkup.Parse(kNotchedShape), ToolTip = "Unsized: the shape's own 150 x 100, plus its outline" };
            m_notched.Activated += this.OnNotchedActivated;
            this.AddLabeledDemo(m_notched.ToolTip, m_notched);
            m_clickCount = ShowroomStyle.Understated("Not clicked yet");
            this.AddLabeledDemo("Clicks", m_clickCount);

            AJutToggleButton toggle = Sized(new AJutToggleButton(), kCircleShape, 110, 110, "Toggle, arc, Uniform");
            toggle.CustomShapeStretch = ePathStretch.Uniform;
            toggle.CustomShapeOutlineThickness = 2.0;
            this.AddLabeledDemo(toggle.ToolTip, toggle);

            m_repeatShape = Sized(new AJutRepeatButton(), kArrowShape, 120, 60, "Repeat, hold it");
            m_repeatShape.CustomShapeStretch = ePathStretch.Fill;
            m_repeatShape.Activated += this.OnRepeatActivated;
            this.AddLabeledDemo(m_repeatShape.ToolTip, m_repeatShape);

            AJutButton accent = Sized(new AJutButton(), kNotchedShape, 150, 100, "Dark red accent");
            accent.PropagatedAccentColor = kDarkRed;
            this.AddLabeledDemo(accent.ToolTip, accent);

            AJutToggleButton accentToggle = Sized(new AJutToggleButton(), kCircleShape, 110, 110, "Accent toggle, checked look only");
            accentToggle.CustomShapeStretch = ePathStretch.Uniform;
            accentToggle.CustomShapeOutlineThickness = 2.0;
            accentToggle.PropagatedAccentColor = kDarkRed;
            this.AddLabeledDemo(accentToggle.ToolTip, accentToggle);

            AJutButton ghost = Sized(new AJutButton(), kNotchedShape, 150, 100, "Ghosted, still takes clicks inside");
            ghost.IsGhost = true;
            this.AddLabeledDemo(ghost.ToolTip, ghost);

            AJutButton symbolShape = Sized(new AJutButton(), kPlayShape, 60, 60, "Symbol colored, the shape shows pointed at");
            symbolShape.CustomShapeStretch = ePathStretch.Uniform;
            symbolShape.IsSymbolColored = true;
            this.AddLabeledDemo(symbolShape.ToolTip, symbolShape);

            AJutButton wave = Sized(new AJutButton(), kWaveShape, 160, 110, "Cubic curves, Fill");
            wave.CustomShapeStretch = ePathStretch.Fill;
            wave.CustomShapeOutlineThickness = 2.0;
            this.AddLabeledDemo(wave.ToolTip, wave);

            foreach (ePathStretch stretch in new[] { ePathStretch.None, ePathStretch.Fill, ePathStretch.Uniform, ePathStretch.UniformToFill })
            {
                AJutButton sized = Sized(new AJutButton(), kPlayShape, 80, 40, $"Stretch {stretch}, 80x40");
                sized.CustomShapeStretch = stretch;
                this.AddLabeledDemo(sized.ToolTip, sized);
            }

            AJutButton disabled = Sized(new AJutButton(), kClippedCornerShape, 220, 60, "Disabled, H V and L");
            disabled.CustomShapeStretch = ePathStretch.Fill;
            disabled.Enabled = false;
            this.AddLabeledDemo(disabled.ToolTip, disabled);

            // 8. The shipped buttons, which still build and look as they did
            this.AddHeading("BrushButton, AutoBrushButton and GeometryButton");
            this.AddText("Kept so existing code builds and looks the same, each now an AJutButton underneath, and each marked obsolete with its replacement named. They go at the next major version.");
#pragma warning disable CS0618 // Shown on purpose: the obsolete buttons still work
            this.AddLabeledDemo("BrushButton, no border", new BrushButton { Title = "Borderless", NormalBorder = null, PointerOverBorder = null, PressedBorder = null });
            this.AddLabeledDemo("AutoBrushButton, system accent", new AutoBrushButton { Title = "Follows System Settings" });
            this.AddLabeledDemo("GeometryButton, traced", Sized(new GeometryButton { GeometryMarkup = kNotchedShape, TraceThickness = 1.0 }, null, 150, 100, "GeometryButton"));
#pragma warning restore CS0618

            this.AddCode(
@"var save = new AJutButton
{
    Title = ""Save"",
    PropagatedAccentColor = NSColor.SystemGreen,
};

var warning = new AJutButton
{
    Title = ""Delete"",
    NormalBackground = NSColor.SystemRed,
    NormalForeground = NSColor.White,
};

// No surface until pointed at, and the symbol look
var more = new AJutButton { Title = ""More"", IsGhost = true };
var add = new AJutButton { Title = ""+"", IsSymbolColored = true, ToolTip = ""Add"" };

// A toggle, and a repeat button
var wrap = new AJutToggleButton { Title = ""Word wrap"" };
var step = new AJutRepeatButton { Title = ""Next"" };
step.Activated += this.OnStep;

// A shape for a face, sized to the shape
var notched = new AJutButton
{
    CustomShape = PathMarkup.Parse(""M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z""),
    ToolTip = ""Notched"", // with no Title, VoiceOver reads it by this
};"
            );
        }

        protected override void OnTeardown ()
        {
            m_notched.Activated -= this.OnNotchedActivated;
            m_repeat.Activated -= this.OnRepeatActivated;
            m_repeatShape.Activated -= this.OnRepeatActivated;
        }

        private void OnNotchedActivated (object sender, EventArgs e)
        {
            ++m_clicks;
            m_clickCount.StringValue = m_clicks == 1 ? "Clicked once" : $"Clicked {m_clicks} times";
        }

        private void OnRepeatActivated (object sender, EventArgs e)
        {
            ++m_repeats;
            m_repeatCount.StringValue = m_repeats.ToString();
        }

        // A shaped button here draws no title, so with no AccessibilityLabel of its own, its ToolTip is what VoiceOver reads
        // it by. Each one carries its row's label as its ToolTip, and the row is labeled from it.
        private static T Sized<T> (T button, string markup, double width, double height, string label) where T : AJutButton
        {
            if (markup != null)
            {
                button.CustomShape = PathMarkup.Parse(markup);
            }

            button.ToolTip = label;
            button.TranslatesAutoresizingMaskIntoConstraints = false;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                button.WidthAnchor.ConstraintEqualTo((nfloat)width),
                button.HeightAnchor.ConstraintEqualTo((nfloat)height),
            });
            return button;
        }
    }
}
