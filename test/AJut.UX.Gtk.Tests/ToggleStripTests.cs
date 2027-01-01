namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// ToggleStrip under a real mouse and keyboard. What a selection may be is AJut.UX's, and tested there. These are about the
    /// input getting to it, and about what happens when the items don't fit.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ToggleStripTests
    {
        private const int kNarrow = 200;
        private const int kRoomForAll = 400;
        private static readonly string[] kSizes = new[] { "Small", "Medium", "Large" };
        private static readonly string[] kManyItems = new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India", "Juliett" };

        private readonly List<string> m_heard = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private AJutButton m_after;
        private int m_afterClicks;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ApplyLook(isThemed: false, isDark: false, isTouch: false);
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Selecting ]===================================
        [TestMethod]
        [DataRow(false, false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, false, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, false, DisplayName = "Themed, light")]
        [DataRow(true, true, false, DisplayName = "Themed, dark")]
        [DataRow(true, true, true, DisplayName = "Themed, dark touch")]
        public void Items_PressedInEveryLook_GoThroughTheirStatesAndSelect (bool isThemed, bool isDark, bool isTouch)
        {
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark, isTouch));
            ToggleStrip strip = Make(kSizes);
            ToggleStrip vertical = Make(kManyItems, each => { each.Orientation = Gtk.Orientation.Vertical; each.OverflowBehavior = eToggleStripOverflow.Scroll; });
            ToggleStrip disabled = Make(kSizes, each => each.Sensitive = false);
            this.Show(strip, Squeezed(vertical, Gtk.Orientation.Vertical, 120), disabled);

            HiddenPointer.MoveTo(strip.Buttons[1]);
            WaitForState(strip.Buttons[1], eManagedButtonState.PointerOver);
            HiddenPointer.Press();
            WaitForState(strip.Buttons[1], eManagedButtonState.Pressed);
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => m_heard.Count == 1, "the selection changed");
            Assert.AreEqual("Small to Medium, by the user", m_heard[0]);

            HiddenPointer.Click(vertical.ScrollForwardArrow);
            GtkTestThread.WaitUntil(() => vertical.ScrollOffset > 0.0, "the vertical strip scrolled");
            HiddenPointer.Click(disabled.Buttons[1]);
            this.ClickAfter();
            Assert.AreEqual("Small", GtkTestThread.Run(() => disabled.SelectedItem), "A disabled strip took a click");
        }

        [TestMethod]
        public void TheOneSelectedItem_Clicked_StaysSelectedUnlessNoneIsAllowed ()
        {
            ToggleStrip strip = Make(kSizes);
            this.Show(strip);

            HiddenPointer.Click(strip.Buttons[0]);
            this.ClickAfter();
            Assert.AreEqual("Small", GtkTestThread.Run(() => strip.SelectedItem));
            Assert.IsTrue(GtkTestThread.Run(() => strip.Buttons[0].IsSelected), "It still shows as selected");

            GtkTestThread.Run(() => strip.AllowNoSelection = true);
            HiddenPointer.Click(strip.Buttons[0]);
            GtkTestThread.WaitUntil(() => strip.SelectedItem == null, "the click cleared the selection");
            Assert.IsFalse(GtkTestThread.Run(() => strip.Buttons[0].IsSelected));
        }

        [TestMethod]
        public void ArrowKeyThenSpace_SelectsTheNextItem ()
        {
            ToggleStrip strip = Make(kSizes);
            this.Show(strip);

            HiddenKeyboard.Focus(strip.Buttons[0]);
            HiddenKeyboard.Tap("Right");
            GtkTestThread.WaitUntil(() => strip.Buttons[1].HasFocus, "the focus moved along the strip");
            HiddenKeyboard.Tap("space");

            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, "Medium"), "the key selected it");
        }

        [TestMethod]
        public void AllChoice_Clicked_SelectsEveryItemAndIsNotOneOfThem ()
        {
            ToggleStrip strip = Make(kSizes, each =>
            {
                each.AllowMultiSelect = true;
                each.AllowNoSelection = true;
                each.AddNone = true;
                each.AddAll = true;
            });
            this.Show(strip);

            HiddenPointer.Click(strip.Buttons[1]);
            GtkTestThread.WaitUntil(() => strip.SelectedItems.Count == 3, "All selected everything");
            CollectionAssert.AreEqual(kSizes, GtkTestThread.Run(() => strip.SelectedItems.Cast<string>().ToArray()));
            Assert.IsFalse(GtkTestThread.Run(() => strip.Buttons[0].IsSelected), "None is not lit");

            HiddenPointer.Click(strip.Buttons[0]);
            GtkTestThread.WaitUntil(() => strip.SelectedItems.Count == 0, "None cleared everything");
        }

        [TestMethod]
        public void BindSelectedItem_GoesBothWaysUntilDisposed ()
        {
            ToggleStrip strip = Make(kSizes);
            var model = new Model();
            BindingSet bindings = Bind(strip, model);
            this.Show(strip);
            Assert.AreEqual("Large", GtkTestThread.Run(() => strip.SelectedItem), "The source's value to begin with");

            HiddenPointer.Click(strip.Buttons[1]);
            GtkTestThread.WaitUntil(() => model.Size == "Medium", "the click reached the source");
            GtkTestThread.Run(() => model.Size = "Small");
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, "Small"), "the source reached the strip");

            GtkTestThread.Run(bindings.Dispose);
            HiddenPointer.Click(strip.Buttons[2]);
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, "Large"), "the strip still works");
            Assert.AreEqual("Small", model.Size);
        }

        [TestMethod]
        public void Items_ToAScreenReader_AreToggleButtonsByNameThatSayWhichIsPressedIn ()
        {
            ToggleStrip strip = Make(kSizes);
            this.Show(strip);

            HiddenPointer.Click(strip.Buttons[2]);
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, "Large"), "the click selected it");

            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(Gtk.AccessibleRole.ToggleButton, strip.Buttons[2].GetAccessibleRole());
                Assert.IsNull(GtkAccessibleNative.CheckName(strip.Buttons[2], "Large"));
                Assert.IsNull(GtkAccessibleNative.CheckPressed(strip.Buttons[2], true));
                Assert.IsNull(GtkAccessibleNative.CheckPressed(strip.Buttons[0], false));
            });
        }

        // ===========[ The source ]===================================
        [TestMethod]
        public void ObservableSource_ChangedWhileShowingAndWhileNot_IsCaughtUpWith ()
        {
            var source = new ObservableCollection<string>(kSizes);
            ToggleStrip strip = Make(source);
            this.Show(Squeezed(strip, Gtk.Orientation.Horizontal, kRoomForAll));

            GtkTestThread.Run(() => source.Add("Huge"));
            HiddenPointer.Click(strip.Buttons[3]);
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, "Huge"), "the added item was clicked");

            GtkTestThread.Run(() =>
            {
                strip.Visible = false;
                source.RemoveAt(0);
                Assert.AreEqual(4, strip.Buttons.Count, "A hidden strip follows nothing");
                strip.Visible = true;
            });
            GtkTestThread.WaitUntil(() => strip.Buttons.Count == 3, "the strip caught up when it showed again");
            Assert.AreEqual("Huge", GtkTestThread.Run(() => strip.SelectedItem), "The selection was kept");
        }

        [TestMethod]
        public void ShownAgainWithNothingChanged_KeepsItsItemsAndReportsNoSelection ()
        {
            ToggleStrip strip = Make(kSizes, each => each.SelectedItem = "Medium");
            this.Show(strip);
            ToggleStripItemButton button = GtkTestThread.Run(() => strip.Buttons[1]);

            GtkTestThread.Run(() =>
            {
                strip.Visible = false;
                strip.Visible = true;
            });
            GtkTestThread.WaitUntil(button.GetMapped, "the strip shows the same items again");

            Assert.AreEqual(0, m_heard.Count, String.Join(", ", m_heard));
        }

        [TestMethod]
        [DataRow(false, DisplayName = "One selected")]
        [DataRow(true, DisplayName = "Two selected")]
        public void SourceClearedAndRefilled_SelectsWhatWasSelectedBefore (bool isMulti)
        {
            string[] picked = isMulti ? new[] { "Medium", "Large" } : new[] { "Medium" };
            var source = new ObservableCollection<string>(kSizes);
            ToggleStrip strip = Make(source, each =>
            {
                each.AllowMultiSelect = isMulti;
                each.SelectedItems = picked.ToList<object>();
            });
            this.Show(strip);

            GtkTestThread.Run(() =>
            {
                source.Clear();
                foreach (string size in kSizes)
                {
                    source.Add(size);
                }

                CollectionAssert.AreEqual(picked, strip.SelectedItems.Cast<string>().ToArray());
                CollectionAssert.AreEqual(picked, strip.Buttons.Where(button => button.IsSelected).Select(button => button.Text).ToArray(), "The items that are lit");
            });
        }

        [TestMethod]
        public void BoundSourceClearedAndRefilled_LeavesTheModelWithItsOwnValue ()
        {
            var source = new ObservableCollection<string>(kSizes);
            ToggleStrip strip = Make(source);
            var model = new Model();
            BindingSet bindings = Bind(strip, model);
            this.Show(strip);

            GtkTestThread.Run(() =>
            {
                source.Clear();
                foreach (string size in kSizes)
                {
                    source.Add(size);
                }

                Assert.AreEqual("Large", strip.SelectedItem);
                Assert.AreEqual("Large", model.Size);
                bindings.Dispose();
            });
        }

        [TestMethod]
        [DataRow(false, DisplayName = "All at once")]
        [DataRow(true, DisplayName = "One at a time")]
        public void SelectedItemBoundBeforeTheItems_IsSelectedOnceTheyArrive_AndNothingElseReachesTheModel (bool isOneAtATime)
        {
            var source = new ObservableCollection<string>(isOneAtATime ? Array.Empty<string>() : kSizes);
            ToggleStrip strip = Make(isOneAtATime ? source : null);
            var model = new Model();
            var heard = new List<string>();
            BindingSet bindings = Bind(strip, model);
            model.PropertyChanged += _OnModelChanged;
            this.Show(strip);

            GtkTestThread.Run(() =>
            {
                if (isOneAtATime)
                {
                    foreach (string size in kSizes)
                    {
                        source.Add(size);
                    }
                }
                else
                {
                    strip.ItemsSource = source;
                }

                Assert.IsTrue(heard.All(size => size == "Large"), $"The model was written to: {String.Join(", ", heard)}");
                Assert.AreEqual("Large", strip.SelectedItem);
                Assert.IsTrue(strip.Buttons[2].IsSelected, "Its item is lit");
                bindings.Dispose();
            });

            void _OnModelChanged (object sender, System.ComponentModel.PropertyChangedEventArgs e) => heard.Add(model.Size);
        }

        [TestMethod]
        public void SelectedItemSetBeforeTheItems_ThenSetBackToNull_IsForgotten ()
        {
            GtkTestThread.Run(() =>
            {
                ToggleStrip strip = ToggleStrip.New();
                strip.AllowNoSelection = true;
                strip.SelectedItem = "Large";
                Assert.AreEqual("Large", strip.SelectedItem, "What it was told to select, with no item for it yet");

                strip.SelectedItem = null;
                Assert.IsNull(strip.SelectedItem);
                strip.ItemsSource = kSizes;
                Assert.IsNull(strip.SelectedItem);
                Assert.IsFalse(strip.Buttons.Any(button => button.IsSelected));
            });
        }

        // ===========[ Items that don't fit ]===================================
        [TestMethod]
        public void Scroll_ArrowsClicked_ScrollToEachEndAndStopThere ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Scroll);
            Assert.IsFalse(GtkTestThread.Run(strip.ScrollBackArrow.IsSensitive), "There is nothing to go back to");

            HiddenPointer.MoveTo(strip.ScrollForwardArrow);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => strip.ScrollOffset > 0.0 && !strip.ScrollForwardArrow.IsSensitive(), "holding the arrow scrolled to the end");
            HiddenPointer.Release();

            HiddenPointer.Click(strip.Buttons[^1]);
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, kManyItems[^1]), "the last item is in reach");
            HiddenPointer.MoveTo(strip.ScrollBackArrow);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => strip.ScrollOffset == 0.0 && !strip.ScrollBackArrow.IsSensitive(), "holding the other scrolled back");
            HiddenPointer.Release();
        }

        [TestMethod]
        public void Scroll_WheelTurned_ScrollsAHorizontalStripSideways ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Scroll);

            HiddenPointer.MoveTo(strip);
            HiddenDisplay.RunXDoTool("click", "5");
            GtkTestThread.WaitUntil(() => strip.ScrollOffset > 0.0, "a turn down scrolled it on");
            HiddenDisplay.RunXDoTool("click", "4");
            GtkTestThread.WaitUntil(() => strip.ScrollOffset == 0.0, "a turn up scrolled it back");
        }

        [TestMethod]
        public void Scroll_ItemsDragged_ScrollWithoutSelectingTheOneThatWasPressed ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Scroll);

            HiddenPointer.MoveTo(strip.Buttons[1]);
            HiddenPointer.Press();
            WaitForState(strip.Buttons[1], eManagedButtonState.Pressed);
            HiddenPointer.MoveTo(strip, 0.2, 0.5);
            GtkTestThread.WaitUntil(() => strip.ScrollOffset > 0.0, "the strip followed the drag");
            Assert.AreNotEqual(eManagedButtonState.Pressed, GtkTestThread.Run(() => strip.Buttons[1].CurrentState), "The drag is no longer a press");
            HiddenPointer.Release();
            this.ClickAfter();
            Assert.AreEqual(kManyItems[0], GtkTestThread.Run(() => strip.SelectedItem), "The drag selected something");

            // The next plain click is one again
            HiddenPointer.Click(strip.Buttons[2]);
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, kManyItems[2]), "a click after the drag selects");
        }

        [TestMethod]
        [DataRow("2", DisplayName = "Middle button")]
        [DataRow("3", DisplayName = "Right button")]
        public void Scroll_ItemsDraggedWithAnotherButton_StayWhereTheyAre (string button)
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Scroll);

            HiddenPointer.MoveTo(strip.Buttons[1]);
            HiddenDisplay.RunXDoTool("mousedown", button);
            HiddenPointer.MoveTo(strip, 0.2, 0.5);
            HiddenDisplay.RunXDoTool("mouseup", button);
            this.ClickAfter();
            Assert.AreEqual(0.0, GtkTestThread.Run(() => strip.ScrollOffset), "Only the main button drags the strip");
            Assert.AreEqual(kManyItems[0], GtkTestThread.Run(() => strip.SelectedItem), "Only the main button selects");

            // The same drag with the main button does scroll
            HiddenPointer.MoveTo(strip.Buttons[1]);
            HiddenPointer.Press();
            HiddenPointer.MoveTo(strip, 0.2, 0.5);
            GtkTestThread.WaitUntil(() => strip.ScrollOffset > 0.0, "the strip followed the main button's drag");
            HiddenPointer.Release();
        }

        [TestMethod]
        public void Scroll_ItemSelectedFromCodeOrReachedByKey_IsScrolledIntoView ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Scroll);

            GtkTestThread.Run(() => strip.SelectedItem = kManyItems[^1]);
            GtkTestThread.WaitUntil(() => strip.ScrollOffset > 0.0 && !strip.ScrollForwardArrow.IsSensitive(), "the last item came into view");

            HiddenKeyboard.Focus(strip.Buttons[^1]);
            for (int index = kManyItems.Length - 2; index >= 0; --index)
            {
                HiddenKeyboard.Tap("Left");
            }

            GtkTestThread.WaitUntil(() => strip.Buttons[0].HasFocus && (strip.ScrollOffset == 0.0), "the arrow keys brought the first one back");
        }

        [TestMethod]
        public void OverflowPopup_ItemPickedFromTheMenu_IsSelectedAndComesIntoTheStrip ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.OverflowPopup);
            Assert.IsFalse(GtkTestThread.Run(strip.Buttons[^1].GetMapped), "The last item doesn't fit");

            HiddenPointer.Click(strip.OverflowButton);
            GtkTestThread.WaitUntil(() => strip.OverflowButton.Choices.Count > 0, "the menu opened");
            Gtk.CheckButton choice = GtkTestThread.Run(() => strip.OverflowButton.Choices[^1]);
            Assert.AreEqual(kManyItems[^1], GtkTestThread.Run(choice.GetLabel));
            HiddenPointer.Click(choice);

            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, kManyItems[^1]), "the pick selected it");
            GtkTestThread.WaitUntil(strip.Buttons[^1].GetMapped, "it came into the strip");
            GtkTestThread.WaitUntil(() => !choice.GetMapped(), "the menu closed");
            Assert.AreEqual($"{kManyItems[0]} to {kManyItems[^1]}, by the user", m_heard.Single());
        }

        [TestMethod]
        public void OverflowPopup_MenuClosed_LetsGoOfItsWindowAndOpensAgain ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.OverflowPopup);
            for (int pick = 0; pick < 2; ++pick)
            {
                HiddenPointer.Click(strip.OverflowButton);
                GtkTestThread.WaitUntil(() => (strip.OverflowButton.Choices.Count > 0) && strip.OverflowButton.Choices[^1].GetMapped(), "the menu opened");
                HiddenPointer.Click(GtkTestThread.Run(() => strip.OverflowButton.Choices[^1]));
                GtkTestThread.WaitUntil(() => !strip.OverflowButton.Choices[^1].GetMapped(), "the menu closed");
                PopoverCheck.WaitUntilClosedOnesAreLetGo(strip);
            }
        }

        [TestMethod]
        public void OverflowPopup_GivenRoomForEverything_HasNoMenu ()
        {
            ToggleStrip strip = Make(kSizes, each => each.OverflowBehavior = eToggleStripOverflow.OverflowPopup);
            this.Show(strip);

            GtkTestThread.WaitUntil(strip.Buttons[^1].GetMapped, "every item shows");
            Assert.IsFalse(GtkTestThread.Run(strip.OverflowButton.GetMapped));
        }

        [TestMethod]
        [DataRow(Gtk.Orientation.Horizontal)]
        [DataRow(Gtk.Orientation.Vertical)]
        public void Wrap_ItemsThatDoNotFit_GoOnFurtherRowsAndStillTakeClicks (Gtk.Orientation orientation)
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Wrap, orientation);
            bool isVertical = orientation == Gtk.Orientation.Vertical;

            GtkTestThread.WaitUntil(() => _RowStart(kManyItems.Length - 1) > 0.0, "the last item is on a later row");
            Assert.AreEqual(0.0, _RowStart(0));
            Assert.IsTrue(GtkTestThread.Run(() => isVertical ? strip.GetHeight() : strip.GetWidth()) <= kNarrow, "The strip kept to its length");

            HiddenPointer.Click(strip.Buttons[^1]);
            GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, kManyItems[^1]), "the click on a later row selected");

            double _RowStart (int index) => GtkTestThread.Run(() =>
            {
                strip.Buttons[index].ComputePoint(strip, new Graphene.Point(), out Graphene.Point start);
                return isVertical ? start.X : start.Y;
            });
        }

        [TestMethod]
        [DataRow(Gtk.Orientation.Horizontal, false, DisplayName = "Horizontal, unthemed")]
        [DataRow(Gtk.Orientation.Horizontal, true, DisplayName = "Horizontal, themed")]
        [DataRow(Gtk.Orientation.Vertical, false, DisplayName = "Vertical, unthemed")]
        [DataRow(Gtk.Orientation.Vertical, true, DisplayName = "Vertical, themed")]
        public void Wrap_AtTheLengthItAsksFor_ShowsEveryItemOnOneRow (Gtk.Orientation orientation, bool isThemed)
        {
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark: false, isTouch: false));
            ToggleStrip plain = Make(kSizes, _Style);
            ToggleStrip thickLines = Make(kSizes, each =>
            {
                _Style(each);
                each.SeparatorThickness = 5.0;
            });
            ToggleStrip withSelection = Make(kSizes, each =>
            {
                _Style(each);
                each.AllowMultiSelect = true;
                each.SelectedItems = new List<object> { "Small", "Large" };
            });
            this.Show(plain, thickLines, withSelection);

            foreach (ToggleStrip strip in new[] { plain, thickLines, withSelection })
            {
                Assert.AreEqual(1, CountRowsShowing(strip));
            }

            void _Style (ToggleStrip strip)
            {
                strip.OverflowBehavior = eToggleStripOverflow.Wrap;
                strip.Orientation = orientation;
            }
        }

        [TestMethod]
        [DataRow(Gtk.Orientation.Horizontal, false, DisplayName = "Horizontal, unthemed")]
        [DataRow(Gtk.Orientation.Horizontal, true, DisplayName = "Horizontal, themed")]
        [DataRow(Gtk.Orientation.Vertical, false, DisplayName = "Vertical, unthemed")]
        [DataRow(Gtk.Orientation.Vertical, true, DisplayName = "Vertical, themed")]
        public void Wrap_GivenJustTheRoomARowNeeds_FillsIt_AndASeparatorLessTakesOneItemFewer (Gtk.Orientation orientation, bool isThemed)
        {
            const int kSeparator = 3;
            string[] items = kManyItems.Take(6).ToArray();
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark: false, isTouch: false));

            // Every item is one length, so what a row needs is that many of them and the lines between
            int itemLength = GtkTestThread.Run(() =>
            {
                ToggleStrip strip = _Make();
                strip.Measure(orientation, -1, out _, out int natural, out _, out _);
                return (natural - ((items.Length - 1) * kSeparator)) / items.Length;
            });

            // One, two, and three rows
            foreach (int itemsInARow in new[] { 6, 3, 2 })
            {
                int needed = (itemsInARow * itemLength) + ((itemsInARow - 1) * kSeparator);
                ToggleStrip justFits = _Make();
                ToggleStrip oneMore = _Make();
                ToggleStrip oneLess = _Make();
                this.Show(
                    Squeezed(justFits, orientation, needed),
                    Squeezed(oneMore, orientation, needed + kSeparator),
                    Squeezed(oneLess, orientation, needed - kSeparator)
                );

                Assert.AreEqual(_CountRows(itemsInARow), CountRowsShowing(justFits), $"{itemsInARow} in a row, just enough room");
                Assert.AreEqual(_CountRows(itemsInARow), CountRowsShowing(oneMore), $"{itemsInARow} in a row, a separator more than that");
                Assert.AreEqual(_CountRows(itemsInARow - 1), CountRowsShowing(oneLess), $"{itemsInARow} in a row, a separator less than that");
                GtkTestThread.Run(m_window.Dispose);
            }

            int _CountRows (int inEach) => (items.Length + inEach - 1) / inEach;
            ToggleStrip _Make () => Make(items, each =>
            {
                each.OverflowBehavior = eToggleStripOverflow.Wrap;
                each.Orientation = orientation;
                each.EnsureUniformSize = true;
                each.SeparatorThickness = kSeparator;
                each.SelectedItem = items[^1];
            });
        }

        [TestMethod]
        public void Clip_GivenLessThanItsItems_IsCutOffRatherThanWideningItsWindow ()
        {
            ToggleStrip strip = this.ShowSqueezed(eToggleStripOverflow.Clip);

            Assert.AreEqual(kNarrow, GtkTestThread.Run(strip.GetWidth));
            Assert.IsFalse(GtkTestThread.Run(strip.OverflowButton.GetMapped) || GtkTestThread.Run(strip.ScrollBackArrow.GetMapped), "Nothing sits at its ends");
        }

        // ===========[ Letting go ]===================================
        [TestMethod]
        public void EveryMode_UsedThenTakenOutOfTheWindow_IsLetGoWhileItsSourceLivesOn ()
        {
            var source = new ObservableCollection<string>(kManyItems);
            var selected = new ObservableCollection<object>();
            foreach (eToggleStripOverflow overflow in Enum.GetValues<eToggleStripOverflow>())
            {
                CollectionCheck.IsLetGo(() => _MakeStrip(overflow), _Use);
            }

            GC.KeepAlive(source);
            GC.KeepAlive(selected);

            ToggleStrip _MakeStrip (eToggleStripOverflow overflow)
            {
                ToggleStrip strip = ToggleStrip.New();
                strip.ItemsSource = source;
                strip.AllowMultiSelect = true;
                strip.SelectedItems = selected;
                strip.OverflowBehavior = overflow;

                // The window it is put in opened with nothing in it, and is no wider than it has to be
                strip.SetSizeRequest(kNarrow, -1);
                return strip;
            }

            void _Use (ToggleStrip strip)
            {
                HiddenPointer.Click(strip.Buttons[1]);
                GtkTestThread.WaitUntil(() => selected.Contains(source[1]), "the click selected");
                GtkTestThread.Run(() => strip.OverflowButton.ShowMenu(strip.Items));
                GtkTestThread.Run(() =>
                {
                    strip.OverflowButton.Choices[2].SetActive(true);
                    selected.Clear();
                    source.Add("More");
                    source.RemoveAt(source.Count - 1);
                });
            }
        }

        // ===========[ Helper Methods ]===================================
        private static void ApplyLook (bool isThemed, bool isDark, bool isTouch)
        {
            if (isThemed)
            {
                ThemedColors.LoadTheme();
            }
            else
            {
                ThemedColors.UnloadTheme();
            }

            ThemedColors.ChosenIsDark = isDark;
            ThemedColors.UsesTouchVariant = isTouch;
        }

        private static ToggleStrip Make (IEnumerable<string> items, Action<ToggleStrip> style = null)
        {
            return GtkTestThread.Run(() =>
            {
                ToggleStrip strip = ToggleStrip.New();
                strip.ItemsSource = items;
                style?.Invoke(strip);
                return strip;
            });
        }

        private static BindingSet Bind (ToggleStrip strip, Model model) => GtkTestThread.Run(() =>
        {
            var bindings = new BindingSet();
            bindings.BindSelectedItem(strip, model, nameof(Model.Size), () => model.Size, value => model.Size = (string)value);
            return bindings;
        });

        /// <summary>How many rows (columns, when vertical) a strip's items are on, once it is sure that every one is all inside the strip</summary>
        private static int CountRowsShowing (ToggleStrip strip) => GtkTestThread.Run(() =>
        {
            var rowStarts = new HashSet<float>();
            foreach (ToggleStripItemButton button in strip.Buttons)
            {
                button.ComputePoint(strip, new Graphene.Point(), out Graphene.Point start);
                rowStarts.Add(strip.Orientation == Gtk.Orientation.Vertical ? start.X : start.Y);
                Assert.IsTrue(
                    button.GetMapped() && (start.X + button.GetWidth() <= strip.GetWidth()) && (start.Y + button.GetHeight() <= strip.GetHeight()),
                    $"'{button.Text}' is at {start.X}, {start.Y} and {button.GetWidth()} by {button.GetHeight()}, outside a strip that is {strip.GetWidth()} by {strip.GetHeight()}"
                );
            }

            return rowStarts.Count;
        });

        private static void WaitForState (ManagedButton button, eManagedButtonState state)
        {
            GtkTestThread.WaitUntil(() => button.CurrentState == state, $"the item is {state}");
        }

        /// <summary>Gives a strip this much length and no more, the way a narrow window does</summary>
        private static Gtk.Widget Squeezed (ToggleStrip strip, Gtk.Orientation orientation, int length)
        {
            return GtkTestThread.Run(() => TightRoom.New(strip, orientation, length));
        }

        private ToggleStrip ShowSqueezed (eToggleStripOverflow overflow, Gtk.Orientation orientation = Gtk.Orientation.Horizontal)
        {
            ToggleStrip strip = Make(kManyItems, each =>
            {
                each.OverflowBehavior = overflow;
                each.Orientation = orientation;
            });
            this.Show(Squeezed(strip, orientation, kNarrow));
            this.Listen(strip);
            return strip;
        }

        // Every test gets a button under its strips: a click on it lands after all the input before it has been dealt with
        private void Show (params Gtk.Widget[] widgets)
        {
            GtkTestThread.Run(() =>
            {
                m_after = AJutButton.New();
                m_after.Title = "After";
                m_after.Clicked += this.After_Clicked;
                m_window = new TestWindow(widgets.Append(m_after).ToArray());
            });
            GtkTestThread.WaitUntil(() => m_after.GetMapped() && (m_after.GetWidth() > 0), "the window is laid out");
            foreach (ToggleStrip strip in widgets.OfType<ToggleStrip>())
            {
                this.Listen(strip);
            }
        }

        private void Listen (ToggleStrip strip) => GtkTestThread.Run(() => strip.SelectionChanged += this.Strip_SelectionChanged);

        private void ClickAfter ()
        {
            int clicksBefore = m_afterClicks;
            HiddenPointer.Click(m_after);
            GtkTestThread.WaitUntil(() => m_afterClicks > clicksBefore, "the click after");
        }

        private void After_Clicked (object sender, EventArgs e) => ++m_afterClicks;

        private void Strip_SelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            m_heard.Add($"{_Text(e.PreviousSelection)} to {_Text(e.CurrentSelection)}, by {(e.IsUserChange ? "the user" : "code")}");

            string _Text (System.Collections.IList selection) => String.Join("+", selection.Cast<object>());
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class Model : System.ComponentModel.INotifyPropertyChanged
        {
            private string m_size = "Large";

            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

            public string Size
            {
                get => m_size;
                set
                {
                    m_size = value;
                    this.PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(this.Size)));
                }
            }
        }
    }
}
