namespace AJut.UX.Tests
{
    using System.Windows.Controls;
    using System.Windows.Documents;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Walking up from an element WPF does not draw as a Visual, a Run in a TextBlock say, which is what a click on it reports.
    /// WPF objects need an STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfDependencyObjectXTTests
    {
        [TestMethod]
        public void WpfGetVisualParent_OfARun_IsNull ()
        {
            StaTestThread.Run(() =>
            {
                var run = new Run("Text");
                var text = new TextBlock(run);

                Assert.IsNull(run.GetVisualParent(), "A Run is never in the visual tree");
                Assert.AreSame(text, run.GetLogicalParent());
            });
        }

        [TestMethod]
        public void WpfGetFirstParentOf_FromARun_FindsWhatItsTextIsIn ()
        {
            StaTestThread.Run(() =>
            {
                var run = new Run("Text");
                var border = new Border { Child = new TextBlock(run) };

                Assert.AreSame(border, run.GetFirstParentOf<Border>(eTraversalTree.Both));
            });
        }
    }
}
