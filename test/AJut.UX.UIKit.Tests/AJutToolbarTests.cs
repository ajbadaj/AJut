namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using CoreGraphics;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using UIKit;

    /// <summary>
    /// What a UIKit <see cref="AJutToolbar"/> does with a layout: which items it reports hidden and when, which items it
    /// keeps as subviews, what its overflow menu lists for each kind of item, and what picking an entry does. The layout
    /// math itself is AJutToolbarRules', tested in AJut.UX.Tests; most of these pass measured lengths in, as Android's do.
    /// </summary>
    [TestClass]
    public class AJutToolbarTests
    {
        private const double kFullLength = 100.0;
        private const double kSmallLength = 40.0;
        private const double kOverflowButtonLength = 30.0;
        private const double kVerticalItemHeight = 32.0;
        private const string kSquare = "M0,0 L10,0 L10,10 Z";

        // A repeat button's delay and interval, short so a hold repeats quickly, and how long a test waits for repeats
        //  before calling it a failure: long enough that only a button that never repeats reaches it
        private static readonly TimeSpan kRepeatTiming = TimeSpan.FromMilliseconds(10);
        private static readonly TimeSpan kRepeatWaitLimit = TimeSpan.FromSeconds(10);
        private const int kClicksThatProveARepeat = 3;

        [TestMethod]
        public void LayOut_TooShort_HidesLowestPriorityAndReportsHiddenItemsInBarOrder ()
        {
            var kept = new AJutToolbarButton { Label = "Kept", Priority = 5 };
            AJutToolbar toolbar = BuildToolbar(Button("First"), kept, Button("Last"));
            int changes = 0;
            toolbar.HiddenItemsChanged += _OnHiddenItemsChanged;

            // Small, the three take 120; hiding Last (tied lowest, nearest the end) leaves 80 plus the overflow button,
            //  still too long, so First goes too
            LayOutButtons(toolbar, 90.0);
            toolbar.HiddenItemsChanged -= _OnHiddenItemsChanged;

            CollectionAssert.AreEqual(new[] { "First", "Last" }, Labels(toolbar.HiddenItems));
            Assert.AreEqual(1, changes);
            Assert.IsTrue(kept.IsSmall, "While anything is hidden, every item still shown is small");

            void _OnHiddenItemsChanged (object sender, EventArgs e) => ++changes;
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

            void _OnHiddenItemsChanged (object sender, EventArgs e) => ++changes;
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

            void _OnHiddenItemsChanged (object sender, EventArgs e) => ++changes;
        }

        [TestMethod]
        public void LayOut_VerticalBarShortOfHeight_HidesAndKeepsLabels_AndANarrowOneRemovesThem ()
        {
            var kept = new AJutToolbarButton { Label = "Kept", Priority = 1 };
            AJutToolbar toolbar = BuildToolbar(kept, Button("Hidden"));
            toolbar.Orientation = UILayoutConstraintAxis.Vertical;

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
            Assert.IsTrue(toolbar.OverflowButton.Hidden);
        }

        [TestMethod]
        public void LayOut_HiddenItemsLeaveTheBar_AndComeBack ()
        {
            AJutToolbarButton hidden = Button("B");
            AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "A", Priority = 5 }, hidden, new AJutToolbarButton { Label = "C", Priority = 5 });

            // Small, the three take 120; B has the lowest priority, and hiding it leaves 80 plus the overflow button
            LayOutButtons(toolbar, 110.0);
            CollectionAssert.AreEquivalent(new[] { "A", "C", "overflow" }, SubviewNames(toolbar));
            Assert.IsNull(hidden.Superview);
            Assert.IsFalse(toolbar.OverflowButton.Hidden);

            LayOutButtons(toolbar, 500.0);
            CollectionAssert.AreEquivalent(new[] { "A", "B", "C", "overflow" }, SubviewNames(toolbar));
            Assert.IsTrue(toolbar.OverflowButton.Hidden);
        }

        [TestMethod]
        public void LayoutSubviews_ItemTheAppHides_IsNeitherOnTheBarNorInTheMenu ()
        {
            AJutToolbarButton gone = Button("Gone");
            AJutToolbar toolbar = BuildToolbar(Button("A"), gone);
            gone.Hidden = true;
            using (TestHost.Attach(toolbar))
            {
                // Narrow enough to hide something: only A is left to hide
                toolbar.Frame = new CGRect(0, 0, 10, 60);
                toolbar.LayoutIfNeeded();

                CollectionAssert.AreEqual(new[] { "A" }, Labels(toolbar.HiddenItems));
                CollectionAssert.AreEqual(new[] { "A" }, toolbar.BuildOverflowMenu().Select(entry => entry.Text).ToArray());
            }
        }

        [TestMethod]
        public void BuildOverflowMenu_EveryKindHidden_ListsEachAsItsOwnEntry ()
        {
            var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
            dropDown.MenuItems.Add(new PopupMenuItem("Row"));
            dropDown.MenuItems.Add(new PopupMenuItem("Column"));
            var bold = new AJutToolbarToggleButton { Label = "Bold", IsChecked = true };
            AJutToolbarButton cut = Button("Cut");
            cut.Enabled = false;
            AJutToolbar toolbar = BuildToolbar(cut, new AJutToolbarSeparator(), bold, dropDown);

            LayOutButtons(toolbar, 0.0);

            CollectionAssert.AreEqual(
                new[] { "item Cut disabled", "separator", "toggle Bold checked", "submenu Insert [Row, Column]" },
                DescribeMenu(toolbar.BuildOverflowMenu())
            );
        }

        [TestMethod]
        public void BuildOverflowMenu_HiddenItems_PassTheirIconsThrough ()
        {
            UIImage image = UIImage.GetSystemImage("star");
            PathMarkupData path = PathMarkup.Parse(kSquare);
            var cut = new AJutToolbarButton { Label = "Cut", Icon = image };
            var bold = new AJutToolbarToggleButton { Label = "Bold", Icon = path };
            var insert = new AJutToolbarDropDownButton { Label = "Insert", Icon = image };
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
            var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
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
        public void PickOverflowItem_Button_Taps ()
        {
            AJutToolbarButton button = Button("Cut");
            int taps = 0;
            button.TouchUpInside += _OnTap;

            AJutToolbar.PickOverflowItem(button);
            button.TouchUpInside -= _OnTap;

            Assert.AreEqual(1, taps);

            void _OnTap (object sender, EventArgs e) => ++taps;
        }

        [TestMethod]
        public void PickOverflowItem_DisabledButton_DoesNothing ()
        {
            AJutToolbarButton button = Button("Cut");
            button.Enabled = false;
            int taps = 0;
            button.TouchUpInside += _OnTap;

            AJutToolbar.PickOverflowItem(button);
            button.TouchUpInside -= _OnTap;

            Assert.AreEqual(0, taps);

            void _OnTap (object sender, EventArgs e) => ++taps;
        }

        [TestMethod]
        public void PickOverflowItem_Toggle_TogglesBeforeItsTap ()
        {
            var toggle = new AJutToolbarToggleButton { Label = "Bold" };
            bool? checkedAtTap = null;
            toggle.TouchUpInside += _OnTap;

            AJutToolbar.PickOverflowItem(toggle);
            toggle.TouchUpInside -= _OnTap;

            Assert.IsTrue(toggle.IsChecked);
            Assert.AreEqual(true, checkedAtTap, "A handler reads the new check, as it does on a tap");

            void _OnTap (object sender, EventArgs e) => checkedAtTap = toggle.IsChecked;
        }

        [TestMethod]
        public async Task RepeatButton_Held_RepeatsUntilLetGo ()
        {
            var nudge = new AJutToolbarRepeatButton { Label = "Nudge", Delay = kRepeatTiming, Interval = kRepeatTiming };
            int clicks = 0;
            nudge.TouchUpInside += _OnTap;
            AJutToolbar toolbar = BuildToolbar(nudge);
            using (TestHost.Attach(toolbar))
            {
                // What UIKit calls as a finger lands on the button and lifts off it
                var touch = new UITouch();
                var touchEvent = new UIEvent();
                nudge.BeginTracking(touch, touchEvent);
                await WaitUntilAsync(() => clicks >= kClicksThatProveARepeat);
                nudge.EndTracking(touch, touchEvent);
                int clicksAtRelease = clicks;

                // Long enough for several more repeats, had the release not stopped them
                await Task.Delay(kRepeatTiming * 10);
                nudge.TouchUpInside -= _OnTap;

                Assert.IsTrue(clicksAtRelease >= kClicksThatProveARepeat, "Held, it clicks again and again");
                Assert.AreEqual(clicksAtRelease, clicks, "Let go, it stops");
            }

            void _OnTap (object sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public async Task OverflowButton_HiddenRepeatButton_PickedClicksOnce ()
        {
            var nudge = new AJutToolbarRepeatButton { Label = "Nudge", Delay = kRepeatTiming, Interval = kRepeatTiming };
            int clicks = 0;
            nudge.TouchUpInside += _OnTap;
            AJutToolbar toolbar = BuildToolbar(Button("Copy"), nudge);

            // Room for one small item and the overflow button: Nudge, nearest the end, hides
            LayOutButtons(toolbar, kSmallLength + kOverflowButtonLength);
            UIMenuElement[] elements = toolbar.OverflowButton.ProvideMenuElements();
            toolbar.OverflowButton.MenuItems.Single().Invoke();

            // Long enough for several repeats, had the pick started one
            await Task.Delay(kRepeatTiming * 10);
            nudge.TouchUpInside -= _OnTap;

            Assert.AreEqual("Nudge", elements.Single().Title);
            Assert.AreEqual(1, clicks, "A menu pick is one click, with nothing held to repeat");

            void _OnTap (object sender, EventArgs e) => ++clicks;
        }

        [TestMethod]
        public void OverflowButton_MenuOpening_ListsWhatIsHiddenNow_AndPickingAnEntryTapsItsItem ()
        {
            AJutToolbarButton cut = Button("Cut");
            int taps = 0;
            cut.TouchUpInside += _OnTap;
            AJutToolbar toolbar = BuildToolbar(Button("Copy"), cut);

            // Room for one small item and the overflow button: Cut, nearest the end, hides
            LayOutButtons(toolbar, kSmallLength + kOverflowButtonLength);
            UIMenuElement[] elements = toolbar.OverflowButton.ProvideMenuElements();
            toolbar.OverflowButton.MenuItems.Single().Invoke();
            cut.TouchUpInside -= _OnTap;

            Assert.AreEqual("Cut", elements.Single().Title);
            Assert.AreEqual(1, taps);

            void _OnTap (object sender, EventArgs e) => ++taps;
        }

        [TestMethod]
        public void LayoutSubviews_VerticalBarWithAnIcon_GivesIconlessItemsAnIconSlot ()
        {
            var withIcon = new AJutToolbarButton { Label = "Zoom in", Icon = PathMarkup.Parse(kSquare) };
            AJutToolbarButton noIcon = Button("Reset zoom");
            AJutToolbar toolbar = BuildToolbar(withIcon, noIcon);
            double slot = MobileLook.AJutToolbar.IconSize + MobileLook.AJutToolbar.IconLabelGap;
            using (TestHost.Attach(toolbar))
            {
                // Side by side, there is nothing to line up
                AJutToolbarItemSizes horizontal = ((IAJutToolbarItem)noIcon).MeasureSizes();

                toolbar.Orientation = UILayoutConstraintAxis.Vertical;
                toolbar.LayoutIfNeeded();
                AJutToolbarItemSizes vertical = ((IAJutToolbarItem)noIcon).MeasureSizes();
                Assert.AreEqual(horizontal.FullWidth + slot, vertical.FullWidth, 0.001, "Stacked under an item with an icon, its label starts after an icon's slot");
                Assert.AreEqual(horizontal.SmallWidth, vertical.SmallWidth, 0.001, "Small, it shrinks its label into the icon column, and keeps no slot");

                // With no icon on the bar there is nothing to line up with
                withIcon.Icon = null;
                toolbar.LayoutIfNeeded();
                Assert.AreEqual(horizontal.FullWidth, ((IAJutToolbarItem)noIcon).MeasureSizes().FullWidth, 0.001);
            }
        }

        [TestMethod]
        public void MeasureSizes_EveryItem_IsAtLeastMinItemSize ()
        {
            AJutToolbarButton tiny = Button("A");
            AJutToolbar toolbar = BuildToolbar(tiny);
            toolbar.MinItemSize = 60;
            using (TestHost.Attach(toolbar))
            {
                toolbar.LayoutIfNeeded();
                AJutToolbarItemSizes sizes = ((IAJutToolbarItem)tiny).MeasureSizes();

                Assert.AreEqual(60.0, sizes.FullWidth, 0.001);
                Assert.AreEqual(60.0, sizes.SmallWidth, 0.001);
                Assert.AreEqual(60.0, sizes.Height, 0.001);
            }
        }

        [TestMethod]
        public void MeasureSizes_LabelOnlyItemSmall_ShrinksToMinItemSize_UnlessItsInitialsNeedMore ()
        {
            AJutToolbarButton resetZoom = Button("Reset zoom");
            var item = (IAJutToolbarItem)resetZoom;
            AJutToolbar toolbar = BuildToolbar(resetZoom);
            toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Clip;
            using (TestHost.Attach(toolbar))
            {
                toolbar.LayoutIfNeeded();
                Assert.AreEqual((double)toolbar.MinItemSize, item.MeasureSizes().SmallWidth, 0.001, "Cut off, the label fits whatever room there is");
                Assert.IsTrue(item.MeasureSizes().FullWidth > item.MeasureSizes().SmallWidth);

                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
                resetZoom.Initials = "RESET";
                toolbar.LayoutIfNeeded();
                Assert.IsTrue(item.MeasureSizes().SmallWidth > (double)toolbar.MinItemSize, "Initials that need more room widen the item");
            }
        }

        [TestMethod]
        public void MeasureSizes_LabelOnlyItemEllipsis_KeepsItsFirstLetter ()
        {
            // An ellipsis alone reads as the overflow button's, so a trimmed label always keeps its first letter, whatever
            //  room MinItemSize leaves
            AJutToolbarButton resetZoom = Button("Reset zoom");
            AJutToolbar toolbar = BuildToolbar(resetZoom);
            toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Ellipsis;
            toolbar.MinItemSize = 1;
            using (TestHost.Attach(toolbar))
            {
                toolbar.LayoutIfNeeded();
                double padding = 2.0 * MobileLook.AJutToolbar.ItemPaddingHorizontal;
                double letterAndEllipsis = new Foundation.NSString("R\u2026")
                    .GetSizeUsingAttributes(new UIStringAttributes { Font = UIFont.GetPreferredFontForTextStyle(UIFontTextStyle.Body) }).Width;

                Assert.AreEqual(padding + Math.Ceiling(letterAndEllipsis), ((IAJutToolbarItem)resetZoom).MeasureSizes().SmallWidth, 0.001);
            }
        }

        [TestMethod]
        public void IsSmall_LabelOnlyItem_ShowsItsInitials_OrItsOwn ()
        {
            AJutToolbarButton resetZoom = Button("Reset zoom");
            AJutToolbar toolbar = BuildToolbar(Button("Copy"), resetZoom);

            // Room for both small and nothing hidden
            LayOutButtons(toolbar, kSmallLength * 2);
            resetZoom.LayoutIfNeeded();
            UILabel label = TestHost.Descendants<UILabel>(resetZoom).Single();
            Assert.IsTrue(resetZoom.IsSmall);
            Assert.AreEqual("RZ", label.Text);

            resetZoom.Initials = "Rz";
            resetZoom.LayoutIfNeeded();
            Assert.AreEqual("Rz", label.Text, "The item's own initials win over the ones worked out from its label");
        }

        [TestMethod]
        public void SmallestSize_VerticalBar_IsItsSmallestLook_NotALabelOnlyItemsFullLabel ()
        {
            AJutToolbarButton resetZoom = Button("Reset zoom");
            AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "Zoom in", Icon = PathMarkup.Parse(kSquare) }, resetZoom);
            toolbar.Orientation = UILayoutConstraintAxis.Vertical;
            toolbar.Padding = new UIEdgeInsets(0, 0, 0, 0);

            CGSize minimum = toolbar.SmallestSize;
            double widestSmall = toolbar.Items.Cast<IAJutToolbarItem>().Max(item => item.MeasureSizes().SmallWidth);
            double border = 2.0 * (double)toolbar.BorderThickness;

            Assert.AreEqual(widestSmall + border, (double)minimum.Width, 0.001);
            Assert.IsTrue((double)minimum.Width < ((IAJutToolbarItem)resetZoom).MeasureSizes().FullWidth, "The bar can narrow past a label-only item's whole label, which shrinks");
        }

        [TestMethod]
        public void SmallestSize_HorizontalBar_IsItsTallestItemAcross_AndItsOverflowButtonAlong ()
        {
            AJutToolbar toolbar = BuildToolbar(Button("Cut"), Button("Paste"));
            toolbar.Padding = new UIEdgeInsets(0, 0, 0, 0);

            CGSize minimum = toolbar.SmallestSize;
            double border = 2.0 * (double)toolbar.BorderThickness;

            Assert.AreEqual((double)toolbar.MinItemSize + border, (double)minimum.Height, 0.001, "As tall as its items, each at least MinItemSize");
            Assert.IsTrue((double)minimum.Width < (2.0 * (double)toolbar.MinItemSize) + border, "As long as its overflow button, everything else hidden");
        }

        [TestMethod]
        public void SmallestSize_VerticalBar_IsTheSharedRule_OnItsOwnMeasures ()
        {
            // Uneven padding, so a side counted on the wrong axis shows
            const float kTop = 1f;
            const float kLeft = 2f;
            const float kBottom = 3f;
            const float kRight = 4f;

            AJutToolbar toolbar = BuildToolbar(
                new AJutToolbarButton { Label = "Zoom in", Icon = PathMarkup.Parse(kSquare) },
                new AJutToolbarSeparator(),
                Button("Reset zoom")
            );
            toolbar.Orientation = UILayoutConstraintAxis.Vertical;
            toolbar.Padding = new UIEdgeInsets(kTop, kLeft, kBottom, kRight);

            // Read first, since the bar hands its items their settings before measuring them
            CGSize smallest = toolbar.SmallestSize;

            // A vertical bar's items are along it by their height, and across it by their width when small. The overflow
            //  button has no label, so its own size is its small size.
            List<AJutToolbarItemMeasure> measures = toolbar.Items.Cast<IAJutToolbarItem>().Select(_ToMeasure).ToList();
            CGSize overflowButton = toolbar.OverflowButton.IntrinsicContentSize;
            double border = 2.0 * (double)toolbar.BorderThickness;
            AJutToolbarRules.BarSize expected = AJutToolbarRules.ComputeSmallestSize(
                measures,
                (double)toolbar.MinItemSize,
                (double)overflowButton.Height,
                (double)overflowButton.Width,
                kTop + kBottom + border,
                kLeft + kRight + border
            );

            Assert.AreEqual(expected.Across, (double)smallest.Width, 0.001, "A vertical bar is across by its width");
            Assert.AreEqual(expected.Along, (double)smallest.Height, 0.001, "A vertical bar is along by its height");

            static AJutToolbarItemMeasure _ToMeasure (IAJutToolbarItem item)
            {
                AJutToolbarItemSizes sizes = item.MeasureSizes();
                return new AJutToolbarItemMeasure(sizes.Height, sizes.Height, item.Priority, item.IsSeparator, sizes.SmallWidth);
            }
        }

        [TestMethod]
        public void LayoutSubviews_JustTooNarrow_RemovesTheLastItemsLabelFirst ()
        {
            var first = new AJutToolbarButton { Label = "First", Icon = PathMarkup.Parse(kSquare) };
            var last = new AJutToolbarButton { Label = "Last", Icon = PathMarkup.Parse(kSquare) };
            AJutToolbar toolbar = BuildToolbar(first, last);
            using (TestHost.Attach(toolbar))
            {
                CGSize full = toolbar.IntrinsicContentSize;
                toolbar.Frame = new CGRect(0, 0, full.Width - 1, full.Height);
                toolbar.LayoutIfNeeded();

                Assert.IsTrue(last.IsSmall);
                Assert.IsFalse(first.IsSmall);
                Assert.AreEqual(0, toolbar.HiddenItems.Count, "Removing one label is room enough, so nothing hides");
            }
        }

        // ===========[ Helpers ]===================================
        private static AJutToolbarButton Button (string label) => new AJutToolbarButton { Label = label };

        private static AJutToolbar BuildToolbar (params UIView[] items)
        {
            var toolbar = new AJutToolbar();
            foreach (UIView item in items)
            {
                toolbar.Items.Add(item);
            }

            return toolbar;
        }

        private static void LayOutButtons (AJutToolbar toolbar, double barLength)
        {
            toolbar.LayOut(toolbar.Items.ToList(), Measures(toolbar.Items), barLength, kOverflowButtonLength);
        }

        private static List<AJutToolbarItemMeasure> Measures (IEnumerable<UIView> items)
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

        // Waits on the condition itself, giving the main loop its turns (a repeat's timer fires on it), and fails only once
        //  the generous limit has passed
        private static async Task WaitUntilAsync (Func<bool> condition)
        {
            DateTime giveUpAt = DateTime.UtcNow + kRepeatWaitLimit;
            while (!condition())
            {
                if (DateTime.UtcNow > giveUpAt)
                {
                    Assert.Fail($"Not reached within {kRepeatWaitLimit.TotalSeconds} seconds");
                }

                await Task.Delay(kRepeatTiming);
            }
        }

        private static string[] Labels (IEnumerable<UIView> items) => items.OfType<AJutToolbarButton>().Select(button => button.Label ?? string.Empty).ToArray();

        private static string[] SubviewNames (AJutToolbar toolbar)
        {
            return toolbar.Subviews
                .Select(subview => subview == toolbar.OverflowButton ? "overflow" : ((AJutToolbarButton)subview).Label ?? string.Empty)
                .ToArray();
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
