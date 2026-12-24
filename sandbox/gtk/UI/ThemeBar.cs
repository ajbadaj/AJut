namespace AJutShowRoomGtk.UI
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Theming;

    // The bar across the top of the showroom window, so every page can be judged in every look without leaving it: Dark, Light or
    // System, the AJut theme on or off, and Touch on or off. The same bar the other showrooms have.
    //
    // Touch only means something with the AJut theme loaded and a look picked here. Under System the look, touch included, is the
    // desktop's answer, which has no touch, so the check box shows that and is disabled; with the theme off it is disabled and keeps
    // the choice for when the theme comes back. No choice here is saved between runs.
    public sealed class ThemeBar
    {
        private static readonly eAppThemeConfiguration[] kThemeChoices = new[] { eAppThemeConfiguration.Dark, eAppThemeConfiguration.Light, eAppThemeConfiguration.UseSameAsOS };

        private readonly ToggleStrip m_themeStrip = ToggleStrip.New();
        private readonly Gtk.CheckButton m_useThemesCheck = Gtk.CheckButton.NewWithLabel("AJut theme");
        private readonly Gtk.CheckButton m_touchCheck = Gtk.CheckButton.NewWithLabel("Touch");
        private bool m_touchChoice;
        private bool m_isShowingState;

        // ===========[ Setup/Construction/Teardown ]===========================
        public ThemeBar ()
        {
            const int kSpaceBetween = 14;
            const int kRoomAround = 8;

            m_themeStrip.ItemNameSelector = NameOf;
            m_themeStrip.ItemsSource = kThemeChoices;
            m_themeStrip.SelectionChanged += this.ThemeStrip_SelectionChanged;
            m_themeStrip.SetValign(Gtk.Align.Center);

            m_useThemesCheck.SetTooltipText("Off shows every control unthemed, in GTK's own colors");
            m_useThemesCheck.OnToggled += this.UseThemesCheck_OnToggled;
            m_touchCheck.SetTooltipText("The touch palette: lifted button surfaces and no button borders, for touch with no hover");
            m_touchCheck.OnToggled += this.TouchCheck_OnToggled;

            Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, kSpaceBetween).WithMargin(kRoomAround);
            row.Append(ShowroomStyle.Understated("Theme"));
            row.Append(m_themeStrip);
            row.Append(m_useThemesCheck);
            row.Append(m_touchCheck);
            this.View = ShowroomStyle.Surface(ShowroomStyle.ShellBackground, row);

            m_touchChoice = ShowroomApp.ThemeManager.UsesTouchVariant;
            this.ShowState();
        }

        public void Teardown ()
        {
            m_themeStrip.SelectionChanged -= this.ThemeStrip_SelectionChanged;
            m_useThemesCheck.OnToggled -= this.UseThemesCheck_OnToggled;
            m_touchCheck.OnToggled -= this.TouchCheck_OnToggled;
        }

        // ===========[ Events ]================================================
        private void ThemeStrip_SelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            if (!m_isShowingState)
            {
                ShowroomApp.ThemeManager.ThemeConfiguration = (eAppThemeConfiguration)m_themeStrip.SelectedItem;
                this.ShowState();
            }
        }

        private void UseThemesCheck_OnToggled (Gtk.CheckButton sender, EventArgs e)
        {
            if (!m_isShowingState)
            {
                ShowroomApp.UseThemes = m_useThemesCheck.GetActive();
                this.ShowState();
            }
        }

        private void TouchCheck_OnToggled (Gtk.CheckButton sender, EventArgs e)
        {
            if (!m_isShowingState)
            {
                m_touchChoice = m_touchCheck.GetActive();
                this.ShowState();
            }
        }

        // ===========[ Properties ]============================================
        public Gtk.Widget View { get; }

        // ===========[ Helper Methods ]========================================
        // The strip, the check boxes and the touch palette, all by the rules in the class comment. GTK's check boxes raise their
        //  event for this too.
        private void ShowState ()
        {
            m_isShowingState = true;
            eAppThemeConfiguration current = ShowroomApp.ThemeManager.ThemeConfiguration;
            m_themeStrip.SelectedItem = current;

            bool followsTheDesktop = current == eAppThemeConfiguration.UseSameAsOS;
            ShowroomApp.ThemeManager.UsesTouchVariant = !followsTheDesktop && m_touchChoice;
            m_touchCheck.SetActive(ShowroomApp.ThemeManager.UsesTouchVariant);
            m_touchCheck.SetSensitive(!followsTheDesktop && ShowroomApp.UseThemes);
            m_useThemesCheck.SetActive(ShowroomApp.UseThemes);
            m_isShowingState = false;
        }

        private static string NameOf (object choice)
        {
            switch (choice)
            {
                case eAppThemeConfiguration.Dark: return "Dark";
                case eAppThemeConfiguration.Light: return "Light";
                default: return "System";
            }
        }
    }
}
