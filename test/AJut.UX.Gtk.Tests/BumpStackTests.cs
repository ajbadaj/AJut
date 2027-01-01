namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>BumpStack on GTK, bumped, turned with the wheel and tabbed through with a real mouse and keyboard</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class BumpStackTests
    {
        private const int kChildLength = 80;
        private const int kChildThickness = 30;
        private const int kChildCount = 10;
        private const int kLength = 300;

        // A 12 pixel chevron, 4 on either side of it along a horizontal stack, and its outline
        private const int kButtonLength = 22;

        private readonly List<string> m_events = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private BumpStack m_stack;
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

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Buttons_BumpTheContent_AndEachStopsAtItsEnd (bool isThemed)
        {
            this.Show(Gtk.Orientation.Horizontal, stack => stack.BumpAmount = 400, isThemed);
            GtkTestThread.Run(() =>
            {
                Assert.IsFalse(m_stack.BackButton.IsSensitive(), "It is at its start");
                Assert.IsTrue(m_stack.ForwardButton.IsSensitive());
                Assert.AreEqual(kButtonLength, StartOf(0), "The first child is clear of the button at the start");
            });

            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForOffset(400);
            Assert.IsTrue(GtkTestThread.Run(() => m_stack.BackButton.IsSensitive()));
            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForOffset((kChildCount * kChildLength) + (2 * kButtonLength) - kLength);
            GtkTestThread.Run(() =>
            {
                Assert.IsFalse(m_stack.ForwardButton.IsSensitive(), "It is at its end");
                Assert.AreEqual(kLength - kButtonLength - kChildLength, StartOf(kChildCount - 1), "The last child is clear of the button at the end");
            });

            HiddenPointer.Click(m_stack.BackButton);
            HiddenPointer.Click(m_stack.BackButton);
            this.WaitForOffset(0);
        }

        [TestMethod]
        public void Button_Held_KeepsBumping_UntilTheEnd ()
        {
            this.Show(Gtk.Orientation.Horizontal, stack =>
            {
                stack.BumpDelay = 20;
                stack.BumpInterval = 5;
            });
            HiddenPointer.MoveTo(m_stack.ForwardButton);
            HiddenPointer.Press();
            GtkTestThread.WaitUntil(() => !m_stack.ForwardButton.IsSensitive(), "one press took it to its end");
            HiddenPointer.Release();
        }

        [TestMethod]
        public void Room_ForEverything_ShowsNoButtonsAndNoClearance ()
        {
            this.Show(Gtk.Orientation.Horizontal);
            Assert.IsTrue(GtkTestThread.Run(() => m_stack.ForwardButton.GetMapped()));
            HiddenPointer.Click(m_stack.ForwardButton);
            this.WaitForOffset(60);

            GtkTestThread.Run(() => m_room.SetLength(kChildCount * kChildLength));
            GtkTestThread.WaitUntil(() => !m_stack.ForwardButton.GetMapped() && (StartOf(0) == 0), "everything shows from the start");
            Assert.AreEqual(0.0, GtkTestThread.Run(() => m_stack.Offset));

            GtkTestThread.Run(() => m_room.SetLength((kChildCount * kChildLength) - 1));
            GtkTestThread.WaitUntil(() => m_stack.ForwardButton.GetMapped() && (StartOf(0) == kButtonLength), "one pixel short, the buttons are back");
            GtkTestThread.Run(() => m_stack.Children[1].SetVisible(false));
            GtkTestThread.WaitUntil(() => !m_stack.ForwardButton.GetMapped(), "with one hidden the rest fit");
            GtkTestThread.Run(() => m_stack.Children[0].SetSizeRequest(3 * kChildLength, kChildThickness));
            GtkTestThread.WaitUntil(() => m_stack.ForwardButton.GetMapped(), "one of them grew, and they don't");
            GtkTestThread.Run(() => m_stack.Children.RemoveAt(0));
            GtkTestThread.WaitUntil(() => !m_stack.ForwardButton.GetMapped(), "with it gone the rest fit");
        }

        [TestMethod]
        public void ScrollingOff_GoesBackToTheStart_AndOnlyClips ()
        {
            this.Show(Gtk.Orientation.Horizontal);
            GtkTestThread.Run(() => m_stack.ScrollBy(100));
            this.WaitForOffset(100);
            GtkTestThread.Run(() => m_stack.ScrollingEnabled = false);
            GtkTestThread.WaitUntil(() => (m_stack.Offset == 0.0) && (StartOf(0) == 0) && !m_stack.BackButton.GetMapped(), "it is at its start with no buttons");
            GtkTestThread.Run(() => m_stack.ScrollBy(100));
            HiddenPointer.MoveTo(m_stack);
            HiddenDisplay.RunXDoTool("click", "5");
            HiddenPointer.Click(m_stack.Children[1]);
            GtkTestThread.WaitUntil(() => m_events.Contains("1"), "a child took its click");
            Assert.AreEqual(0.0, GtkTestThread.Run(() => m_stack.Offset));
        }

        [TestMethod]
        [DataRow(Gtk.Orientation.Horizontal, false, DisplayName = "Horizontal")]
        [DataRow(Gtk.Orientation.Horizontal, true, DisplayName = "Horizontal, over a button")]
        [DataRow(Gtk.Orientation.Vertical, false, DisplayName = "Vertical")]
        public void Wheel_ScrollsAlongTheStack_AndAtAnEndGoesToWhatItIsIn (Gtk.Orientation orientation, bool isOverButton)
        {
            int outside = 0;
            this.Show(orientation);
            GtkTestThread.Run(() =>
            {
                Gtk.EventControllerScroll wheel = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.BothAxes);
                wheel.OnScroll += (sender, e) =>
                {
                    ++outside;
                    return true;
                };
                m_room.AddController(wheel);
            });

            HiddenPointer.MoveTo(isOverButton ? m_stack.ForwardButton : m_stack);
            HiddenDisplay.RunXDoTool("click", "5");
            this.WaitForOffset(60);
            HiddenDisplay.RunXDoTool("click", "4");
            this.WaitForOffset(0);
            Assert.AreEqual(0, outside);
            HiddenDisplay.RunXDoTool("click", "4");
            GtkTestThread.WaitUntil(() => outside == 1, "at its start, the turn went on");
        }

        [TestMethod]
        public void ScrollFirstElementIntoView_ShowsItClearOfTheButtons ()
        {
            this.Show(Gtk.Orientation.Horizontal);
            GtkTestThread.Run(() =>
            {
                Gtk.Widget eighth = m_stack.Children[7];
                Assert.IsTrue(m_stack.ScrollFirstElementIntoView(child => child == eighth));
                Assert.IsFalse(m_stack.ScrollFirstElementIntoView(child => false));
            });
            GtkTestThread.WaitUntil(() => StartOf(7) == kLength - kButtonLength - kChildLength, "it is up against the button at the end");
            GtkTestThread.Run(() => m_stack.ScrollFirstElementIntoView(child => child == m_stack.Children[2]));
            GtkTestThread.WaitUntil(() => StartOf(2) == kButtonLength, "it is up against the button at the start");
        }

        [TestMethod]
        public void Tab_ToAChildOutOfSight_ScrollsToIt ()
        {
            this.Show(Gtk.Orientation.Horizontal);
            HiddenKeyboard.Focus(m_stack.Children[0]);
            for (int index = 1; index < 5; ++index)
            {
                int next = index;
                HiddenKeyboard.Tap("Tab");
                GtkTestThread.WaitUntil(() => ((AJutButton)m_stack.Children[next]).HasFocus, $"child {next} has the keyboard");
            }

            GtkTestThread.WaitUntil(() => StartOf(4) == kLength - kButtonLength - kChildLength, "it is in view, clear of the button");
        }

        [TestMethod]
        public void Bumped_UnderAStillPointer_TheNextClickIsTheOneThatIsThereNow ()
        {
            this.Show(Gtk.Orientation.Horizontal);
            HiddenPointer.Click(m_stack.Children[1]);
            GtkTestThread.WaitUntil(() => m_events.Contains("1"), "the child under the pointer took its click");
            GtkTestThread.Run(() => m_stack.ScrollBy(kChildLength));
            var under = (AJutButton)m_stack.Children[2];
            GtkTestThread.WaitUntil(() => under.CurrentState == eManagedButtonState.PointerOver, "the next one is under the pointer");
            HiddenPointer.Press();
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => m_events.Contains("2"), "it took the click");
        }

        [TestMethod]
        public void RightToLeft_StartsAtTheRight ()
        {
            this.Show(Gtk.Orientation.Horizontal, stack => stack.SetDirection(Gtk.TextDirection.Rtl));
            GtkTestThread.WaitUntil(() => StartOf(0) == kLength - kButtonLength - kChildLength, "the first child is at the right");
            HiddenPointer.Click(m_stack, 0.02, 0.5);
            this.WaitForOffset(60);
            Assert.AreEqual(kLength - kButtonLength - kChildLength + 60, GtkTestThread.Run(() => StartOf(0)));
            Assert.IsNull(GtkTestThread.Run(() => GtkAccessibleNative.CheckName(m_stack.ForwardButton, "Scroll left")));
        }

        [TestMethod]
        public void Size_IsItsContent_AndNoLessThanItsButtons () => GtkTestThread.Run(() =>
        {
            BumpStack stack = this.MakeStack(Gtk.Orientation.Horizontal);
            stack.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out int natural, out _, out _);
            Assert.AreEqual(2 * kButtonLength, minimum);
            Assert.AreEqual(kChildCount * kChildLength, natural);
            stack.Measure(Gtk.Orientation.Vertical, -1, out _, out int thickness, out _, out _);
            Assert.AreEqual(kChildThickness, thickness);
            stack.Children[0].SetVisible(false);
            stack.Measure(Gtk.Orientation.Horizontal, -1, out _, out natural, out _, out _);
            Assert.AreEqual((kChildCount - 1) * kChildLength, natural);
        });

        [TestMethod]
        public void Children_InsertedMovedAndCleared_AreInOrder ()
        {
            this.Show(Gtk.Orientation.Horizontal);
            Gtk.Widget first = GtkTestThread.Run(() => m_stack.Children[0]);
            GtkTestThread.Run(() => m_stack.Children.Move(0, 1));
            GtkTestThread.WaitUntil(() => (StartOf(0) == kButtonLength) && (StartOf(1) == kButtonLength + kChildLength), "the two changed places");
            GtkTestThread.Run(() =>
            {
                Assert.AreSame(first, m_stack.Children[1]);
                Assert.AreSame(first, m_stack.Children[0].GetNextSibling(), "Tab goes in the same order");
                m_stack.Children.Clear();
                Assert.IsNull(first.GetParent());
            });
        }

        [TestMethod]
        public void BumpStack_BumpedThenTakenOutWithTheKeyboardInIt_IsLetGo ()
        {
            // Longer than the display is wide, so no window has room for it all
            CollectionCheck.IsLetGo(() => this.MakeStack(Gtk.Orientation.Horizontal, 100), stack =>
            {
                HiddenPointer.Click(stack.ForwardButton);
                GtkTestThread.WaitUntil(() => stack.Offset > 0.0, "it was bumped");
                HiddenKeyboard.Focus(stack.Children[2]);
            });
        }

        // ===========[ Helper Methods ]===================================
        private BumpStack MakeStack (Gtk.Orientation orientation, int childCount = kChildCount)
        {
            BumpStack stack = BumpStack.New();
            stack.Orientation = orientation;
            List<string> events = m_events;
            for (int index = 0; index < childCount; ++index)
            {
                string name = index.ToString();
                AJutButton child = AJutButton.New();
                child.Clicked += (sender, e) => events.Add(name);
                bool isHorizontal = orientation == Gtk.Orientation.Horizontal;
                child.SetSizeRequest(isHorizontal ? kChildLength : kChildThickness, isHorizontal ? kChildThickness : kChildLength);
                stack.Children.Add(child);
            }

            return stack;
        }

        private void Show (Gtk.Orientation orientation, Action<BumpStack> style = null, bool isThemed = false)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                m_stack = this.MakeStack(orientation);
                style?.Invoke(m_stack);
                m_room = TightRoom.New(m_stack, orientation, kLength);
                m_window = new TestWindow(m_room);
            });
            GtkTestThread.WaitUntil(() => m_stack.ForwardButton.GetMapped() && (m_stack.ForwardButton.GetWidth() > 0), "the stack is showing, with its buttons");
        }

        private void WaitForOffset (double offset) => GtkTestThread.WaitUntil(() => m_stack.Offset == offset, $"it is scrolled to {offset}");

        private float StartOf (int index)
        {
            m_stack.Children[index].ComputeBounds(m_stack, out Graphene.Rect bounds);
            return (m_stack.Orientation == Gtk.Orientation.Horizontal) ? bounds.GetX() : bounds.GetY();
        }
    }
}
