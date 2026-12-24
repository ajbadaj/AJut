namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    /// <summary>The BumpStack demos, the WinUI3 page's three: horizontal, vertical, and clip only, each holding chips in tints of their own</summary>
    public sealed class BumpStackPage : ShowroomPage
    {
        private const string kStackBorder = "AJut_BumpStack_ButtonBorder";
        private const string kChipToFind = "Eight";

        private readonly AJutButton m_bringEightIntoView = AJutButton.New();
        private readonly BumpStack m_horizontal;

        // ===========[ Setup/Construction/Teardown ]===========================
        public BumpStackPage ()
            : base("BumpStack", "A scroll container with a chevron bump button at each end instead of a scroll bar. The buttons appear only when the content overflows, disable at each end, and repeat while held, and the content is inset so scrolling all the way parks a button over empty space. A mouse wheel scrolls a horizontal stack.")
        {
            const int kLength = 320;
            const int kThickness = 44;
            const int kVerticalWidth = 160;
            const int kVerticalHeight = 130;
            const int kRowCount = 8;
            string[] words = { "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten" };

            m_horizontal = MakeStack(Gtk.Orientation.Horizontal);
            BumpStack clip = MakeStack(Gtk.Orientation.Horizontal);
            clip.ScrollingEnabled = false;
            for (int index = 0; index < words.Length; ++index)
            {
                m_horizontal.Children.Add(MakeChip(words[index], index, isVertical: false));
                clip.Children.Add(MakeChip(words[index], index, isVertical: false));
            }

            BumpStack vertical = MakeStack(Gtk.Orientation.Vertical);
            for (int index = 0; index < kRowCount; ++index)
            {
                vertical.Children.Add(MakeChip($"Row {index + 1}", index, isVertical: true));
            }

            this.AddLabeledDemo("Horizontal", ShowroomStyle.TightRoom(m_horizontal, kLength, kThickness));
            m_bringEightIntoView.Title = "Bring Eight into view";
            m_bringEightIntoView.Clicked += this.BringEightIntoView_Clicked;
            this.AddLabeledDemo("ScrollFirstElementIntoView", m_bringEightIntoView);
            this.AddLabeledDemo("Vertical", ShowroomStyle.TightRoom(vertical, kVerticalWidth, kVerticalHeight));
            this.AddLabeledDemo("ScrollingEnabled = false (clip only)", ShowroomStyle.TightRoom(clip, kLength, kThickness));

            this.AddCode(
@"BumpStack stack = BumpStack.New();
stack.BorderColorKey = ""AJut_BumpStack_ButtonBorder"";
stack.BorderThickness = 1.0;
stack.Children.Add(chip);

BumpStack vertical = BumpStack.New();
vertical.Orientation = Gtk.Orientation.Vertical;

BumpStack clip = BumpStack.New();
clip.ScrollingEnabled = false;"
            );
        }

        protected override void OnTeardown () => m_bringEightIntoView.Clicked -= this.BringEightIntoView_Clicked;

        // ===========[ Events ]================================================
        private void BringEightIntoView_Clicked (object sender, EventArgs e) => m_horizontal.ScrollFirstElementIntoView(IsEight);

        // ===========[ Helper Methods ]========================================
        private static bool IsEight (Gtk.Widget chip) => chip.GetName() == kChipToFind;

        private static BumpStack MakeStack (Gtk.Orientation orientation)
        {
            BumpStack stack = BumpStack.New();
            stack.Orientation = orientation;
            stack.BorderColorKey = kStackBorder;
            stack.BorderThickness = 1.0;
            return stack;
        }

        // A chip: a rounded tint with its name in the middle, at a fixed length along the stack
        private static Gtk.Widget MakeChip (string text, int index, bool isVertical)
        {
            const int kChipLength = 70;
            const int kRowHeight = 24;
            const int kChipMargin = 3;
            const int kFirstTint = 70;
            const int kTintStep = 22;

            ThemedView chip = ThemedView.New();
            chip.SetName(text);
            chip.BackgroundColor = new ColorArgb(0x55, (byte)(kFirstTint + (index * kTintStep) % 150), 0x90, 0xC8);
            chip.CornerRadius = 4.0;
            chip.Child = Gtk.Label.New(text);
            chip.SetSizeRequest(isVertical ? -1 : kChipLength, isVertical ? kRowHeight : -1);
            return chip.WithMargin(kChipMargin);
        }
    }
}
