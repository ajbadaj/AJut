namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>SimpleWrapPanel on GTK: that its height follows its width, and that it hears its children change</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class SimpleWrapPanelTests
    {
        private const int kChildWidth = 100;
        private const int kChildHeight = 20;

        private ErrorLog m_errors;
        private TestWindow m_window;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() => m_window?.Dispose());
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(-1, 1, DisplayName = "No width yet, one line")]
        [DataRow(316, 1, DisplayName = "Just wide enough for three")]
        [DataRow(315, 2, DisplayName = "One pixel short of it")]
        [DataRow(100, 3, DisplayName = "As narrow as one child")]
        public void Height_IsWhatItsLinesTakeAtThatWidth (int width, int lines) => GtkTestThread.Run(() =>
        {
            SimpleWrapPanel panel = MakePanel(3);
            panel.Measure(Gtk.Orientation.Vertical, width, out _, out int height, out _, out _);
            Assert.AreEqual((lines * kChildHeight) + ((lines - 1) * 6), height);

            panel.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out int natural, out _, out _);
            Assert.AreEqual(kChildWidth, minimum);
            Assert.AreEqual(316, natural);
        });

        [TestMethod]
        [DataRow(false, new[] { "0,0", "110,0", "0,24" }, DisplayName = "Left to right")]
        [DataRow(true, new[] { "150,0", "40,0", "150,24" }, DisplayName = "Right to left")]
        public void Children_FlowAndWrap_AtTheirOwnSize (bool isRightToLeft, string[] places)
        {
            SimpleWrapPanel panel = this.Show(250, p =>
            {
                p.HorizontalSpacing = 10.0;
                p.VerticalSpacing = 4.0;
                p.SetDirection(isRightToLeft ? Gtk.TextDirection.Rtl : Gtk.TextDirection.Ltr);
            });
            GtkTestThread.WaitUntil(() => FindPlaces(panel).SequenceEqual(places), "the third child is on a second line");
            Assert.AreEqual(kChildWidth, GtkTestThread.Run(() => panel.GetFirstChild().GetWidth()));
        }

        [TestMethod]
        public void Child_HiddenShownOrTakenOut_TheRestFlowAgain ()
        {
            SimpleWrapPanel panel = this.Show(250);
            Gtk.Widget first = GtkTestThread.Run(panel.GetFirstChild);
            GtkTestThread.Run(() => first.SetVisible(false));
            GtkTestThread.WaitUntil(() => panel.GetHeight() == kChildHeight, "two children fit on one line");
            GtkTestThread.Run(() => first.SetVisible(true));
            GtkTestThread.WaitUntil(() => panel.GetHeight() > kChildHeight, "the third is on a second line again");
            GtkTestThread.Run(() => panel.Remove(first));
            GtkTestThread.WaitUntil(() => FindPlaces(panel).SequenceEqual(new[] { "0,0", "108,0" }), "the two left moved up");
        }

        [TestMethod]
        public void Text_WiderThanThePanel_WrapsInIt () => GtkTestThread.Run(() =>
        {
            const int kNarrow = 200;
            Gtk.Label text = Gtk.Label.New(String.Join(' ', Enumerable.Repeat("Several words", 12)));
            text.SetWrap(true);
            SimpleWrapPanel panel = SimpleWrapPanel.New();
            panel.Append(text);
            text.Measure(Gtk.Orientation.Vertical, kNarrow, out _, out int wrapped, out _, out _);
            panel.Measure(Gtk.Orientation.Vertical, kNarrow, out _, out int height, out _, out _);
            Assert.AreEqual(wrapped, height);
        });

        [TestMethod]
        public void Button_OnTheSecondLine_TakesItsClick ()
        {
            int clicks = 0;
            AJutButton button = GtkTestThread.Run(() =>
            {
                AJutButton button = AJutButton.New();
                button.Title = "On the second line";
                button.Clicked += (sender, e) => ++clicks;
                return button;
            });
            this.Show(250, p => p.Append(button));
            HiddenPointer.Click(button);
            GtkTestThread.WaitUntil(() => clicks == 1, "the button was clicked");
        }

        [TestMethod]
        public void SimpleWrapPanel_OutOfItsWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(() => MakePanel(3), panel => HiddenPointer.Click(panel));
        }

        // ===========[ Helper Methods ]===================================
        private SimpleWrapPanel Show (int width, Action<SimpleWrapPanel> style = null) => GtkTestThread.Run(() =>
        {
            SimpleWrapPanel panel = MakePanel(3);
            style?.Invoke(panel);
            m_window = new TestWindow(TightRoom.New(panel, Gtk.Orientation.Horizontal, width));
            return panel;
        });

        private static SimpleWrapPanel MakePanel (int childCount)
        {
            SimpleWrapPanel panel = SimpleWrapPanel.New();
            for (int index = 0; index < childCount; ++index)
            {
                Gtk.Widget child = Gtk.Label.New(null);
                child.SetSizeRequest(kChildWidth, kChildHeight);
                panel.Append(child);
            }

            return panel;
        }

        private static string[] FindPlaces (SimpleWrapPanel panel)
        {
            var places = new List<string>();
            for (Gtk.Widget child = panel.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                child.ComputeBounds(panel, out Graphene.Rect bounds);
                places.Add($"{bounds.GetX()},{bounds.GetY()}");
            }

            return places.ToArray();
        }
    }
}
