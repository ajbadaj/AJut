namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class GtkAJutSingleInstanceAppTests
    {
        // AJutSingleInstanceApp is once per process, so this is the only test that can claim with it
        [TestMethod]
        public async Task AJutSingleInstanceApp_SubscribedBeforeClaiming_LaunchArrivesOnTheGtkThread ()
        {
            string key = $"AJut tests {Guid.NewGuid()}";
            int gtkThreadId = GtkTestThread.Run(() => Environment.CurrentManagedThreadId);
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

                // Answered by the running app, or not at all. It has as long as it needs, and ends here only if nothing ever comes.
                using var second = new AJutSingleInstanceAppCore(new AJutSingleInstanceAppConfig(key) { AnswerTimeout = TimeSpan.FromMinutes(2) });
                Assert.IsFalse(await Task.Factory.StartNew(second.TryClaim, TaskCreationOptions.LongRunning));
                GtkTestThread.WaitUntil(() => launch != null, "the launch has arrived");
                Assert.AreEqual(Environment.GetCommandLineArgs().Skip(1).Count(), launch.Arguments.Count);
                Assert.AreEqual(gtkThreadId, raisedOnThreadId);
            }
            finally
            {
                AJutSingleInstanceApp.AnotherLaunchArrived -= onLaunch;
            }
        }
    }
}
