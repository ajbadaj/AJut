namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Android.App;
    using Android.Content;
    using Android.OS;
    using Android.Util;
    using Android.Views;
    using Android.Views.InputMethods;
    using Android.Widget;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class PageStackTests
    {
        private const int kStackHeightDp = 200;

        // Android saves a view's state under its id, and saves nothing for a view without one
        private const int kStackId = 1001;

        // ===========[ Selection ]=============================================
        [TestMethod]
        public void SelectedIndexPastTheEnd_ShowsTheLastPage_AndKeepsTheIndexGiven ()
        {
            PageStack stack = _Stack(4);
            stack.SelectedIndex = 9;

            Assert.AreEqual(9, stack.SelectedIndex, "Kept as given, so one set before the pages are added still lands");
            Assert.IsTrue(_IsShown(stack.Children[3]));
            Assert.IsFalse(_IsShown(stack.Children[2]));
            Assert.IsFalse(_Button(stack, "Next page").Enabled);
        }

        [TestMethod]
        public void InsertingAndRemovingPages_KeepsTheShownPage ()
        {
            PageStack stack = _Stack(5);
            stack.SelectedIndex = 2;
            View shown = stack.Children[2];

            stack.Children.Insert(0, new View(TestHost.RequiredContext));
            Assert.AreEqual(3, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(shown));

            stack.Children.RemoveAt(1);
            Assert.AreEqual(2, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(shown));
        }

        [TestMethod]
        public void RemovingTheShownPage_ShowsThePageThatTookItsPlace ()
        {
            PageStack stack = _Stack(4);
            stack.SelectedIndex = 1;
            View next = stack.Children[2];
            int changes = 0;
            stack.SelectedIndexChanged += _Count;

            stack.Children.RemoveAt(1);

            Assert.AreEqual(1, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(next));
            Assert.AreEqual(0, changes, "The index stays 1, so nothing changed");
            stack.SelectedIndexChanged -= _Count;

            void _Count (object? sender, EventArgs e) => ++changes;
        }

        [TestMethod]
        public void InflatedPages_BecomeTheChildren_AndTheIndexSetFirstLands ()
        {
            View root = LayoutInflater.From(TestHost.RequiredContext)!.Inflate(Resource.Layout.page_stack_test, null)!;
            var stack = root.FindViewById<PageStack>(Resource.Id.page_stack)!;

            Assert.AreEqual(3, stack.Children.Count);
            Assert.AreSame(root.FindViewById(Resource.Id.page_stack_first), stack.Children[0]);
            Assert.AreEqual(2, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(root.FindViewById(Resource.Id.page_stack_last)!));
            Assert.IsTrue(stack.ShowDots);
            Assert.IsFalse(stack.IsSwipeEnabled);
            Assert.IsFalse(((AJutButton)_Button(stack, "Previous page")).IsGhost, "ajutProgressionButtonIsGhost reaches the button");
        }

        // ===========[ Page buttons and dots ]=================================
        [TestMethod]
        public void PageButtons_EnableOnlyWhereThereIsAPage_AndATapPages ()
        {
            PageStack stack = _Stack(3);
            View back = _Button(stack, "Previous page");
            View forward = _Button(stack, "Next page");
            Assert.IsFalse(back.Enabled);
            Assert.IsTrue(forward.Enabled);

            forward.PerformClick();
            Assert.AreEqual(1, stack.SelectedIndex);
            Assert.IsTrue(back.Enabled);

            forward.PerformClick();
            Assert.AreEqual(2, stack.SelectedIndex);
            Assert.IsFalse(forward.Enabled);

            back.PerformClick();
            Assert.AreEqual(1, stack.SelectedIndex);
        }

        [TestMethod]
        public void ADotTap_GoesToItsPage ()
        {
            PageStack stack = _Stack(7);
            stack.ShowDots = true;

            _Button(stack, "Page 4 of 7").PerformClick();

            Assert.AreEqual(3, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(stack.Children[3]));
        }

        // ===========[ Progression buttons ]===================================
        [TestMethod]
        public void ProgressionButtons_TakeTheRestColors_OnlyWhileTheyAreSet ()
        {
            const uint kHandSetArgb = 0xFF112233;

            PageStack stack = _Stack(3);
            var back = (AJutButton)_Button(stack, "Previous page");
            Assert.IsTrue(back.IsGhost);
            Assert.IsNull(back.NormalBackground, "An untouched stack leaves the slot to the theme and the accent");
            Assert.IsNull(back.NormalForeground);
            Assert.IsNull(back.NormalBorder);

            stack.ProgressionButtonBackground = ThemedColor.FromArgb("PageStackTests_NotAPaletteKey", kHandSetArgb, kHandSetArgb);
            Assert.AreEqual(unchecked((int)kHandSetArgb), back.NormalBackground!.Value.ToArgb());

            stack.ProgressionButtonBackground = null;
            Assert.IsNull(back.NormalBackground, "Unset again, the slot is cleared rather than left at the last color");
        }

        // ===========[ Swiping ]===============================================
        [TestMethod]
        public async Task AQuickFlick_PagesForward ()
        {
            PageStack stack = _Stack(5);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);

            _Swipe(stack, alongDistances: new[] { -40f, -120f, -200f, -240f }, stepMilliseconds: 10);

            Assert.AreEqual(1, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(stack.Children[1]));
        }

        [TestMethod]
        public async Task AShortSlowSwipe_SpringsBack ()
        {
            PageStack stack = _Stack(5);
            stack.SelectedIndex = 2;
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);

            _Swipe(stack, alongDistances: new float[] { -TestViews.ToPixels(12), -TestViews.ToPixels(16), -TestViews.ToPixels(18), -TestViews.ToPixels(18) }, stepMilliseconds: 200);

            Assert.AreEqual(2, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(stack.Children[2]));
            Assert.AreEqual(0f, ((View)stack.Children[2].Parent!).TranslationX, 0.5f, "Back where it was");
        }

        [TestMethod]
        public async Task SwipeDisabled_IgnoresAFlick ()
        {
            PageStack stack = _Stack(5);
            stack.IsSwipeEnabled = false;
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);

            var offsets = new List<float>();
            _Swipe(stack, alongDistances: new[] { -40f, -120f, -200f, -240f }, stepMilliseconds: 10, afterEachEvent: () => offsets.Add(_FirstPageOffset(stack)));

            Assert.AreEqual(0, stack.SelectedIndex);
            _AssertNeverLeftTheFirstPage(stack, offsets);
        }

        [TestMethod]
        public async Task ADragAcrossTheStack_IsNotTaken ()
        {
            PageStack stack = _Stack(5);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);

            // Down the stack, drifting a little along it: still mostly across
            var offsets = new List<float>();
            _Swipe(
                stack,
                alongDistances: new[] { -10f, -20f, -30f, -30f },
                stepMilliseconds: 10,
                acrossDistances: new[] { 40f, 120f, 200f, 240f },
                afterEachEvent: () => offsets.Add(_FirstPageOffset(stack))
            );

            Assert.AreEqual(0, stack.SelectedIndex);
            _AssertNeverLeftTheFirstPage(stack, offsets);
        }

        // ===========[ Leaving a page ]========================================
        [TestMethod]
        public async Task LeavingAPage_TakesTheKeyboardOffItsField ()
        {
            PageStack stack = _StackOfFields(out EditText left, out EditText shown);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);
            Assert.IsTrue(left.RequestFocus());

            stack.SelectedIndex = 1;

            Assert.IsFalse(left.HasFocus, "What is typed next would go into a page nobody can see");
            Assert.IsFalse(shown.HasFocus, "and the page it went to was not asked for a field either");
        }

        [TestMethod]
        public async Task LeavingAPage_WithKeysInUse_GivesTheStackTheKeyboard ()
        {
            // Older Android does not tell a window that code took it out of touch mode
            if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                return;
            }

            PageStack stack = _StackOfFields(out EditText left, out EditText shown);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);
            using var device = new Instrumentation();
            try
            {
                // Out of touch mode, as after a key from a hardware keyboard or a remote
                device.SetInTouchMode(false);
                Assert.IsTrue(await _WaitFor(() => !stack.IsInTouchMode), "The window left touch mode, or this would only be the touch case again");
                Assert.IsTrue(left.RequestFocus());

                stack.SelectedIndex = 1;

                Assert.IsFalse(stack.IsInTouchMode, "Still out of touch mode");
                Assert.IsTrue(stack.IsFocused, "The stack itself has the keyboard, so the keys go on paging");
                Assert.IsFalse(left.HasFocus);
                Assert.IsFalse(shown.HasFocus);
            }
            finally
            {
                device.SetInTouchMode(true);
                await _WaitFor(() => stack.IsInTouchMode);
            }
        }

        [TestMethod]
        public Task LeavingAPage_ClosesTheSoftKeyboardItsFieldHadOpen () => _AssertSoftKeyboardClosesOnGoingTo(1);

        // A page further off than a neighbor can't be seen at all, so the page left is hidden outright
        [TestMethod]
        public Task LeavingAPage_ForOneFurtherOn_ClosesTheSoftKeyboardItsFieldHadOpen () => _AssertSoftKeyboardClosesOnGoingTo(2);

        private static async Task _AssertSoftKeyboardClosesOnGoingTo (int pageIndex)
        {
            // Older Android cannot say whether the soft keyboard shows
            if (!OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                return;
            }

            PageStack stack = _StackOfFields(out EditText left, out _);
            _AddPages(stack, 1);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);
            var keyboard = (InputMethodManager)TestHost.RequiredContext.GetSystemService(Context.InputMethodService)!;
            try
            {
                // Asked for until it comes, since Android turns down a request made before the field is the one it serves
                left.RequestFocus();
                Assert.IsTrue(await _WaitFor(() => _IsKeyboardShown() || (keyboard.ShowSoftInput(left, ShowFlags.Implicit) && _IsKeyboardShown())), "The soft keyboard opened for the field");

                stack.SelectedIndex = pageIndex;

                Assert.IsTrue(await _WaitFor(() => !_IsKeyboardShown()), "The soft keyboard types into the field it opened for, focused or not, so it has to close");
            }
            finally
            {
                keyboard.HideSoftInputFromWindow(stack.WindowToken, HideSoftInputFlags.None);
            }

            bool _IsKeyboardShown () => OperatingSystem.IsAndroidVersionAtLeast(30) && (stack.RootWindowInsets?.IsVisible(WindowInsets.Type.Ime()) ?? false);
        }

        [TestMethod]
        public async Task Paging_LeavesTheKeyboardAloneOutsideThePages ()
        {
            var outside = new EditText(TestHost.RequiredContext);
            PageStack stack = _StackOfFields(out _, out _);
            var layout = new LinearLayout(TestHost.RequiredContext) { Orientation = Orientation.Vertical };
            layout.AddView(outside);
            layout.AddView(stack, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, TestViews.ToPixels(kStackHeightDp)));
            using IDisposable attached = TestHost.Attach(layout);
            await TestViews.LayOutAsync(stack);
            Assert.IsTrue(outside.RequestFocus());

            stack.SelectedIndex = 1;

            Assert.IsTrue(outside.HasFocus);
        }

        [TestMethod]
        public async Task LeavingAPage_WhoseFieldPicksAnotherPageAsItLosesTheKeyboard_ShowsThatPage ()
        {
            var heard = new List<MotionEventActions>();
            PageStack stack = _StackOfFields(out EditText left, out _);
            _AddPages(stack, 1);
            View picked = stack.Children[2];
            picked.Touch += _OnTouch;
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);
            left.RequestFocus();
            left.FocusChange += _OnFocusChange;

            stack.SelectedIndex = 1;
            left.FocusChange -= _OnFocusChange;

            Assert.AreEqual(2, stack.SelectedIndex);
            Assert.IsTrue(_IsShown(picked));
            Assert.IsFalse(_IsShown(stack.Children[1]));
            Assert.IsFalse(_Button(stack, "Next page").Enabled);
            _SendToCenter(stack, MotionEventActions.Down);
            _SendToCenter(stack, MotionEventActions.Up);
            CollectionAssert.AreEqual(new[] { MotionEventActions.Down, MotionEventActions.Up }, heard, "The page picked is the one that takes touches");
            picked.Touch -= _OnTouch;

            void _OnFocusChange (object? sender, View.FocusChangeEventArgs e) => stack.SelectedIndex = 2;

            void _OnTouch (object? sender, View.TouchEventArgs e)
            {
                heard.Add(e.Event!.ActionMasked);
                e.Handled = true;
            }
        }

        [TestMethod]
        public async Task LeavingAPage_WhoseFieldTurnsDownAPageFurtherOn_LeavesThePageButtonsAndPagesRight ()
        {
            PageStack stack = _StackOfFields(out EditText left, out _);
            _AddPages(stack, 1);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);
            left.RequestFocus();
            left.FocusChange += _OnFocusChange;

            stack.SelectedIndex = 2;
            left.FocusChange -= _OnFocusChange;

            Assert.AreEqual(1, stack.SelectedIndex);
            Assert.IsTrue(_Button(stack, "Previous page").Enabled);
            Assert.IsTrue(_Button(stack, "Next page").Enabled, "There is a page after the one shown");
            Assert.AreEqual(0f, ((View)stack.Children[1].Parent!).TranslationX, 0.5f, "The page shown sits in the middle");

            void _OnFocusChange (object? sender, View.FocusChangeEventArgs e) => stack.SelectedIndex = 1;
        }

        [TestMethod]
        public async Task LeavingAPage_EndsATouchUnderWayOnIt ()
        {
            var heard = new List<MotionEventActions>();
            PageStack stack = _Stack(3);
            stack.Children[0].Touch += _OnTouch;
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);

            _SendToCenter(stack, MotionEventActions.Down);
            stack.SelectedIndex = 1;
            CollectionAssert.AreEqual(new[] { MotionEventActions.Down, MotionEventActions.Cancel }, heard, "The page left is told its touch is over");

            _SendToCenter(stack, MotionEventActions.Up);
            Assert.AreEqual(2, heard.Count, "and hears nothing more of it");
            stack.Children[0].Touch -= _OnTouch;

            void _OnTouch (object? sender, View.TouchEventArgs e)
            {
                heard.Add(e.Event!.ActionMasked);
                e.Handled = true;
            }
        }

        [TestMethod]
        public async Task APageThatPagesOnThePress_IsToldItsTouchIsOver ()
        {
            var heard = new List<MotionEventActions>();
            PageStack stack = _Stack(3);
            stack.Children[0].Touch += _OnTouch;
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);

            _SendToCenter(stack, MotionEventActions.Down);
            _SendToCenter(stack, MotionEventActions.Up);
            stack.Children[0].Touch -= _OnTouch;

            CollectionAssert.AreEqual(new[] { MotionEventActions.Down, MotionEventActions.Cancel }, heard);

            void _OnTouch (object? sender, View.TouchEventArgs e)
            {
                heard.Add(e.Event!.ActionMasked);
                e.Handled = true;
                stack.SelectedIndex = 1;
            }
        }

        [TestMethod]
        public async Task LeavingAPage_StopsARepeatButtonHeldOnIt ()
        {
            const int kIntervalMilliseconds = 20;

            int clicks = 0;
            var held = new AJutRepeatButton(TestHost.RequiredContext)
            {
                Delay = TimeSpan.Zero,
                Interval = TimeSpan.FromMilliseconds(kIntervalMilliseconds),
            };
            held.Click += _OnClick;
            var stack = new PageStack(TestHost.RequiredContext) { TransitionDuration = TimeSpan.Zero };
            stack.Children.Add(held);
            _AddPages(stack, 2);
            using IDisposable attached = TestViews.AttachSized(stack, kStackHeightDp);
            await TestViews.LayOutAsync(stack);
            try
            {
                _SendToCenter(stack, MotionEventActions.Down);
                Assert.IsTrue(await _WaitFor(() => clicks > 1), "The button is repeating");

                stack.SelectedIndex = 1;
                int clicksWhenLeft = clicks;
                await Task.Delay(10 * kIntervalMilliseconds);

                Assert.AreEqual(clicksWhenLeft, clicks, "It went on clicking on a page nobody can see");
                Assert.IsFalse(held.Pressed);
            }
            finally
            {
                held.Click -= _OnClick;
            }

            void _OnClick (object? sender, EventArgs e) => ++clicks;
        }

        // ===========[ Saved state ]===========================================
        // Android tears an activity down and makes it again on a rotation, a dark mode switch, or a return after its process
        //  was killed. It saves the view tree by id, makes the views anew, and hands each its state back after OnCreate.
        [TestMethod]
        public void ARestoredStack_ShowsThePageItWasOn_WithNoTransition ()
        {
            PageStack before = _Stack(4, kStackId);
            before.SelectedIndex = 2;

            // In a window with a transition time, so a page picked here would still be on its way when this looks
            PageStack after = _Stack(4, kStackId);
            after.TransitionDuration = TimeSpan.FromSeconds(30);
            using IDisposable attached = TestHost.Attach(after);
            _RestoreFrom(before, after);

            Assert.AreEqual(2, after.SelectedIndex);
            Assert.IsTrue(_IsShown(after.Children[2]));
            Assert.IsFalse(_IsShown(after.Children[0]));
        }

        [TestMethod]
        public void PagesAddedAfterARestore_LandOnTheRestoredPage ()
        {
            PageStack before = _Stack(4, kStackId);
            before.SelectedIndex = 2;

            PageStack after = _Stack(0, kStackId);
            _RestoreFrom(before, after);
            _AddPages(after, 4);

            Assert.AreEqual(2, after.SelectedIndex);
            Assert.IsTrue(_IsShown(after.Children[2]));
        }

        [TestMethod]
        public void ARestoreWithFewerPages_ShowsTheLastPage_AndKeepsTheIndexSaved ()
        {
            PageStack before = _Stack(6, kStackId);
            before.SelectedIndex = 5;

            PageStack after = _Stack(3, kStackId);
            _RestoreFrom(before, after);

            Assert.AreEqual(5, after.SelectedIndex, "Kept as given, so it still lands if the rest of the pages are added");
            Assert.IsTrue(_IsShown(after.Children[2]));
        }

        [TestMethod]
        public void TwoStacksInOneLayout_EachRestoreTheirOwnPage ()
        {
            const int kSecondStackId = 1002;
            PageStack firstBefore = _Stack(4, kStackId);
            PageStack secondBefore = _Stack(4, kSecondStackId);
            firstBefore.SelectedIndex = 3;
            secondBefore.SelectedIndex = 1;

            PageStack firstAfter = _Stack(4, kStackId);
            PageStack secondAfter = _Stack(4, kSecondStackId);
            _RestoreFrom(_Layout(firstBefore, secondBefore), _Layout(firstAfter, secondAfter));

            Assert.AreEqual(3, firstAfter.SelectedIndex);
            Assert.AreEqual(1, secondAfter.SelectedIndex);

            static FrameLayout _Layout (PageStack first, PageStack second)
            {
                var layout = new FrameLayout(TestHost.RequiredContext);
                layout.AddView(first);
                layout.AddView(second);
                return layout;
            }
        }

        [TestMethod]
        public void ARestore_TakesOverThePageSetBeforeIt_AndRaisesTheChangeOnce ()
        {
            PageStack before = _Stack(4, kStackId);
            before.SelectedIndex = 2;

            // The page an app opens on in OnCreate, which runs before Android restores the views
            PageStack after = _Stack(4, kStackId);
            after.SelectedIndex = 1;
            int changes = 0;
            after.SelectedIndexChanged += _Count;

            _RestoreFrom(before, after);
            Assert.AreEqual(2, after.SelectedIndex);
            Assert.AreEqual(1, changes, "Whatever follows the stack's page hears where the restore put it");

            _RestoreFrom(before, after);
            Assert.AreEqual(1, changes, "Already on that page, so nothing changed");
            after.SelectedIndexChanged -= _Count;

            void _Count (object? sender, EventArgs e) => ++changes;
        }

        // Saves one view tree and restores the other from it, by way of a parcel as after the process was killed, so the
        //  state has to survive being written out as well as being handed over
        private static void _RestoreFrom (View before, View after)
        {
            const string kViews = "views";
            var views = new SparseArray();
            before.SaveHierarchyState(views);
            using var saved = new Bundle();
            saved.PutSparseParcelableArray(kViews, views);

            Parcel parcel = Parcel.Obtain();
            try
            {
                parcel.WriteBundle(saved);
                parcel.SetDataPosition(0);
                using Bundle restored = parcel.ReadBundle(TestHost.RequiredContext.ClassLoader)!;
#pragma warning disable CA1422 // The replacement needs Android 13, and these tests run from Android 8 on
                after.RestoreHierarchyState(restored.GetSparseParcelableArray(kViews));
#pragma warning restore CA1422
            }
            finally
            {
                parcel.Recycle();
            }
        }

        // A stack of plain pages that jumps straight to a page, so a test sees where it lands without waiting on a transition
        private static PageStack _Stack (int pageCount, int id = View.NoId)
        {
            var stack = new PageStack(TestHost.RequiredContext) { Id = id, TransitionDuration = TimeSpan.Zero };
            _AddPages(stack, pageCount);
            return stack;
        }

        private static void _AddPages (PageStack stack, int pageCount)
        {
            for (int index = 0; index < pageCount; ++index)
            {
                stack.Children.Add(new View(TestHost.RequiredContext));
            }
        }

        // Two pages, each a text field, on the first
        private static PageStack _StackOfFields (out EditText first, out EditText second)
        {
            first = new EditText(TestHost.RequiredContext);
            second = new EditText(TestHost.RequiredContext);
            PageStack stack = _Stack(0);
            stack.Children.Add(first);
            stack.Children.Add(second);
            return stack;
        }

        // Polls on the main looper until the condition holds: false when it never did
        private static async Task<bool> _WaitFor (Func<bool> condition)
        {
            const int kPollMilliseconds = 50;
            const int kWaitSeconds = 20;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(kWaitSeconds);
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline)
                {
                    return false;
                }

                await Task.Delay(kPollMilliseconds);
            }

            return true;
        }

        // The page shown draws fully opaque; every other page fades
        private static bool _IsShown (View page) => ((View)page.Parent!).Alpha >= 0.999f;

        // A page button or dot, by what it reads out as
        private static View _Button (PageStack stack, string description)
        {
            return TestViews.Descendants<View>(stack).First(view => view.ContentDescription == description);
        }

        private static float _FirstPageOffset (PageStack stack) => ((View)stack.Children[0].Parent!).TranslationX;

        // The first page does not rest at zero: with no neighbor before it, it slides over to sit just past its page button
        private static void _AssertNeverLeftTheFirstPage (PageStack stack, List<float> offsets)
        {
            float rest = (float)PageStackRules.EndPageShift(
                position: 0.0,
                stack.Children.Count,
                stack.PagePeek,
                stack.PageSpacing,
                stack.ProgressionButtonContentMargin
            );
            foreach (float offset in offsets)
            {
                Assert.AreEqual(rest, offset, 0.5f, "The pages never moved, during the drag or after it");
            }
        }

        // A finger down in the middle of the stack, moved by each distance in turn (along the stack, and across it when
        //  given) a step apart, and lifted at the last
        private static void _Swipe (PageStack stack, float[] alongDistances, int stepMilliseconds, float[]? acrossDistances = null, Action? afterEachEvent = null)
        {
            float startX = stack.Width / 2f;
            float startY = stack.Height / 2f;
            long downTime = SystemClock.UptimeMillis();
            _Send(stack, downTime, downTime, MotionEventActions.Down, startX, startY);
            for (int step = 0; step < alongDistances.Length; ++step)
            {
                long eventTime = downTime + ((step + 1) * stepMilliseconds);
                float across = acrossDistances?[step] ?? 0f;
                MotionEventActions action = step == alongDistances.Length - 1 ? MotionEventActions.Up : MotionEventActions.Move;
                _Send(stack, downTime, eventTime, action, startX + alongDistances[step], startY + across);
                afterEachEvent?.Invoke();
            }
        }

        private static void _SendToCenter (PageStack stack, MotionEventActions action)
        {
            long now = SystemClock.UptimeMillis();
            _Send(stack, now, now, action, stack.Width / 2f, stack.Height / 2f);
        }

        private static void _Send (PageStack stack, long downTime, long eventTime, MotionEventActions action, float x, float y)
        {
            using MotionEvent motion = MotionEvent.Obtain(downTime, eventTime, action, x, y, 0)!;
            stack.DispatchTouchEvent(motion);
        }
    }
}
