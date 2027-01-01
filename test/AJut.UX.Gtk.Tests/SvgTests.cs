namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>Svg on GTK, by the pixels it draws</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class SvgTests
    {
        private const int kSize = 100;
        private static readonly ColorArgb kClear = new ColorArgb(0, 0, 0, 0);
        private static readonly ColorArgb kRed = new ColorArgb(255, 255, 0, 0);
        private static readonly ColorArgb kBlue = new ColorArgb(255, 0, 0, 255);
        private static readonly ColorArgb kGreen = new ColorArgb(255, 0, 255, 0);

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

        // ===========[ Size ]===================================
        [TestMethod]
        [DataRow(ePathStretch.None, 15, 25, 15, DisplayName = "Unstretched, from the origin to its far edges")]
        [DataRow(ePathStretch.Uniform, 10, 20, 0, DisplayName = "Stretched, what it paints, or less")]
        public void Size_IsTheDrawings (ePathStretch stretch, int width, int height, int leastWidth) => GtkTestThread.Run(() =>
        {
            Svg svg = MakeSvg(@"<rect x=""5"" y=""5"" width=""10"" height=""20"" fill=""#FF0000""/>", stretch);
            svg.Measure(Gtk.Orientation.Horizontal, -1, out int minimum, out int natural, out _, out _);
            Assert.AreEqual(width, natural);
            Assert.AreEqual(leastWidth, minimum);
            svg.Measure(Gtk.Orientation.Vertical, -1, out _, out natural, out _, out _);
            Assert.AreEqual(height, natural);

            svg.Source = null;
            svg.Measure(Gtk.Orientation.Horizontal, -1, out _, out natural, out _, out _);
            Assert.AreEqual(0, natural);
        });

        // ===========[ Drawing ]===================================
        [TestMethod]
        public void Unstretched_DrawsAtItsOwnCoordinates_CutToTheWidget ()
        {
            Svg svg = MakeSvgOnThread(@"<rect x=""-15"" y=""10"" width=""35"" height=""20"" fill=""#FF0000""/>", ePathStretch.None);
            GtkTestThread.Run(() =>
            {
                svg.SetMarginStart(20);
                m_window = new TestWindow(svg);
            });
            GtkTestThread.WaitUntil(() => svg.GetMapped() && (svg.GetWidth() == 20), "it is showing");

            // What it is in, where the widget starts 20 across
            Pixels pixels = GtkTestThread.Run(() => Pixels.Read(svg.GetParent()));
            Assert.AreEqual(kRed, pixels.At(25, 20));
            Assert.AreEqual(kClear, pixels.At(25, 5));
            Assert.AreEqual(kClear, pixels.At(10, 20), "it reaches past the widget, and is cut there");
        }

        [TestMethod]
        public void Stretched_FitsTheStrokeInAsWell ()
        {
            // 10 across with its stroke, so it is 10 times the size, and the stroke 20 wide
            Pixels pixels = this.Draw(MakeSvgOnThread(@"<rect x=""51"" y=""51"" width=""8"" height=""8"" fill=""#FF0000"" stroke=""#0000FF"" stroke-width=""2""/>", ePathStretch.Uniform));
            Assert.AreEqual(kBlue, pixels.At(2, 2));
            Assert.AreEqual(kBlue, pixels.At(17, 50));
            Assert.AreEqual(kRed, pixels.At(23, 50));
            Assert.AreEqual(kBlue, pixels.At(97, 97));
        }

        [TestMethod]
        public void Opacity_IsForTheFillAndTheStrokeTogether ()
        {
            Pixels pixels = this.Draw(MakeSvgOnThread(@"<rect x=""20"" y=""20"" width=""60"" height=""60"" fill=""#FF0000"" stroke=""#0000FF"" stroke-width=""20"" opacity=""0.5""/>", ePathStretch.None));

            // Inside the outline, where the stroke is over the fill, none of the fill shows through it
            ColorArgb overlap = pixels.At(25, 50);
            Assert.AreEqual(0, overlap.R);
            Assert.AreEqual(128.0, overlap.A, 2.0);
        }

        [TestMethod]
        public void EvenOdd_LeavesTheHoleOpen ()
        {
            const string kFrame = @"<path fill-rule=""evenodd"" fill=""#FF0000"" d=""M0,0 H100 V100 H0 Z M30,30 H70 V70 H30 Z""/>";
            Pixels pixels = this.Draw(MakeSvgOnThread(kFrame, ePathStretch.None));
            Assert.AreEqual(kRed, pixels.At(10, 50));
            Assert.AreEqual(kClear, pixels.At(50, 50));
        }

        [TestMethod]
        public void Gradients_SpanThePath ()
        {
            // 90 degrees runs from left to right
            var linear = new GradientBuilder(new[] { MakeStop(0f, kRed), MakeStop(1f, kBlue) }, new LinearGradientParams(90f));
            Pixels pixels = this.Draw(GtkTestThread.Run(() => MakeFilled(linear)));
            Assert.IsGreaterThan(240, pixels.At(2, 50).R);
            Assert.IsGreaterThan(240, pixels.At(97, 50).B);
            Assert.AreEqual(128.0, pixels.At(50, 50).R, 8.0);

            var radial = new GradientBuilder(new[] { MakeStop(0f, kRed), MakeStop(1f, kBlue) }, new RadialGradientParams(0.5f, 0.5f, 0.5f, 0.25f));
            pixels = this.Draw(GtkTestThread.Run(() => MakeFilled(radial)));
            Assert.IsGreaterThan(240, pixels.At(50, 50).R);
            Assert.AreEqual(kBlue, pixels.At(50, 90), "past its end it goes on in the last color");
            Assert.AreEqual(128.0, pixels.At(75, 50).R, 10.0, "it is an ellipse, wider than it is tall");
        }

        [TestMethod]
        public void GradientStops_OutOfOrder_OutOfRange_OrTooFew_StillDraw ()
        {
            // The third is behind the second, so it starts there: red up to the middle, and blue from there
            var stops = new[] { MakeStop(-1f, kRed), MakeStop(0.5f, kRed), MakeStop(0.2f, kBlue), MakeStop(4f, kBlue) };
            Pixels pixels = this.Draw(GtkTestThread.Run(() => MakeFilled(new GradientBuilder(stops, new LinearGradientParams(90f)))));
            Assert.AreEqual(kRed, pixels.At(45, 50));
            Assert.AreEqual(kBlue, pixels.At(55, 50));

            pixels = this.Draw(GtkTestThread.Run(() => MakeFilled(new GradientBuilder(new[] { MakeStop(0.5f, kGreen) }, new LinearGradientParams(90f)))));
            Assert.AreEqual(kGreen, pixels.At(50, 50), "one stop is one color");

            pixels = this.Draw(GtkTestThread.Run(() => MakeFilled(new GradientBuilder(Array.Empty<GradientStopBuilder>(), new LinearGradientParams(90f)))));
            Assert.AreEqual(kClear, pixels.At(50, 50), "none is no paint");
        }

        [TestMethod]
        [DataRow("90deg", DisplayName = "Across the line, where it has no width to span")]
        [DataRow("180deg", DisplayName = "Along the line")]
        public void GradientStroke_OnAStraightLine_Draws (string angle)
        {
            Pixels pixels = this.Draw(MakeSvgOnThread($@"<path fill=""none"" stroke-width=""20"" stroke=""linear-gradient({angle}, #FF0000 0%, #0000FF 100%)"" d=""M50,0 V100""/>", ePathStretch.None));
            Assert.AreEqual(255, pixels.At(55, 50).A);
            Assert.AreEqual(kClear, pixels.At(80, 50));
        }

        [TestMethod]
        public void Source_AndStretch_ChangedWhileShowing_DrawAgain ()
        {
            Svg svg = MakeSvgOnThread(@"<rect width=""10"" height=""10"" fill=""#FF0000""/>", ePathStretch.None);
            Assert.AreEqual(kClear, this.Draw(svg).At(50, 50));
            GtkTestThread.Run(() => svg.Stretch = ePathStretch.Fill);
            GtkTestThread.WaitUntil(() => Pixels.Read(svg).At(50, 50) == kRed, "it fills the widget");
            GtkTestThread.Run(() => svg.Source = Parse(@"<rect width=""10"" height=""10"" fill=""#0000FF""/>"));
            GtkTestThread.WaitUntil(() => Pixels.Read(svg).At(50, 50) == kBlue, "it is the other drawing");
            GtkTestThread.Run(() => svg.Source = null);
            GtkTestThread.WaitUntil(() => Pixels.Read(svg).At(50, 50) == kClear, "there is nothing to draw");
        }

        [TestMethod]
        public void Svg_IsLetGo ()
        {
            CollectionCheck.IsLetGo(
                () => MakeSvg(@"<rect width=""10"" height=""10"" fill=""#FF0000""/>", ePathStretch.None),
                svg => GtkTestThread.Run(() => svg.Source = Parse(@"<circle cx=""5"" cy=""5"" r=""5"" fill=""#0000FF""/>"))
            );
        }

        // ===========[ Helper Methods ]===================================
        private static GradientStopBuilder MakeStop (float offset, ColorArgb color) => new GradientStopBuilder(offset, new[] { color.A, color.R, color.G, color.B });

        private static SvgDocument Parse (string elements) => SvgParsing.ParseText($@"<svg xmlns=""http://www.w3.org/2000/svg"">{elements}</svg>");

        private static Svg MakeSvg (string elements, ePathStretch stretch)
        {
            Svg svg = Svg.New();
            svg.Source = Parse(elements);
            svg.Stretch = stretch;
            return svg;
        }

        private static Svg MakeSvgOnThread (string elements, ePathStretch stretch) => GtkTestThread.Run(() => MakeSvg(elements, stretch));

        // SvgParsing reads a gradient for a stroke only, and a document made in code can fill with one
        private static Svg MakeFilled (GradientBuilder gradient)
        {
            var node = new SvgNode("box", "M0,0 H100 V100 H0 Z", SvgMatrix.Identity, SvgPaint.FromGradient(gradient, "test"), null, 0.0, 1.0);
            Svg svg = Svg.New();
            svg.Source = new SvgDocument(new SvgNode("root", new[] { node }), new SvgMetadata("root"));
            return svg;
        }

        // Shows it 100 by 100, whatever it asks for
        private Pixels Draw (Svg svg)
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                TightRoom tall = TightRoom.New(svg, Gtk.Orientation.Vertical, kSize);
                m_window = new TestWindow(TightRoom.New(tall, Gtk.Orientation.Horizontal, kSize));
            });
            GtkTestThread.WaitUntil(() => svg.GetMapped() && (svg.GetWidth() == kSize) && (svg.GetHeight() == kSize), "it is showing");
            return GtkTestThread.Run(() => Pixels.Read(svg));
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>What a widget draws, pixel by pixel</summary>
        private sealed class Pixels
        {
            private const int kChannels = 4;
            private readonly byte[] m_bytes;
            private readonly int m_rowLength;

            private Pixels (byte[] bytes, int rowLength)
            {
                m_bytes = bytes;
                m_rowLength = rowLength;
            }

            public static Pixels Read (Gtk.Widget widget)
            {
                Gtk.Snapshot snapshot = Gtk.Snapshot.New();
                Gtk.WidgetPaintable.New(widget).Snapshot(snapshot, widget.GetWidth(), widget.GetHeight());
                Gsk.RenderNode node = snapshot.ToNode();
                if (node == null)
                {
                    return new Pixels(new byte[kSize * kSize * kChannels], kSize * kChannels);
                }

                Graphene.Rect box = Graphene.Rect.Alloc();
                box.Init(0f, 0f, kSize, kSize);
                Gdk.Texture texture = widget.GetNative().GetRenderer().RenderTexture(node, box);
                GdkPixbuf.Pixbuf picture = Gdk.Functions.PixbufGetFromTexture(texture);
                Assert.AreEqual(kChannels, picture.GetNChannels());
                GLib.Bytes bytes = picture.ReadPixelBytes();
                return new Pixels(bytes.GetRegionSpan<byte>(0, bytes.GetSize()).ToArray(), picture.GetRowstride());
            }

            public ColorArgb At (int x, int y)
            {
                int start = (y * m_rowLength) + (x * kChannels);
                return new ColorArgb(m_bytes[start + 3], m_bytes[start], m_bytes[start + 1], m_bytes[start + 2]);
            }
        }
    }
}
