namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using System.Collections.ObjectModel;
    using AJut.UX.Controls;
    using AJut.UX.Theming;

    public sealed class ToggleStripPage : ShowroomPage
    {
        private static readonly string[] kSizes = new[] { "Small", "Medium", "Large" };
        private static readonly string[] kManyItems = new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India", "Juliett" };
        private static readonly string[] kSevenItems = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };

        private readonly ObservableCollection<string> m_growingItems = new ObservableCollection<string> { "One", "Two" };
        private readonly Gtk.Label m_singleSelection = ShowroomStyle.Understated(String.Empty);
        private readonly ToggleStrip m_single;
        private readonly AJutButton m_addItem = AJutButton.New();

        // ===========[ Setup/Construction/Teardown ]===========================
        public ToggleStripPage ()
            : base("ToggleStrip", "Mutually exclusive options, laid out as a strip of toggle buttons. Use it instead of a drop-down for two to four choices. AllowMultiSelect and AllowNoSelection loosen the rules, and OverflowBehavior decides what happens when the items do not fit.")
        {
            // 1. Selecting
            m_single = MakeStrip(kSizes);
            m_single.SelectionChanged += this.Single_SelectionChanged;
            this.AddLabeledDemo("Single select", m_single);
            this.AddLabeledDemo("Selected", m_singleSelection);
            this.ShowSingleSelection();

            ToggleStrip multi = MakeStrip(kSizes);
            multi.AllowMultiSelect = true;
            this.AddLabeledDemo("Multi select", multi);

            ToggleStrip none = MakeStrip(kSizes);
            none.AllowNoSelection = true;
            this.AddLabeledDemo("No selection allowed", none);

            ToggleStrip choices = MakeStrip(kSizes);
            choices.AllowMultiSelect = true;
            choices.AllowNoSelection = true;
            choices.AddNone = true;
            choices.AddAll = true;
            this.AddLabeledDemo("AddNone and AddAll", choices);

            ToggleStrip uniform = MakeStrip("A", "Wide one", "B");
            uniform.EnsureUniformSize = true;
            this.AddLabeledDemo("Uniform size", uniform);

            ToggleStrip disabled = MakeStrip(kSizes);
            disabled.Sensitive = false;
            this.AddLabeledDemo("Disabled", disabled);

            // 2. Items that don't fit
            this.AddHeading("Overflow");
            this.AddText("Drag the divider to change how much room the strips have. The Scroll strip also scrolls with the mouse wheel, and by dragging its items.");
            this.AddDemo(MakeOverflowSplit(), Gtk.Align.Fill);

            // 3. Top to bottom
            this.AddHeading("Vertical");
            ToggleStrip vertical = MakeStrip(kSizes);
            vertical.Orientation = Gtk.Orientation.Vertical;
            this.AddLabeledDemo("Single select", vertical);
            this.AddLabeledDemo("OverflowPopup, 90 pixels tall", MakeShortVerticalStrip(eToggleStripOverflow.OverflowPopup));
            this.AddLabeledDemo("Scroll, 120 pixels tall", MakeShortVerticalStrip(eToggleStripOverflow.Scroll));

            // 4. Rows
            this.AddHeading("Wrap");
            this.AddText("Given less room than it wants, a Wrap strip puts the items that do not fit on the next row (the next column, when vertical), and every row stretches to the strip's length.");
            this.AddLabeledDemo("Multi select, 220 pixels wide", MakeWrapStrip(Gtk.Orientation.Horizontal));
            this.AddLabeledDemo("Vertical, 120 pixels tall", MakeWrapStrip(Gtk.Orientation.Vertical));

            // 5. A source that changes
            this.AddHeading("Following its source");
            ToggleStrip following = ToggleStrip.New();
            following.ItemsSource = m_growingItems;
            this.AddLabeledDemo("Observable source", following);
            m_addItem.Title = "Add an item";
            m_addItem.Clicked += this.AddItem_Clicked;
            this.AddLabeledDemo(String.Empty, m_addItem);

            this.AddCode(
@"ToggleStrip sizes = ToggleStrip.New();
sizes.ItemsSource = new[] { ""Small"", ""Medium"", ""Large"" };
sizes.OverflowBehavior = eToggleStripOverflow.OverflowPopup;
sizes.Orientation = Gtk.Orientation.Vertical; // or Horizontal, the default
sizes.SelectionChanged += this.Sizes_SelectionChanged;

// or, through a binding set
bindings.BindSelectedItem(sizes, viewModel, nameof(ViewModel.Size), () => viewModel.Size, v => viewModel.Size = (string)v);"
            );
        }

        protected override void OnTeardown ()
        {
            m_single.SelectionChanged -= this.Single_SelectionChanged;
            m_addItem.Clicked -= this.AddItem_Clicked;
        }

        // ===========[ Events ]================================================
        private void Single_SelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => this.ShowSingleSelection();
        private void AddItem_Clicked (object sender, EventArgs e) => m_growingItems.Insert(1, $"New {m_growingItems.Count + 1}");

        // ===========[ Helper Methods ]========================================
        private void ShowSingleSelection () => m_singleSelection.SetText(m_single.SelectedItem?.ToString() ?? "(none)");

        private static ToggleStrip MakeStrip (params string[] items)
        {
            ToggleStrip strip = ToggleStrip.New();
            strip.ItemsSource = items;
            return strip;
        }

        // The overflow strips fill the left pane of a split, so dragging the divider is what squeezes them
        private static Gtk.Widget MakeOverflowSplit ()
        {
            const int kSplitHeight = 330;
            const int kStartPosition = 330;
            const int kPanePadding = 8;
            const int kRowSpacing = 6;

            Gtk.Box strips = Gtk.Box.New(Gtk.Orientation.Vertical, kRowSpacing).WithMargin(kPanePadding);
            foreach (eToggleStripOverflow overflow in new[] { eToggleStripOverflow.Clip, eToggleStripOverflow.Scroll, eToggleStripOverflow.OverflowPopup, eToggleStripOverflow.Wrap })
            {
                ToggleStrip strip = MakeStrip(kManyItems);
                strip.OverflowBehavior = overflow;
                strips.Append(ShowroomStyle.Understated(overflow.ToString()));
                strips.Append(strip);
            }

            // Multi select with two already picked, so a pick from the menu can be seen to come into the strip ahead of the
            //  earlier selections rather than staying in the menu
            ToggleStrip multi = MakeStrip(kManyItems);
            multi.AllowMultiSelect = true;
            multi.OverflowBehavior = eToggleStripOverflow.OverflowPopup;
            multi.SelectedItem = kManyItems[2];
            strips.Append(ShowroomStyle.Understated("OverflowPopup, multi select, Alpha and Charlie picked"));
            strips.Append(multi);

            Gtk.Paned split = Gtk.Paned.New(Gtk.Orientation.Horizontal);
            split.SetStartChild(ShowroomStyle.Surface(ShowroomStyle.ShellBackground, strips));
            split.SetEndChild(ShowroomStyle.Understated("The divider is the left edge of this pane.").WithMargin(kPanePadding));
            split.SetShrinkStartChild(false);
            split.SetPosition(kStartPosition);
            split.SetSizeRequest(-1, kSplitHeight);
            return split;
        }

        private static Gtk.Widget MakeShortVerticalStrip (eToggleStripOverflow overflow)
        {
            const int kMenuHeight = 90;
            const int kScrollHeight = 120;

            ToggleStrip strip = MakeStrip(kManyItems);
            strip.OverflowBehavior = overflow;
            strip.Orientation = Gtk.Orientation.Vertical;
            return ShowroomStyle.TightRoom(strip, -1, overflow == eToggleStripOverflow.Scroll ? kScrollHeight : kMenuHeight);
        }

        private static Gtk.Widget MakeWrapStrip (Gtk.Orientation orientation)
        {
            const int kWidth = 220;
            const int kRoomForRows = 90;
            const int kHeight = 120;

            bool isVertical = orientation == Gtk.Orientation.Vertical;
            ToggleStrip strip = MakeStrip(kSevenItems);
            strip.AllowMultiSelect = !isVertical;
            strip.OverflowBehavior = eToggleStripOverflow.Wrap;
            strip.Orientation = orientation;
            strip.SetHalign(Gtk.Align.Start);
            strip.SetValign(Gtk.Align.Start);
            return ShowroomStyle.TightRoom(strip, kWidth, isVertical ? kHeight : kRoomForRows);
        }
    }
}
