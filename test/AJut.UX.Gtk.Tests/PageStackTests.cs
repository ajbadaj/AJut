namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>PageStack on GTK, paged with a real mouse and keyboard</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class PageStackTests
    {
        private const int kLength = 400;
        private const int kPageWidth = 100;
        private const int kPageHeight = 60;

        // The button's edge margin 3, its length 12 + 18 + 2, the peek 16 and the gap 8
        private const int kClearance = 59;

        // The first page gives up the peek and the gap, less the 3 it keeps off its button
        private const int kEndShift = 21;
        private const int kUnsetPagePadding = 5;

        private readonly List<string> m_events = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private PageStack m_stack;
        private TightRoom m_room;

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

        // ===========[ Paging ]===================================
        [TestMethod]
        [DataRow(false, Gtk.Orientation.Horizontal, DisplayName = "Unthemed")]
        [DataRow(true, Gtk.Orientation.Horizontal, DisplayName = "Themed")]
        [DataRow(false, Gtk.Orientation.Vertical, DisplayName = "Vertical")]
        public void PageButtons_PageOnceAClick_AndStopAtTheEnds (bool isThemed, Gtk.Orientation orientation)
        {
            this.Show(3, stack => stack.Orientation = orientation, isThemed);
            Assert.IsFalse(GtkTestThread.Run(() => m_stack.BackButton.IsSensitive()), "It is on its first page");
            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForPage(1);
            Assert.IsTrue(GtkTestThread.Run(() => m_stack.BackButton.IsSensitive()));
            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForPage(2);
            Assert.IsFalse(GtkTestThread.Run(() => m_stack.ForwardButton.IsSensitive()), "It is on its last page");
            HiddenPointer.Click(m_stack.BackButton);
            this.WaitForPage(1);
            CollectionAssert.AreEqual(new[] { "to 1", "to 2", "to 1" }, m_events);
        }

        [TestMethod]
        public void Dots_GoToTheirPage_AndAnEdgeDotJustPastTheRange ()
        {
            this.Show(20, stack =>
            {
                stack.ShowDots = true;
                stack.DotReach = 2;
            });
            Assert.AreEqual(6, GtkTestThread.Run(() => m_stack.Dots.Count), "five in the range, and one at its end");
            HiddenPointer.Click(this.FindDot(2));
            this.WaitForPage(2);
            HiddenPointer.Click(this.FindDot(5));
            this.WaitForPage(5);
            GtkTestThread.Run(() => Assert.AreEqual("2 3 4 5 6 7 8", String.Join(" ", m_stack.Dots.Select(dot => dot.PageIndex))));

            // With no transition the dot that was clicked goes away in the middle of its own click
            GtkTestThread.Run(() => m_stack.TransitionDuration = TimeSpan.Zero);
            HiddenPointer.Click(this.FindDot(8));
            this.WaitForPage(8);
            HiddenPointer.Click(this.FindDot(9));
            this.WaitForPage(9);
        }

        [TestMethod]
        [DataRow(Gtk.Orientation.Horizontal, false, "Right", "Left", DisplayName = "Horizontal")]
        [DataRow(Gtk.Orientation.Horizontal, true, "Left", "Right", DisplayName = "Right to left")]
        [DataRow(Gtk.Orientation.Vertical, false, "Down", "Up", DisplayName = "Vertical")]
        public void Keys_Page_AndKeepTheKeyboardPastTheEnds (Gtk.Orientation orientation, bool isRightToLeft, string onward, string back)
        {
            this.Show(4, stack =>
            {
                stack.Orientation = orientation;
                stack.SetDirection(isRightToLeft ? Gtk.TextDirection.Rtl : Gtk.TextDirection.Ltr);
                for (int index = 0; index < stack.Children.Count; ++index)
                {
                    stack.Children[index] = Gtk.Label.New("Nothing for the keyboard");
                }
            });

            // Somewhere else for GTK's own arrow keys to go
            int timesLeft = 0;
            GtkTestThread.Run(() =>
            {
                Gtk.Entry outside = Gtk.Entry.New();
                Gtk.EventControllerFocus focus = Gtk.EventControllerFocus.New();
                focus.OnEnter += (sender, e) => ++timesLeft;
                outside.AddController(focus);
                m_window.Add(outside);
            });
            HiddenKeyboard.Focus(m_stack);
            HiddenKeyboard.Tap(onward);
            this.WaitForPage(1);
            HiddenKeyboard.Tap("End");
            this.WaitForPage(3);
            HiddenKeyboard.Tap(onward);
            HiddenKeyboard.Tap("ctrl+" + back);
            HiddenKeyboard.Tap(back);
            this.WaitForPage(2);
            HiddenKeyboard.Tap("Home");
            this.WaitForPage(0);
            Assert.IsTrue(GtkTestThread.Run(() => m_stack.HasFocus));
            Assert.AreEqual(0, timesLeft, "a key past the end took the keyboard out of the stack");
            Assert.AreEqual(4, m_events.Count);
        }

        [TestMethod]
        public void Click_OnThePageOrAPageButton_GivesTheStackTheKeyboard ()
        {
            this.Show(3, stack => stack.Children[1] = Gtk.Label.New("Nothing to click"));
            Gtk.Entry outside = GtkTestThread.Run(Gtk.Entry.New);
            GtkTestThread.Run(() => m_window.Add(outside));
            HiddenKeyboard.Focus(outside);
            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForPage(1);
            Assert.IsTrue(GtkTestThread.Run(() => m_stack.HasFocus), "A page button gave it the keyboard");
            HiddenKeyboard.Focus(outside);
            HiddenPointer.Click(m_stack.Children[1]);
            GtkTestThread.WaitUntil(() => m_stack.HasFocus, "a press on nothing did too");
        }

        // ===========[ Leaving a page ]===================================
        [TestMethod]
        [DataRow(true, DisplayName = "By a page button")]
        [DataRow(false, DisplayName = "From code")]
        public void Typing_DoesNotReachThePageJustLeft (bool isByButton)
        {
            var fields = new List<Gtk.Entry>();
            this.Show(3, stack =>
            {
                for (int index = 0; index < 3; ++index)
                {
                    fields.Add(Gtk.Entry.New());
                    stack.Children[index] = fields[index];
                }
            });
            HiddenKeyboard.Focus(fields[0]);
            HiddenKeyboard.Tap("a");
            GtkTestThread.WaitUntil(() => fields[0].GetText() == "a", "the first page's field took it");

            // Not waited for to land, since the page just left is still showing until then
            if (isByButton)
            {
                HiddenPointer.Click(m_stack.ForwardButton);
                GtkTestThread.WaitUntil(() => m_stack.SelectedIndex == 1, "the stack is on its way");
            }
            else
            {
                GtkTestThread.Run(() => m_stack.SelectedIndex = 1);
            }

            HiddenKeyboard.Tap("b");
            this.WaitForPage(1);
            HiddenKeyboard.Tap("Tab");
            GtkTestThread.WaitUntil(() => IsKeyboardIn(fields[1]), "Tab went into the page that shows");
            HiddenKeyboard.Tap("c");
            GtkTestThread.WaitUntil(() => fields[1].GetText() == "c", "it takes what is typed");
            Assert.AreEqual("a", GtkTestThread.Run(() => fields[0].GetText()));
            HiddenKeyboard.Tap("Tab");
            GtkTestThread.WaitUntil(() => !IsKeyboardIn(fields[1]), "Tab went on");
            GtkTestThread.Run(() => Assert.IsFalse(IsKeyboardIn(fields[0]) || IsKeyboardIn(fields[2]), "A neighbor's peek is no Tab stop"));
        }

        [TestMethod]
        public void RepeatButton_WhoseClickPages_StopsRepeating ()
        {
            int clicks = 0;
            AJutRepeatButton held = null;
            this.Show(3, stack =>
            {
                held = AJutRepeatButton.New();
                held.Title = "Hold";
                held.RepeatDelay = TimeSpan.FromMilliseconds(20);
                held.RepeatInterval = TimeSpan.FromMilliseconds(5);
                held.Clicked += (sender, e) =>
                {
                    if (++clicks == 3)
                    {
                        stack.SelectedIndex = 1;
                    }
                };
                stack.Children[0] = held;
            });
            HiddenPointer.MoveTo(held);
            HiddenPointer.Press();
            this.WaitForPage(1);
            GtkTestThread.Run(() => Assert.AreNotEqual(eManagedButtonState.Pressed, held.CurrentState));
            HiddenPointer.Release();

            // Going around again gives any repeat still running far longer than its interval
            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForPage(2);
            Assert.AreEqual(3, clicks);
        }

        [TestMethod]
        [DataRow(true, DisplayName = "GTK's button")]
        [DataRow(false, DisplayName = "AJut's button")]
        public void PressUnderWay_OnThePageJustLeft_IsNoClick (bool isStock)
        {
            int clicks = 0;
            this.Show(3, stack => stack.Children[0] = isStock ? _MakeStock() : _MakeOwn());
            Gtk.Widget held = GtkTestThread.Run(() => m_stack.Children[0]);
            HiddenPointer.MoveTo(held);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => (((held as AJutButton)?.CurrentState == eManagedButtonState.Pressed) || held.GetStateFlags().HasFlag(Gtk.StateFlags.Active)), "it is held");

            // The start of a transition, so the button is still about where the pointer is
            GtkTestThread.Run(() =>
            {
                m_stack.TransitionDuration = TimeSpan.FromSeconds(1);
                m_stack.SelectedIndex = 1;
            });
            HiddenPointer.Release();
            this.WaitForPage(1);
            Assert.AreEqual(0, clicks);

            // The page is as good as new once it is back
            GtkTestThread.Run(() => m_stack.SelectedIndex = 0);
            this.WaitForPage(0);
            HiddenPointer.Click(held);
            GtkTestThread.WaitUntil(() => clicks == 1, "it takes a click again");

            Gtk.Widget _MakeStock ()
            {
                Gtk.Button button = Gtk.Button.NewWithLabel("Hold");
                button.OnClicked += (sender, e) => ++clicks;
                return button;
            }

            Gtk.Widget _MakeOwn ()
            {
                AJutButton button = AJutButton.New();
                button.Clicked += (sender, e) => ++clicks;
                return button;
            }
        }

        [TestMethod]
        public void Neighbor_PeekingIn_TakesNoClick ()
        {
            this.Show(3);
            HiddenPointer.Click(m_stack.Children[1], 0.02, 0.5);
            HiddenPointer.Click(m_stack.Children[0]);
            GtkTestThread.WaitUntil(() => m_events.Count > 0, "the shown page took its click");
            CollectionAssert.AreEqual(new[] { "clicked 0" }, m_events);
        }

        [TestMethod]
        public void Paged_UnderAStillPointer_TheNextClickIsThePageThatIsThereNow ()
        {
            this.Show(3);
            HiddenPointer.Click(m_stack.Children[0]);
            GtkTestThread.WaitUntil(() => m_events.Contains("clicked 0"), "the page under the pointer took its click");
            GtkTestThread.Run(() => m_stack.SelectedIndex = 1);
            this.WaitForPage(1);
            var page = (AJutButton)m_stack.Children[1];
            GtkTestThread.WaitUntil(() => page.CurrentState == eManagedButtonState.PointerOver, "the next page is under the pointer");
            HiddenPointer.Press();
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => m_events.Contains("clicked 1"), "it took the click");
        }

        // ===========[ Transitions ]===================================
        [TestMethod]
        public void Transition_GoesBetween_AndOneOnTheWayCarriesOnFromThere ()
        {
            this.Show(10, stack => stack.ShowDots = true);
            GtkTestThread.Run(() =>
            {
                m_stack.TransitionDuration = TimeSpan.FromSeconds(30);
                m_stack.SelectedIndex = 1;
            });
            GtkTestThread.WaitUntil(() => (m_stack.Position > 0.0) && (m_stack.Position < 1.0), "it is between the two");
            GtkTestThread.Run(() =>
            {
                double position = m_stack.Position;
                m_stack.SelectedIndex = 9;
                Assert.AreEqual(position, m_stack.Position, "it carries on from where it is");
                m_stack.TransitionDuration = TimeSpan.Zero;
            });
            this.WaitForPage(9);
            GtkTestThread.WaitUntil(() => !m_stack.IsAnimating, "nothing is left running");
            GtkTestThread.Run(() => m_stack.SelectedIndex = 0);
            Assert.AreEqual(0.0, GtkTestThread.Run(() => m_stack.Position), "with no duration it is there at once");
        }

        [TestMethod]
        public void TakenOffTheScreen_MidTransition_LandsWhereItWasGoing ()
        {
            this.Show(20, stack =>
            {
                stack.ShowDots = true;
                stack.DotReach = 2;
                stack.SelectedIndex = 10;
            });
            GtkTestThread.Run(() =>
            {
                m_stack.TransitionDuration = TimeSpan.FromSeconds(30);
                m_stack.SelectedIndex = 11;
                Assert.IsTrue(m_stack.IsAnimating);
                Assert.AreEqual(8, m_stack.Dots.Count, "it holds the dots of both places while they slide");
                m_room.SetVisible(false);
                Assert.IsFalse(m_stack.IsAnimating);
                Assert.AreEqual(11.0, m_stack.Position);
                Assert.AreEqual("8 9 10 11 12 13 14", String.Join(" ", m_stack.Dots.Select(dot => dot.PageIndex)));
                m_stack.SelectedIndex = 3;
                Assert.AreEqual(3.0, m_stack.Position, "off the screen there is nothing to animate");
                m_room.SetVisible(true);
            });
            this.WaitForPage(3);
        }

        [TestMethod]
        public void EdgeDot_GrowsUnderThePointer_AndTheEaseEnds ()
        {
            this.Show(20, stack =>
            {
                stack.ShowDots = true;
                stack.DotReach = 1;
            });
            string rest = GtkTestThread.Run(() => DrawnNodes.Read(m_stack.Dots[3]));
            HiddenPointer.MoveTo(this.FindDot(3));
            GtkTestThread.WaitUntil(() => (DrawnNodes.Read(m_stack.Dots[3]) != rest) && !m_stack.IsAnimating, "it grew, and that is over");
            HiddenPointer.MoveTo(m_stack.Children[0]);
            GtkTestThread.WaitUntil(() => (DrawnNodes.Read(m_stack.Dots[3]) == rest) && !m_stack.IsAnimating, "it is as it was");
        }

        // ===========[ Pages coming and going ]===================================
        [TestMethod]
        public void Children_ComingAndGoing_KeepThePageShown ()
        {
            this.Show(4, stack => stack.SelectedIndex = 2);
            Gtk.Widget shown = GtkTestThread.Run(() => m_stack.Children[2]);
            GtkTestThread.Run(() =>
            {
                m_stack.Children.Insert(0, this.MakePage(9));
                Assert.AreEqual(3, m_stack.SelectedIndex);
                m_stack.Children.RemoveAt(4);
                m_stack.Children.RemoveAt(1);
                Assert.AreEqual(2, m_stack.SelectedIndex);
                Assert.AreEqual(2.0, m_stack.Position, "it took its place at once");
                CollectionAssert.AreEqual(new[] { "to 3", "to 2" }, m_events);
            });
            HiddenPointer.Click(shown);
            GtkTestThread.WaitUntil(() => m_events.Contains("clicked 2"), "it is still the page that shows");

            GtkTestThread.Run(() =>
            {
                m_stack.Children.Remove(shown);
                Assert.IsNull(shown.GetParent(), "a page taken out can go somewhere else");
                Assert.AreEqual(1, m_stack.SelectedIndex, "the last page has its place");
                m_stack.Children.Clear();
                Assert.IsFalse(m_stack.BackButton.GetChildVisible() && m_stack.BackButton.IsSensitive());
                m_stack.Children.Add(shown);
                Assert.AreEqual(1, m_stack.SelectedIndex, "it is kept as it was");
            });
            HiddenPointer.Click(shown);
            GtkTestThread.WaitUntil(() => m_events.Count(name => name == "clicked 2") == 2, "the only page shows");
            GtkTestThread.WaitUntil(() => !m_stack.ForwardButton.GetMapped(), "there is nowhere to page to");
        }

        [TestMethod]
        public void SelectedIndex_SetBeforeThePages_LandsOnceTheyAreThere ()
        {
            GtkTestThread.Run(() =>
            {
                PageStack stack = PageStack.New();
                stack.SelectedIndex = 2;
                for (int index = 0; index < 4; ++index)
                {
                    stack.Children.Add(this.MakePage(index));
                }

                Assert.AreEqual(2, stack.SelectedIndex);
                Assert.AreEqual(2.0, stack.Position);
            });
        }

        [TestMethod]
        public void PageMoved_KeepsTheKeyboardAndItsPlaceInTheOrder ()
        {
            this.Show(3);
            Gtk.Widget page = GtkTestThread.Run(() => m_stack.Children[0]);
            HiddenKeyboard.Focus(page);
            GtkTestThread.Run(() =>
            {
                m_stack.Children.Insert(0, this.MakePage(9));
                Assert.IsTrue(page.HasFocus, "a page added before it takes nothing from it");
                m_stack.Children.RemoveAt(1);
                Assert.IsTrue(m_stack.HasFocus, "with the page gone the stack has the keyboard");
            });
            HiddenKeyboard.Tap("End");
            this.WaitForPage(2);
        }

        // ===========[ Layout ]===================================
        [TestMethod]
        public void Size_IsItsLargestPage_AndWhatGoesAroundIt () => GtkTestThread.Run(() =>
        {
            PageStack stack = this.MakeStack(3);
            stack.Children[1].SetSizeRequest(kPageWidth + 20, kPageHeight + 10);
            stack.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out _, out _, out _);
            Assert.AreEqual(kPageWidth + 20 + (2 * kClearance), minimum);
            stack.Measure(Gtk.Orientation.Vertical, minimum, out minimum, out _, out _, out _);
            Assert.AreEqual(kPageHeight + 10 + (2 * kUnsetPagePadding), minimum);

            // An 8 pixel dot with 3 around it and 4 over the strip, which takes the place of the padding under the pages
            stack.ShowDots = true;
            stack.Measure(Gtk.Orientation.Vertical, -1, out minimum, out _, out _, out _);
            Assert.AreEqual(kPageHeight + 10 + kUnsetPagePadding + 18, minimum);
        });

        [TestMethod]
        public void Text_ThatWraps_HasRoomForAllItsLines ()
        {
            Gtk.Label label = null;
            this.Show(2, stack =>
            {
                label = Gtk.Label.New(String.Join(" ", Enumerable.Repeat("words that wrap", 30)));
                label.SetWrap(true);
                stack.Children[0] = label;
            });
            GtkTestThread.Run(() =>
            {
                label.Measure(Gtk.Orientation.Vertical, label.GetWidth(), out int needed, out _, out _, out _);
                Assert.IsGreaterThan(kPageHeight, needed);
                Assert.IsGreaterThanOrEqualTo(needed, label.GetHeight());
            });
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Left to right")]
        [DataRow(true, DisplayName = "Right to left")]
        public void Pages_SitBetweenTheButtons_WithTheNeighborsPeeking (bool isRightToLeft)
        {
            this.Show(3, stack => stack.SetDirection(isRightToLeft ? Gtk.TextDirection.Rtl : Gtk.TextDirection.Ltr));
            const int kShownLength = kLength - (2 * kClearance);
            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(kClearance - kEndShift, _StartOf(0), "the first page is up against its button");
                Assert.AreEqual(kClearance - kEndShift + kShownLength + 8, _StartOf(1));
                Assert.IsFalse(m_stack.Children[2].GetMapped(), "two away can't be seen");
                m_stack.SelectedIndex = 1;
            });
            this.WaitForPage(1);
            GtkTestThread.WaitUntil(() => _StartOf(1) == kClearance, "a page in the middle leaves room for both peeks");

            float _StartOf (int index)
            {
                m_stack.Children[index].ComputeBounds(m_stack, out Graphene.Rect bounds);
                Assert.AreEqual(kShownLength, bounds.GetWidth());
                return isRightToLeft ? kLength - bounds.GetX() - bounds.GetWidth() : bounds.GetX();
            }
        }

        [TestMethod]
        public void PageCount_FollowsThePageAndTheFormat ()
        {
            this.Show(3, stack => stack.ShowPageCount = true);
            GtkTestThread.WaitUntil(() => m_stack.PageCount.GetMapped() && (m_stack.PageCount.GetWidth() > 0), "the page count shows");
            GtkTestThread.Run(() =>
            {
                Assert.IsNull(GtkAccessibleNative.CheckName(m_stack.PageCount, "1 of 3"));
                m_stack.SelectedIndex = 2;
                m_stack.PageCountFormat = "Page {0} / {1}";
                Assert.IsNull(GtkAccessibleNative.CheckName(m_stack.PageCount, "Page 3 / 3"));
                m_stack.Children.RemoveAt(0);
                m_stack.Children.RemoveAt(0);
            });
            GtkTestThread.WaitUntil(() => !m_stack.PageCount.GetMapped(), "one page is nothing to count");
        }

        [TestMethod]
        public void ProgressionButtonColorKeys_FollowTheTheme ()
        {
            const string kKey = "AJut_BumpStack_ButtonBackground";
            this.Show(3, stack => stack.ProgressionButtonBackgroundColorKey = kKey);
            GtkTestThread.Run(() =>
            {
                ThemedColors.LoadTheme();
                Assert.AreEqual(ThemedColors.Get(kKey), m_stack.BackButton.NormalBackground);
                m_stack.ProgressionButtonBackgroundColorKey = null;
                Assert.IsNull(m_stack.BackButton.NormalBackground, "it is left to the button's own look again");
            });
        }

        [TestMethod]
        public void PageStack_PagedThenTakenOutMidTransition_IsLetGo ()
        {
            CollectionCheck.IsLetGo(() => this.MakeStack(5), stack =>
            {
                GtkTestThread.Run(() =>
                {
                    stack.ShowDots = true;
                    stack.ShowPageCount = true;
                });
                HiddenPointer.Click(stack.ForwardButton);
                GtkTestThread.WaitUntil(() => stack.SelectedIndex == 1, "it was paged");
                HiddenKeyboard.Focus(stack.Children[1]);
                GtkTestThread.Run(() =>
                {
                    stack.TransitionDuration = TimeSpan.FromSeconds(30);
                    stack.SelectedIndex = 2;
                });
            });
        }

        // ===========[ Helper Methods ]===================================
        private static bool IsKeyboardIn (Gtk.Widget widget)
        {
            Gtk.Widget focused = widget.GetRoot().GetFocus();
            return (focused == widget) || (focused?.IsAncestor(widget) == true);
        }

        private Gtk.Widget MakePage (int index)
        {
            List<string> events = m_events;
            AJutButton page = AJutButton.New();
            page.Clicked += (sender, e) => events.Add($"clicked {index}");
            page.SetSizeRequest(kPageWidth, kPageHeight);
            return page;
        }

        private PageStack MakeStack (int pageCount)
        {
            PageStack stack = PageStack.New();
            stack.TransitionDuration = TimeSpan.FromMilliseconds(60);
            for (int index = 0; index < pageCount; ++index)
            {
                stack.Children.Add(this.MakePage(index));
            }

            return stack;
        }

        private void Show (int pageCount, Action<PageStack> style = null, bool isThemed = false)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                m_stack = this.MakeStack(pageCount);
                style?.Invoke(m_stack);
                m_stack.SelectedIndexChanged += (sender, e) => m_events.Add($"to {m_stack.SelectedIndex}");
                m_room = TightRoom.New(m_stack, m_stack.Orientation, kLength);
                m_window = new TestWindow(m_room);
            });
            GtkTestThread.WaitUntil(() => m_stack.ForwardButton.GetMapped() && (m_stack.ForwardButton.GetWidth() > 0), "the stack is showing, with its buttons");
        }

        // Landed, with the page laid out and under the pointer if that is where it is
        private void WaitForPage (int index)
        {
            GtkTestThread.WaitUntil(() => (m_stack.SelectedIndex == index) && (m_stack.Position == index) && m_stack.Children[index].GetMapped(), $"page {index} shows");
        }

        private PageStackDot FindDot (int page)
        {
            GtkTestThread.WaitUntil(() => m_stack.Dots.Any(dot => (dot.PageIndex == page) && dot.GetMapped() && (dot.GetWidth() > 0)), $"page {page} has a dot");
            return GtkTestThread.Run(() => m_stack.Dots.First(dot => dot.PageIndex == page));
        }
    }
}
