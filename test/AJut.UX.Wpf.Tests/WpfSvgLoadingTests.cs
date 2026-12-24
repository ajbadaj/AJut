namespace AJut.UX.Tests
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Text;
    using System.Threading;
    using System.Windows;
    using System.Windows.Media;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What WPF's <see cref="SvgSerialization.LoadSvg(Stream)"/> makes of a document: the tree, each path's paint and
    /// transform, and the metadata kept beside them.
    /// </summary>
    [TestClass]
    public class WpfSvgLoadingTests
    {
        private const double kTolerance = 1e-9;
        private const string kSvgNamespace = "xmlns=\"http://www.w3.org/2000/svg\"";

        // Two squares in one path, both drawn the same way around, that cross at (7, 7)
        private const string kOverlappingSquares = "M0,0 H10 V10 H0 Z M5,5 H15 V15 H5 Z";

        // Written by the 2.4.1 package's WriteSvgTo, as it wrote them: a padded icon, a stroke under a scale, a gradient
        //  stroke, a circle and curves in a group, and a nonzero geometry an app had made itself
        private const string kSavedIcon = @"<?xml version=""1.0"" encoding=""utf-8"" standalone=""no""?>
<svg id=""icon"" width=""24px"" height=""24px"" viewBox=""6 6 12 12"" version=""1.1"" xmlns=""http://www.w3.org/2000/svg"">
  <path id=""r"" style=""fill:rgb(0,0,0);stroke-width:1px;"" d=""M6,6L18,6 18,18 6,18z"" />
</svg>";
        private const string kSavedScaledStroke = @"<?xml version=""1.0"" encoding=""utf-8"" standalone=""no""?>
<svg id=""doc"" width=""NaNpx"" height=""NaNpx"" viewBox=""0 0 3 3"" version=""1.1"" xmlns=""http://www.w3.org/2000/svg"">
  <g id=""wide"">
    <path transform=""matrix(3 0 0 3 0 0)"" id=""a"" style=""fill:rgb(0,0,0);stroke:rgb(0,0,0);stroke-width:6px;"" d=""M0,0L1,1"" />
  </g>
</svg>";
        private const string kSavedGradientStroke = @"<?xml version=""1.0"" encoding=""utf-8"" standalone=""no""?>
<svg id=""doc"" width=""10px"" height=""10px"" viewBox=""0 0 10 10"" version=""1.1"" xmlns=""http://www.w3.org/2000/svg"">
  <path id=""a"" style=""fill:none;stroke:linear-gradient(-90.00000deg, rgb(255,0,0) 0%, rgb(0,0,255) 100%);stroke-width:1px;"" d=""M0,0L10,10"" />
</svg>";
        private const string kSavedCurves = @"<?xml version=""1.0"" encoding=""utf-8"" standalone=""no""?>
<svg id=""doc"" width=""24px"" height=""24px"" viewBox=""0 -2.5 24 26.5"" version=""1.1"" xmlns=""http://www.w3.org/2000/svg"">
  <g id=""layer"">
    <path id=""c"" style=""fill:rgba(255,0,0,0.501961);stroke-width:1px;opacity:0.5000"" d=""M0,12A12,12,0,1,0,24,12A12,12,0,1,0,0,12z"" />
    <path id=""q"" style=""fill:rgb(0,0,0);stroke-width:1px;opacity:0.5000"" d=""M0,0Q5,5 10,0 15,-5 20,0C1,2 3,4 5,6 7,8 7,8 9,10A2,3,0,0,1,13,14z M1,1L4,1 4,4"" />
  </g>
</svg>";
        private const string kSavedFillRulePrefix = @"<?xml version=""1.0"" encoding=""utf-8"" standalone=""no""?>
<svg id=""doc"" width=""15px"" height=""15px"" viewBox=""0 0 15 15"" version=""1.1"" xmlns=""http://www.w3.org/2000/svg"">
  <path id=""a"" style=""fill:rgb(255,0,0);"" d=""F1M0,0L10,0 10,10 0,10z M5,5L15,5 15,15 5,15z"" />
</svg>";

        // ===========[ The tree ]===================================

        [TestMethod]
        public void LoadSvg_GroupsAndPaths_BecomeATreeUnderTheSvgElement ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}>
                    <g id=""layer"">
                        <path id=""first"" d=""M0,0 L10,0 L10,10 Z""/>
                        <g id=""inner""><path id=""second"" d=""M1,1 L2,2""/></g>
                    </g>
                    <path id=""third"" d=""M5,5 L6,6""/>
                </svg>");

                Assert.IsNotNull(source);
                Assert.AreEqual("doc", source.Root.Id, "The svg element itself is the root");
                Assert.IsNull(source.Root.Data, "A group draws nothing of its own");
                CollectionAssert.AreEqual(new[] { "layer", "third" }, source.Root.Children.Select(c => c.Id).ToArray(), "Children keep document order");

                SvgTreeElement layer = source.Root.Children[0];
                Assert.IsNull(layer.Data);
                CollectionAssert.AreEqual(new[] { "first", "inner" }, layer.Children.Select(c => c.Id).ToArray());
                Assert.IsNotNull(Find(source, "first").Data, "A path carries its geometry");
                Assert.IsNotNull(Find(source, "second").Data, "A path in a nested group is found");
                Assert.IsTrue(Find(source, "first").Data.Bounds.Width > 0.0, "The geometry is the path's d");
            });
        }

        [TestMethod]
        public void LoadSvg_PathWithoutData_IsLeftOut ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g id=""layer""><path id=""empty""/><path id=""drawn"" d=""M0,0 L1,1""/></g></svg>");
                CollectionAssert.AreEqual(new[] { "drawn" }, source.Root.Children[0].Children.Select(c => c.Id).ToArray());
            });
        }

        [TestMethod]
        public void LoadSvg_NotAnSvgOrNotXml_IsNull ()
        {
            StaTestThread.Run(() =>
            {
                Assert.IsNull(Load(@"<html id=""page""><body/></html>"), "A document that is not an svg loads nothing");
                Assert.IsNull(Load(@"<svg id=""broken"""), "Text that is not xml loads nothing");
            });
        }

        [TestMethod]
        public void LoadSvg_SvgWithoutAnId_LoadsWithAMadeUpId ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/></svg>");
                Assert.IsNotNull(source);
                Assert.IsFalse(string.IsNullOrEmpty(source.Root.Id));
                Assert.AreEqual("a", source.Root.Children.Single().Id);
            });
        }

        [TestMethod]
        public void LoadSvg_GroupWithoutAnId_LoadsWithAMadeUpId ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g><path id=""a"" d=""M0,0 L1,1""/></g></svg>");
                Assert.IsNotNull(source);
                Assert.IsFalse(string.IsNullOrEmpty(source.Root.Children.Single().Id));
                Assert.IsNotNull(Find(source, "a"));
            });
        }

        [TestMethod]
        public void LoadSvg_CommentInTheSvg_IsSkipped ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><!-- made by hand --><path id=""a"" d=""M0,0 L1,1""/></svg>");
                Assert.IsNotNull(source);
                Assert.IsNotNull(Find(source, "a"));
            });
        }

        [TestMethod]
        public void LoadSvg_PathThatDoesNotParse_IsLeftOutAndTheRestLoads ()
        {
            StaTestThread.Run(() =>
            {
                foreach (string unreadable in new[] { "none", "M0,0 L5", "M0,0 X5,5" })
                {
                    SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""bad"" d=""{unreadable}""/><path id=""good"" d=""M0,0 L1,1""/></svg>");
                    CollectionAssert.AreEqual(new[] { "good" }, source.Root.Children.Select(c => c.Id).ToArray(), $"d=\"{unreadable}\" draws nothing, and costs the drawing nothing else");
                    Assert.IsNotNull(Find(source, "good").Data);
                }
            });
        }

        [TestMethod]
        public void LoadSvg_Millimeters_Are96ToTheInchOnEveryDisplay ()
        {
            StaTestThread.Run(() =>
            {
                // WPF scales its units to the display itself, so this only fails on one that is scaled
                SvgSource source = Load($@"<svg id=""doc"" width=""25.4mm"" height=""2.54cm"" viewBox=""0 0 10 10"" {kSvgNamespace}><rect id=""box"" width=""10"" height=""10""/></svg>");
                Assert.AreEqual(96.0, source.Metadata.Width, kTolerance);
                Assert.AreEqual(96.0, source.Metadata.Height, kTolerance);
                AssertRect(new Rect(0, 0, 96, 96), Find(source, "box").Data.Bounds);
            });
        }

        // ===========[ Metadata ]===================================

        [TestMethod]
        public void LoadSvg_Metadata_KeepsTheIdSizeAttributesAndOtherElements ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" width=""100px"" height=""50"" viewBox=""0 0 10 5"" version=""1.1"" {kSvgNamespace}>
                    <defs id=""shared""><linearGradient id=""fade""/></defs>
                    <g id=""layer"" class=""art""><path id=""a"" d=""M0,0 L1,1""/></g>
                </svg>");

                Assert.AreEqual("doc", source.Metadata.Id);
                Assert.AreEqual(100.0, source.Metadata.Width, kTolerance, "px is read as pixels");
                Assert.AreEqual(50.0, source.Metadata.Height, kTolerance, "A number with no unit is pixels");
                Assert.AreEqual("0 0 10 5", source.Metadata["viewBox"]);
                Assert.AreEqual("1.1", source.Metadata["version"]);
                Assert.IsTrue(source.Metadata["defs"].Contains("linearGradient"), "An element that is not a group or a path is kept whole");
                Assert.IsTrue(source.Metadata.GetOrGenerateElementMetadata("layer").TryGetArbitraryData("class", out string groupClass), "A group's attributes are kept by its id");
                Assert.AreEqual("art", groupClass);
            });
        }

        [TestMethod]
        public void LoadSvg_NoSize_IsNaN ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/></svg>");
                Assert.IsTrue(double.IsNaN(source.Metadata.Width));
                Assert.IsTrue(double.IsNaN(source.Metadata.Height));
            });
        }

        [TestMethod]
        public void LoadSvg_OneCharacterNumber_Reads ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" width=""5"" height=""8"" {kSvgNamespace}><g id=""moved"" transform=""translate(5,0)""><path id=""a"" d=""M0,0 L1,1""/></g></svg>");
                Assert.AreEqual(5.0, source.Metadata.Width, kTolerance);
                Assert.AreEqual(8.0, source.Metadata.Height, kTolerance);
                AssertPoint(new Point(5, 0), Find(source, "a").Data.Transform.Value.Transform(new Point(0, 0)));
            });
        }

        // ===========[ Paint ]===================================

        [TestMethod]
        public void LoadSvg_PathStyle_ReadsFillStrokeStrokeWidthAndOpacity ()
        {
            StaTestThread.Run(() =>
            {
                SvgTreeElement path = LoadPath("fill:rgb(255,0,0);stroke:#0000FF;stroke-width:2.5;opacity:0.5");
                Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), SolidColorOf(path.FillBrush));
                Assert.AreEqual(Color.FromArgb(255, 0, 0, 255), SolidColorOf(path.StrokeBrush));
                Assert.AreEqual(2.5, path.StrokeWidth, kTolerance);
                Assert.AreEqual(0.5, path.Opacity, kTolerance);
            });
        }

        [TestMethod]
        public void LoadSvg_NoStyle_HasNoStrokeAndTheDefaultWidthAndOpacity ()
        {
            StaTestThread.Run(() =>
            {
                SvgTreeElement path = LoadPath(null);
                Assert.IsNull(path.StrokeBrush);
                Assert.AreEqual(1.0, path.StrokeWidth, kTolerance);
                Assert.AreEqual(1.0, path.Opacity, kTolerance);
            });
        }

        [TestMethod]
        public void LoadSvg_NoFill_IsBlack ()
        {
            StaTestThread.Run(() =>
            {
                Assert.AreEqual(Colors.Black, SolidColorOf(LoadPath(null).FillBrush), "SVG fills a path black when it names no fill");
                Assert.AreEqual(Colors.Black, SolidColorOf(LoadPath("stroke:#0000FF").FillBrush));
            });
        }

        [TestMethod]
        public void LoadSvg_FillNone_IsNoFill ()
        {
            StaTestThread.Run(() =>
            {
                Assert.IsNull(LoadPath("fill:none").FillBrush);
            });
        }

        [TestMethod]
        public void WriteSvgTo_PathWithNoFill_ReadsBackWithNoFill ()
        {
            StaTestThread.Run(() =>
            {
                SvgTreeElement unfilled = LoadPath("fill:none;stroke:#0000FF;stroke-width:2");
                SvgTreeElement readBack = RoundTrip(new SvgSource(unfilled.Parent, new SvgMetadata("doc", 10, 10))).Root.Children.Single();
                Assert.IsNull(readBack.FillBrush, "A path written with no fill reads back with none, not black");
                Assert.AreEqual(Color.FromArgb(255, 0, 0, 255), SolidColorOf(readBack.StrokeBrush));
            });
        }

        [TestMethod]
        public void LoadSvg_FillColor_ReadsRgbHexAndNames ()
        {
            StaTestThread.Run(() =>
            {
                Assert.AreEqual(Color.FromArgb(255, 1, 2, 3), SolidColorOf(LoadPath("fill:rgb(1, 2, 3)").FillBrush));
                Assert.AreEqual(Color.FromArgb(255, 0, 128, 255), SolidColorOf(LoadPath("fill:rgba(0,128,255,1)").FillBrush), "rgba's alpha runs from 0 to 1");
                Assert.AreEqual(Color.FromArgb(255, 0, 255, 0), SolidColorOf(LoadPath("fill:#00FF00").FillBrush));
                Assert.AreEqual(Color.FromArgb(255, 0, 255, 0), SolidColorOf(LoadPath("fill:#0F0").FillBrush));
                Assert.AreEqual(Color.FromArgb(0x80, 0xFF, 0, 0), SolidColorOf(LoadPath("fill:#80FF0000").FillBrush), "Eight digits are alpha first, as XAML writes them");
                Assert.AreEqual(Colors.Green, SolidColorOf(LoadPath("fill:Green").FillBrush), "A color name in XAML's casing");
            });
        }

        [TestMethod]
        public void LoadSvg_RgbaFill_ReadsAFractionalAlpha ()
        {
            StaTestThread.Run(() =>
            {
                Assert.AreEqual(Color.FromArgb(127, 0, 128, 255), SolidColorOf(LoadPath("fill:rgba(0,128,255,0.5)").FillBrush));
            });
        }

        [TestMethod]
        public void LoadSvg_ColorName_ReadsInAnyCaseAndLength ()
        {
            StaTestThread.Run(() =>
            {
                Assert.AreEqual(Colors.Red, SolidColorOf(LoadPath("fill:red").FillBrush));
                Assert.AreEqual(Colors.Red, SolidColorOf(LoadPath("fill:Red").FillBrush));
                Assert.AreEqual(Colors.Blue, SolidColorOf(LoadPath("fill:blue").FillBrush));
                Assert.AreEqual(Colors.Orange, SolidColorOf(LoadPath("fill:orange").FillBrush));
                Assert.AreEqual(Colors.White, SolidColorOf(LoadPath("fill:white").FillBrush));
                Assert.AreEqual(Colors.DarkBlue, SolidColorOf(LoadPath("fill:darkblue").FillBrush));
            });
        }

        [TestMethod]
        public void LoadSvg_StrokeGradient_ReadsAsAGradientBrush ()
        {
            StaTestThread.Run(() =>
            {
                SvgTreeElement path = LoadPath("stroke:linear-gradient(90deg, #FF0000 0%, #0000FF 100%)");
                Assert.IsInstanceOfType(path.StrokeBrush, typeof(LinearGradientBrush));
                Assert.AreEqual(2, ((LinearGradientBrush)path.StrokeBrush).GradientStops.Count);
            });
        }

        [TestMethod]
        public void LoadSvg_StrokeNoneOrRgb_IsNoStrokeOrThatColor ()
        {
            StaTestThread.Run(() =>
            {
                Assert.IsNull(LoadPath("stroke:none").StrokeBrush, "none asks for no stroke");
                Assert.AreEqual(Color.FromArgb(255, 0, 0, 255), SolidColorOf(LoadPath("stroke:rgb(0,0,255)").StrokeBrush));
            });
        }

        [TestMethod]
        public void LoadSvg_StrokeWidthInPixels_ReadsTheNumber ()
        {
            StaTestThread.Run(() =>
            {
                Assert.AreEqual(2.0, LoadPath("stroke:#000000;stroke-width:2px").StrokeWidth, kTolerance, "The px unit WPF's own writer puts on a stroke width");
            });
        }

        [TestMethod]
        public void LoadSvg_StyleWithSpaces_ReadsEveryPart ()
        {
            StaTestThread.Run(() =>
            {
                SvgTreeElement path = LoadPath("fill: #FF0000; stroke: #0000FF; stroke-width: 3; opacity: 0.25");
                Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), SolidColorOf(path.FillBrush));
                Assert.AreEqual(Color.FromArgb(255, 0, 0, 255), SolidColorOf(path.StrokeBrush));
                Assert.AreEqual(3.0, path.StrokeWidth, kTolerance);
                Assert.AreEqual(0.25, path.Opacity, kTolerance);
            });
        }

        [TestMethod]
        public void LoadSvg_PaintAttributes_ReadLikeStyle ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" fill=""#FF0000"" stroke=""#0000FF"" stroke-width=""2"" opacity=""0.5"" d=""M0,0 L1,1""/></svg>");
                SvgTreeElement path = Find(source, "a");
                Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), SolidColorOf(path.FillBrush));
                Assert.AreEqual(Color.FromArgb(255, 0, 0, 255), SolidColorOf(path.StrokeBrush));
                Assert.AreEqual(2.0, path.StrokeWidth, kTolerance);
                Assert.AreEqual(0.5, path.Opacity, kTolerance);
            });
        }

        [TestMethod]
        public void LoadSvg_CommaDecimalCulture_ReadsNumbersTheSame ()
        {
            StaTestThread.Run(() =>
            {
                CultureInfo previous = Thread.CurrentThread.CurrentCulture;
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                try
                {
                    SvgTreeElement path = LoadPath("stroke:#000000;stroke-width:1.5;opacity:0.25");
                    Assert.AreEqual(1.5, path.StrokeWidth, kTolerance);
                    Assert.AreEqual(0.25, path.Opacity, kTolerance);
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = previous;
                }
            });
        }

        [TestMethod]
        public void LoadSvg_OverlappingPartsOfAPath_FillUnlessEvenOddIsAskedFor ()
        {
            StaTestThread.Run(() =>
            {
                Assert.IsTrue(_FillsWhereItOverlaps("", ""), "SVG's own default, nonzero");
                Assert.IsTrue(_FillsWhereItOverlaps("", @"fill-rule=""nonzero"""));
                Assert.IsFalse(_FillsWhereItOverlaps("", @"fill-rule=""evenodd"""));
                Assert.IsFalse(_FillsWhereItOverlaps("", @"style=""fill-rule: evenodd"""));
                Assert.IsFalse(_FillsWhereItOverlaps(@"fill-rule=""evenodd""", ""), "A group's reaches its paths");
                Assert.IsTrue(_FillsWhereItOverlaps(@"fill-rule=""evenodd""", @"fill-rule=""nonzero"""), "The path's own wins");
            });

            static bool _FillsWhereItOverlaps (string groupAttributes, string pathAttributes)
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g {groupAttributes}><path id=""a"" {pathAttributes} d=""{kOverlappingSquares}""/></g></svg>");
                return Find(source, "a").Data.FillContains(new Point(7, 7));
            }
        }

        // ===========[ Shapes, viewBox and group paint ]===================================

        [TestMethod]
        public void LoadSvg_Shapes_AreDrawnAsPaths ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><rect id=""box"" x=""10"" y=""20"" width=""30"" height=""40"" fill=""#FF0000""/><circle id=""dot"" cx=""50"" cy=""50"" r=""10""/></svg>");
                SvgTreeElement box = Find(source, "box");
                Assert.IsNotNull(box?.Data, "A rect is drawn");
                Assert.AreEqual(new Rect(10, 20, 30, 40), box.Data.Bounds);
                Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), SolidColorOf(box.FillBrush));
                Assert.IsNotNull(Find(source, "dot")?.Data, "A circle is drawn");
            });
        }

        [TestMethod]
        public void LoadSvg_ViewBox_ScalesTheDrawingToTheSvgsSize ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" width=""200"" height=""100"" viewBox=""0 0 20 10"" {kSvgNamespace}><path id=""a"" d=""M0,0 L20,10""/></svg>");
                AssertPoint(new Point(200, 100), Find(source, "a").Data.Transform.Value.Transform(new Point(20, 10)));
            });
        }

        [TestMethod]
        public void LoadSvg_StrokeUnderAScaledGroup_ScalesItsWidth ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g transform=""scale(3)""><path id=""a"" stroke=""#000000"" stroke-width=""2"" d=""M0,0 L1,1""/></g></svg>");
                Assert.AreEqual(6.0, Find(source, "a").StrokeWidth, kTolerance, "The geometry's transform leaves a WPF Path's stroke alone, so the width carries the scale");
            });
        }

        [TestMethod]
        public void LoadSvg_GroupPaint_ReachesItsPaths ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g fill=""#FF0000""><path id=""a"" d=""M0,0 L1,1""/></g></svg>");
                Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), SolidColorOf(Find(source, "a").FillBrush));
            });
        }

        // ===========[ Writing ]===================================

        [TestMethod]
        public void WriteSvgTo_CommaDecimalCulture_WritesNumbersThatReadBack ()
        {
            StaTestThread.Run(() =>
            {
                // The drawing fills the svg's size exactly, so the viewBox WriteSvgTo writes (the drawing's bounds, in
                //  that size) reads back as no scale at all
                SvgTreeElement path = Find(Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""target"" style=""fill:#FF0000;stroke:#0000FF;stroke-width:1.5;opacity:0.5"" d=""M0,0 L10.5,20.25""/></svg>"), "target");
                var source = new SvgSource(path.Parent, new SvgMetadata("doc", 10.5, 20.25));
                CultureInfo previous = Thread.CurrentThread.CurrentCulture;
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                SvgSource readBack;
                try
                {
                    readBack = RoundTrip(source);
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = previous;
                }

                SvgTreeElement readPath = readBack.Root.Children.Single();
                Assert.AreEqual(1.5, readPath.StrokeWidth, kTolerance);
                Assert.AreEqual(0.5, readPath.Opacity, 1e-4);
                Assert.AreEqual(10.5, readBack.Metadata.Width, kTolerance);
                Assert.AreEqual(20.25, readBack.Metadata.Height, kTolerance);
            });
        }

        [TestMethod]
        public void WriteSvgTo_PathWithNoId_WritesItWithoutOne ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path fill=""#FF0000"" d=""M0,0 L10,10""/></svg>");
                SvgTreeElement readPath = RoundTrip(source).Root.Children.Single();
                Assert.IsNull(readPath.Id, "A path the document gave no id still has none");
                Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), SolidColorOf(readPath.FillBrush));
            });
        }

        [TestMethod]
        public void WriteSvgTo_PathUnderATransform_KeepsItsTransform ()
        {
            StaTestThread.Run(() =>
            {
                // The svg is the size the scaled square draws at, so the viewBox WriteSvgTo writes reads back as no scale
                SvgSource source = Load($@"<svg id=""doc"" width=""20"" height=""10"" {kSvgNamespace}><g id=""wide"" transform=""scale(2,1)""><path id=""a"" d=""M0,0 L10,0 L10,10 L0,10 Z""/></g></svg>");
                SvgTreeElement readBack = TreeTraversal<SvgTreeElement>.All(RoundTrip(source).Root).Single(e => e.Data != null);
                Assert.AreEqual(new Rect(0, 0, 20, 10), readBack.Data.Bounds, "The square comes back stretched twice as wide, as it was drawn");
            });
        }

        [TestMethod]
        public void WriteSvgTo_TranslucentFill_KeepsItsAlpha ()
        {
            StaTestThread.Run(() =>
            {
                foreach (byte alpha in new byte[] { 0x80, 0x01, 0xFE, 0x00 })
                {
                    SvgTreeElement path = LoadPath($"fill:#{alpha:X2}FF0000");
                    SvgTreeElement readPath = RoundTrip(new SvgSource(path.Parent, new SvgMetadata("doc", 10, 10))).Root.Children.Single();
                    Assert.AreEqual(Color.FromArgb(alpha, 0xFF, 0, 0), SolidColorOf(readPath.FillBrush), $"Alpha {alpha} survives being written");
                }
            });
        }

        [TestMethod]
        public void WriteSvgTo_GradientStroke_KeepsItsStopOffsets ()
        {
            StaTestThread.Run(() =>
            {
                SvgTreeElement path = LoadPath("stroke:linear-gradient(90deg, #FF0000 0%, #00FF00 25%, #0000FF 100%)");
                SvgTreeElement readPath = RoundTrip(new SvgSource(path.Parent, new SvgMetadata("doc", 10, 10))).Root.Children.Single();
                Assert.IsInstanceOfType(readPath.StrokeBrush, typeof(LinearGradientBrush));
                CollectionAssert.AreEqual(new[] { 0.0, 0.25, 1.0 }, ((LinearGradientBrush)readPath.StrokeBrush).GradientStops.Select(s => Math.Round(s.Offset, 6)).ToArray());
            });
        }

        [TestMethod]
        public void WriteSvgTo_StrokeUnderAScale_KeepsItsWidthHoweverOftenItIsSaved ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g transform=""scale(3)""><path id=""a"" stroke=""#000000"" stroke-width=""2"" d=""M0,0 L1,1""/></g></svg>");
                Assert.AreEqual(6.0, Find(source, "a").StrokeWidth, kTolerance);
                Assert.AreEqual(6.0, Find(RoundTrip(source), "a").StrokeWidth, 1e-6);
                Assert.AreEqual(6.0, Find(RoundTrip(RoundTrip(source)), "a").StrokeWidth, 1e-6);
            });
        }

        [TestMethod]
        public void WriteSvgTo_StrokeWidthOfZero_StaysZero ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" stroke=""#0000FF"" stroke-width=""0"" d=""M0,0 L10,10""/></svg>");
                Assert.AreEqual(0.0, Find(RoundTrip(source), "a").StrokeWidth, kTolerance);
            });
        }

        [TestMethod]
        public void WriteSvgTo_DrawingWithPadding_KeepsItsPadding ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource icon = Load($@"<svg id=""icon"" width=""24"" height=""24"" viewBox=""0 0 24 24"" {kSvgNamespace}><rect id=""r"" x=""6"" y=""6"" width=""12"" height=""12""/></svg>");
                AssertRect(new Rect(6, 6, 12, 12), Find(RoundTrip(icon), "r").Data.Bounds);

                SvgSource scaled = Load($@"<svg id=""icon"" width=""48"" height=""100"" viewBox=""0 0 24 24"" {kSvgNamespace}><rect id=""r"" x=""6"" y=""6"" width=""12"" height=""12""/></svg>");
                AssertRect(new Rect(12, 38, 24, 24), Find(scaled, "r").Data.Bounds);
                AssertRect(new Rect(12, 38, 24, 24), Find(RoundTrip(scaled), "r").Data.Bounds);
            });
        }

        [TestMethod]
        public void WriteSvgTo_DrawingMissingAWidthOrHeight_StaysWhereItWas ()
        {
            StaTestThread.Run(() =>
            {
                foreach (string size in new[] { "", @"viewBox=""5 5 20 10""", @"width=""200"" viewBox=""0 0 20 10""", @"height=""30""" })
                {
                    SvgSource source = Load($@"<svg id=""doc"" {size} {kSvgNamespace}><rect id=""r"" x=""6"" y=""7"" width=""3"" height=""2""/></svg>");
                    SvgSource readBack = RoundTrip(source);
                    AssertRect(Find(source, "r").Data.Bounds, Find(readBack, "r").Data.Bounds, $"With [{size}]");
                    Assert.AreEqual(source.Metadata.Width, readBack.Metadata.Width, $"With [{size}]");
                    Assert.AreEqual(source.Metadata.Height, readBack.Metadata.Height, $"With [{size}]");
                }

                Assert.IsFalse(Written(Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/></svg>")).Contains("NaN"), "No size is written as none");
            });
        }

        [TestMethod]
        public void WriteSvgTo_GradientStroke_KeepsItsDirectionCenterAndRadius ()
        {
            StaTestThread.Run(() =>
            {
                foreach (string angle in new[] { "0", "30", "90", "180", "225" })
                {
                    SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" stroke=""linear-gradient({angle}deg, #FF0000 0%, #0000FF 100%)"" d=""M0,0 L10,10""/></svg>");
                    var before = (LinearGradientBrush)Find(source, "a").StrokeBrush;
                    var after = (LinearGradientBrush)Find(RoundTrip(source), "a").StrokeBrush;
                    AssertPoint(before.StartPoint, after.StartPoint);
                    AssertPoint(before.EndPoint, after.EndPoint);
                }

                SvgSource radial = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" stroke=""radial-gradient(ellipse 30% 20% at 25% 75%, #FF0000 0%, #0000FF 100%)"" d=""M0,0 L10,10""/></svg>");
                var readBack = (RadialGradientBrush)Find(RoundTrip(radial), "a").StrokeBrush;
                AssertPoint(new Point(0.25, 0.75), readBack.GradientOrigin);
                Assert.AreEqual(0.3, readBack.RadiusX, 1e-6);
                Assert.AreEqual(0.2, readBack.RadiusY, 1e-6);
            });
        }

        [TestMethod]
        public void WriteSvgTo_FillRule_ReadsBackTheSame ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""whole"" d=""{kOverlappingSquares}""/><path id=""cut"" fill-rule=""evenodd"" d=""{kOverlappingSquares}""/></svg>");
                SvgSource readBack = RoundTrip(source);
                Assert.IsTrue(Find(readBack, "whole").Data.FillContains(new Point(7, 7)));
                Assert.IsFalse(Find(readBack, "cut").Data.FillContains(new Point(7, 7)));
                Assert.IsFalse(Written(source).Contains("d=\"F"), "XAML's fill rule prefix is not svg path data");
            });
        }

        [TestMethod]
        public void WriteSvgTo_NewFile_MakesIt ()
        {
            StaTestThread.Run(() => WithScratchFolder(folder =>
            {
                string path = Path.Combine(folder, "new.svg");
                SvgSerialization.WriteSvgTo(Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/></svg>"), path);
                Assert.IsNotNull(Find(SvgSerialization.LoadSvg(path), "a"));
            }));
        }

        [TestMethod]
        public void WriteSvgTo_ExistingFile_IsReplacedWhole ()
        {
            StaTestThread.Run(() => WithScratchFolder(folder =>
            {
                string path = Path.Combine(folder, "drawing.svg");
                File.WriteAllText(path, $@"<svg id=""doc"" {kSvgNamespace}><!-- {new string('x', 4000)} --><path id=""old"" d=""M0,0 L1,1""/></svg>");
                SvgSerialization.WriteSvgTo(Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""new"" d=""M0,0 L1,1""/></svg>"), path);

                SvgSource saved = SvgSerialization.LoadSvg(path);
                Assert.IsNotNull(Find(saved, "new"));
                Assert.IsNull(Find(saved, "old"));
                Assert.AreEqual(1, Directory.GetFiles(folder).Length, "Nothing the save made on the way is left beside it");
            }));
        }

        [TestMethod]
        public void WriteSvgTo_DrawingWithNoPaths_LeavesTheFileAsItWas ()
        {
            StaTestThread.Run(() => WithScratchFolder(folder =>
            {
                string path = Path.Combine(folder, "words.svg");
                string words = $@"<svg id=""doc"" {kSvgNamespace}><text x=""1"" y=""2"">Only words</text></svg>";
                File.WriteAllText(path, words);
                SvgSource source = SvgSerialization.LoadSvg(path);

                // Text is not kept in the tree, so a save of this one would lose it
                Assert.ThrowsExactly<InvalidOperationException>(() => SvgSerialization.WriteSvgTo(source, path));
                Assert.AreEqual(words, File.ReadAllText(path));
                Assert.AreEqual(1, Directory.GetFiles(folder).Length);
            }));
        }

        [TestMethod]
        public void ConvertPathToSvg_Written_KeepsItsPath ()
        {
            StaTestThread.Run(() =>
            {
                foreach (Geometry data in new[] { Geometry.Parse("M0,0 L10,10 L0,10 Z"), new RectangleGeometry(new Rect(2, 3, 4, 5)) })
                {
                    var path = new System.Windows.Shapes.Path { Data = data, Fill = Brushes.Red };
                    SvgTreeElement readBack = TreeTraversal<SvgTreeElement>.All(RoundTrip(SvgSerialization.ConvertPathToSvg(path)).Root).SingleOrDefault(e => e.Data != null);
                    Assert.IsNotNull(readBack, $"A {data.GetType().Name} is written");
                    AssertRect(data.Bounds, readBack.Data.Bounds);
                    Assert.AreEqual(Colors.Red, SolidColorOf(readBack.FillBrush));
                }
            });
        }

        [TestMethod]
        public void WriteSvgTo_TreeBuiltByHand_KeepsEveryPathWhereItsTransformsPutIt ()
        {
            StaTestThread.Run(() =>
            {
                var root = new SvgTreeElement("root", new RectangleGeometry(new Rect(0, 0, 1, 1)), Brushes.Red, 0.0, null) { LocalTransform = new TranslateTransform(100, 0) };
                var under = new SvgTreeElement("under", new RectangleGeometry(new Rect(0, 0, 2, 2)), Brushes.Red, 0.0, null) { LocalTransform = new ScaleTransform(2, 2) };
                var group = new SvgTreeElement("group", new TranslateTransform(0, 50));
                var inGroup = new SvgTreeElement("inGroup", new RectangleGeometry(new Rect(0, 0, 3, 3)), Brushes.Red, 0.0, null);
                root.InsertChild(0, under);
                root.InsertChild(1, group);
                group.InsertChild(0, inGroup);

                SvgSource readBack = RoundTrip(new SvgSource(root, new SvgMetadata("doc", 200, 200)));
                AssertRect(new Rect(100, 0, 1, 1), Find(readBack, "root").Data.Bounds);
                AssertRect(new Rect(100, 0, 4, 4), Find(readBack, "under").Data.Bounds);
                AssertRect(new Rect(100, 50, 3, 3), Find(readBack, "inGroup").Data.Bounds);
            });
        }

        // ===========[ Files the 2.4.1 package saved ]===================================

        [TestMethod]
        public void LoadSvg_FilesSavedByAnEarlierVersion_StillLoad ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource icon = Load(kSavedIcon);
                Assert.AreEqual(24.0, icon.Metadata.Width, kTolerance);
                AssertRect(new Rect(0, 0, 24, 24), Find(icon, "r").Data.Bounds);

                // That version wrote the size of an svg that gave none as NaNpx
                SvgSource scaled = Load(kSavedScaledStroke);
                Assert.IsTrue(double.IsNaN(scaled.Metadata.Width));
                AssertRect(new Rect(0, 0, 3, 3), Find(scaled, "a").Data.Bounds);
                Assert.AreEqual(18.0, Find(scaled, "a").StrokeWidth, 1e-6);

                SvgTreeElement gradient = Find(Load(kSavedGradientStroke), "a");
                Assert.IsNull(gradient.FillBrush);
                Assert.AreEqual(2, ((LinearGradientBrush)gradient.StrokeBrush).GradientStops.Count);

                SvgSource curves = Load(kSavedCurves);
                Assert.AreEqual(Color.FromArgb(0x80, 0xFF, 0, 0), SolidColorOf(Find(curves, "c").FillBrush));
                Assert.AreEqual(0.5, Find(curves, "q").Opacity, kTolerance);

                // XAML's fill rule prefix, which it wrote for a nonzero geometry an app had made itself
                Assert.AreEqual(new Rect(0, 0, 15, 15), Find(Load(kSavedFillRulePrefix), "a").Data.Bounds);
            });
        }

        // ===========[ Copies ]===================================

        [TestMethod]
        public void SvgSource_Clone_CopiesTheDrawing ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" width=""10"" {kSvgNamespace}><path id=""a"" opacity=""0.5"" fill=""#FF0000"" d=""M0,0 L1,1""/></svg>");
                foreach (SvgSource copy in new[] { (SvgSource)source.Clone(), (SvgSource)source.CloneCurrentValue(), (SvgSource)source.GetAsFrozen(), (SvgSource)source.GetCurrentValueAsFrozen() })
                {
                    Assert.AreEqual(10.0, copy.Metadata.Width, kTolerance);
                    SvgTreeElement copied = Find(copy, "a");
                    Assert.AreEqual(0.5, copied.Opacity, kTolerance);
                    Assert.IsNotNull(copied.Data);

                    copied.FillBrush = Brushes.Blue;
                    Assert.AreEqual(Colors.Red, SolidColorOf(Find(source, "a").FillBrush), "Recoloring the copy leaves the original alone");
                }

                Assert.IsNull(((SvgSource)new SvgSource().Clone()).Root, "One with nothing in it copies to another");
            });
        }

        [TestMethod]
        public void SvgTreeElement_Duplicate_KeepsOpacityAndTransform ()
        {
            StaTestThread.Run(() =>
            {
                var group = new SvgTreeElement("group", new TranslateTransform(10, 0)) { Opacity = 0.5 };
                group.InsertChild(0, new SvgTreeElement("a", Geometry.Parse("M0,0 L1,1"), Brushes.Red, 2.0, Brushes.Blue, 0.25));

                SvgTreeElement copy = group.Duplicate();
                Assert.AreEqual(0.5, copy.Opacity, kTolerance);
                Assert.AreSame(group.LocalTransform, copy.LocalTransform);
                Assert.AreEqual(0.25, copy.Children.Single().Opacity, kTolerance);
            });
        }

        // ===========[ The Svg control ]===================================

        [TestMethod]
        public void Svg_ControlsLetGoOf_AreNotKeptByTheSourceTheyShared ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/></svg>");
                // More than one control, since WPF itself keeps the only owner of a Freezable that isn't frozen (as it does a
                //  Border's on a brush), and lets go of it once there is another
                WeakReference[] items = _ShowAndLetGo(source, 10);
                for (int pass = 0; pass < 2; ++pass)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }

                Assert.AreEqual(0, items.Count(i => i.IsAlive), "A source outlives the controls that show it, so it can't hold what they made");
                GC.KeepAlive(source);
            });

            [MethodImpl(MethodImplOptions.NoInlining)]
            static WeakReference[] _ShowAndLetGo (SvgSource source, int controlCount)
            {
                return Enumerable.Range(0, controlCount).Select(_ => new WeakReference(new Svg { Source = source }.Items)).ToArray();
            }
        }

        [TestMethod]
        public void Svg_ItemsFollowTheSourcesElements ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/><path id=""b"" d=""M0,0 L1,1""/></svg>");
                var svg = new Svg { Source = source };
                CollectionAssert.AreEqual(new[] { "doc", "a", "b" }, svg.Items.Select(i => i.Id).ToArray());

                var late = new SvgTreeElement("late", null);
                source.Root.InsertChild(1, late);
                late.InsertChild(0, new SvgTreeElement("under", null));
                CollectionAssert.AreEqual(new[] { "doc", "a", "late", "under", "b" }, svg.Items.Select(i => i.Id).ToArray(), "One added later is followed as well");

                source.Root.RemoveChild(late);
                late.InsertChild(1, new SvgTreeElement("gone", null));
                CollectionAssert.AreEqual(new[] { "doc", "a", "b" }, svg.Items.Select(i => i.Id).ToArray());
            });
        }

        [TestMethod]
        public void Svg_SourceChanged_LetsGoOfTheOldOne ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" d=""M0,0 L1,1""/></svg>");
                var svg = new Svg { Source = source };
                ObservableFlatTreeStore<SvgTreeElement> oldItems = svg.Items;
                svg.Source = null;

                source.Root.InsertChild(0, new SvgTreeElement("late", null));
                Assert.AreEqual(0, oldItems.Count, "The items it showed no longer follow the source");
            });
        }

        // ===========[ Transforms ]===================================

        [TestMethod]
        public void LoadSvg_GroupTransform_MovesTheGroupsOwnPaths ()
        {
            StaTestThread.Run(() =>
            {
                AssertPoint(new Point(11, 20), TransformOfPathIn("translate(10,20)").Transform(new Point(1, 0)));
                AssertPoint(new Point(2, 0), TransformOfPathIn("scale(2)").Transform(new Point(1, 0)));
                AssertPoint(new Point(2, 3), TransformOfPathIn("scale(2,3)").Transform(new Point(1, 1)));
                AssertPoint(new Point(0, 1), TransformOfPathIn("rotate(90)").Transform(new Point(1, 0)));
                AssertPoint(new Point(0, 1), TransformOfPathIn("rotate(90deg)").Transform(new Point(1, 0)));
            });
        }

        [TestMethod]
        public void LoadSvg_GroupTransform_LeavesTheGroupsOwnTransformEmpty ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g id=""moved"" transform=""translate(10,20)""><path id=""a"" d=""M0,0 L1,1""/></g></svg>");
                Assert.IsNull(Find(source, "moved").LocalTransform, "The group's transform reaches its paths through their geometry, so the template does not apply it twice");
            });
        }

        [TestMethod]
        public void LoadSvg_TransformList_AppliesRightToLeft ()
        {
            StaTestThread.Run(() =>
            {
                // SVG applies the last transform in a list first: translate(10,20) scale(2) scales, then moves
                AssertPoint(new Point(12, 20), TransformOfPathIn("translate(10,20) scale(2)").Transform(new Point(1, 0)));
            });
        }

        [TestMethod]
        public void LoadSvg_NestedGroupTransforms_AllApply ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}>
                    <g id=""outer"" transform=""translate(10,30)""><g id=""inner"" transform=""translate(20,40)""><path id=""a"" d=""M0,0 L1,1""/></g></g>
                </svg>");
                AssertPoint(new Point(30, 70), Find(source, "a").Data.Transform.Value.Transform(new Point(0, 0)));
            });
        }

        [TestMethod]
        public void LoadSvg_ScaleWithOneNumber_ScalesBothAxes ()
        {
            StaTestThread.Run(() =>
            {
                AssertPoint(new Point(2, 2), TransformOfPathIn("scale(2)").Transform(new Point(1, 1)));
            });
        }

        [TestMethod]
        public void LoadSvg_TransformArgumentsSeparatedBySpaces_Read ()
        {
            StaTestThread.Run(() =>
            {
                AssertPoint(new Point(10, 20), TransformOfPathIn("translate(10 20)").Transform(new Point(0, 0)));
                AssertPoint(new Point(2, 3), TransformOfPathIn("scale(2 3)").Transform(new Point(1, 1)));
            });
        }

        [TestMethod]
        public void LoadSvg_MatrixTransform_Applies ()
        {
            StaTestThread.Run(() =>
            {
                AssertPoint(new Point(11, 20), TransformOfPathIn("matrix(1,0,0,1,10,20)").Transform(new Point(1, 0)));
                AssertPoint(new Point(2, 3), TransformOfPathIn("matrix(2 0 0 3 0 0)").Transform(new Point(1, 1)));
            });
        }

        [TestMethod]
        public void LoadSvg_SkewXAndSkewY_Apply ()
        {
            StaTestThread.Run(() =>
            {
                AssertPoint(new Point(1, 1), TransformOfPathIn("skewX(45)").Transform(new Point(0, 1)));
                AssertPoint(new Point(1, 1), TransformOfPathIn("skewY(45)").Transform(new Point(1, 0)));
            });
        }

        [TestMethod]
        public void LoadSvg_RotateAboutAPoint_Applies ()
        {
            StaTestThread.Run(() =>
            {
                // A quarter turn about (10,10) carries (10,0), above the center, round to its right
                AssertPoint(new Point(20, 10), TransformOfPathIn("rotate(90 10 10)").Transform(new Point(10, 0)));
            });
        }

        [TestMethod]
        public void LoadSvg_PathTransform_Applies ()
        {
            StaTestThread.Run(() =>
            {
                SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""a"" transform=""translate(30,40)"" d=""M0,0 L1,1""/></svg>");
                AssertPoint(new Point(30, 40), Find(source, "a").Data.Transform.Value.Transform(new Point(0, 0)));
            });
        }

        // ===========[ Transforms of a tree built by hand ]===================================

        [TestMethod]
        public void FinalTransform_NestedElements_AppliesTheInnerTransformFirst ()
        {
            StaTestThread.Run(() =>
            {
                var outer = new SvgTreeElement("outer", new ScaleTransform(2, 2));
                var inner = new SvgTreeElement("inner", new TranslateTransform(10, 0));
                outer.InsertChild(0, inner);
                AssertPoint(new Point(20, 0), inner.FinalTransform.Value.Transform(new Point(0, 0)));
            });
        }

        [TestMethod]
        public void FinalTransform_TransformOrParentChangedAfterItWasRead_IsWorkedOutAgain ()
        {
            StaTestThread.Run(() =>
            {
                var outer = new SvgTreeElement("outer", new ScaleTransform(2, 2));
                var middle = new SvgTreeElement("middle", null);
                var inner = new SvgTreeElement("inner", new TranslateTransform(10, 0));
                middle.InsertChild(0, inner);
                AssertPoint(new Point(10, 0), _Origin(inner));

                int timesTold = 0;
                inner.PropertyChanged += (s, e) => timesTold += e.PropertyName == nameof(SvgTreeElement.FinalTransform) ? 1 : 0;

                inner.LocalTransform = new TranslateTransform(5, 0);
                AssertPoint(new Point(5, 0), _Origin(inner));
                Assert.AreEqual(1, timesTold);

                outer.InsertChild(0, middle);
                AssertPoint(new Point(10, 0), _Origin(inner));
                Assert.AreEqual(2, timesTold, "What is under a moved element moves with it");

                outer.LocalTransform = new ScaleTransform(3, 3);
                AssertPoint(new Point(15, 0), _Origin(inner));

                outer.RemoveChild(middle);
                middle.Parent = null;
                AssertPoint(new Point(5, 0), _Origin(inner));
            });

            static Point _Origin (SvgTreeElement element) => element.FinalTransform.Value.Transform(new Point(0, 0));
        }

        // ===========[ Helpers ]===================================

        private static SvgSource Load (string svgText)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svgText));
            return SvgSerialization.LoadSvg(stream);
        }

        private static SvgSource RoundTrip (SvgSource source)
        {
            using var written = new MemoryStream();
            SvgSerialization.WriteSvgTo(source, written);
            written.Position = 0;
            return SvgSerialization.LoadSvg(written);
        }

        private static string Written (SvgSource source)
        {
            using var written = new MemoryStream();
            SvgSerialization.WriteSvgTo(source, written);
            return Encoding.UTF8.GetString(written.ToArray());
        }

        private static void WithScratchFolder (Action<string> body)
        {
            string folder = Path.Combine(AppContext.BaseDirectory, $"svg-{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);
            try
            {
                body(folder);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        private static SvgTreeElement LoadPath (string style)
        {
            string styleAttribute = style == null ? string.Empty : $@" style=""{style}""";
            SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><path id=""target""{styleAttribute} d=""M0,0 L10,10""/></svg>");
            return Find(source, "target");
        }

        private static Matrix TransformOfPathIn (string groupTransform)
        {
            SvgSource source = Load($@"<svg id=""doc"" {kSvgNamespace}><g id=""moved"" transform=""{groupTransform}""><path id=""target"" d=""M0,0 L1,1""/></g></svg>");
            Transform transform = Find(source, "target").Data.Transform;
            Assert.IsNotNull(transform, $"'{groupTransform}' reaches the path");
            return transform.Value;
        }

        private static SvgTreeElement Find (SvgSource source, string id)
        {
            return TreeTraversal<SvgTreeElement>.All(source.Root).FirstOrDefault(e => e.Id == id);
        }

        private static Color SolidColorOf (Brush brush)
        {
            Assert.IsInstanceOfType(brush, typeof(SolidColorBrush));
            return ((SolidColorBrush)brush).Color;
        }

        private static void AssertPoint (Point expected, Point actual)
        {
            Assert.AreEqual(expected.X, actual.X, 1e-6, $"x of {actual}");
            Assert.AreEqual(expected.Y, actual.Y, 1e-6, $"y of {actual}");
        }

        private static void AssertRect (Rect expected, Rect actual, string message = "")
        {
            Assert.AreEqual(expected.X, actual.X, 1e-6, $"x of {actual}, not {expected}. {message}");
            Assert.AreEqual(expected.Y, actual.Y, 1e-6, $"y of {actual}, not {expected}. {message}");
            Assert.AreEqual(expected.Width, actual.Width, 1e-6, $"Width of {actual}, not {expected}. {message}");
            Assert.AreEqual(expected.Height, actual.Height, 1e-6, $"Height of {actual}, not {expected}. {message}");
        }
    }
}
