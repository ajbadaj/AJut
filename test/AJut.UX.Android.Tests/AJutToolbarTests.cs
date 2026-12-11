namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Views;
    using Android.Widget;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What an Android <see cref="AJutToolbar"/> does with a layout: which items it reports hidden and when, which items it
    /// keeps as children and in what order, what its overflow menu lists for each kind of item, and what picking an entry
    /// does. The layout math itself is AJutToolbarRules', tested in AJut.UX.Tests; most of these pass measured lengths in.
    /// </summary>
    [TestClass]
    public class AJutToolbarTests
    {
        private const double kFullLength = 100.0;
        private const double kSmallLength = 40.0;
        private const double kOverflowButtonLength = 30.0;
        private const double kVerticalItemHeight = 32.0;

        [TestMethod]
        public void LayOut_TooShort_HidesLowestPriorityAndReportsHiddenItemsInBarOrder ()
        {
            var first = new AJutToolbarButton(TestHost.RequiredContext) { Label = "First" };
            var kept = new AJutToolbarButton(TestHost.RequiredContext) { Label = "Kept", Priority = 5 };
            var last = new AJutToolbarButton(TestHost.RequiredContext) { Label = "Last" };
            AJutToolbar toolbar = BuildToolbar(first, kept, last);
            int changes = 0;
            toolbar.HiddenItemsChanged += _OnHiddenItemsChanged;

            // Small, the three take 120; hiding Last (tied lowest, nearest the end) leaves 80 plus the overflow button,
            //  still too long, so First goes too
            LayOutButtons(toolbar, 90.0);
            toolbar.HiddenItemsChanged -= _OnHiddenItemsChanged;

            CollectionAssert.AreEqual(new[] { "First", "Last" }, Labels(toolbar.HiddenItems));
            Assert.AreEqual(1, changes);
            Assert.IsTrue(kept.IsSmall, "While anything is hidden, every item still shown is small");

            void _OnHiddenItemsChanged (object? sender, EventArgs e) => ++changes;
        }

        [TestMethod]
        public void LayOut_SameItemsHiddenAgain_RaisesNoChange ()
        {
            AJutToolbar toolbar = BuildToolbar(Button("A"), Button("B"));
            int changes = 0;
            toolbar.HiddenItemsChanged += _OnHiddenItemsChanged;

            LayOutButtons(toolbar, 75.0);
            LayOutButtons(toolbar, 76.0);
            toolbar.HiddenItemsChanged -= _OnHiddenItemsChanged;

            CollectionAssert.AreEqual(new[] { "B" }, Labels(toolbar.HiddenItems));
            Assert.AreEqual(1, changes);

            void _OnHiddenItemsChanged (object? sender, EventArgs e) => ++changes;
        }

        [TestMethod]
        public void LayOut_RoomAgain_ReportsNothingHiddenAndItemsFull ()
        {
            AJutToolbarButton item = Button("A");
            AJutToolbar toolbar = BuildToolbar(item, Button("B"));
            int changes = 0;
            toolbar.HiddenItemsChanged += _OnHiddenItemsChanged;

            LayOutButtons(toolbar, 75.0);
            LayOutButtons(toolbar, 500.0);
            toolbar.HiddenItemsChanged -= _OnHiddenItemsChanged;

            Assert.AreEqual(0, toolbar.HiddenItems.Count);
            Assert.AreEqual(2, changes);
            Assert.IsFalse(item.IsSmall);

            void _OnHiddenItemsChanged (object? sender, EventArgs e) => ++changes;
        }

        [TestMethod]
        public void LayOut_VerticalBarShortOfHeight_HidesAndKeepsLabels_AndANarrowOneRemovesThem ()
        {
            var kept = new AJutToolbarButton(TestHost.RequiredContext) { Label = "Kept", Priority = 1 };
            AJutToolbar toolbar = BuildToolbar(kept, Button("Hidden"));
            toolbar.Orientation = Orientation.Vertical;

            // In a vertical bar the label sits beside the icon, so an item is as tall small as full
            var measures = new List<AJutToolbarItemMeasure>
            {
                new AJutToolbarItemMeasure(kVerticalItemHeight, kVerticalItemHeight, 1, false),
                new AJutToolbarItemMeasure(kVerticalItemHeight, kVerticalItemHeight, 0, false),
            };

            // Room for one item and the overflow button, on a bar wider than its widest item
            double barHeight = kVerticalItemHeight + kOverflowButtonLength;
            toolbar.LayOut(toolbar.Items.ToList(), measures, barHeight, kOverflowButtonLength, kFullLength * 2, kFullLength);
            CollectionAssert.AreEqual(new[] { "Hidden" }, Labels(toolbar.HiddenItems));
            Assert.IsFalse(kept.IsSmall, "Removing a label saves no height, so a wide enough vertical bar keeps them");

            // The same height on a bar narrower than its widest item
            toolbar.LayOut(toolbar.Items.ToList(), measures, barHeight, kOverflowButtonLength, kFullLength / 2, kFullLength);
            Assert.IsTrue(kept.IsSmall);
        }

        [TestMethod]
        public void LayOut_OverflowButtonOff_StillReportsHiddenItems ()
        {
            AJutToolbar toolbar = BuildToolbar(Button("A"), Button("B"));
            toolbar.ShowOverflowButton = false;

            // With no overflow button, nothing is paid for one
            toolbar.LayOut(toolbar.Items.ToList(), Measures(toolbar.Items), 50.0, 0.0);

            CollectionAssert.AreEqual(new[] { "B" }, Labels(toolbar.HiddenItems));
            Assert.AreEqual(ViewStates.Gone, toolbar.OverflowButton.Visibility);
        }

        [TestMethod]
        public void LayOut_HiddenItemsLeaveTheBar_AndComeBackInBarOrder ()
        {
            AJutToolbar toolbar = BuildToolbar(
                new AJutToolbarButton(TestHost.RequiredContext) { Label = "A", Priority = 5 },
                Button("B"),
                new AJutToolbarButton(TestHost.RequiredContext) { Label = "C", Priority = 5 }
            );

            // Small, the three take 120; B has the lowest priority, and hiding it leaves 80 plus the overflow button
            LayOutButtons(toolbar, 110.0);
            CollectionAssert.AreEqual(new[] { "A", "C", "overflow" }, ChildNames(toolbar));
            Assert.AreEqual(ViewStates.Visible, toolbar.OverflowButton.Visibility);

            LayOutButtons(toolbar, 500.0);
            CollectionAssert.AreEqual(new[] { "A", "B", "C", "overflow" }, ChildNames(toolbar));
            Assert.AreEqual(ViewStates.Gone, toolbar.OverflowButton.Visibility);
        }

        [TestMethod]
        public void BuildOverflowMenu_EveryKindHidden_ListsEachAsItsOwnEntry ()
        {
            var dropDown = new AJutToolbarDropDownButton(TestHost.RequiredContext) { Label = "Insert" };
            dropDown.MenuItems.Add(new PopupMenuItem("Row"));
            dropDown.MenuItems.Add(new PopupMenuItem("Column"));
            var bold = new AJutToolbarToggleButton(TestHost.RequiredContext) { Label = "Bold" };
            bold.Checked = true;
            var cut = Button("Cut");
            cut.Enabled = false;
            AJutToolbar toolbar = BuildToolbar(cut, new AJutToolbarSeparator(TestHost.RequiredContext), bold, dropDown);

            LayOutButtons(toolbar, 0.0);

            CollectionAssert.AreEqual(
                new[] { "item Cut disabled", "separator", "toggle Bold checked", "submenu Insert [Row, Column]" },
                DescribeMenu(toolbar.BuildOverflowMenu())
            );
        }

        [TestMethod]
        public void BuildOverflowMenu_HiddenItems_PassTheirIconsThrough ()
        {
            var image = new ColorDrawable(Color.Black);
            PathMarkupData path = PathMarkup.Parse("M0,0 L10,0 L10,10 Z");
            AJutToolbarButton cut = Button("Cut");
            cut.Icon = image;
            var bold = new AJutToolbarToggleButton(TestHost.RequiredContext) { Label = "Bold", Icon = path };
            var insert = new AJutToolbarDropDownButton(TestHost.RequiredContext) { Label = "Insert", Icon = image };
            insert.MenuItems.Add(new PopupMenuItem("Row"));
            AJutToolbar toolbar = BuildToolbar(cut, bold, insert, Button("Paste"));

            LayOutButtons(toolbar, 0.0);
            List<PopupMenuItem> entries = toolbar.BuildOverflowMenu();

            Assert.AreSame(image, entries[0].Icon);
            Assert.AreSame(path, entries[1].Icon);
            Assert.AreSame(image, entries[2].Icon);
            Assert.IsNull(entries[3].Icon);
        }

        [TestMethod]
        public void BuildOverflowMenu_HiddenDropDown_ListsItsOwnMenuItems ()
        {
            var row = new PopupMenuItem("Row");
            var dropDown = new AJutToolbarDropDownButton(TestHost.RequiredContext) { Label = "Insert" };
            dropDown.MenuItems.Add(row);
            AJutToolbar toolbar = BuildToolbar(dropDown);
            LayOutButtons(toolbar, 0.0);

            // Built twice, as the menu is each time it opens: the drop down's own item is listed, and stays in its own menu
            toolbar.BuildOverflowMenu();
            PopupMenuItem submenu = toolbar.BuildOverflowMenu().Single();

            Assert.AreSame(row, submenu.Items.Single());
            Assert.AreSame(row, dropDown.MenuItems.Single());
        }

        [TestMethod]
        public void PickOverflowItem_Button_Clicks ()
        {
            AJutToolbarButton button = Button("Cut");
            int clicks = 0;
            button.Click += _OnClick;
            AJutToolbar toolbar = BuildToolbar(button);

            toolbar.PickOverflowItem(button);
            button.Click -= _OnClick;

            Assert.AreEqual(1, clicks);

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void PickOverflowItem_DisabledButton_DoesNothing ()
        {
            AJutToolbarButton button = Button("Cut");
            button.Enabled = false;
            int clicks = 0;
            button.Click += _OnClick;
            AJutToolbar toolbar = BuildToolbar(button);

            toolbar.PickOverflowItem(button);
            button.Click -= _OnClick;

            Assert.AreEqual(0, clicks);

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        // The repeats themselves come later, on the UI thread this test holds, and their timing is RepeatClickSchedule's,
        //  tested in AJut.UX.Tests; what is checked here is that the item is held as a repeat button is
        [TestMethod]
        public void RepeatButton_Held_ClicksOnThePressAndStaysHeld ()
        {
            var zoomIn = new AJutToolbarRepeatButton(TestHost.RequiredContext) { Label = "Zoom in" };
            int clicks = 0;
            zoomIn.Click += _OnClick;
            BuildToolbar(zoomIn);
            try
            {
                zoomIn.DispatchKeyEvent(_Key(KeyEventActions.Down, Keycode.Space));
                Assert.AreEqual(1, clicks, "The press clicks at once");
                Assert.IsTrue(zoomIn.Pressed, "and the item is held, repeating until it is let go");

                zoomIn.DispatchKeyEvent(_Key(KeyEventActions.Up, Keycode.Space));
                Assert.AreEqual(1, clicks, "Letting go ends the hold without clicking again");
                Assert.IsFalse(zoomIn.Pressed);
            }
            finally
            {
                zoomIn.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e) => ++clicks;

            static KeyEvent _Key (KeyEventActions action, Keycode key)
            {
                long now = Android.OS.SystemClock.UptimeMillis();
                return new KeyEvent(now, now, action, key, 0);
            }
        }

        [TestMethod]
        public void PickOverflowItem_RepeatButton_ClicksOnce ()
        {
            var zoomIn = new AJutToolbarRepeatButton(TestHost.RequiredContext) { Label = "Zoom in", Icon = new ColorDrawable(Color.Black) };
            int clicks = 0;
            zoomIn.Click += _OnClick;
            AJutToolbar toolbar = BuildToolbar(zoomIn);
            LayOutButtons(toolbar, 0.0);

            PopupMenuItem entry = toolbar.BuildOverflowMenu().Single();
            toolbar.PickOverflowItem(zoomIn);
            zoomIn.Click -= _OnClick;

            Assert.AreEqual("Zoom in", entry.Text);
            Assert.AreSame(zoomIn.Icon, entry.Icon);
            Assert.AreEqual(1, clicks);
            Assert.IsFalse(zoomIn.Pressed, "A menu entry cannot be held, so the pick leaves nothing repeating");

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void PickOverflowItem_Toggle_TogglesAndClicks ()
        {
            var toggle = new AJutToolbarToggleButton(TestHost.RequiredContext) { Label = "Bold" };
            int clicks = 0;
            toggle.Click += _OnClick;
            AJutToolbar toolbar = BuildToolbar(toggle);

            toolbar.PickOverflowItem(toggle);
            toggle.Click -= _OnClick;

            Assert.IsTrue(toggle.Checked);
            Assert.AreEqual(1, clicks);

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void OverflowButton_Opened_ListsWhatIsHiddenNow_AndPickingAnEntryClicksItsItem ()
        {
            AJutToolbarButton cut = Button("Cut");
            int clicks = 0;
            cut.Click += _OnClick;
            AJutToolbar toolbar = BuildToolbar(Button("Copy"), cut);
            using (TestHost.Attach(toolbar))
            {
                // Room for one small item and the overflow button: Cut, nearest the end, hides
                LayOutButtons(toolbar, kSmallLength + kOverflowButtonLength);
                toolbar.OverflowButton.IsOpen = true;
                try
                {
                    IMenu menu = toolbar.OverflowButton.ShownMenu!.Menu!;
                    Assert.AreEqual(1, menu.Size());
                    Assert.AreEqual("Cut", menu.GetItem(0)!.TitleFormatted!.ToString());

                    menu.PerformIdentifierAction(menu.GetItem(0)!.ItemId, 0);
                    Assert.AreEqual(1, clicks);
                }
                finally
                {
                    toolbar.OverflowButton.IsOpen = false;
                    cut.Click -= _OnClick;
                }
            }

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void Measure_JustTooNarrow_RemovesTheLastItemsLabelFirst ()
        {
            AJutToolbarButton first = Button("First");
            AJutToolbarButton last = Button("Last");
            first.Icon = new ColorDrawable(Color.Black);
            last.Icon = new ColorDrawable(Color.Black);
            AJutToolbar toolbar = BuildToolbar(first, last);
            int unlimited = View.MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);
            toolbar.Measure(unlimited, unlimited);
            int fullWidth = toolbar.MeasuredWidth;

            toolbar.Measure(View.MeasureSpec.MakeMeasureSpec(fullWidth - 1, MeasureSpecMode.Exactly), unlimited);

            Assert.IsTrue(last.IsSmall);
            Assert.IsFalse(first.IsSmall);
            Assert.AreEqual(0, toolbar.HiddenItems.Count, "Removing one label is room enough, so nothing hides");
        }

        [TestMethod]
        public void Measure_VerticalBarWithAnIcon_EveryItemKeepsAnIconSlot_AndAHorizontalOrIconlessBarNone ()
        {
            AJutToolbarButton draw = Button("Draw");
            draw.Icon = new ColorDrawable(Color.Black);
            var snap = new AJutToolbarToggleButton(TestHost.RequiredContext) { Label = "Snap" };
            AJutToolbar toolbar = BuildToolbar(draw, new AJutToolbarSeparator(TestHost.RequiredContext), snap);
            int unlimited = View.MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);

            // 1. Vertical, with one icon: the item without one keeps its slot, so the labels line up
            toolbar.Orientation = Orientation.Vertical;
            toolbar.Measure(unlimited, unlimited);
            Assert.IsTrue(((IAJutToolbarItem)snap).KeepsIconSlot, "On a vertical bar with an icon, an item with none keeps an icon slot");

            // 2. The same bar horizontal
            toolbar.Orientation = Orientation.Horizontal;
            toolbar.Measure(unlimited, unlimited);
            Assert.IsFalse(((IAJutToolbarItem)snap).KeepsIconSlot, "A horizontal bar keeps no icon slots");

            // 3. Vertical again, once the only icon is gone
            toolbar.Orientation = Orientation.Vertical;
            draw.Icon = null;
            toolbar.Measure(unlimited, unlimited);
            Assert.IsFalse(((IAJutToolbarItem)snap).KeepsIconSlot, "A vertical bar with no icons keeps no icon slots");
        }

        [TestMethod]
        public void Inflated_DeclaredViewsBecomeItems_WithTheirSettings ()
        {
            View root = LayoutInflater.From(TestHost.RequiredContext)!.Inflate(Resource.Layout.ajut_toolbar_test, null)!;
            var toolbar = (AJutToolbar)root;

            Assert.AreEqual(Orientation.Vertical, toolbar.Orientation);
            Assert.IsFalse(toolbar.ShowOverflowButton);
            Assert.AreEqual(3, toolbar.Items.Count);
            var cut = (AJutToolbarButton)toolbar.Items[0];
            Assert.AreEqual("Cut", cut.Label);
            Assert.AreEqual(3, cut.Priority);
            Assert.IsInstanceOfType(cut.Icon, typeof(PathMarkupData), "A string icon is path markup");
            Assert.IsInstanceOfType(toolbar.Items[1], typeof(AJutToolbarSeparator));
            Assert.AreEqual("Bold", ((AJutToolbarToggleButton)toolbar.Items[2]).Label);
        }

        // ===========[ Helpers ]===================================
        private static AJutToolbarButton Button (string label) => new AJutToolbarButton(TestHost.RequiredContext) { Label = label };

        private static AJutToolbar BuildToolbar (params View[] items)
        {
            var toolbar = new AJutToolbar(TestHost.RequiredContext);
            foreach (View item in items)
            {
                toolbar.Items.Add(item);
            }

            return toolbar;
        }

        private static void LayOutButtons (AJutToolbar toolbar, double barLength)
        {
            toolbar.LayOut(toolbar.Items.ToList(), Measures(toolbar.Items), barLength, kOverflowButtonLength);
        }

        private static List<AJutToolbarItemMeasure> Measures (IEnumerable<View> items)
        {
            return items.Select(
                item => item switch
                {
                    AJutToolbarSeparator => new AJutToolbarItemMeasure(9.0, 9.0, 0, true),
                    AJutToolbarButton button => new AJutToolbarItemMeasure(kFullLength, kSmallLength, button.Priority, false),
                    AJutToolbarRepeatButton repeatButton => new AJutToolbarItemMeasure(kFullLength, kSmallLength, repeatButton.Priority, false),
                    AJutToolbarToggleButton toggle => new AJutToolbarItemMeasure(kFullLength, kSmallLength, toggle.Priority, false),
                    AJutToolbarDropDownButton dropDown => new AJutToolbarItemMeasure(kFullLength, kSmallLength, dropDown.Priority, false),
                    _ => throw new ArgumentException("Not a toolbar item", nameof(items)),
                }
            ).ToList();
        }

        private static string[] Labels (IEnumerable<View> items) => items.OfType<AJutToolbarButton>().Select(button => button.Label ?? string.Empty).ToArray();

        private static string[] ChildNames (AJutToolbar toolbar)
        {
            var names = new List<string>();
            for (int index = 0; index < toolbar.ChildCount; ++index)
            {
                View child = toolbar.GetChildAt(index)!;
                names.Add(ReferenceEquals(child, toolbar.OverflowButton) ? "overflow" : ((AJutToolbarButton)child).Label ?? string.Empty);
            }

            return names.ToArray();
        }

        private static string[] DescribeMenu (List<PopupMenuItem> entries)
        {
            return entries.Select(
                entry => entry switch
                {
                    { IsSeparator: true } => "separator",
                    { HasSubmenu: true } => $"submenu {entry.Text} [{string.Join(", ", entry.Items.Select(item => item.Text))}]",
                    { IsCheckable: true } => $"toggle {entry.Text}{(entry.IsChecked ? " checked" : string.Empty)}{(entry.IsEnabled ? string.Empty : " disabled")}",
                    _ => $"item {entry.Text}{(entry.IsEnabled ? string.Empty : " disabled")}",
                }
            ).ToArray();
        }
    }
}
