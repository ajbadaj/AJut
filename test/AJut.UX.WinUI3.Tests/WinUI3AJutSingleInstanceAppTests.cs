namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.UI.Dispatching;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class WinUI3AJutSingleInstanceAppTests
    {
        // AJutSingleInstanceApp is once per process, so this is the only test that can claim with it
        [TestMethod]
        public async Task AJutSingleInstanceApp_ClaimedInMain_LaunchesWaitForTheUIThreadToSubscribe ()
        {
            string key = $"AJut tests {Guid.NewGuid()}";
            AnotherLaunchWithActivationEventArgs launch = null;
            bool wasOnUIThread = false;
            DispatcherQueueController uiThread = DispatcherQueueController.CreateOnDedicatedThread();

            // Main, where there is no UI thread yet
            Assert.IsTrue(AJutSingleInstanceApp.TryClaim(new AJutSingleInstanceAppConfig(key)));
            await Task.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => AJutSingleInstanceApp.AnotherLaunchArrived += OnLaunch));

            using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key) { AnswerTimeout = TimeSpan.FromMinutes(2) });
            Task<bool> secondClaim = Task.Factory.StartNew(second.TryClaim, TaskCreationOptions.LongRunning);

            try
            {
                uiThread.DispatcherQueue.TryEnqueue(() => AJutSingleInstanceApp.AnotherLaunchArrived += OnLaunch);
                Assert.IsFalse(await secondClaim);

                // The handler was under way when the second copy was answered, so what comes after it is queued behind it
                var handlerIsDone = new TaskCompletionSource();
                uiThread.DispatcherQueue.TryEnqueue(handlerIsDone.SetResult);
                await handlerIsDone.Task;

                CollectionAssert.AreEqual(Environment.GetCommandLineArgs().Skip(1).ToArray(), launch.Arguments.ToArray());
                Assert.AreEqual(Environment.CurrentDirectory, launch.WorkingFolder);
                Assert.IsNull(launch.Activation);
                Assert.IsTrue(wasOnUIThread);
            }
            finally
            {
                AJutSingleInstanceApp.AnotherLaunchArrived -= OnLaunch;
                await uiThread.ShutdownQueueAsync();
            }

            void OnLaunch (object sender, AnotherLaunchWithActivationEventArgs e)
            {
                launch = e;
                wasOnUIThread = uiThread.DispatcherQueue.HasThreadAccess;
            }
        }
    }
}
