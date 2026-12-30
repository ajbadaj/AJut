namespace AJut.UX.Tests
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Going back in a StackNavFlowController while the page on top is still deciding whether to close, or when it is the
    /// only page, and how often a page hears that its drawer opened or closed.
    /// </summary>
    [TestClass]
    public class WpfStackNavFlowTests
    {
        [TestMethod]
        public void WpfStackNavPop_AgainWhileThePageIsClosing_ClosesItOnce ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            flow.GenerateAndPushDisplay<SecondPage>();
            var secondPage = (RecordingPage)flow.StackTopDisplayAdapter.Display;
            var saveBeforeClosing = new TaskCompletionSource<bool>();
            flow.StackTopDisplayAdapter.AsyncClosingHandler = () => saveBeforeClosing.Task;

            Task<bool> firstBack = flow.PopDisplay();
            Task<bool> secondBack = flow.PopDisplay();
            saveBeforeClosing.SetResult(true);

            Assert.IsTrue(firstBack.GetAwaiter().GetResult());
            Assert.IsFalse(secondBack.GetAwaiter().GetResult(), "The page was already on its way out");
            CollectionAssert.AreEqual(new[] { "Closed" }, secondPage.Heard);
            Assert.IsInstanceOfType(flow.StackTopDisplayAdapter.Display, typeof(FirstPage));
        }

        [TestMethod]
        public void WpfStackNavPop_AgainWhileThePageIsClosing_DoesNotSkipThePageUnderIt ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            flow.GenerateAndPushDisplay<SecondPage>();
            flow.GenerateAndPushDisplay<ThirdPage>();
            var saveBeforeClosing = new TaskCompletionSource<bool>();
            flow.StackTopDisplayAdapter.AsyncClosingHandler = () => saveBeforeClosing.Task;

            Task<bool> firstBack = flow.PopDisplay();
            Task<bool> secondBack = flow.PopDisplay();
            saveBeforeClosing.SetResult(true);
            Task.WaitAll(firstBack, secondBack);

            Assert.IsInstanceOfType(flow.StackTopDisplayAdapter.Display, typeof(SecondPage));
            Assert.IsTrue(flow.CanGoBack);
        }

        [TestMethod]
        public void WpfStackNavPop_AfterThePageRefusedToClose_CanBeAskedAgain ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            flow.GenerateAndPushDisplay<SecondPage>();
            bool mayClose = false;
            flow.StackTopDisplayAdapter.AsyncClosingHandler = () => Task.FromResult(mayClose);

            Assert.IsFalse(flow.PopDisplay().GetAwaiter().GetResult());
            mayClose = true;

            Assert.IsTrue(flow.PopDisplay().GetAwaiter().GetResult());
            Assert.IsInstanceOfType(flow.StackTopDisplayAdapter.Display, typeof(FirstPage));
        }

        // Saving before a page closes may put up a page of its own to ask how, which goes back to give its answer
        [TestMethod]
        public void WpfStackNavPop_FromAPageAskingWhetherToClose_GoesBackAndLetsTheCloseFinish ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            flow.GenerateAndPushDisplay<SecondPage>();
            var answer = new TaskCompletionSource<bool>();
            flow.StackTopDisplayAdapter.AsyncClosingHandler = () =>
            {
                flow.GenerateAndPushDisplay<ThirdPage>();
                return answer.Task;
            };

            Task<bool> back = flow.PopDisplay();
            Assert.IsTrue(flow.PopDisplay().GetAwaiter().GetResult(), "The page asking can go back");
            answer.SetResult(true);

            Assert.IsTrue(back.GetAwaiter().GetResult());
            Assert.IsInstanceOfType(flow.StackTopDisplayAdapter.Display, typeof(FirstPage));
        }

        [TestMethod]
        public void WpfStackNavPop_OnTheOnlyPage_FailsAndLeavesItOpen ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            StackNavAdapter onlyPage = flow.StackTopDisplayAdapter;

            Assert.IsFalse(flow.PopDisplay().GetAwaiter().GetResult());

            Assert.AreSame(onlyPage, flow.StackTopDisplayAdapter);
            Assert.AreEqual(0, ((RecordingPage)onlyPage.Display).Heard.Count, "The page still showing was never closed");
        }

        [TestMethod]
        public void WpfStackNavDrawer_OpenedThenClosed_TellsThePageOnceEach ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            var page = (RecordingPage)flow.StackTopDisplayAdapter.Display;

            flow.OpenDrawer();
            flow.CloseDrawer();

            CollectionAssert.AreEqual(new[] { "Drawer opening", "Drawer opened", "Drawer closed" }, page.Heard);
        }

        [TestMethod]
        public void WpfStackNavDrawer_ForcedToStayOpen_IsAlreadyHeldWhenThePageHears ()
        {
            var flow = new StackNavFlowController();
            flow.GenerateAndPushDisplay<FirstPage>();
            var couldCloseWhenOpened = new List<bool>();
            flow.StackTopDisplayAdapter.DrawerOpened += (s, e) => couldCloseWhenOpened.Add(flow.CanCloseDrawer);

            flow.OpenDrawer(forceStayOpen: true);

            CollectionAssert.AreEqual(new[] { false }, couldCloseWhenOpened);
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A page that keeps what its adapter told it, in order</summary>
        public abstract class RecordingPage : IStackNavDisplayControl
        {
            public List<string> Heard { get; } = new List<string>();

            public void Setup (StackNavAdapter adapter)
            {
                adapter.Closed += (s, e) => this.Heard.Add("Closed");
                adapter.DrawerOpening += (s, e) => this.Heard.Add("Drawer opening");
                adapter.DrawerOpened += (s, e) => this.Heard.Add("Drawer opened");
                adapter.DrawerClosed += (s, e) => this.Heard.Add("Drawer closed");
            }
        }

        public sealed class FirstPage : RecordingPage
        {
        }

        public sealed class SecondPage : RecordingPage
        {
        }

        public sealed class ThirdPage : RecordingPage
        {
        }
    }
}
