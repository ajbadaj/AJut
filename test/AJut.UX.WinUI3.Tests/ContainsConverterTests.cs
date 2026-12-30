namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Collections;
    using System.Threading;
    using AJut.UX.Converters;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WinUI3 ContainsConverter compares by value, so it finds a number, an enum or a string equal to its Target. A
    /// converter is a markup extension, which only a thread with XAML started can make.
    /// </summary>
    [TestClass]
    public class ContainsConverterTests
    {
        [TestMethod]
        public void ContainsConverter_ComparesWithItsTargetByValue ()
        {
            bool[] found = null;
            RunOnXamlThread(() => found = new[]
            {
                Contains(new[] { 1, 2, 3 }, 2),
                Contains(new[] { DayOfWeek.Monday, DayOfWeek.Friday }, DayOfWeek.Friday),
                Contains(new[] { "left", "right" }, new string("right".ToCharArray())),
                Contains(new[] { 1, 2, 3 }, 4),
                Contains(new[] { 1, 2, 3 }, "2"),
                Contains(new[] { "left", "right" }, null),
            });

            CollectionAssert.AreEqual(new[] { true, true, true, false, false, false }, found, String.Join(", ", found));
        }

        // ===========[ Helper Methods ]========================================
        private static bool Contains (IEnumerable items, object target)
            => (bool)new ContainsConverter { Target = target }.Convert(items, typeof(bool), null, null);

        private static void RunOnXamlThread (Action work)
        {
            DispatcherQueueController controller = DispatcherQueueController.CreateOnDedicatedThread();
            using var finished = new ManualResetEventSlim(false);
            Exception failure = null;
            controller.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    using WindowsXamlManager xaml = WindowsXamlManager.InitializeForCurrentThread();
                    work();
                }
                catch (Exception e)
                {
                    failure = e;
                }
                finally
                {
                    finished.Set();
                }
            });

            finished.Wait();
            controller.ShutdownQueueAsync().AsTask().Wait();
            Assert.IsNull(failure, $"The work on the XAML thread threw: {failure}");
        }
    }
}
