namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Threading;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Runs a test's work on a thread of its own with XAML started, which making any WinUI3 object needs (debug fact
    /// winui3-tests-can-make-dependency). The work hands back what the test asserts on, since an assert thrown on that
    /// thread never reaches MSTest.
    /// </summary>
    internal static class XamlTestThread
    {
        private static readonly TimeSpan kGenerousWait = TimeSpan.FromSeconds(60);

        public static T Run<T> (Func<T> work)
        {
            DispatcherQueueController controller = DispatcherQueueController.CreateOnDedicatedThread();
            var finished = new ManualResetEventSlim(false);
            T result = default;
            Exception failure = null;

            bool queued = controller.DispatcherQueue.TryEnqueue(() =>
            {
                WindowsXamlManager xaml = null;
                try
                {
                    xaml = WindowsXamlManager.InitializeForCurrentThread();
                    result = work();
                }
                catch (Exception e)
                {
                    failure = e;
                }
                finally
                {
                    xaml?.Dispose();
                    finished.Set();
                }
            });

            Assert.IsTrue(queued, "The work was queued");
            bool didFinish = finished.Wait(kGenerousWait);
            controller.ShutdownQueueAsync().AsTask().Wait(kGenerousWait);

            if (failure != null)
            {
                throw new AssertFailedException("The work on the XAML thread threw: " + failure);
            }

            Assert.IsTrue(didFinish, "The work on the XAML thread finished");
            return result;
        }
    }
}
