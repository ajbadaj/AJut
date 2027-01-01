namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>PopupMenuButton's menu opened, picked from and closed with a real mouse and keyboard</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class PopupMenuButtonTests
    {
        private const string kSquareIcon = "M0,0 L10,0 L10,10 L0,10 Z";

        private readonly List<string> m_events = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private PopupMenuButton m_button;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ThemedColors.UnloadTheme();
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void ClickedAndAnItemClicked_MenuClosesAndThenTheItemIsPicked (bool isThemed)
        {
            this.Show(isThemed, this.MakeItem("Open"), this.MakeItem("Save"));

            this.OpenByClick();
            Assert.IsTrue(GtkTestThread.Run(() => m_button.IsChecked), "Checked while it is open");
            this.ClickEntry("Save");

            GtkTestThread.WaitUntil(() => m_events.Contains("Save"), "the item was picked");
            CollectionAssert.AreEqual(new[] { "Opened", "Closed", "Save" }, m_events);
            Assert.IsFalse(GtkTestThread.Run(() => m_button.IsChecked || m_button.IsOpen));
        }

        [TestMethod]
        public void ItemInASubmenuOfASubmenu_Clicked_IsPicked ()
        {
            PopupMenuItem recent = MakeSubmenu("Recent", MakeSubmenu("Older", this.MakeItem("draft.txt")));
            this.Show(false, this.MakeItem("Open"), PopupMenuItem.CreateSeparator(), recent);

            this.OpenByClick();
            this.ClickEntry("Recent");
            this.ClickEntry("Older");
            this.ClickEntry("draft.txt");

            GtkTestThread.WaitUntil(() => m_events.Contains("draft.txt"), "the item two menus in was picked");
            CollectionAssert.AreEqual(new[] { "Opened", "Closed", "draft.txt" }, m_events);
        }

        [TestMethod]
        public void OpenMenu_ButtonClickedAgainOrEscape_ClosesAndStaysClosed ()
        {
            AJutButton other = GtkTestThread.Run(AJutButton.New);
            GtkTestThread.Run(() =>
            {
                other.Title = "Other";
                other.Clicked += (sender, e) => m_events.Add("Other");
            });
            this.Show(false, this.MakeItem("Open"));
            GtkTestThread.Run(() => m_window.Add(other));

            this.OpenByClick();
            HiddenPointer.Click(m_button);
            GtkTestThread.WaitUntil(() => m_events.Contains("Closed"), "the click on the button closed it");
            HiddenPointer.Click(other);
            GtkTestThread.WaitUntil(() => m_events.Contains("Other"), "the next button took its click");
            CollectionAssert.AreEqual(new[] { "Opened", "Closed", "Other" }, m_events);

            m_events.Clear();
            this.OpenByClick();
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => m_events.Contains("Closed"), "Escape closed it");
            CollectionAssert.AreEqual(new[] { "Opened", "Closed" }, m_events);
        }

        [TestMethod]
        public void Keyboard_OpensMovesAndPicks ()
        {
            this.Show(false, this.MakeItem("Open"), this.MakeItem("Save"));

            HiddenKeyboard.Focus(m_button);
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_button.IsOpen && FindMenu(m_button).GetMapped(), "Return opened it");
            GtkTestThread.WaitUntil(() => FindEntry(m_button, "Open").IsFocus(), "the first entry has the keyboard");
            HiddenKeyboard.Tap("Down");
            GtkTestThread.WaitUntil(() => IsSelected("Save"), "Down selected the next entry");
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_events.Contains("Save"), "Return picked it");

            bool IsSelected (string text) => (FindEntry(m_button, text).GetStateFlags() & Gtk.StateFlags.Selected) != 0;
        }

        [TestMethod]
        public void CheckableItem_Picked_FlipsAndShowsTheNextTime ()
        {
            PopupMenuItem wrap = this.MakeItem("Word wrap");
            wrap.IsCheckable = true;
            this.Show(false, wrap, this.MakeItem("Open"));

            this.OpenByClick();
            Assert.IsNull(GtkTestThread.Run(() => FindCheck("Word wrap")), "No room is kept for checks while nothing is checked");
            this.ClickEntry("Word wrap");
            GtkTestThread.WaitUntil(() => m_events.Contains("Word wrap"), "it was picked");
            Assert.IsTrue(wrap.IsChecked);

            this.OpenByClick();
            GtkTestThread.Run(() =>
            {
                Assert.IsTrue((FindCheck("Word wrap").GetStateFlags() & Gtk.StateFlags.Checked) != 0);
                Assert.IsNull(FindCheck("Open"));
            });

            Gtk.Widget FindCheck (string text) => Find(FindEntry(m_button, text), widget => widget.GetCssName() == "check");
        }

        [TestMethod]
        public void Menu_Closed_LetsGoOfItsWindowAndOpensAgain ()
        {
            this.Show(false, this.MakeItem("Open"), this.MakeItem("Save"));
            foreach (string text in new[] { "Open", "Save" })
            {
                this.OpenByClick();
                this.ClickEntry(text);
                GtkTestThread.WaitUntil(() => m_events.Contains(text), "the item was picked");
                PopoverCheck.WaitUntilClosedOnesAreLetGo(m_button);
            }
        }

        [TestMethod]
        public void Submenu_LeftForAnotherEntry_LetsGoOfItsWindowWhileTheMenuStaysOpen ()
        {
            this.Show(false, this.MakeItem("Open"), MakeSubmenu("More", this.MakeItem("Inside")));
            this.OpenByClick();
            HiddenPointer.MoveTo(WaitForEntry(m_button, "More"));
            Gtk.Widget inside = WaitForEntry(m_button, "Inside");
            HiddenPointer.MoveTo(WaitForEntry(m_button, "Open"));

            GtkTestThread.WaitUntil(() => !inside.GetMapped(), "the submenu closed");
            PopoverCheck.WaitUntilClosedOnesAreLetGo(m_button);
            Assert.IsTrue(GtkTestThread.Run(() => m_button.IsOpen));
        }

        [TestMethod]
        public void ItemsThatCannotBePicked_AreDisabledAndClickDoesNothing ()
        {
            PopupMenuItem disabled = this.MakeItem("Disabled");
            disabled.IsEnabled = false;
            PopupMenuItem cannotRun = this.MakeItem("Can't run");
            cannotRun.Command = new NeverCommand();
            PopupMenuItem closedOff = MakeSubmenu("Closed off", this.MakeItem("Inside"));
            closedOff.IsEnabled = false;
            this.Show(false, disabled, cannotRun, closedOff, this.MakeItem("Open"));

            this.OpenByClick();
            foreach (string text in new[] { "Disabled", "Can't run", "Closed off" })
            {
                Assert.IsFalse(GtkTestThread.Run(() => FindEntry(m_button, text).IsSensitive()), text);
                this.ClickEntry(text);
            }

            this.ClickEntry("Open");
            GtkTestThread.WaitUntil(() => m_events.Contains("Open"), "the one that can be picked was");
            CollectionAssert.AreEqual(new[] { "Opened", "Closed", "Open" }, m_events);
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Icons_InSomeEntries_ShowAndEveryTextStartsInLine (bool isThemed)
        {
            PopupMenuItem path = this.MakeItem("Path");
            path.Icon = PathMarkup.Parse(kSquareIcon);
            PopupMenuItem named = this.MakeItem("Named");
            GtkTestThread.Run(() => named.Icon = Gio.ThemedIcon.New("object-select-symbolic"));
            PopupMenuItem submenu = MakeSubmenu("Submenu", this.MakeItem("Inside"));
            submenu.Icon = PathMarkup.Parse(kSquareIcon);
            submenu.Items[0].Icon = PathMarkup.Parse(kSquareIcon);
            this.Show(isThemed, path, named, PopupMenuItem.CreateSeparator(), this.MakeItem("my_file"), submenu);

            this.OpenByClick();
            this.ClickEntry("Submenu");
            GtkTestThread.WaitUntil(() => FindEntry(m_button, "Inside").GetMapped(), "the submenu opened");
            GtkTestThread.Run(() =>
            {
                float textStart = StartOfText("my_file");
                foreach (string text in new[] { "Path", "Named", "Submenu" })
                {
                    Assert.AreEqual(textStart, StartOfText(text), text);
                    Assert.AreEqual(16, FindIcon(text).GetWidth(), text);
                }

                Assert.IsNull(FindIcon("my_file"));
                Assert.IsTrue(FindIcon("Inside").GetMapped());
            });

            Gtk.Widget FindIcon (string text) => Find(FindEntry(m_button, text), widget => (widget is PopupMenuIcon) || (widget is Gtk.Image));

            float StartOfText (string text)
            {
                Gtk.Widget entry = FindEntry(m_button, text);
                Assert.IsTrue(Find(entry, widget => widget is Gtk.Label).ComputeBounds(entry, out Graphene.Rect bounds));
                return bounds.GetX();
            }
        }

        [TestMethod]
        public void IsOpenAndIsChecked_SetFromCodeAndLeavingTheWindow_StayInStep ()
        {
            this.Show(false, this.MakeItem("Open"));
            GtkTestThread.Run(() =>
            {
                m_button.IsOpen = true;
                Assert.IsTrue(m_button.IsChecked);
                m_button.IsChecked = false;
                Assert.IsFalse(m_button.IsOpen);
                m_button.IsChecked = true;
                Assert.IsTrue(m_button.IsOpen);
                m_button.IsOpen = false;
                Assert.IsFalse(m_button.IsChecked);
                CollectionAssert.AreEqual(new[] { "Opened", "Closed", "Opened", "Closed" }, m_events);

                m_button.SetSensitive(false);
                m_button.IsOpen = true;
                Assert.IsFalse(m_button.IsOpen || m_button.IsChecked, "Disabled");
                m_button.IsChecked = true;
                Assert.IsFalse(m_button.IsOpen || m_button.IsChecked, "Disabled");
                m_button.SetSensitive(true);

                m_button.IsOpen = true;
                m_window.Remove(m_button);
                Assert.IsFalse(m_button.IsOpen || m_button.IsChecked, "Taken out of its window");
                m_button.IsOpen = true;
                Assert.IsFalse(m_button.IsOpen, "Not in a window");
                m_window.Add(m_button);
            });
            Assert.AreEqual(6, m_events.Count);

            // Back in the window the menu it left with is gone, and it opens as before
            m_events.Clear();
            this.OpenByClick();
            this.ClickEntry("Open");
            GtkTestThread.WaitUntil(() => m_events.Contains("Open"), "the item was picked");
            CollectionAssert.AreEqual(new[] { "Opened", "Closed", "Open" }, m_events);
        }

        [TestMethod]
        public void MenuItems_ChangedWhileClosed_ShowTheNextTime ()
        {
            this.Show(false, this.MakeItem("Open"));
            this.OpenByClick();
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => !m_button.IsOpen, "it closed");

            m_button.MenuItems.Clear();
            m_button.MenuItems.Add(this.MakeItem("New"));
            this.OpenByClick();
            Assert.IsNull(GtkTestThread.Run(() => FindEntry(m_button, "Open")));
            this.ClickEntry("New");
            GtkTestThread.WaitUntil(() => m_events.Contains("New"), "the new item was picked");
        }

        [TestMethod]
        public void CreateMenu_OnAnotherWidget_PicksTheSameItems ()
        {
            PopupMenuItem[] items = { this.MakeItem("Cut"), this.MakeItem("Copy") };
            Gtk.Label label = GtkTestThread.Run(() =>
            {
                Gtk.Label label = Gtk.Label.New("Right click me");
                m_window = new TestWindow(label);
                return label;
            });
            GtkTestThread.WaitUntil(label.GetMapped, "the label is showing");
            Gtk.PopoverMenu menu = GtkTestThread.Run(() =>
            {
                Gtk.PopoverMenu menu = PopupMenuButton.CreateMenu(items);
                menu.SetParent(label);
                menu.Popup();
                return menu;
            });

            HiddenPointer.Click(GtkTestThread.Run(() => FindEntry(menu, "Copy")));
            GtkTestThread.WaitUntil(() => m_events.Contains("Copy"), "the item was picked");
            GtkTestThread.Run(menu.Unparent);
        }

        [TestMethod]
        public void Accessibility_IsANamedButtonThatIsOpenOrNot ()
        {
            this.Show(false, this.MakeItem("Open"));
            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(Gtk.AccessibleRole.Button, m_button.GetAccessibleRole());
                Assert.IsNull(GtkAccessibleNative.CheckName(m_button, "Options"));
                Assert.IsTrue(Gtk.Functions.TestAccessibleHasProperty(m_button, Gtk.AccessibleProperty.HasPopup));
                Assert.IsFalse(Gtk.Functions.TestAccessibleHasState(m_button, Gtk.AccessibleState.Pressed));
                Assert.IsNull(GtkAccessibleNative.CheckExpanded(m_button, false));
                m_button.IsOpen = true;
                Assert.IsNull(GtkAccessibleNative.CheckExpanded(m_button, true));
                m_button.IsOpen = false;
                Assert.IsNull(GtkAccessibleNative.CheckExpanded(m_button, false));
            });
        }

        [TestMethod]
        public void PopupMenuButton_PickedFromThenTakenOutWithItsMenuOpen_IsLetGo ()
        {
            CollectionCheck.IsLetGo(_Make, button =>
            {
                var picker = new Picker(button);
                HiddenPointer.Click(button);
                HiddenPointer.Click(WaitForEntry(button, "Open"));
                GtkTestThread.WaitUntil(() => picker.Picks == 1, "the item was picked");
                GtkTestThread.Run(() => button.IsOpen = true);
            });

            PopupMenuButton _Make ()
            {
                PopupMenuButton button = PopupMenuButton.New();
                button.ButtonContent = "Options";
                button.MenuItems.Add(new PopupMenuItem("Open") { Icon = PathMarkup.Parse(kSquareIcon) });
                button.MenuItems.Add(MakeSubmenu("More", new PopupMenuItem("Inside")));
                return button;
            }
        }

        // ===========[ Helper Methods ]===================================
        private PopupMenuItem MakeItem (string text)
        {
            var item = new PopupMenuItem(text);
            item.Click += this.Item_Click;
            return item;
        }

        private static PopupMenuItem MakeSubmenu (string text, PopupMenuItem inside)
        {
            var item = new PopupMenuItem(text);
            item.Items.Add(inside);
            return item;
        }

        private void Item_Click (object sender, EventArgs e) => m_events.Add(((PopupMenuItem)sender).Text);

        private void Show (bool isThemed, params PopupMenuItem[] items)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                m_button = PopupMenuButton.New();
                m_button.ButtonContent = "Options";
                foreach (PopupMenuItem item in items)
                {
                    m_button.MenuItems.Add(item);
                }

                m_button.FlyoutOpened += (sender, e) => m_events.Add("Opened");
                m_button.FlyoutClosed += (sender, e) => m_events.Add("Closed");
                m_window = new TestWindow(m_button);
            });
            GtkTestThread.WaitUntil(() => m_button.GetMapped() && (m_button.GetWidth() > 0), "the button is showing");
        }

        private void OpenByClick ()
        {
            HiddenPointer.Click(m_button);
            GtkTestThread.WaitUntil(() => m_button.IsOpen && FindMenu(m_button).GetMapped(), "the click opened the menu");
        }

        private void ClickEntry (string text) => HiddenPointer.Click(WaitForEntry(m_button, text));

        private static Gtk.Widget WaitForEntry (PopupMenuButton button, string text)
        {
            GtkTestThread.WaitUntil(() => FindEntry(button, text)?.GetMapped() == true, $"{text} is showing");
            return GtkTestThread.Run(() => FindEntry(button, text));
        }

        private static Gtk.Widget FindMenu (Gtk.Widget widget) => Find(widget, child => child is Gtk.Popover);

        // An entry's own label is right inside it, and a submenu's entries are further in
        private static Gtk.Widget FindEntry (Gtk.Widget widget, string text)
        {
            return Find(widget, child => child is Gtk.Label label && label.GetText() == text && label.GetParent().GetCssName() == "modelbutton")?.GetParent();
        }

        private static Gtk.Widget Find (Gtk.Widget widget, Predicate<Gtk.Widget> isMatch)
        {
            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                Gtk.Widget found = isMatch(child) ? child : Find(child, isMatch);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Listens to a button's items and holds the button, the way a page that has one does</summary>
        private sealed class Picker
        {
            private readonly PopupMenuButton m_button;

            public Picker (PopupMenuButton button)
            {
                m_button = button;
                m_button.MenuItems[0].Click += this.Item_Click;
            }

            public int Picks { get; private set; }

            private void Item_Click (object sender, EventArgs e) => ++this.Picks;
        }

        private sealed class NeverCommand : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute (object parameter) => false;
            public void Execute (object parameter) => throw new InvalidOperationException("It can't run");
        }
    }
}
