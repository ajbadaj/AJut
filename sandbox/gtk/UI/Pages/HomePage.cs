namespace AJutShowRoomGtk.UI.Pages
{
    using System;
    using AJut.UX.Controls;

    // The landing page: what the showroom is, and a card per area
    public sealed class HomePage : ShowroomPage
    {
        private readonly Action<int> m_openArea;
        private readonly AJutButton[] m_exploreButtons = new AJutButton[ShowroomAreas.All.Count];

        // ===========[ Setup/Construction/Teardown ]===========================
        public HomePage (Action<int> openArea)
            : base("What do we have here?", "This app shows what AJut.UX.Gtk can do, with the code beside each example, and it's the testing ground for the library on Linux.")
        {
            const int kCardPadding = 12;

            m_openArea = openArea;
            this.AddText("Pick an area on the left, or from the cards below. The other showrooms have the same areas and the same page names, so what you find here you can find there.");
            this.AddText("Use the theme bar along the top to switch between dark, light, and the desktop's setting, to turn the AJut theme off, and to try the touch look. Every control has to look right every way. Debug > Theme Tester shows each one in its states side by side.");

            for (int index = 0; index < m_exploreButtons.Length; ++index)
            {
                ShowroomArea area = ShowroomAreas.All[index];
                AJutButton explore = AJutButton.New();
                explore.Title = "Explore";
                explore.SetHalign(Gtk.Align.Start);
                explore.Clicked += this.ExploreButton_Clicked;
                m_exploreButtons[index] = explore;

                Gtk.Box card = Gtk.Box.New(Gtk.Orientation.Vertical, 6).WithMargin(kCardPadding);
                card.Append(ShowroomStyle.Heading(area.Title));
                card.Append(ShowroomStyle.Body(area.Blurb));
                card.Append(explore);
                this.AddDemo(ShowroomStyle.Card(ShowroomStyle.SidebarBackground, card), Gtk.Align.Fill);
            }
        }

        protected override void OnTeardown ()
        {
            foreach (AJutButton button in m_exploreButtons)
            {
                button.Clicked -= this.ExploreButton_Clicked;
            }
        }

        // ===========[ Events ]================================================
        private void ExploreButton_Clicked (object sender, EventArgs e) => m_openArea(Array.IndexOf(m_exploreButtons, (AJutButton)sender));
    }
}
