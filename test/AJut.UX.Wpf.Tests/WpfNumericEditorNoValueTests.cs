namespace AJut.UX.Tests
{
    using System.Collections.Generic;
    using System.Windows;
    using System.Windows.Controls;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WPF NumericEditor finishing an edit, as it does when focus leaves it, with no value to compare. WPF objects need an
    /// STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfNumericEditorNoValueTests
    {
        [TestMethod]
        public void WpfNumericEditor_EditFinishedWithNoValue_ReportsTheChangeOnce ()
        {
            StaTestThread.Run(() =>
            {
                var editor = new NumericEditor { Value = 5 };
                var host = new Grid();
                host.Children.Add(editor);
                host.Measure(new Size(200, 50));
                host.Arrange(new Rect(0, 0, 200, 50));
                host.UpdateLayout();
                editor.PerformTextUpdate();

                var edits = new List<UserEditAppliedEventArgs>();
                editor.UserEditComplete += (s, e) => edits.Add(e);
                editor.Value = null;

                Assert.IsTrue(editor.PerformTextUpdate());
                Assert.IsFalse(editor.PerformTextUpdate(), "Nothing changed since");
                Assert.AreEqual(1, edits.Count);
                Assert.AreEqual(5, edits[0].OldValue);
                Assert.IsNull(edits[0].NewValue);
            });
        }
    }
}
