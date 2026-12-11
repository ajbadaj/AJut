namespace AJut.UX.Tests
{
    using System.Globalization;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What a WPF <see cref="AJutToolbar"/> measures: the least size of its items, how a label-only item shrinks, and the
    /// bar's own minimum. Each bar is laid out for real, in a Grid measured and arranged at a given size, so its items are
    /// templated and measured; nothing is shown. WPF objects need an STA thread, so each test runs on one.
    /// </summary>
    [TestClass]
    public class WpfAJutToolbarLayoutTests
    {
        // Large enough that a bar given it shows every item at full size
        private const double kRoomy = 2000.0;

        // A Segoe Fluent Icons glyph, so an item has an icon
        private const string kGlyphIcon = "\uE8A3";

        [TestMethod]
        public void WpfMeasure_EveryItem_IsAtLeastMinItemSize ()
        {
            StaTestThread.Run(() =>
            {
                var labelOnly = new AJutToolbarButton { Label = "A" };
                var withIcon = new AJutToolbarButton { Label = "A", Icon = kGlyphIcon };
                AJutToolbar toolbar = BuildToolbar(labelOnly, withIcon);
                toolbar.MinItemSize = 60;
                LayOut(toolbar, kRoomy, kRoomy);

                foreach (AJutToolbarButton item in new[] { labelOnly, withIcon })
                {
                    AJutToolbarItemCore core = Core(item);
                    Assert.AreEqual(60.0, core.FullLength, 0.001, $"{Describe(item)} with its label");
                    Assert.AreEqual(60.0, core.SmallLength, 0.001, $"{Describe(item)} small");
                    Assert.AreEqual(60.0, core.SmallThickness, 0.001, $"{Describe(item)} across");
                }
            });
        }

        [TestMethod]
        public void WpfMeasure_LabelOnlyItemSmall_ShrinksToMinItemSize_UnlessItsInitialsNeedMore ()
        {
            StaTestThread.Run(() =>
            {
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbar toolbar = BuildToolbar(resetZoom);
                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Clip;
                LayOut(toolbar, kRoomy, kRoomy);
                Assert.AreEqual(toolbar.MinItemSize, Core(resetZoom).SmallLength, 0.001, "Cut off, the label fits whatever room there is");
                Assert.IsTrue(Core(resetZoom).FullLength > Core(resetZoom).SmallLength);

                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;
                resetZoom.Initials = "RESET";
                LayOut(toolbar, kRoomy, kRoomy);
                Assert.IsTrue(Core(resetZoom).SmallLength > toolbar.MinItemSize, "Initials that need more room widen the item");
            });
        }

        [TestMethod]
        public void WpfMeasure_LabelOnlyItemEllipsis_KeepsItsFirstLetter ()
        {
            // An ellipsis alone reads as the overflow button's, so a trimmed label always keeps its first letter, whatever
            //  room MinItemSize leaves. Cut off instead, nothing of the label is kept, so the two differ by "R..." exactly.
            StaTestThread.Run(() =>
            {
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbar toolbar = BuildToolbar(resetZoom);
                toolbar.MinItemSize = 1;
                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Clip;
                LayOut(toolbar, kRoomy, kRoomy);
                double clippedWidth = Core(resetZoom).SmallLength;

                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Ellipsis;
                LayOut(toolbar, kRoomy, kRoomy);

                Assert.AreEqual(TextWidth(LabelPart(resetZoom), "R\u2026"), Core(resetZoom).SmallLength - clippedWidth, 0.5);
            });
        }

        [TestMethod]
        public void WpfIsSmall_LabelOnlyItem_ShowsItsInitials_OrItsOwn_WithItsLabelAsTooltip ()
        {
            StaTestThread.Run(() =>
            {
                var copy = new AJutToolbarButton { Label = "Copy" };
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbar toolbar = BuildToolbar(copy, resetZoom);
                LayOut(toolbar, kRoomy, kRoomy);

                // Room for both small and nothing hidden
                LayOut(toolbar, Core(copy).SmallLength + Core(resetZoom).SmallLength + Insets(toolbar).Width, kRoomy);
                Assert.IsTrue(resetZoom.IsSmall);
                Assert.AreEqual("RZ", LabelPart(resetZoom).Text);
                Assert.AreEqual("Reset zoom", resetZoom.ToolTip, "The shrunk label's whole text is its tooltip");

                resetZoom.Initials = "Rz";
                Assert.AreEqual("Rz", LabelPart(resetZoom).Text, "The item's own initials win over the ones worked out from its label");
            });
        }

        [TestMethod]
        public void WpfLayOut_VerticalBar_TrimsALabelOnlyItemsLabelToTheBarsWidth ()
        {
            StaTestThread.Run(() =>
            {
                var zoomIn = new AJutToolbarButton { Label = "Zoom in", Icon = kGlyphIcon };
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbar toolbar = BuildToolbar(zoomIn, resetZoom);
                toolbar.Orientation = Orientation.Vertical;
                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Ellipsis;
                LayOut(toolbar, kRoomy, kRoomy);

                // Wider than its smallest look by plenty, and narrower than Reset zoom's whole label
                double barWidth = Core(resetZoom).SmallThickness + 20.0;
                Assert.IsTrue(barWidth < Core(resetZoom).FullWidth, "The test's bar must be too narrow for the whole label");
                LayOut(toolbar, barWidth + Insets(toolbar).Width, kRoomy);

                TextBlock label = LabelPart(resetZoom);
                double labelRight = label.TranslatePoint(new Point(label.ActualWidth, 0), resetZoom).X;
                Assert.IsTrue(resetZoom.IsSmall);
                Assert.AreEqual("Reset zoom", label.Text, "Trimmed to fit, not swapped for less");
                Assert.IsTrue(label.ActualWidth > TextWidth(label, "R\u2026") + 10.0, "The label takes the bar's width, not only its least");
                Assert.IsTrue(labelRight <= resetZoom.ActualWidth - resetZoom.Padding.Right + 0.5, "The label stops at the item's padding");
            });
        }

        [TestMethod]
        public void WpfMeasuredMinimumSize_VerticalBar_IsItsSmallestLook_NotALabelOnlyItemsFullLabel ()
        {
            StaTestThread.Run(() =>
            {
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "Zoom in", Icon = kGlyphIcon }, resetZoom);
                toolbar.Orientation = Orientation.Vertical;
                LayOut(toolbar, kRoomy, kRoomy);

                double widestSmall = toolbar.Items.Max(item => Core(item).SmallThickness);
                Assert.AreEqual(widestSmall + Insets(toolbar).Width, toolbar.MeasuredMinimumSize.Width, 0.001);
                Assert.IsTrue(toolbar.MeasuredMinimumSize.Width < Core(resetZoom).FullWidth, "The bar can narrow past a label-only item's whole label, which shrinks");
            });
        }

        [TestMethod]
        public void WpfMeasuredMinimumSize_HorizontalBar_IsItsTallestItemAcross_AndItsOverflowButtonAlong ()
        {
            StaTestThread.Run(() =>
            {
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "Cut" }, new AJutToolbarButton { Label = "Paste" });
                LayOut(toolbar, kRoomy, kRoomy);

                double tallest = toolbar.Items.Max(item => Core(item).SmallThickness);
                Assert.AreEqual(tallest + Insets(toolbar).Height, toolbar.MeasuredMinimumSize.Height, 0.001, "As tall as its tallest item");
                Assert.IsTrue(tallest >= toolbar.MinItemSize);
                // Along, only the overflow button is left once everything hides, and it is at least MinItemSize too
                double along = toolbar.MeasuredMinimumSize.Width - Insets(toolbar).Width;
                Assert.IsTrue(along >= toolbar.MinItemSize, "The overflow button is at least MinItemSize");
                Assert.IsTrue(along < toolbar.Items.Sum(item => Core(item).SmallLength), "As long as its overflow button, everything else hidden");
            });
        }

        // ===========[ Helpers ]===================================
        private static AJutToolbar BuildToolbar (params FrameworkElement[] items)
        {
            var toolbar = new AJutToolbar { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            foreach (FrameworkElement item in items)
            {
                toolbar.Items.Add(item);
            }

            return toolbar;
        }

        // Lays the bar out in a Grid of the given size, which offers the bar that much room
        private static void LayOut (AJutToolbar toolbar, double width, double height)
        {
            if (toolbar.Parent is not Grid host)
            {
                host = new Grid();
                host.Children.Add(toolbar);
            }

            var size = new Size(width, height);
            host.Measure(size);
            host.Arrange(new Rect(size));
            host.UpdateLayout();
        }

        private static AJutToolbarItemCore Core (FrameworkElement item) => ((IAJutToolbarItem)item).ToolbarItemCore;

        private static Size Insets (AJutToolbar toolbar)
        {
            Thickness border = toolbar.BorderThickness;
            Thickness padding = toolbar.Padding;
            return new Size(border.Left + border.Right + padding.Left + padding.Right, border.Top + border.Bottom + padding.Top + padding.Bottom);
        }

        private static TextBlock LabelPart (Control item) => (TextBlock)item.Template.FindName(AJutToolbarItemCore.kLabelPart, item);

        private static double TextWidth (TextBlock label, string text)
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch),
                label.FontSize,
                Brushes.Black,
                VisualTreeHelper.GetDpi(label).PixelsPerDip
            );
            return formatted.WidthIncludingTrailingWhitespace;
        }

        private static string Describe (AJutToolbarButton item) => item.Icon == null ? "A label-only item" : "An item with an icon";
    }
}
