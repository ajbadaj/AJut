namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut.UX.Controls;

    /// <summary>
    /// The SimpleWrapPanel demo: uneven chips, enough of them to take several lines at any size of the window, with one that starts
    /// hidden so bringing it back has a widget join the flow. A second panel holds stock widgets at their own size. Both are as wide as
    /// the page and wrap again as the window narrows.
    /// </summary>
    public sealed class SimpleWrapPanelPage : ShowroomPage
    {
        private readonly AJutButton m_toggle = AJutButton.New();
        private Gtk.Widget m_epsilon;

        // ===========[ Setup/Construction/Teardown ]===========================
        public SimpleWrapPanelPage ()
            : base("SimpleWrapPanel", "Flows its widgets left to right at their own size and wraps to the next line when the next one would run past the width. HorizontalSpacing and VerticalSpacing gap them, and one that isn't visible takes no place.")
        {
            const int kFramePadding = 8;
            const string kHiddenChip = "Epsilon";

            this.AddHeading("Chips across the page");
            this.AddText("Change the window's width and they wrap again. Epsilon starts hidden: the button brings it back into the flow between Delta and Zeta.");
            m_toggle.Title = "Show or hide Epsilon";
            m_toggle.Clicked += this.OnToggleEpsilon;
            this.AddDemo(m_toggle);

            SimpleWrapPanel chips = SimpleWrapPanel.New();
            string[] names =
            {
                "Alpha", "Beta", "Gamma", "Delta", kHiddenChip, "Zeta", "Eta", "Theta", "Iota", "Kappa", "Lambda", "Mu",
                "Nu", "Xi", "Omicron", "Pi", "Rho", "Sigma", "Tau", "Upsilon", "Phi", "Chi", "Psi", "Omega",
            };
            foreach (string name in names)
            {
                Gtk.Widget chip = AutoBrushPage.MakePill(name);
                chips.Append(chip);
                if (name == kHiddenChip)
                {
                    chip.SetVisible(false);
                    m_epsilon = chip;
                }
            }

            this.AddDemo(ShowroomStyle.Card(ShowroomStyle.PageBackground, chips.WithMargin(kFramePadding)), Gtk.Align.Fill);

            this.AddHeading("Stock widgets across the page");
            this.AddText("Each widget at its own size. Narrow the window and the line wraps.");
            SimpleWrapPanel stock = SimpleWrapPanel.New();
            stock.HorizontalSpacing = 12.0;
            stock.VerticalSpacing = 8.0;
            stock.Append(Gtk.Button.NewWithLabel("Push button"));
            stock.Append(Gtk.Button.NewWithLabel("A longer push button"));
            stock.Append(Gtk.CheckButton.NewWithLabel("Checkbox"));
            stock.Append(Gtk.Switch.New());
            stock.Append(Gtk.DropDown.NewFromStrings(new[] { "Drop-down", "Second choice" }));
            stock.Append(Gtk.Label.New("A label"));
            stock.Append(Gtk.Entry.New());
            this.AddDemo(stock, Gtk.Align.Fill);

            this.AddCode(
@"SimpleWrapPanel panel = SimpleWrapPanel.New();
panel.HorizontalSpacing = 8.0;
panel.VerticalSpacing = 6.0;
panel.Append(chip);"
            );
        }

        protected override void OnTeardown () => m_toggle.Clicked -= this.OnToggleEpsilon;

        // ===========[ Events ]================================================
        private void OnToggleEpsilon (object sender, EventArgs e) => m_epsilon.SetVisible(!m_epsilon.GetVisible());
    }
}
