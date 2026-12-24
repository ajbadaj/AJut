namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Text;
    using Android.Text.Style;
    using Android.Views;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class PopupMenuButtonTests
    {
        private const int kOpaque = 255;

        [TestMethod]
        public void Tap_OpensTheMenuFromTheItems_InOrderWithGroupsAndChecks ()
        {
            var button = new PopupMenuButton(TestHost.RequiredContext) { ButtonContent = "Options" };
            button.MenuItems.Add(new PopupMenuItem("Open"));
            button.MenuItems.Add(new PopupMenuItem("Word wrap") { IsCheckable = true, IsChecked = true });
            button.MenuItems.Add(PopupMenuItem.CreateSeparator());
            button.MenuItems.Add(new PopupMenuItem("Delete") { IsEnabled = false });
            using (TestHost.Attach(button))
            {
                button.PerformClick();
                try
                {
                    Assert.IsTrue(button.IsOpen);
                    Assert.IsTrue(button.Checked, "The button is checked while the menu is open");
                    IMenu menu = button.ShownMenu!.Menu!;
                    Assert.AreEqual(3, menu.Size(), "The separator is a divider between groups, not an item");
                    Assert.AreEqual("Open", menu.GetItem(0)!.TitleFormatted!.ToString());
                    Assert.IsTrue(menu.GetItem(1)!.IsCheckable);
                    Assert.IsTrue(menu.GetItem(1)!.IsChecked);
                    Assert.IsFalse(menu.GetItem(0)!.IsCheckable);
                    Assert.IsFalse(menu.GetItem(2)!.IsEnabled);
                    Assert.AreEqual(menu.GetItem(0)!.GroupId, menu.GetItem(1)!.GroupId);
                    Assert.AreNotEqual(menu.GetItem(1)!.GroupId, menu.GetItem(2)!.GroupId, "Items after a separator are a group of their own");
                }
                finally
                {
                    button.IsOpen = false;
                }
            }
        }

        [TestMethod]
        public void Tap_ChecksShowOnlyAtALevelWithACheckedItem ()
        {
            var wrap = new PopupMenuItem("Word wrap") { IsCheckable = true };
            var numbers = new PopupMenuItem("Line numbers") { IsCheckable = true };
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(new PopupMenuItem("Open"));
            button.MenuItems.Add(wrap);
            button.MenuItems.Add(numbers);
            using (TestHost.Attach(button))
            {
                bool[] uncheckedLevel = _OpenAndReadCheckable();
                wrap.IsChecked = true;
                bool[] checkedLevel = _OpenAndReadCheckable();

                CollectionAssert.AreEqual(new[] { false, false, false }, uncheckedLevel, "Nothing checked: no entry shows an empty check");
                CollectionAssert.AreEqual(new[] { false, true, true }, checkedLevel, "One checked: every checkable entry shows its check");
            }

            bool[] _OpenAndReadCheckable ()
            {
                button.PerformClick();
                try
                {
                    IMenu menu = button.ShownMenu!.Menu!;
                    return new[] { menu.GetItem(0)!.IsCheckable, menu.GetItem(1)!.IsCheckable, menu.GetItem(2)!.IsCheckable };
                }
                finally
                {
                    button.IsOpen = false;
                }
            }
        }

        [TestMethod]
        public void Tap_ItemWithItemsOfItsOwn_IsASubmenu ()
        {
            var recent = new PopupMenuItem("Recent");
            recent.Items.Add(new PopupMenuItem("first.txt"));
            recent.Items.Add(new PopupMenuItem("second.txt"));
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(recent);
            using (TestHost.Attach(button))
            {
                button.PerformClick();
                try
                {
                    IMenuItem entry = button.ShownMenu!.Menu!.GetItem(0)!;
                    Assert.IsTrue(entry.HasSubMenu);
                    Assert.AreEqual(2, entry.SubMenu!.Size());
                    Assert.AreEqual("second.txt", entry.SubMenu.GetItem(1)!.TitleFormatted!.ToString());
                }
                finally
                {
                    button.IsOpen = false;
                }
            }
        }

        [TestMethod]
        public void Tap_ItemIcons_ShowADrawableOrPathMarkup_AtMenuIconSize_AndNothingForAnythingElse ()
        {
            var image = new ColorDrawable(Color.Red);
            image.SetBounds(0, 0, 3, 3);
            var recent = new PopupMenuItem("Recent") { Icon = PathMarkup.Parse("M0,0 L10,0 L10,10 Z") };
            recent.Items.Add(new PopupMenuItem("first.txt"));
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(new PopupMenuItem("Open") { Icon = image });
            button.MenuItems.Add(new PopupMenuItem("Save") { Icon = PathMarkup.Parse("M0,0 L10,0 L10,10 Z"), IsEnabled = false });
            button.MenuItems.Add(new PopupMenuItem("Close") { Icon = "not an icon" });
            button.MenuItems.Add(new PopupMenuItem("Quit"));
            button.MenuItems.Add(recent);
            button.MenuItems.Add(new PopupMenuItem("Print") { Icon = image, IsEnabled = false });
            using (TestHost.Attach(button))
            {
                button.PerformClick();
                try
                {
                    IMenu menu = button.ShownMenu!.Menu!;
                    Drawable openIcon = LeadingIcon(menu.GetItem(0)!)!;
                    Drawable saveIcon = LeadingIcon(menu.GetItem(1)!)!;
                    Assert.IsNotNull(openIcon);
                    Assert.IsNotNull(saveIcon);
                    Assert.IsNull(LeadingIcon(menu.GetItem(2)!), "Anything but a Drawable or path markup is no icon");
                    Assert.IsNull(LeadingIcon(menu.GetItem(3)!));
                    Assert.IsNotNull(LeadingIcon(menu.GetItem(4)!), "A submenu's entry shows its icon too");

                    // Every icon is drawn at the menu icon size: a ColorDrawable and a path have none of their own
                    Assert.IsTrue(openIcon.Bounds.Width() > 0);
                    Assert.AreEqual(openIcon.Bounds.Width(), saveIcon.Bounds.Width());
                    Assert.AreEqual(openIcon.Bounds.Height(), saveIcon.Bounds.Height());
                    Assert.AreEqual(3, image.Bounds.Width(), "The menu sizes its own copy, not the Drawable it was given");

                    // Labels line up: an entry with no icon keeps the icon's room, and says its plain text to a screen reader
                    Assert.AreEqual(LabelStart(menu.GetItem(0)!), LabelStart(menu.GetItem(3)!));
                    Assert.AreEqual("Quit", menu.GetItem(3)!.ContentDescriptionFormatted!.ToString());

                    Assert.IsTrue(LeadingIcon(menu.GetItem(5)!)!.Alpha < kOpaque, "A disabled entry's image is dimmed with its text");
                }
                finally
                {
                    button.IsOpen = false;
                }
            }
        }

        [TestMethod]
        public void PickingAnItem_InvokesIt ()
        {
            var picked = new List<string>();
            var wrap = new PopupMenuItem("Word wrap") { IsCheckable = true };
            wrap.Click += _OnClick;
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(new PopupMenuItem("Open"));
            button.MenuItems.Add(wrap);
            using (TestHost.Attach(button))
            {
                button.PerformClick();
                try
                {
                    IMenu menu = button.ShownMenu!.Menu!;
                    menu.PerformIdentifierAction(menu.GetItem(1)!.ItemId, 0);
                    CollectionAssert.AreEqual(new[] { "Word wrap" }, picked);
                    Assert.IsTrue(wrap.IsChecked, "A checkable item flips when picked");
                }
                finally
                {
                    button.IsOpen = false;
                    wrap.Click -= _OnClick;
                }
            }

            void _OnClick (object? sender, EventArgs e) => picked.Add(((PopupMenuItem)sender!).Text);
        }

        [TestMethod]
        public void IsOpen_SetFromCode_OpensAndClosesWithItsEvents ()
        {
            int opened = 0;
            int closed = 0;
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(new PopupMenuItem("Open"));
            button.FlyoutOpened += _OnOpened;
            button.FlyoutClosed += _OnClosed;
            using (TestHost.Attach(button))
            {
                button.IsOpen = true;
                Assert.IsTrue(button.IsOpen);
                Assert.AreEqual(1, opened);

                button.IsOpen = false;
                Assert.IsFalse(button.IsOpen);
                Assert.IsFalse(button.Checked, "Closing the menu unchecks it");
                Assert.AreEqual(1, closed);
                Assert.IsNull(button.ShownMenu);
            }

            button.FlyoutOpened -= _OnOpened;
            button.FlyoutClosed -= _OnClosed;

            void _OnOpened (object? sender, EventArgs e) => ++opened;
            void _OnClosed (object? sender, EventArgs e) => ++closed;
        }

        [TestMethod]
        public void IsOpen_OutOfAWindow_StaysClosed ()
        {
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(new PopupMenuItem("Open"));
            button.IsOpen = true;
            Assert.IsFalse(button.IsOpen, "A menu needs its button in a window");
        }

        [TestMethod]
        public void LeavingTheWindow_ClosesAnOpenMenu ()
        {
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(new PopupMenuItem("Open"));
            IDisposable attached = TestHost.Attach(button);
            button.IsOpen = true;
            attached.Dispose();
            Assert.IsFalse(button.IsOpen);
            Assert.IsNull(button.ShownMenu);
        }

        // On a phone the platform closes the menu as a submenu opens, and shows the submenu in its place
        [TestMethod]
        public void IsOpen_SetFalseWithASubmenuOpen_ClosesTheSubmenu ()
        {
            int closed = 0;
            PopupMenuButton button = WithSubmenu();
            button.FlyoutClosed += _OnClosed;
            using (TestHost.Attach(button))
            {
                IMenuItem entry = OpenSubmenu(button);
                try
                {
                    button.IsOpen = false;
                    Assert.IsFalse(button.IsOpen);
                    Assert.IsFalse(button.Checked, "Closing the menu unchecks the button");
                    Assert.AreEqual(1, closed);
                }
                finally
                {
                    entry.SubMenu!.Close();
                    button.FlyoutClosed -= _OnClosed;
                }
            }

            void _OnClosed (object? sender, EventArgs e) => ++closed;
        }

        [TestMethod]
        public void LeavingTheWindow_WithASubmenuOpen_ClosesTheSubmenu ()
        {
            PopupMenuButton button = WithSubmenu();
            IDisposable attached = TestHost.Attach(button);
            IMenuItem entry = OpenSubmenu(button);
            try
            {
                attached.Dispose();
                Assert.IsFalse(button.IsOpen, "A submenu left showing would sit over whatever screen comes next");
            }
            finally
            {
                entry.SubMenu!.Close();
            }
        }

        // ===========[ Helpers ]===================================
        private static PopupMenuButton WithSubmenu ()
        {
            var insert = new PopupMenuItem("Insert");
            insert.Items.Add(new PopupMenuItem("Row"));
            var button = new PopupMenuButton(TestHost.RequiredContext);
            button.MenuItems.Add(insert);
            return button;
        }

        // Opens the button's menu and then its first entry's submenu, as tapping both does
        private static IMenuItem OpenSubmenu (PopupMenuButton button)
        {
            button.IsOpen = true;
            IMenu menu = button.ShownMenu!.Menu!;
            IMenuItem entry = menu.GetItem(0)!;
            menu.PerformIdentifierAction(entry.ItemId, 0);
            Assert.IsTrue(button.IsOpen, "The submenu is part of the menu, so the menu is still open");
            return entry;
        }

        // An entry's icon leads its title as an image span; an entry with none at a level that has one leads with a blank
        //  span instead, which is no icon
        private static Drawable? LeadingIcon (IMenuItem entry)
        {
            Drawable? leading = TitleSpans(entry).Length > 0 ? TitleSpans(entry)[0].Drawable : null;
            return (leading is ColorDrawable blank && (blank.Color.A == 0)) ? null : leading;
        }

        // Where an entry's label starts: after every span leading its title
        private static int LabelStart (IMenuItem entry)
        {
            int start = 0;
            foreach (ImageSpan span in TitleSpans(entry))
            {
                start += span.Drawable!.Bounds.Width();
            }

            return start;
        }

        private static ImageSpan[] TitleSpans (IMenuItem entry)
        {
            if (entry.TitleFormatted is not ISpanned title)
            {
                return Array.Empty<ImageSpan>();
            }

            Java.Lang.Object[] spans = title.GetSpans(0, title.Length(), Java.Lang.Class.FromType(typeof(ImageSpan)))!;
            var imageSpans = new ImageSpan[spans.Length];
            for (int index = 0; index < spans.Length; ++index)
            {
                imageSpans[index] = (ImageSpan)spans[index];
            }

            Array.Sort(imageSpans, (left, right) => title.GetSpanStart(left).CompareTo(title.GetSpanStart(right)));
            return imageSpans;
        }
    }
}
