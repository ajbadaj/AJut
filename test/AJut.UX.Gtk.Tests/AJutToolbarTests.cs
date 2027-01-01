namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// AJutToolbar on GTK, narrowed and widened in a window, its overflow menu opened and picked from with a real mouse. Which items give
    /// way first is AJutToolbarRules', tested with it.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AJutToolbarTests
    {
        private const string kSquareIcon = "M0,0 L10,0 L10,10 L0,10 Z";
        private const int kIconAndGap = 22;

        private readonly List<string> m_events = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private AJutToolbar m_toolbar;
        private TightRoom m_width;
        private TightRoom m_height;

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
        public void Narrowed_LosesLabelsThenItems_AndGetsThemBack (bool isThemed)
        {
            AJutToolbarButton open = this.MakeButton("Open", priority: 1);
            AJutToolbarButton cut = this.MakeButton("Cut");
            AJutToolbarButton copy = this.MakeButton("Copy");
            AJutToolbarButton paste = this.MakeButton("Paste", priority: 2);
            AJutToolbarSeparator separator = MakeSeparator();
            AJutToolbarSeparator trailing = MakeSeparator();
            this.Show(isThemed, Gtk.Orientation.Horizontal, open, separator, cut, trailing, copy, paste);
            int full = GtkTestThread.Run(this.NaturalWidth);
            this.WaitForWidth(full);
            AssertRuns(open, cut, copy, paste);
            Assert.IsFalse(GtkTestThread.Run(() => open.IsSmall || cut.IsSmall || copy.IsSmall || paste.IsSmall));

            // One pixel short, only the last item gives up its label
            this.SetWidth(full - 1);
            GtkTestThread.WaitUntil(() => paste.IsSmall, "the last item went small");
            Assert.IsFalse(GtkTestThread.Run(() => open.IsSmall || cut.IsSmall || copy.IsSmall));
            AssertRuns(open, cut, copy, paste);

            // Room for two small items, a separator between them, and the overflow button
            this.SetWidth(GtkTestThread.Run(() => m_toolbar.SmallestSize.Width + SmallWidth(open) + SmallWidth(separator) + SmallWidth(paste)));
            this.WaitForHidden("Cut", "Copy");
            AssertRuns(open, paste, m_toolbar.OverflowButton);
            Assert.IsTrue(GtkTestThread.Run(() => separator.GetMapped() && !trailing.GetMapped()), "Only one line between the two left");
            Assert.IsTrue(GtkTestThread.Run(() => cut.GetVisible()), "An item's Visible is the app's");

            this.SetWidth(full);
            this.WaitForHidden();
            GtkTestThread.WaitUntil(() => !m_toolbar.OverflowButton.GetMapped() && cut.GetMapped() && !cut.IsSmall, "everything is back at full size");
            AssertRuns(open, cut, copy, paste);
            CollectionAssert.AreEqual(new[] { "Hidden: Cut, Copy", "Hidden: " }, m_events);
        }

        [TestMethod]
        public void HiddenItem_GivenAHigherPriority_TakesThePlaceOfAnother ()
        {
            AJutToolbarButton open = this.MakeButton("Open", priority: 1);
            AJutToolbarButton paste = this.MakeButton("Paste");
            this.Show(false, Gtk.Orientation.Horizontal, open, this.MakeButton("Cut"), paste);
            this.SetWidth(GtkTestThread.Run(() => m_toolbar.SmallestSize.Width + SmallWidth(open)));
            this.WaitForHidden("Cut", "Paste");
            GtkTestThread.Run(() => paste.Priority = 2);
            this.WaitForHidden("Open", "Cut");
            AssertRuns(paste, m_toolbar.OverflowButton);
        }

        [TestMethod]
        public void Vertical_NarrowLosesEveryLabel_AndShortOnlyHides ()
        {
            AJutToolbarButton open = this.MakeButton("Open");
            AJutToolbarButton longest = this.MakeButton("The longest label");
            this.Show(false, Gtk.Orientation.Vertical, open, longest);
            int width = GtkTestThread.Run(this.NaturalWidth);
            int height = GtkTestThread.Run(this.NaturalHeight);

            this.SetWidth(width - 1);
            GtkTestThread.WaitUntil(() => open.IsSmall && longest.IsSmall, "both went small, though only one is too wide");
            this.SetWidth(width);
            GtkTestThread.WaitUntil(() => !open.IsSmall && !longest.IsSmall, "both have their labels back");

            this.SetHeight(height - 1);
            this.WaitForHidden("Open", "The longest label");
            GtkTestThread.WaitUntil(m_toolbar.OverflowButton.GetMapped, "the overflow button shows");
            this.SetHeight(height);
            this.WaitForHidden();
            Assert.IsFalse(GtkTestThread.Run(() => open.IsSmall), "Losing height takes no label");
        }

        [TestMethod]
        public void Vertical_OneItemWithAnIcon_LinesUpEveryLabel_UntilItIsHidden () => GtkTestThread.Run(() =>
        {
            AJutToolbarButton plain = this.MakeButton("Reset zoom", icon: null);
            AJutToolbarButton withIcon = this.MakeButton("Open");
            AJutToolbar toolbar = AJutToolbar.New();
            toolbar.Items.Add(plain);
            int without = FullWidth(plain);
            toolbar.Items.Add(withIcon);
            Assert.AreEqual(without, FullWidth(plain), "Side by side there is nothing to line up");

            toolbar.Orientation = Gtk.Orientation.Vertical;
            Assert.AreEqual(without + kIconAndGap, FullWidth(plain));
            withIcon.SetVisible(false);
            Assert.AreEqual(without, FullWidth(plain), "The app hid the only icon");
            withIcon.SetVisible(true);
            Assert.AreEqual(without + kIconAndGap, FullWidth(plain));
            withIcon.Icon = null;
            Assert.AreEqual(without, FullWidth(plain));
            withIcon.Icon = PathMarkup.Parse(kSquareIcon);
            toolbar.Items.Remove(plain);
            Assert.AreEqual(without, FullWidth(plain), "It takes no slot with it");
        });

        [TestMethod]
        public void LabelWithNoIcon_ShrinksAsTheBarSays_ToNoLessThanMinItemSize () => GtkTestThread.Run(() =>
        {
            AJutToolbarButton zoom = this.MakeButton("Reset zoom", icon: null);
            AJutToolbar toolbar = AJutToolbar.New();
            toolbar.Items.Add(zoom);

            toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Clip;
            Assert.AreEqual(30, SmallWidth(zoom));
            toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
            int initials = SmallWidth(zoom);
            Assert.IsTrue(initials < FullWidth(zoom));
            zoom.Initials = "Zoom";
            Assert.IsTrue(SmallWidth(zoom) > initials, "Its own initials need more room");

            toolbar.MinItemSize = 200;
            Assert.AreEqual(200, SmallWidth(zoom));
            Assert.AreEqual(200, FullWidth(zoom));
            Assert.AreEqual(202, toolbar.SmallestSize.Height);
        });

        [TestMethod]
        [DataRow(Gtk.Orientation.Horizontal)]
        [DataRow(Gtk.Orientation.Vertical)]
        public void SmallestSize_IsTheLeastItAsksGtkFor_AndHoldsOnlyTheOverflowButton (Gtk.Orientation orientation)
        {
            this.Show(false, orientation, this.MakeButton("Open"), this.MakeButton("Reset zoom", icon: null));
            System.Drawing.Size smallest = GtkTestThread.Run(() =>
            {
                System.Drawing.Size smallest = m_toolbar.SmallestSize;
                m_toolbar.Measure(Gtk.Orientation.Horizontal, -1, out int width, out _, out _, out _);
                m_toolbar.Measure(Gtk.Orientation.Vertical, -1, out int height, out _, out _, out _);
                Assert.AreEqual(new System.Drawing.Size(width, height), smallest);
                return smallest;
            });
            this.SetWidth(smallest.Width);
            this.SetHeight(smallest.Height);
            this.WaitForHidden("Open", "Reset zoom");
            AssertRuns(m_toolbar.OverflowButton);
        }

        [TestMethod]
        public void OverflowMenu_EveryKindOfItem_IsPickedAsAClickOnItWould ()
        {
            AJutToolbarButton cut = this.MakeButton("Cut");
            AJutToolbarRepeatButton zoom = GtkTestThread.Run(AJutToolbarRepeatButton.New);
            AJutToolbarToggleButton bold = GtkTestThread.Run(AJutToolbarToggleButton.New);
            AJutToolbarDropDownButton insert = GtkTestThread.Run(AJutToolbarDropDownButton.New);
            GtkTestThread.Run(() =>
            {
                zoom.Label = "Zoom in";
                zoom.Clicked += (sender, e) => m_events.Add("Zoom in");
                bold.Label = "Bold";
                bold.Clicked += (sender, e) => m_events.Add($"Bold: {bold.IsChecked}");
                insert.Label = "Insert";
                var table = new PopupMenuItem("Table");
                table.Click += (sender, e) => m_events.Add("Table");
                insert.MenuItems.Add(table);
            });
            this.ShowAllHidden(cut, zoom, bold, insert);

            foreach (string entry in new[] { "Cut", "Zoom in", "Bold" })
            {
                this.OpenOverflowMenu();
                this.ClickEntry(entry);
                GtkTestThread.WaitUntil(() => m_events.Any(happened => happened.StartsWith(entry)), $"{entry} was picked");
            }

            this.OpenOverflowMenu();
            Assert.IsNotNull(GtkTestThread.Run(() => Find(this.FindEntry("Bold"), widget => widget.GetCssName() == "check")), "Bold shows its check now");
            this.ClickEntry("Insert");
            this.ClickEntry("Table");
            GtkTestThread.WaitUntil(() => m_events.Contains("Table"), "the drop down's own item was picked");
            CollectionAssert.AreEqual(new[] { "Cut", "Zoom in", "Bold: True", "Table" }, m_events);
        }

        [TestMethod]
        public void OverflowMenu_ItemsThatCannotBeUsed_AreDisabled ()
        {
            AJutToolbarButton disabled = this.MakeButton("Disabled");
            AJutToolbarDropDownButton empty = GtkTestThread.Run(AJutToolbarDropDownButton.New);
            GtkTestThread.Run(() =>
            {
                disabled.SetSensitive(false);
                empty.Label = "Empty";
                empty.MenuItems.Add(PopupMenuItem.CreateSeparator());
            });
            this.ShowAllHidden(disabled, empty, this.MakeButton("Cut"));

            this.OpenOverflowMenu();
            foreach (string text in new[] { "Disabled", "Empty" })
            {
                Assert.IsFalse(GtkTestThread.Run(() => this.FindEntry(text).IsSensitive()), text);
                this.ClickEntry(text);
            }

            this.ClickEntry("Cut");
            GtkTestThread.WaitUntil(() => m_events.Contains("Cut"), "the one that can be picked was");
            CollectionAssert.AreEqual(new[] { "Cut" }, m_events);
        }

        [TestMethod]
        public void HiddenItem_TheAppHides_LeavesTheMenu_WhetherItIsOpenOrNot ()
        {
            AJutToolbarButton cut = this.MakeButton("Cut");
            AJutToolbarButton copy = this.MakeButton("Copy");
            this.ShowAllHidden(cut, MakeSeparator(), copy, this.MakeButton("Paste"), this.MakeButton("Delete"));

            GtkTestThread.Run(() =>
            {
                cut.SetVisible(false);
                CollectionAssert.AreEqual(new[] { "Copy", "Paste", "Delete" }, this.HiddenLabels(), "Before the next layout");

                m_toolbar.FillOverflowMenu();
                CollectionAssert.AreEqual(new[] { "Copy", "Paste", "Delete" }, m_toolbar.OverflowButton.MenuItems.Where(item => !item.IsSeparator).Select(item => item.Text).ToArray());
            });
            this.WaitForHidden("Copy", "Paste", "Delete");

            this.OpenOverflowMenu();
            GtkTestThread.Run(() => copy.SetVisible(false));
            GtkTestThread.WaitUntil(() => !m_toolbar.OverflowButton.IsOpen, "the menu that listed it closed");
            this.OpenOverflowMenu();
            Assert.IsNull(GtkTestThread.Run(() => this.FindEntry("Copy")));
            this.ClickEntry("Paste");
            GtkTestThread.WaitUntil(() => m_events.Contains("Paste"), "one that is left was picked");
        }

        [TestMethod]
        public void OverflowButtonOff_HiddenItemsAreStillReported ()
        {
            this.Show(false, Gtk.Orientation.Horizontal, this.MakeButton("Open"), this.MakeButton("Cut"));
            GtkTestThread.Run(() => m_toolbar.ShowOverflowButton = false);
            int one = GtkTestThread.Run(() => SmallWidth(m_toolbar.Items[0]) + 2);
            this.SetWidth(one);
            this.WaitForHidden("Cut");
            Assert.IsFalse(GtkTestThread.Run(m_toolbar.OverflowButton.GetMapped));
            GtkTestThread.WaitUntil(() => m_events.Contains("Hidden: Cut"), "the app was told");
        }

        [TestMethod]
        public void HiddenItemsChanged_WhoHearsOfItThrows_IsLogged_AndTheBarGoesOn ()
        {
            const string kFailure = "The app could not follow the hidden items";
            this.Show(false, Gtk.Orientation.Horizontal, this.MakeButton("Open"), this.MakeButton("Cut"), this.MakeButton("Paste"));
            GtkTestThread.Run(() => m_toolbar.HiddenItemsChanged += (sender, e) => throw new InvalidOperationException(kFailure));
            this.SetWidth(GtkTestThread.Run(() => m_toolbar.SmallestSize.Width));
            GtkTestThread.WaitUntil(() => m_errors.Read().Contains(kFailure), "it is in the log");
            m_events.Clear();
            this.SetWidth(GtkTestThread.Run(this.NaturalWidth));
            this.WaitForHidden();
            GtkTestThread.WaitUntil(() => m_events.Contains("Hidden: "), "the app is told of the next change");
        }

        [TestMethod]
        public void Tooltip_OnASmallItem_IsItsLabel_UnlessTheAppHasOne ()
        {
            AJutToolbarButton open = this.MakeButton("Open");
            AJutToolbarButton save = this.MakeButton("Save");
            GtkTestThread.Run(() => save.TooltipText = "Save the file");
            this.Show(false, Gtk.Orientation.Horizontal, open, save);
            this.SetWidth(GtkTestThread.Run(() => (2 * SmallWidth(open)) + 2));
            GtkTestThread.WaitUntil(() => open.IsSmall && save.IsSmall, "both are small");

            this.WaitForTooltip(open, "Open");
            this.WaitForTooltip(save, "Save the file");
            Assert.AreEqual("Save the file", GtkTestThread.Run(() => save.TooltipText), "What the app keeps there is never written");

            // The app takes its own away again, which has GTK stop asking for one
            GtkTestThread.Run(() => save.TooltipText = null);
            this.WaitForTooltip(open, "Open");
            this.WaitForTooltip(save, "Save");
            Assert.IsNull(GtkTestThread.Run(() => save.TooltipText));
        }

        [TestMethod]
        public void ItemUnderThePointer_HiddenByTheApp_TheNextClickIsTheOneThatTookItsPlace ()
        {
            AJutToolbarButton open = this.MakeButton("Open");
            AJutToolbarButton cut = this.MakeButton("Cut");
            this.Show(false, Gtk.Orientation.Horizontal, open, cut);
            HiddenPointer.Click(open);
            GtkTestThread.WaitUntil(() => m_events.Contains("Open"), "it took its click");
            GtkTestThread.Run(() => open.SetVisible(false));
            GtkTestThread.WaitUntil(() => LeftOf(cut) < 10, "the next one is in its place");
            GtkTestThread.WaitUntil(() => cut.CurrentState == eManagedButtonState.PointerOver, "and under the pointer");
            HiddenPointer.Press();
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => m_events.Contains("Cut"), "the click went to it");
        }

        [TestMethod]
        public void Tab_GoesInBarOrder_WhateverOrderItemsCameIn ()
        {
            AJutToolbarButton first = this.MakeButton("First");
            AJutToolbarButton last = this.MakeButton("Last");
            AJutToolbarButton between = this.MakeButton("Between");
            this.Show(false, Gtk.Orientation.Horizontal, last);
            GtkTestThread.Run(() =>
            {
                m_toolbar.Items.Insert(0, first);
                m_toolbar.Items.Insert(1, between);
                m_width.SetLength(this.NaturalWidth());
            });
            GtkTestThread.WaitUntil(() => first.GetMapped() && between.GetMapped() && last.GetMapped(), "all three show");
            AssertRuns(first, between, last);
            HiddenKeyboard.Focus(first);
            HiddenKeyboard.Tap("Tab");
            GtkTestThread.WaitUntil(() => between.HasFocus, "Tab went to the one between");
            HiddenKeyboard.Tap("Tab");
            GtkTestThread.WaitUntil(() => last.HasFocus, "and then to the last");
            HiddenKeyboard.Tap("space");
            GtkTestThread.WaitUntil(() => m_events.Contains("Last"), "Space clicked it");
        }

        [TestMethod]
        public void RightToLeft_RunsFromTheRight_WithTheOverflowButtonAtTheLeft ()
        {
            AJutToolbarButton open = this.MakeButton("Open", priority: 1);
            this.Show(false, Gtk.Orientation.Horizontal, open, this.MakeButton("Cut"), this.MakeButton("Copy"));
            GtkTestThread.Run(() => m_toolbar.SetDirection(Gtk.TextDirection.Rtl));
            this.SetWidth(GtkTestThread.Run(() => m_toolbar.SmallestSize.Width + SmallWidth(open)));
            this.WaitForHidden("Cut", "Copy");
            AssertRuns(m_toolbar.OverflowButton, open);
        }

        [TestMethod]
        public void ThemeLoadedWhileShowing_InsetsTheItems ()
        {
            this.Show(false, Gtk.Orientation.Horizontal, this.MakeButton("Open"));
            int plain = GtkTestThread.Run(this.NaturalWidth);
            this.WaitForWidth(plain);
            Assert.AreEqual(1f, GtkTestThread.Run(() => LeftOf(m_toolbar.Items[0])));
            GtkTestThread.Run(() =>
            {
                m_width.SetLength(plain + 10);
                m_height.SetLength(this.NaturalHeight() + 10);
                ThemedColors.LoadTheme();
            });
            GtkTestThread.WaitUntil(() => LeftOf(m_toolbar.Items[0]) == 6f, "the item moved in by the theme's padding");
            Assert.AreEqual(plain + 10, GtkTestThread.Run(this.NaturalWidth));
            GtkTestThread.Run(() => m_toolbar.Padding = new AJutButton.ButtonPadding(20, 0, 0, 0));
            GtkTestThread.WaitUntil(() => LeftOf(m_toolbar.Items[0]) == 21f, "the app's own padding goes over the theme's");
        }

        [TestMethod]
        public void Items_NotAToolbarItemOrTwice_AreSkipped_AndOneTakenOutComesBackWhole ()
        {
            AJutToolbarButton open = this.MakeButton("Open");
            AJutToolbarButton cut = this.MakeButton("Cut");
            this.ShowAllHidden(open, cut);
            GtkTestThread.Run(() =>
            {
                Gtk.Label label = Gtk.Label.New("Not an item");
                m_toolbar.Items.Add(label);
                m_toolbar.Items.Add(open);
                Assert.IsNull(label.GetParent());
                m_toolbar.Items.Remove(label);
                m_toolbar.Items.RemoveAt(m_toolbar.Items.Count - 1);
                Assert.AreSame(m_toolbar, open.GetParent());

                m_toolbar.Items.Remove(open);
                CollectionAssert.AreEqual(new[] { "Cut" }, this.HiddenLabels());
                Assert.IsNull(open.GetParent());
                m_window.Add(open);
            });
            StringAssert.Contains(m_errors.Read(), "AJutToolbar skips a Label");
            HiddenPointer.Click(open);
            GtkTestThread.WaitUntil(() => m_events.Contains("Open"), "off the bar it is a button like any other");
            Assert.IsFalse(GtkTestThread.Run(() => open.IsSmall));
        }

        [TestMethod]
        public void Accessibility_AToolbarOfNamedItems () => GtkTestThread.Run(() =>
        {
            AJutToolbar toolbar = AJutToolbar.New();
            AJutToolbarButton open = this.MakeButton("Open");
            toolbar.Items.Add(open);
            Assert.AreEqual(Gtk.AccessibleRole.Toolbar, toolbar.GetAccessibleRole());
            Assert.IsNull(GtkAccessibleNative.CheckName(open, "Open"));
            Assert.IsNull(GtkAccessibleNative.CheckName(toolbar.OverflowButton, "More"));
        });

        [TestMethod]
        public void AJutToolbar_PickedFromThenTakenOutWithTheKeyboardInIt_IsLetGo ()
        {
            CollectionCheck.IsLetGo(_Make, toolbar =>
            {
                m_toolbar = toolbar;
                this.OpenOverflowMenu();
                this.ClickEntry("Cut");
                GtkTestThread.WaitUntil(() => !m_toolbar.OverflowButton.IsOpen, "the menu closed");
                HiddenKeyboard.Focus(toolbar.OverflowButton);
                m_toolbar = null;
            });

            AJutToolbar _Make ()
            {
                AJutToolbar toolbar = AJutToolbar.New();
                foreach (string label in new[] { "Open", "Cut" })
                {
                    AJutToolbarButton button = AJutToolbarButton.New();
                    button.Label = label;
                    button.Icon = PathMarkup.Parse(kSquareIcon);
                    toolbar.Items.Add(button);
                    toolbar.Items.Add(AJutToolbarSeparator.New());
                }

                AJutToolbarDropDownButton insert = AJutToolbarDropDownButton.New();
                insert.Label = "Insert";
                insert.MenuItems.Add(new PopupMenuItem("Table"));
                toolbar.Items.Add(insert);

                // Wider than the display, so no window has room for it, and everything after it hides first
                const int kTooWide = 5000;
                toolbar.Items[0].SetSizeRequest(kTooWide, -1);
                return toolbar;
            }
        }

        // ===========[ Helper Methods ]===================================
        private static AJutToolbarSeparator MakeSeparator () => GtkTestThread.Run(AJutToolbarSeparator.New);

        private AJutToolbarButton MakeButton (string label, int priority = 0, string icon = kSquareIcon) => GtkTestThread.Run(() =>
        {
            AJutToolbarButton button = AJutToolbarButton.New();
            button.Label = label;
            button.Priority = priority;
            button.Icon = (icon == null) ? null : PathMarkup.Parse(icon);
            button.Clicked += (sender, e) => m_events.Add(label);
            return button;
        });

        private void Show (bool isThemed, Gtk.Orientation orientation, params Gtk.Widget[] items)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                m_toolbar = AJutToolbar.New();
                m_toolbar.Orientation = orientation;
                foreach (Gtk.Widget item in items)
                {
                    m_toolbar.Items.Add(item);
                }

                m_toolbar.HiddenItemsChanged += (sender, e) => m_events.Add("Hidden: " + String.Join(", ", this.HiddenLabels()));
                m_height = TightRoom.New(m_toolbar, Gtk.Orientation.Vertical, this.NaturalHeight());
                m_width = TightRoom.New(m_height, Gtk.Orientation.Horizontal, this.NaturalWidth());
                m_window = new TestWindow(m_width);
            });
            GtkTestThread.WaitUntil(() => m_toolbar.GetMapped() && (m_toolbar.GetWidth() > 0), "the bar is showing");
        }

        /// <summary>Shows a bar with room for nothing but its overflow button</summary>
        private void ShowAllHidden (params Gtk.Widget[] items)
        {
            this.Show(false, Gtk.Orientation.Horizontal, items);
            this.SetWidth(GtkTestThread.Run(() => m_toolbar.SmallestSize.Width));
            this.WaitForHidden(items.OfType<IAJutToolbarItem>().Where(item => item.Core != null).Select(item => item.Core.Label).ToArray());
            GtkTestThread.WaitUntil(() => m_events.Count == 1, "the app was told");
            m_events.Clear();
        }

        private void SetWidth (int width) => GtkTestThread.Run(() => m_width.SetLength(width));
        private void SetHeight (int height) => GtkTestThread.Run(() => m_height.SetLength(height));
        private void WaitForWidth (int width) => GtkTestThread.WaitUntil(() => m_toolbar.GetWidth() == width, $"the bar is {width} wide");

        private void WaitForHidden (params string[] labels)
        {
            GtkTestThread.WaitUntil(() => this.HiddenLabels().SequenceEqual(labels), $"what the bar hides is: {String.Join(", ", labels)}");
        }

        private string[] HiddenLabels () => m_toolbar.HiddenItems.Select(item => ((IAJutToolbarItem)item).Core.Label).ToArray();

        private int NaturalWidth () => FullWidth(m_toolbar);

        private int NaturalHeight ()
        {
            m_toolbar.Measure(Gtk.Orientation.Vertical, -1, out _, out int height, out _, out _);
            return height;
        }

        private static int SmallWidth (Gtk.Widget widget)
        {
            widget.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out _, out _, out _);
            return minimum;
        }

        private static int FullWidth (Gtk.Widget widget)
        {
            widget.Measure(Gtk.Orientation.Horizontal, -1, out _, out int natural, out _, out _);
            return natural;
        }

        private float LeftOf (Gtk.Widget item)
        {
            item.ComputeBounds(m_toolbar, out Graphene.Rect bounds);
            return bounds.GetX();
        }

        /// <summary>That these are what shows on the bar, one after another from its left edge, none over the next or past the end</summary>
        private void AssertRuns (params Gtk.Widget[] items) => GtkTestThread.WaitUntil(() =>
        {
            float at = 0f;
            foreach (Gtk.Widget item in items)
            {
                if (!item.GetMapped() || (this.LeftOf(item) < at))
                {
                    return false;
                }

                at = this.LeftOf(item) + item.GetWidth();
            }

            int showing = m_toolbar.Items.Count(item => item.GetMapped() && item is not AJutToolbarSeparator);
            showing += m_toolbar.OverflowButton.GetMapped() ? 1 : 0;
            return (at <= m_toolbar.GetWidth()) && (showing == items.Length);
        }, "only these show on the bar, in this order");

        private void OpenOverflowMenu ()
        {
            GtkTestThread.WaitUntil(() => Find(m_toolbar.OverflowButton, child => child is Gtk.Popover)?.GetMapped() != true, "the last menu is gone");
            HiddenPointer.Click(m_toolbar.OverflowButton);
            GtkTestThread.WaitUntil(() => m_toolbar.OverflowButton.IsOpen, "the click opened the menu");
        }

        private void ClickEntry (string text)
        {
            GtkTestThread.WaitUntil(() => this.FindEntry(text)?.GetMapped() == true, $"{text} is showing");
            HiddenPointer.Click(GtkTestThread.Run(() => this.FindEntry(text)));
        }

        private Gtk.Widget FindEntry (string text)
        {
            return Find(m_toolbar.OverflowButton, child => child is Gtk.Label label && label.GetText() == text && label.GetParent().GetCssName() == "modelbutton")?.GetParent();
        }

        // GTK takes the first move onto a widget as leaving the last one, and shows its tooltip once the pointer has moved in it
        private void WaitForTooltip (ManagedButton item, string text)
        {
            HiddenPointer.MoveTo(item, 0.4, 0.5);
            GtkTestThread.WaitUntil(() => item.CurrentState == eManagedButtonState.PointerOver, "the pointer is on the item");
            HiddenPointer.MoveTo(item, 0.6, 0.5);
            GtkTestThread.WaitUntil(() => Find((Gtk.Widget)m_toolbar.GetRoot(), _IsShowingIt) != null, $"a tooltip says {text}");

            bool _IsShowingIt (Gtk.Widget widget) => widget.GetCssName() == "tooltip" && widget.GetMapped()
                && Find(widget, child => child is Gtk.Label label && label.GetText() == text && label.GetMapped()) != null;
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
    }
}
