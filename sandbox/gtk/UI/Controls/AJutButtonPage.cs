namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    public sealed class AJutButtonPage : ShowroomPage
    {
        // The colors the WinUI3 showroom shows these same samples in
        private static readonly ColorArgb kDarkRed = new ColorArgb(0xFF, 0x8B, 0x00, 0x00);
        private static readonly ColorArgb kGhostRedPointerOver = new ColorArgb(0xFF, 0xE0, 0x4A, 0x3A);
        private static readonly ColorArgb kGhostRedPressed = new ColorArgb(0xFF, 0x96, 0x28, 0x1B);

        private static readonly ColorArgb kWhite = new ColorArgb(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly ColorArgb kRed = new ColorArgb(0xFF, 0xE0, 0x1B, 0x24);
        private static readonly ColorArgb kOrange = new ColorArgb(0xFF, 0xE6, 0x61, 0x00);
        private static readonly ColorArgb kBrown = new ColorArgb(0xFF, 0x86, 0x5E, 0x3C);
        private static readonly ColorArgb kGreen = new ColorArgb(0xFF, 0x26, 0xA2, 0x69);
        private static readonly ColorArgb kYellow = new ColorArgb(0xFF, 0xF6, 0xD3, 0x2D);
        private static readonly ColorArgb kPurple = new ColorArgb(0xFF, 0x91, 0x41, 0xAC);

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
        private readonly Gtk.Label m_clickCount = ShowroomStyle.Understated("Not clicked yet");
        private readonly Gtk.Label m_repeatCount = ShowroomStyle.Understated("0");
        private int m_clicks;
        private int m_repeats;

        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutButtonPage ()
            : base("AJutButton", "The AJut button family: AJutButton, AJutToggleButton and AJutRepeatButton. Every state's background, foreground and border is its own color, PropagatedAccentColor derives the rest from one accent, IsGhost leaves the surface undrawn until the button is pointed at, IsSymbolColored takes the symbol button look, and CustomShape draws a shape instead of the box.")
        {
            // 1. AJutButton
            this.AddHeading("AJutButton");
            this.AddLabeledDemo("Defaults", Titled(AJutButton.New(), "Themed defaults"));

            AJutButton restyled = Titled(AJutButton.New(), "Warning colors");
            restyled.NormalBackground = kRed;
            restyled.NormalForeground = kWhite;
            restyled.PointerOverBackground = kOrange;
            restyled.PointerOverForeground = kWhite;
            restyled.PressedBackground = kBrown;
            restyled.PressedForeground = kWhite;
            this.AddLabeledDemo("Restyled", restyled);

            AJutButton borderless = Titled(AJutButton.New(), "Borderless");
            borderless.BorderThickness = 0.0;
            this.AddLabeledDemo("No border", borderless);
            this.AddLabeledDemo("Disabled", Disabled(Titled(AJutButton.New(), "Disabled")));

            // 2. AJutToggleButton and AJutRepeatButton
            this.AddHeading("AJutToggleButton and AJutRepeatButton");
            this.AddText("A toggle flips IsChecked on each click, before Clicked is raised. On a toggle the accent colors only its checked look, so checked and unchecked stay apart. A repeat button clicks on the press, again after a delay, then steadily while held; sliding off pauses it, and holding Space repeats too.");
            this.AddLabeledDemo("Toggle", Titled(AJutToggleButton.New(), "Word wrap"));

            AJutToggleButton accentToggle = Accented(Titled(AJutToggleButton.New(), "Checked look only"), kDarkRed);
            accentToggle.IsChecked = true;
            this.AddLabeledDemo("Accent toggle", accentToggle);

            m_repeat = Titled(AJutRepeatButton.New(), "Hold me");
            m_repeat.Clicked += this.RepeatButton_Clicked;
            this.AddLabeledDemo("Repeat", m_repeat);
            this.AddLabeledDemo("Repeats", m_repeatCount);

            // 3. IsGhost
            this.AddHeading("IsGhost");
            this.AddText("No background and no border until pointed at or pressed, then the button's own pointer over and pressed looks. An accented ghost rests in the themed button text color, since its accent is not behind it.");
            this.AddLabeledDemo("Ghost", Ghosted(Titled(AJutButton.New(), "Ghost")));
            this.AddLabeledDemo("Disabled", Disabled(Ghosted(Titled(AJutButton.New(), "Disabled ghost"))));

            AJutButton ghostedRed = Ghosted(Titled(AJutButton.New(), "Ghosted red"));
            ghostedRed.PointerOverBackground = kGhostRedPointerOver;
            ghostedRed.PointerOverForeground = kWhite;
            ghostedRed.PressedBackground = kGhostRedPressed;
            ghostedRed.PressedForeground = kWhite;
            this.AddLabeledDemo("Ghosted red", ghostedRed);
            this.AddLabeledDemo("Ghosted accent", Ghosted(Accented(Titled(AJutButton.New(), "Dark red accent"), kDarkRed)));

            // 4. IsSymbolColored
            this.AddHeading("IsSymbolColored");
            this.AddText("The symbol button look: only the content shows at rest, and pointed at, pressed or checked it fills with the highlight.");
            AJutButton symbol = Titled(AJutButton.New(), "+");
            symbol.TitleFont = Pango.FontDescription.FromString("Sans 14");
            symbol.IsSymbolColored = true;
            symbol.SetTooltipText("Add");
            this.AddLabeledDemo("Symbol", symbol);

            AJutToggleButton symbolToggle = Titled(AJutToggleButton.New(), "Pin");
            symbolToggle.IsSymbolColored = true;
            this.AddLabeledDemo("Symbol toggle", symbolToggle);

            // 5. CustomShape
            this.AddHeading("CustomShape");
            this.AddText("A shape for a face. CustomShape takes parsed path mini-language (PathMarkup.Parse), the background slots fill it and the border slots outline it (CustomShapeOutlineThickness, the border thickness by default), and CustomShapeStretch fits it to the button. Clicks land inside the shape only. With nothing sizing it, the button is the shape's own size.");

            m_notched = AJutButton.New();
            m_notched.CustomShape = PathMarkup.Parse(kNotchedShape);
            m_notched.Clicked += this.NotchedButton_Clicked;
            this.AddShape("Unsized: the shape's own 150 x 100, plus its outline", m_notched);
            this.AddLabeledDemo("Clicks", m_clickCount);

            AJutToggleButton circle = Shaped(AJutToggleButton.New(), kCircleShape, ePathStretch.Uniform, 110, 110);
            circle.CustomShapeOutlineThickness = 2.0;
            this.AddShape("Toggle, arc, Uniform", circle);

            m_repeatShape = Shaped(AJutRepeatButton.New(), kArrowShape, ePathStretch.Fill, 120, 60);
            m_repeatShape.Clicked += this.RepeatButton_Clicked;
            this.AddShape("Repeat, hold it", m_repeatShape);

            this.AddShape("Dark red accent", Accented(Shaped(AJutButton.New(), kNotchedShape, ePathStretch.UniformToFill, 150, 100), kDarkRed));

            AJutToggleButton accentCircle = Accented(Shaped(AJutToggleButton.New(), kCircleShape, ePathStretch.Uniform, 110, 110), kDarkRed);
            accentCircle.CustomShapeOutlineThickness = 2.0;
            this.AddShape("Accent toggle, checked look only", accentCircle);

            this.AddShape("Ghosted, still takes clicks inside", Ghosted(Shaped(AJutButton.New(), kNotchedShape, ePathStretch.UniformToFill, 150, 100)));

            AJutButton symbolShape = Shaped(AJutButton.New(), kPlayShape, ePathStretch.Uniform, 60, 60);
            symbolShape.IsSymbolColored = true;
            this.AddShape("Symbol colored, the shape shows pointed at", symbolShape);

            AJutButton wave = Shaped(AJutButton.New(), kWaveShape, ePathStretch.Fill, 160, 110);
            wave.CustomShapeOutlineThickness = 2.0;
            this.AddShape("Cubic curves, Fill", wave);

            foreach (ePathStretch stretch in new[] { ePathStretch.None, ePathStretch.Fill, ePathStretch.Uniform, ePathStretch.UniformToFill })
            {
                this.AddShape($"Stretch {stretch}, 80x40", Shaped(AJutButton.New(), kPlayShape, stretch, 80, 40));
            }

            this.AddShape("Disabled, H V and L", Disabled(Shaped(AJutButton.New(), kClippedCornerShape, ePathStretch.Fill, 220, 60)));

            // 6. The accent
            this.AddHeading("PropagatedAccentColor");
            this.AddText("One accent color, and every state is derived from it, with the text kept readable on it. A slot set by hand still wins.");
            this.AddLabeledDemo("Green accent", Accented(Titled(AJutButton.New(), "Green"), kGreen));
            this.AddLabeledDemo("Yellow accent", Accented(Titled(AJutButton.New(), "Dark text on light"), kYellow));
            this.AddLabeledDemo("Disabled", Disabled(Accented(Titled(AJutButton.New(), "Disabled"), kPurple)));

            this.AddCode(
"""
AJutButton save = AJutButton.New();
save.Title = "Save";
save.PropagatedAccentColor = new ColorArgb(0xFF, 0x26, 0xA2, 0x69);
save.Clicked += this.SaveButton_Clicked;

AJutButton delete = AJutButton.New();
delete.Title = "Delete";
delete.NormalBackground = new ColorArgb(0xFF, 0xE0, 0x1B, 0x24);
delete.NormalForeground = new ColorArgb(0xFF, 0xFF, 0xFF, 0xFF);

// No surface until pointed at, and the symbol look
AJutButton more = AJutButton.New();
more.Title = "More";
more.IsGhost = true;
AJutButton add = AJutButton.New();
add.Title = "+";
add.IsSymbolColored = true;
add.SetTooltipText("Add");

// A toggle, and a repeat button
AJutToggleButton wrap = AJutToggleButton.New();
wrap.Title = "Word wrap";
wrap.IsCheckedChanged += this.WrapToggle_IsCheckedChanged;
AJutRepeatButton step = AJutRepeatButton.New();
step.Title = "Next";
step.Clicked += this.StepButton_Clicked;

// A shape for a face, sized to the shape
AJutButton notched = AJutButton.New();
notched.CustomShape = PathMarkup.Parse("M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z");
notched.SetTooltipText("Notched");
"""
            );
        }

        protected override void OnTeardown ()
        {
            m_notched.Clicked -= this.NotchedButton_Clicked;
            m_repeat.Clicked -= this.RepeatButton_Clicked;
            m_repeatShape.Clicked -= this.RepeatButton_Clicked;
        }

        // ===========[ Events ]================================================
        private void NotchedButton_Clicked (object sender, EventArgs e)
        {
            ++m_clicks;
            m_clickCount.SetText(m_clicks == 1 ? "Clicked once" : $"Clicked {m_clicks} times");
        }

        private void RepeatButton_Clicked (object sender, EventArgs e)
        {
            ++m_repeats;
            m_repeatCount.SetText(m_repeats.ToString());
        }

        // ===========[ Helper Methods ]========================================
        // A shaped button here draws no title, so it carries its row's label as its tooltip
        private void AddShape (string label, AJutButton button)
        {
            button.SetTooltipText(label);
            this.AddLabeledDemo(label, button);
        }

        private static T Titled<T> (T button, string title)
            where T : AJutButton
        {
            button.Title = title;
            return button;
        }

        private static T Ghosted<T> (T button)
            where T : AJutButton
        {
            button.IsGhost = true;
            return button;
        }

        private static T Accented<T> (T button, ColorArgb accent)
            where T : AJutButton
        {
            button.PropagatedAccentColor = accent;
            return button;
        }

        private static T Disabled<T> (T button)
            where T : AJutButton
        {
            button.SetSensitive(false);
            return button;
        }

        private static T Shaped<T> (T button, string markup, ePathStretch stretch, int width, int height)
            where T : AJutButton
        {
            button.CustomShape = PathMarkup.Parse(markup);
            button.CustomShapeStretch = stretch;
            button.SetSizeRequest(width, height);
            return button;
        }
    }
}
