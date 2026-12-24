namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The base every AJut GTK widget draws and lays out through, from a widget declared outside the library as an app's would be</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public partial class CustomWidgetTests
    {
        private ErrorLog m_errors;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestMethod]
        public void CustomWidget_InAWindow_IsMeasuredPlacedAndDrawnByItsOwnMethods ()
        {
            FramedLabel frame = GtkTestThread.Run(FramedLabel.New);
            TestWindow window = GtkTestThread.Run(() => new TestWindow(frame));

            GtkTestThread.WaitUntil(() => frame.DrawCount > 0, "the widget drew itself");
            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(frame.Child.GetWidth() + (2 * FramedLabel.kRoomAround), frame.GetWidth(), "The width it asked for");
                Assert.AreEqual(frame.Child.GetHeight() + (2 * FramedLabel.kRoomAround), frame.GetHeight(), "The height it asked for");
                window.Dispose();
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        public void CustomWidget_ThatWrapsItsContent_IsAskedForItsHeightAtTheWidthItGets ()
        {
            const int kWidth = 80;
            FramedLabel frame = GtkTestThread.Run(FramedLabel.New);
            TestWindow window = GtkTestThread.Run(() =>
            {
                frame.Child.SetWrap(true);
                frame.Child.SetText("Enough words that they can't all fit on the one line");
                frame.SetSizeRequest(kWidth, -1);
                frame.Child.SetMaxWidthChars(1);
                return new TestWindow(frame);
            });

            GtkTestThread.WaitUntil(() => frame.DrawCount > 0, "the widget drew itself");
            GtkTestThread.Run(() =>
            {
                frame.Child.Measure(Gtk.Orientation.Vertical, frame.Child.GetWidth(), out _, out int wrappedHeight, out _, out _);
                Assert.IsTrue(frame.GetHeight() >= wrappedHeight + (2 * FramedLabel.kRoomAround), $"{frame.GetHeight()} tall for text that needs {wrappedHeight}");
                window.Dispose();
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        public void CustomWidget_ThatThrowsWhileDrawing_IsLoggedAndLeavesTheAppRunning ()
        {
            FramedLabel frame = GtkTestThread.Run(FramedLabel.New);
            GtkTestThread.Run(() => frame.ThrowsWhileDrawing = true);
            TestWindow window = GtkTestThread.Run(() => new TestWindow(frame));

            GtkTestThread.WaitUntil(() => frame.DrawCount > 0, "the widget tried to draw");
            GtkTestThread.Run(window.Dispose);
            StringAssert.Contains(m_errors.Read(), FramedLabel.kDrawingError);
        }

        [TestMethod]
        public void CustomWidget_WithAChildAndSubclassed_IsLetGo ()
        {
            CollectionCheck.IsLetGo(FramedLabel.New);
            CollectionCheck.IsLetGo(DoubleFramedLabel.New);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>A label with room around it</summary>
        [GObject.Subclass<CustomWidget>]
        internal partial class FramedLabel : CustomWidget
        {
            public const int kRoomAround = 10;
            public const string kDrawingError = "This widget can't draw";

            public static FramedLabel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

            partial void Initialize () => this.Child.SetParent(this);

            public Gtk.Label Child { get; } = Gtk.Label.New("Framed");
            public int DrawCount { get; private set; }
            public bool ThrowsWhileDrawing { get; set; }

            protected override Gtk.SizeRequestMode OnGetRequestMode () => this.Child.GetRequestMode();

            protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
            {
                int childForSize = (forSize < 0) ? forSize : Math.Max(0, forSize - (2 * kRoomAround));
                this.Child.Measure(orientation, childForSize, out int childMinimum, out int childNatural, out _, out _);
                minimum = childMinimum + (2 * kRoomAround);
                natural = childNatural + (2 * kRoomAround);
            }

            protected override void OnSizeAllocate (int width, int height, int baseline)
            {
                var place = new Graphene.Point { X = kRoomAround, Y = kRoomAround };
                this.Child.Allocate(width - (2 * kRoomAround), height - (2 * kRoomAround), -1, Gsk.Transform.New().Translate(place));
            }

            protected override void OnSnapshot (Gtk.Snapshot snapshot)
            {
                ++this.DrawCount;
                if (this.ThrowsWhileDrawing)
                {
                    throw new InvalidOperationException(kDrawingError);
                }

                this.SnapshotChild(this.Child, snapshot);
            }
        }

        [GObject.Subclass<FramedLabel>]
        internal partial class DoubleFramedLabel : FramedLabel
        {
            public static new DoubleFramedLabel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());
        }
    }
}
