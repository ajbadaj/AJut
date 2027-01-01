namespace AJutShowRoomGtk.UI
{
    using System.Collections.Generic;

    // The layout every control page shares, the same as the other showrooms: a title, a description, the live demo, then the code
    // that built the demo. The page scrolls vertically.
    //
    // To add a page: derive from this, build the page in the constructor with the Add methods, take off in OnTeardown every handler
    // it put on something, and list it in ShowroomAreas.
    public class ShowroomPage : IShowroomPage
    {
        private const int kPagePadding = 20;
        private const int kSpaceBetween = 12;

        private readonly Gtk.Box m_document = Gtk.Box.New(Gtk.Orientation.Vertical, kSpaceBetween).WithMargin(kPagePadding);
        private readonly List<ShowroomCodeDisplay> m_codeDisplays = new List<ShowroomCodeDisplay>();

        // ===========[ Setup/Construction/Teardown ]===========================
        public ShowroomPage (string title, string description)
        {
            Gtk.ScrolledWindow scroll = Gtk.ScrolledWindow.New();
            scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            scroll.SetChild(m_document);
            this.View = ShowroomStyle.Surface(ShowroomStyle.PageBackground, scroll);

            m_document.Append(ShowroomStyle.Title(title));
            if (description != null)
            {
                this.AddText(description);
            }
        }

        /// <summary>Lets go of everything the page hooked up: its code displays, then whatever the page itself added</summary>
        public void Teardown ()
        {
            foreach (ShowroomCodeDisplay codeDisplay in m_codeDisplays)
            {
                codeDisplay.Teardown();
            }

            m_codeDisplays.Clear();
            this.OnTeardown();
        }

        /// <summary>Unhooks what a page added on top of the shared layout</summary>
        protected virtual void OnTeardown ()
        {
        }

        // ===========[ Properties ]============================================
        public Gtk.Widget View { get; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Adds a section heading</summary>
        protected void AddHeading (string text)
        {
            Gtk.Label heading = ShowroomStyle.Heading(text);
            heading.SetMarginTop(kSpaceBetween);
            m_document.Append(heading);
        }

        /// <summary>Adds a paragraph of explanation</summary>
        protected void AddText (string text) => m_document.Append(ShowroomStyle.Body(text));

        /// <summary>Adds a demo widget, at the page's start and its own size unless <paramref name="alignment"/> says otherwise</summary>
        protected void AddDemo (Gtk.Widget demo, Gtk.Align alignment = Gtk.Align.Start)
        {
            demo.SetHalign(alignment);
            m_document.Append(demo);
        }

        /// <summary>A labeled row, label on the left, for laying variants of a control side by side</summary>
        protected void AddLabeledDemo (string label, Gtk.Widget demo)
        {
            const int kLabelWidth = 180;
            const int kLabelCharacters = 24;

            Gtk.Label labelText = ShowroomStyle.Body(label);
            labelText.SetSizeRequest(kLabelWidth, -1);
            labelText.SetMaxWidthChars(kLabelCharacters);

            demo.SetHalign(Gtk.Align.Start);
            demo.SetValign(Gtk.Align.Center);

            Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, kSpaceBetween);
            row.Append(labelText);
            row.Append(demo);
            m_document.Append(row);
        }

        /// <summary>Adds the code display, showing the code that built the demo above it</summary>
        protected void AddCode (string code)
        {
            var codeDisplay = new ShowroomCodeDisplay(code);
            m_codeDisplays.Add(codeDisplay);
            this.AddDemo(codeDisplay.View, Gtk.Align.Fill);
        }
    }
}
