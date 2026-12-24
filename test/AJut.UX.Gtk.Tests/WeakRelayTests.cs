namespace AJut.UX.Tests
{
    using System;
    using System.Runtime.CompilerServices;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>WeakRelay as an app uses it, from a page that is a plain class, on widgets that outlive the page</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class WeakRelayTests
    {
        [TestMethod]
        public void PageNobodyHolds_IsLetGo_AndItsWidgetsStillWork ()
        {
            int clicks = 0;
            Gtk.Button stock = GtkTestThread.Run(() => Gtk.Button.NewWithLabel("Stock"));
            AJutButton ajut = GtkTestThread.Run(AJutButton.New);
            TestWindow window = GtkTestThread.Run(() =>
            {
                ajut.Title = "AJut";
                return new TestWindow(stock, ajut);
            });
            try
            {
                WeakReference page = _UseAndDropAPage();
                GtkTestThread.WaitUntil(() => _IsGone(page), "the page was collected while its buttons were still showing");

                HiddenPointer.Click(stock);
                HiddenPointer.Click(ajut);
                GtkTestThread.WaitUntil(() => clicks == 2, "both buttons were clicked with their page gone");
            }
            finally
            {
                GtkTestThread.Run(window.Dispose);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference _UseAndDropAPage ()
            {
                Page page = GtkTestThread.Run(() => new Page(stock, ajut));
                HiddenPointer.Click(stock);
                HiddenPointer.Click(ajut);
                GtkTestThread.WaitUntil(() => page.StockClicks == 1 && page.AJutClicks == 1, "the page heard both buttons");

                // The test's own, to know that a click arrived once the page can't say so
                GtkTestThread.Run(() =>
                {
                    stock.OnClicked += (sender, e) => ++clicks;
                    ajut.Clicked += (sender, e) => ++clicks;
                });
                return new WeakReference(page);
            }

            bool _IsGone (WeakReference page)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !page.IsAlive;
            }
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class Page
        {
            public Page (Gtk.Button stock, AJutButton ajut)
            {
                stock.OnClicked += WeakRelay.For<Page, Gtk.Button>(this, OnStockClicked);
                ajut.Clicked += WeakRelay.ForEvent<Page, EventArgs>(this, OnAJutClicked);
            }

            public int StockClicks { get; private set; }
            public int AJutClicks { get; private set; }

            private static void OnStockClicked (Page page, Gtk.Button sender) => ++page.StockClicks;
            private static void OnAJutClicked (Page page, EventArgs e) => ++page.AJutClicks;
        }
    }
}
