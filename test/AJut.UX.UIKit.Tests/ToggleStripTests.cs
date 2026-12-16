namespace AJut.UX.Tests
{
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using UIKit;

    [TestClass]
    public class ToggleStripTests
    {
        private static readonly string[] kSevenItems = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };

        // ===========[ Wrap ]===================================
        [TestMethod]
        public void ToggleStrip_Wrap_ItemsThatDoNotFitFlowOntoTheNextRow_NoneHidden ()
        {
            // Room for One and Two side by side, at about 55 points each, and nowhere near all seven
            const float kMaxWidth = 160f;

            ToggleStrip strip = MakeWrapStrip(isVertical: false);
            UIView host = MakeHost(strip, strip.WidthAnchor.ConstraintLessThanOrEqualTo(kMaxWidth));
            using (TestHost.Attach(host))
            {
                Settle(host);

                Assert.IsTrue(ButtonsOf(strip).All(button => !button.Hidden), "Every item stays in the strip");
                UIButton one = ButtonFor(strip, "One");
                Assert.AreEqual((double)one.Frame.Y, (double)ButtonFor(strip, "Two").Frame.Y, 0.01, "Two fits beside One, on the first row");
                Assert.IsTrue(ButtonFor(strip, "Seven").Frame.Y > one.Frame.Y, "Seven, past the first row's room, goes on a later row");
                Assert.IsTrue(strip.Frame.Width <= kMaxWidth, "The rows stay inside the strip's max width");
            }
        }

        [TestMethod]
        public void ToggleStrip_Wrap_Vertical_ItemsThatDoNotFitFlowIntoTheNextColumn ()
        {
            // Room for two buttons at their least height of 40 points, one above the other
            const float kMaxHeight = 100f;

            ToggleStrip strip = MakeWrapStrip(isVertical: true);
            UIView host = MakeHost(strip, strip.HeightAnchor.ConstraintLessThanOrEqualTo(kMaxHeight));
            using (TestHost.Attach(host))
            {
                Settle(host);

                Assert.IsTrue(ButtonsOf(strip).All(button => !button.Hidden), "Every item stays in the strip");
                UIButton one = ButtonFor(strip, "One");
                Assert.AreEqual((double)one.Frame.X, (double)ButtonFor(strip, "Two").Frame.X, 0.01, "Two fits under One, in the first column");
                Assert.IsTrue(ButtonFor(strip, "Seven").Frame.X > one.Frame.X, "Seven, past the first column's room, goes in a later column");
                Assert.IsTrue(strip.Frame.Height <= kMaxHeight, "The columns stay inside the strip's max height");
            }
        }

        // ===========[ Helper Methods ]===================================
        private static ToggleStrip MakeWrapStrip (bool isVertical)
        {
            return new ToggleStrip
            {
                Orientation = isVertical ? UILayoutConstraintAxis.Vertical : UILayoutConstraintAxis.Horizontal,
                OverflowBehavior = eToggleStripOverflow.Wrap,
                ItemsSource = kSevenItems,
            };
        }

        // The strip sits at the host's top left, sized by its items under the given limit, the way a strip under a max
        // width sits in a page
        private static UIView MakeHost (ToggleStrip strip, NSLayoutConstraint limit)
        {
            var host = new UIView();
            strip.TranslatesAutoresizingMaskIntoConstraints = false;
            host.AddSubview(strip);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                strip.LeadingAnchor.ConstraintEqualTo(host.LeadingAnchor),
                strip.TopAnchor.ConstraintEqualTo(host.TopAnchor),
                limit,
            });

            return host;
        }

        // A Wrap strip asks for a new size once it has laid out at the length it was given, so it takes a pass or two to
        // settle; a few more than that is plenty
        private static void Settle (UIView host)
        {
            const int kLayoutPasses = 5;
            for (int pass = 0; pass < kLayoutPasses; ++pass)
            {
                host.SetNeedsLayout();
                host.LayoutIfNeeded();
            }
        }

        // The item buttons, told from the strip's other buttons by their names
        private static UIButton[] ButtonsOf (ToggleStrip strip)
        {
            return TestHost.Descendants<UIButton>(strip)
                .Where(button => kSevenItems.Contains(button.Configuration?.Title))
                .ToArray();
        }

        private static UIButton ButtonFor (ToggleStrip strip, string name)
        {
            return ButtonsOf(strip).First(button => button.Configuration.Title == name);
        }
    }
}
