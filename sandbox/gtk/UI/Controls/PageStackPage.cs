namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // The PageStack demos, the WinUI3 page's three: horizontal, vertical, and a few pages. The stack and progression button
    // properties sit at the top and turn all three at once. The pages are translucent tints of their own, like the WinUI3 page's.
    public sealed class PageStackPage : ShowroomPage
    {
        private const string kStackBorder = "AJut_BumpStack_ButtonBorder";

        private readonly Gtk.CheckButton m_showDots;
        private readonly Gtk.CheckButton m_showPageCount;
        private readonly Gtk.CheckButton m_customContent;
        private readonly Gtk.CheckButton m_isGhost;
        private readonly Gtk.CheckButton m_hasAccent;
        private readonly ColorEditIngressControl m_accent = ColorEditIngressControl.New();
        private readonly Gtk.Scale m_transitionMilliseconds;
        private readonly Gtk.Scale m_pagePeek;
        private readonly Gtk.Scale m_pageSpacing;
        private readonly Gtk.Scale m_buttonMaxLength;
        private readonly Gtk.Scale m_buttonEdgeMargin;
        private readonly Gtk.Scale m_buttonContentMargin;
        private readonly Gtk.Scale m_buttonPaddingSides;
        private readonly Gtk.Scale m_buttonPaddingEnds;
        private readonly Gtk.Scale m_buttonCornerRadius;
        private readonly PageStack m_horizontal = MakeStack(Gtk.Orientation.Horizontal);
        private readonly PageStack m_vertical = MakeStack(Gtk.Orientation.Vertical);
        private readonly PageStack m_few = MakeStack(Gtk.Orientation.Horizontal);
        private readonly Gtk.Label m_selectedIndex = ShowroomStyle.Body(String.Empty);

        // ===========[ Setup/Construction/Teardown ]===========================
        public PageStackPage ()
            : base("PageStack", "BumpStack's sibling for paging: one page shows at a time, and the neighbor pages peek in, faded, past the page buttons. A click on a page button or a dot runs an animated transition. With the stack focused, the arrow keys, Home and End page too. The dot strip shows DotReach dots each side of the current page, plus a smaller, faded edge dot while there are more pages past them; clicking an edge dot goes just past the range.")
        {
            const int kWidth = 420;
            const int kHeight = 180;
            const int kVerticalWidth = 260;
            const int kVerticalHeight = 240;
            const int kFewHeight = 120;
            const int kHorizontalPageCount = 20;
            const int kVerticalPageCount = 6;

            // 1. The settings, for every stack below
            this.AddHeading("PageStack properties (every stack below)");
            m_showDots = this.AddCheckBox("ShowDots", isOn: true);
            m_showPageCount = this.AddCheckBox("ShowPageCount", isOn: true);
            m_transitionMilliseconds = this.AddSlider("TransitionDuration, in milliseconds", 1500, 600);
            m_pagePeek = this.AddSlider("PagePeek", 60, 16);
            m_pageSpacing = this.AddSlider("PageSpacing", 30, 8);

            this.AddText("Progression buttons");
            m_buttonMaxLength = this.AddSlider("ProgressionButtonMaxLength (0 runs the full length)", 250, 90);
            m_buttonEdgeMargin = this.AddSlider("ProgressionButtonEdgeMargin", 20, 3);
            m_buttonContentMargin = this.AddSlider("ProgressionButtonContentMargin (end pages)", 40, 3);
            m_buttonPaddingSides = this.AddSlider("ProgressionButtonPadding, left and right", 20, 9);
            m_buttonPaddingEnds = this.AddSlider("ProgressionButtonPadding, top and bottom", 20, 7);
            m_buttonCornerRadius = this.AddSlider("ProgressionButtonCornerRadius", 30, 0);
            m_customContent = this.AddCheckBox("BackButtonContent and ForwardButtonContent, as pictures", isOn: false);
            m_isGhost = this.AddCheckBox("ProgressionButtonIsGhost", isOn: true);
            m_hasAccent = this.AddCheckBox("ProgressionButtonPropagatedAccentColor", isOn: false);
            m_accent.EditColor = new ColorArgb(0xFF, 0x2E, 0x7D, 0x5B);
            m_accent.EditColorChanged += this.OnSettingChanged;
            this.AddLabeledDemo("The accent", m_accent);

            // 2. The stacks
            m_horizontal.DotReach = 3;
            for (int index = 0; index < kHorizontalPageCount; ++index)
            {
                m_horizontal.Children.Add(MakePage($"Page {index + 1}", index));
            }

            m_horizontal.SetSizeRequest(kWidth, kHeight);
            m_horizontal.SelectedIndexChanged += this.OnSelectedIndexChanged;
            this.AddLabeledDemo("Horizontal, 20 pages, DotReach = 3", m_horizontal);
            this.AddLabeledDemo("SelectedIndexChanged", m_selectedIndex);

            for (int index = 0; index < kVerticalPageCount; ++index)
            {
                m_vertical.Children.Add(MakePage($"Card {index + 1}", index));
            }

            m_vertical.SetSizeRequest(kVerticalWidth, kVerticalHeight);
            this.AddLabeledDemo("Vertical, 6 pages", m_vertical);

            // 3. The index is set before the pages are added
            m_few.SelectedIndex = 2;
            foreach (string name in new[] { "First", "Second", "Third" })
            {
                m_few.Children.Add(MakePage(name, m_few.Children.Count));
            }

            m_few.SetSizeRequest(kWidth, kFewHeight);
            this.AddLabeledDemo("Three pages, starting on the last", m_few);
            this.ShowSelectedIndex();
            this.ApplySettings();

            this.AddCode(
@"PageStack stack = PageStack.New();
stack.ShowDots = true;
stack.DotReach = 3;
stack.ShowPageCount = true;
stack.Children.Add(page); // each page is given the whole page area
stack.SelectedIndex = 4;  // runs a transition to it
stack.SelectedIndexChanged += this.OnPageChanged;

// The progression buttons are AJutButtons, run at most ProgressionButtonMaxLength (90 by default; 0 runs the full
// length) along their side, and sit ProgressionButtonEdgeMargin (3 by default) off the edge. The first and last
// pages sit ProgressionButtonContentMargin (3 by default) past their button.
stack.ProgressionButtonMaxLength = 120;
stack.ProgressionButtonCornerRadius = 4;
stack.ProgressionButtonPadding = new AJutButton.ButtonPadding(8, 4, 8, 4);
stack.ProgressionButtonIsGhost = false;
stack.ProgressionButtonPropagatedAccentColor = new ColorArgb(0xFF, 0x2E, 0x7D, 0x5B);
stack.BackButtonContent = backPicture; // any Gdk.Paintable"
            );
        }

        protected override void OnTeardown ()
        {
            m_accent.EditColorChanged -= this.OnSettingChanged;
            m_horizontal.SelectedIndexChanged -= this.OnSelectedIndexChanged;
        }

        // ===========[ Events ]================================================
        private static void OnCheckToggled (PageStackPage page, Gtk.CheckButton sender) => page.ApplySettings();
        private static void OnSliderMoved (PageStackPage page, Gtk.Range sender) => page.ApplySettings();
        private void OnSettingChanged (object sender, EventArgs e) => this.ApplySettings();
        private void OnSelectedIndexChanged (object sender, EventArgs e) => this.ShowSelectedIndex();

        // ===========[ Helper Methods ]========================================
        private void ShowSelectedIndex () => m_selectedIndex.SetText($"SelectedIndex: {m_horizontal.SelectedIndex}");

        private void ApplySettings ()
        {
            // The settings report as they are made, before the rest of them are there
            if (m_hasAccent == null)
            {
                return;
            }

            bool isCustomContent = m_customContent.GetActive();
            foreach (PageStack stack in new[] { m_horizontal, m_vertical, m_few })
            {
                bool isHorizontal = stack.Orientation == Gtk.Orientation.Horizontal;
                stack.ShowDots = m_showDots.GetActive();
                stack.ShowPageCount = m_showPageCount.GetActive();
                stack.TransitionDuration = TimeSpan.FromMilliseconds(m_transitionMilliseconds.GetValue());
                stack.PagePeek = m_pagePeek.GetValue();
                stack.PageSpacing = m_pageSpacing.GetValue();
                stack.ProgressionButtonMaxLength = m_buttonMaxLength.GetValue();
                stack.ProgressionButtonEdgeMargin = m_buttonEdgeMargin.GetValue();
                stack.ProgressionButtonContentMargin = m_buttonContentMargin.GetValue();
                stack.ProgressionButtonPadding = new AJutButton.ButtonPadding(
                    m_buttonPaddingSides.GetValue(),
                    m_buttonPaddingEnds.GetValue(),
                    m_buttonPaddingSides.GetValue(),
                    m_buttonPaddingEnds.GetValue()
                );
                stack.ProgressionButtonCornerRadius = m_buttonCornerRadius.GetValue();
                stack.ProgressionButtonIsGhost = m_isGhost.GetActive();
                stack.ProgressionButtonPropagatedAccentColor = m_hasAccent.GetActive() ? m_accent.EditColor : null;
                stack.BackButtonContent = isCustomContent ? FindPicture(isHorizontal ? "go-previous-symbolic" : "go-up-symbolic") : null;
                stack.ForwardButtonContent = isCustomContent ? FindPicture(isHorizontal ? "go-next-symbolic" : "go-down-symbolic") : null;
            }
        }

        private Gtk.CheckButton AddCheckBox (string text, bool isOn)
        {
            Gtk.CheckButton check = Gtk.CheckButton.NewWithLabel(text);
            check.SetActive(isOn);
            check.OnToggled += WeakRelay.For<PageStackPage, Gtk.CheckButton>(this, OnCheckToggled);
            this.AddDemo(check);
            return check;
        }

        // A slider over whole numbers from zero, with its value beside it
        private Gtk.Scale AddSlider (string label, double most, double startingValue)
        {
            const int kSliderWidth = 260;

            Gtk.Scale slider = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, 0.0, most, 1.0);
            slider.SetSizeRequest(kSliderWidth, -1);
            slider.SetDrawValue(true);
            slider.SetValuePos(Gtk.PositionType.Right);
            slider.SetValue(startingValue);
            slider.OnValueChanged += WeakRelay.For<PageStackPage, Gtk.Range>(this, OnSliderMoved);
            this.AddLabeledDemo(label, slider);
            return slider;
        }

        // A picture from the desktop's icon theme
        private static Gdk.Paintable FindPicture (string name)
        {
            const int kPictureSize = 16;
            return Gtk.IconTheme.GetForDisplay(Gdk.Display.GetDefault()).LookupByGicon(Gio.ThemedIcon.New(name), kPictureSize, 1, Gtk.TextDirection.None, 0);
        }

        private static PageStack MakeStack (Gtk.Orientation orientation)
        {
            PageStack stack = PageStack.New();
            stack.Orientation = orientation;
            stack.BorderColorKey = kStackBorder;
            stack.BorderThickness = 1.0;
            return stack;
        }

        // A page: a rounded tint with its name in the middle
        internal static Gtk.Widget MakePage (string text, int index)
        {
            const int kFirstTint = 70;
            const int kTintStep = 37;
            const int kTintRange = 150;

            ThemedView page = ThemedView.New();
            page.BackgroundColor = new ColorArgb(0x88, (byte)(kFirstTint + ((index * kTintStep) % kTintRange)), 0x90, 0xC8);
            page.CornerRadius = 6.0;
            page.Child = Gtk.Label.New(text);
            return page;
        }
    }
}
