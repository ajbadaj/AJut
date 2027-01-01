namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class WpfAJutSingleInstanceAppTests
    {
        // AJutSingleInstanceApp is once per process, so this is the only test that can claim with it
        [TestMethod]
        public void AJutSingleInstanceApp_SubscribedBeforeClaiming_LaunchArrivesOnTheUIThread ()
        {
            StaTestThread.Run(() =>
            {
                string key = $"AJut tests {Guid.NewGuid()}";
                int uiThreadId = Environment.CurrentManagedThreadId;
                int raisedOnThreadId = 0;
                AnotherLaunchEventArgs launch = null;
                EventHandler<AnotherLaunchEventArgs> onLaunch = (sender, e) =>
                {
                    launch = e;
                    raisedOnThreadId = Environment.CurrentManagedThreadId;
                };

                AJutSingleInstanceApp.AnotherLaunchArrived += onLaunch;
                try
                {
                    Assert.IsTrue(AJutSingleInstanceApp.TryClaim(new AJutSingleInstanceAppConfig(key)));

                    using var second = new AJutSingleInstanceAppCore(
                        new AJutSingleInstanceAppConfig(key) { AnswerTimeout = TimeSpan.FromMinutes(2) },
                        new[] { "notes.txt" },
                        @"C:\from here"
                    );
                    Task<bool> secondClaim = Task.Factory.StartNew(second.TryClaim, TaskCreationOptions.LongRunning);
                    while (!secondClaim.IsCompleted)
                    {
                        StaTestThread.PumpDispatcher();
                        Thread.Yield();
                    }

                    Assert.IsFalse(secondClaim.GetAwaiter().GetResult());
                    Assert.AreEqual("notes.txt", launch.Arguments.Single());
                    Assert.AreEqual(uiThreadId, raisedOnThreadId);
                }
                finally
                {
                    AJutSingleInstanceApp.AnotherLaunchArrived -= onLaunch;
                }
            });
        }
    }
}
