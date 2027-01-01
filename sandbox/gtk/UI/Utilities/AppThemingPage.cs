namespace AJutShowRoomGtk.UI.Utilities
{
    using System;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    /// <summary>
    /// What an app does to make AJut's look its own: its colors in the palette, its style rules, a panel in a color that is data, and
    /// handlers that let its pages go
    /// </summary>
    public sealed class AppThemingPage : ShowroomPage
    {
        private const string kPanelKey = "AJut_Brush_ControlBackground";
        private const string kWordKey = "AJut_Brush_PrimaryHighlight";

        private const string kStartingRules =
            """
            label.showroom-word { color: var(--ajut-AJut_Brush_PrimaryHighlight); font-weight: bold; }
            button.showroom-round { border-radius: 14px; padding: 4px 18px; }
            """;

        private static readonly ColorArgb kPanelColor = new ColorArgb(0xFF, 0x18, 0x6E, 0x11);
        private static readonly AJutGradientStop[] kPanelGradient =
        [
            new AJutGradientStop(0.0, new ColorArgb(0xFF, 0x7A, 0x1F, 0x5C)),
            new AJutGradientStop(1.0, new ColorArgb(0xFF, 0x1B, 0x3A, 0x7A)),
        ];

        // AJut's highlight and each of its shades, light then dark
        private static readonly BrandColor[] kOrange =
        [
            new BrandColor("AJut_Color_PrimaryHighlight", new ColorArgb(0xFF, 0xC4, 0x56, 0x0A), new ColorArgb(0xFF, 0xE0, 0x6C, 0x1A)),
            new BrandColor("AJut_Color_PrimaryHighlightDark", new ColorArgb(0xFF, 0x7F, 0x36, 0x04), new ColorArgb(0xFF, 0x7A, 0x36, 0x08)),
            new BrandColor("AJut_Color_PrimaryHighlightBright", new ColorArgb(0xFF, 0xF0, 0x7A, 0x1E), new ColorArgb(0xFF, 0xFF, 0x8A, 0x33)),
            new BrandColor("AJut_Color_PrimaryHighlightDesat", new ColorArgb(0xFF, 0xD0, 0x95, 0x6A), new ColorArgb(0xDD, 0x8A, 0x5A, 0x3A)),
            new BrandColor("AJut_Color_PrimaryHighlightTint", new ColorArgb(0x37, 0xC4, 0x56, 0x0A), new ColorArgb(0x37, 0xE0, 0x6C, 0x1A)),
        ];

        private readonly Gtk.TextView m_rulesEditor = Gtk.TextView.New();
        private readonly Gtk.Label m_rulesResult = ShowroomStyle.Understated(String.Empty);
        private readonly ThemedView m_panel = ThemedView.New();
        private readonly Gtk.Label m_clickCount = Gtk.Label.New("Not clicked yet");
        private AppStylesheet m_stylesheet;
        private int m_clicks;

        // ===========[ Setup/Construction/Teardown ]===========================
        static AppThemingPage ()
        {
            // The rules on this page name a palette key that no control draws with, so with no theme loaded it is up to the app what it is
            ThemedColors.SetUnthemedDefault(kWordKey, new ColorArgb(0xFF, 0x1B, 0x6A, 0xCB), new ColorArgb(0xFF, 0x62, 0xA0, 0xEA));
            ThemedColors.SetUnthemedDefault(kPanelKey, new ColorArgb(0xFF, 0xE1, 0xDE, 0xDB), new ColorArgb(0xFF, 0x2B, 0x2B, 0x2B));
        }

        public AppThemingPage ()
            : base("App Theming", "How an app makes AJut's look its own. Try the theme bar with each of these on: they all follow light, dark, and the theme being on or off. Leaving the page puts everything back.")
        {
            this.AddPalette();
            this.AddStylesheet();
            this.AddPanel();
            this.AddWeakRelay();
        }

        protected override void OnTeardown ()
        {
            this.UseAJutsColors();
            this.TakeRulesAway();
        }

        // ===========[ Events ]================================================
        // Static, each given the page, so WeakRelay can hook them up without the button holding the page
        private static void OnOrangeClicked (AppThemingPage page, EventArgs e) => page.UseOrange();
        private static void OnAJutsOwnClicked (AppThemingPage page, EventArgs e) => page.UseAJutsColors();
        private static void OnApplyClicked (AppThemingPage page, EventArgs e) => page.ApplyRules();
        private static void OnTakeAwayClicked (AppThemingPage page, EventArgs e) => page.TakeRulesAway();
        private static void OnColorClicked (AppThemingPage page, EventArgs e) => page.m_panel.BackgroundColor = kPanelColor;
        private static void OnGradientClicked (AppThemingPage page, EventArgs e) => page.m_panel.BackgroundGradient = kPanelGradient;
        private static void OnItsKeyClicked (AppThemingPage page, EventArgs e)
        {
            page.m_panel.BackgroundColor = null;
            page.m_panel.BackgroundGradient = null;
        }

        private static void OnCountClicked (AppThemingPage page, Gtk.Button sender) => page.m_clickCount.SetText($"Clicked: {++page.m_clicks}");

        // ===========[ Helper Methods ]========================================
        private void AddPalette ()
        {
            this.AddHeading("A color of the app's own in the palette");
            this.AddText("ThemedColors.SetThemedColor sets a palette key, light and dark, and every AJut control and GTK widget that uses the key follows at once. The highlight has five shades, each a key of its own. With the AJut theme off there is no palette, and controls keep their unthemed colors.");
            this.AddDemo(MakeRow(this.MakeButton("Orange", OnOrangeClicked), this.MakeButton("AJut's own", OnAJutsOwnClicked)));

            AJutToggleButton toggle = AJutToggleButton.New();
            toggle.Title = "AJutToggleButton";
            toggle.IsChecked = true;
            Gtk.ToggleButton stockToggle = Gtk.ToggleButton.NewWithLabel("ToggleButton");
            stockToggle.SetActive(true);
            Gtk.Switch stockSwitch = Gtk.Switch.New();
            stockSwitch.SetActive(true);
            this.AddDemo(MakeRow(toggle, Controls.AutoBrushPage.MakePill("AutoBrushBorder"), stockToggle, stockSwitch));
            this.AddCode(
@"ThemedColors.SetThemedColor(""AJut_Color_PrimaryHighlight"", light, dark);
ThemedColors.RemoveThemedColor(""AJut_Color_PrimaryHighlight"");"
            );
        }

        private void AddStylesheet ()
        {
            const int kEditorHeight = 80;
            const int kEditorPadding = 8;

            this.AddHeading("The app's own style rules");
            this.AddText("AppStylesheet.Add takes GTK CSS, for what only a stylesheet can set, such as the color of a label's text. Any palette key is a color in it, as var(--ajut-TheKey). The rules win over AJut's, themed and unthemed. Change them here and apply them: what GTK can't read is skipped and listed.");

            m_rulesEditor.SetMonospace(true);
            m_rulesEditor.SetLeftMargin(kEditorPadding);
            m_rulesEditor.SetTopMargin(kEditorPadding);
            m_rulesEditor.GetBuffer().SetText(kStartingRules, -1);
            Gtk.ScrolledWindow room = Gtk.ScrolledWindow.New();
            room.SetPolicy(Gtk.PolicyType.Automatic, Gtk.PolicyType.Automatic);
            room.SetMinContentHeight(kEditorHeight);
            room.SetChild(m_rulesEditor);
            this.AddDemo(room, Gtk.Align.Fill);
            this.AddDemo(MakeRow(this.MakeButton("Apply", OnApplyClicked), this.MakeButton("Take away", OnTakeAwayClicked)));
            this.AddDemo(m_rulesResult);

            Gtk.Label word = Gtk.Label.New("A label, class showroom-word");
            word.AddCssClass("showroom-word");
            Gtk.Button round = Gtk.Button.NewWithLabel("A button, class showroom-round");
            round.AddCssClass("showroom-round");
            this.AddDemo(MakeRow(word, round));
            this.AddCode(
@"AppStylesheet sheet = AppStylesheet.Add(
    ""label.showroom-word { color: var(--ajut-AJut_Brush_PrimaryHighlight); }""
);
label.AddCssClass(""showroom-word"");

// Only to take them away again
sheet.Dispose();"
            );
        }

        private void AddPanel ()
        {
            const int kPanelMargin = 16;

            this.AddHeading("ThemedView in a color or a gradient");
            this.AddText("A panel's background is named by palette key, and takes a color or a gradient too, for a color that is data. Those are the same in every theme, and with null the panel goes back to its key.");
            this.AddDemo(MakeRow(this.MakeButton("Color", OnColorClicked), this.MakeButton("Gradient", OnGradientClicked), this.MakeButton("Its key", OnItsKeyClicked)));

            m_panel.BackgroundColorKey = kPanelKey;
            m_panel.BorderColorKey = ShowroomStyle.Divider;
            m_panel.BorderThickness = 1.0;
            m_panel.CornerRadius = 6.0;
            m_panel.Child = Controls.AutoBrushPage.MakePill("In the panel").WithMargin(kPanelMargin);
            this.AddDemo(m_panel);
            this.AddCode(
@"panel.BackgroundColorKey = ""AJut_Brush_ControlBackground"";
panel.BackgroundColor = new ColorArgb(0xFF, 0x18, 0x6E, 0x11);
panel.BackgroundGradient = [new AJutGradientStop(0.0, top), new AJutGradientStop(1.0, bottom)];
panel.BackgroundGradient = null;    // Back to its key"
            );
        }

        private void AddWeakRelay ()
        {
            this.AddHeading("Handlers that let a page go");
            this.AddText("GTK holds on to whatever handles its signals, so a page that hooks up its own buttons the plain way is never let go. Through WeakRelay it is. Every button on this page is hooked up that way.");
            Gtk.Button button = Gtk.Button.NewWithLabel("Click to count");
            button.OnClicked += WeakRelay.For<AppThemingPage, Gtk.Button>(this, OnCountClicked);
            this.AddDemo(MakeRow(button, m_clickCount));
            this.AddCode(
@"button.OnClicked += WeakRelay.For<MyPage, Gtk.Button>(this, OnCountClicked);
ajutButton.Clicked += WeakRelay.ForEvent<MyPage, EventArgs>(this, OnSaveClicked);

private static void OnCountClicked (MyPage page, Gtk.Button sender) => page.Count();"
            );
        }

        private void UseOrange ()
        {
            foreach (BrandColor color in kOrange)
            {
                ThemedColors.SetThemedColor(color.Key, color.Light, color.Dark);
            }
        }

        private void UseAJutsColors ()
        {
            foreach (BrandColor color in kOrange)
            {
                ThemedColors.RemoveThemedColor(color.Key);
            }
        }

        private void ApplyRules ()
        {
            Gtk.TextBuffer buffer = m_rulesEditor.GetBuffer();
            buffer.GetBounds(out Gtk.TextIter start, out Gtk.TextIter end);
            string rules = buffer.GetText(start, end, false);
            if (m_stylesheet == null)
            {
                m_stylesheet = AppStylesheet.Add(rules);
            }
            else
            {
                m_stylesheet.Rules = rules;
            }

            m_rulesResult.SetText(m_stylesheet.Errors.Count == 0 ? "In effect" : String.Join('\n', m_stylesheet.Errors));
        }

        private void TakeRulesAway ()
        {
            m_stylesheet?.Dispose();
            m_stylesheet = null;
            m_rulesResult.SetText("Not in effect");
        }

        private AJutButton MakeButton (string title, Action<AppThemingPage, EventArgs> onClicked)
        {
            AJutButton button = AJutButton.New();
            button.Title = title;
            button.Clicked += WeakRelay.ForEvent<AppThemingPage, EventArgs>(this, onClicked);
            return button;
        }

        private static Gtk.Box MakeRow (params Gtk.Widget[] widgets)
        {
            const int kSpaceBetween = 12;

            Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, kSpaceBetween);
            foreach (Gtk.Widget widget in widgets)
            {
                widget.SetValign(Gtk.Align.Center);
                row.Append(widget);
            }

            return row;
        }

        // ===========[ Subclasses/structs ]====================================
        private readonly record struct BrandColor (string Key, ColorArgb Light, ColorArgb Dark);
    }
}
