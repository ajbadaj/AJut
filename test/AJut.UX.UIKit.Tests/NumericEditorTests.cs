namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using UIKit;

    /// <summary>
    /// The UIKit NumericEditor's own part of a number and its limits. The editing rules are AJut.UX's NumericEditorController,
    /// tested headless there.
    /// </summary>
    [TestClass]
    public class NumericEditorTests
    {
        // A form that goes from one object to the next sets the value, and then the limits that go with it
        [TestMethod]
        public void NumericEditor_LimitChangedAfterTheValue_ShowsTheValueUnderTheNewLimit ()
        {
            var editor = new NumericEditor { Maximum = 100, Value = 500.0 };
            int valueChanges = 0;
            editor.AddTarget(_OnValueChanged, UIControlEvent.ValueChanged);

            editor.Maximum = 1000;
            Assert.AreEqual("500", editor.TextField.Text);

            editor.Value = -5.0;
            editor.Minimum = 0;
            Assert.AreEqual("0", editor.TextField.Text);
            editor.Minimum = -10;
            Assert.AreEqual("-5", editor.TextField.Text);

            editor.RemoveTarget(_OnValueChanged, UIControlEvent.ValueChanged);
            Assert.AreEqual(-5.0, editor.Value, "A limit changes what shows, not the value");
            Assert.AreEqual(0, valueChanges);

            void _OnValueChanged (object sender, EventArgs e) => ++valueChanges;
        }

        // An app can work its limits out again on every change, and then a number is typed under them
        [TestMethod]
        public void NumericEditor_SameLimitSetWhileTyping_LeavesTheTextAsTyped ()
        {
            var editor = new NumericEditor { Minimum = 0, Maximum = 100, Value = 5.0 };
            using (TestHost.Attach(editor))
            {
                editor.TextField.Text = "1.";
                editor.TextField.SendActionForControlEvents(UIControlEvent.EditingChanged);

                editor.Minimum = 0;
                editor.Maximum = 100;

                Assert.AreEqual("1.", editor.TextField.Text);
            }
        }

        [TestMethod]
        public void NumericEditor_LimitSetWithNoValue_LeavesTheFieldAsItWas ()
        {
            var editor = new NumericEditor();
            string before = editor.TextField.Text;

            editor.Minimum = 5;
            editor.Maximum = 10;

            Assert.IsNull(editor.Value);
            Assert.AreEqual(before, editor.TextField.Text);
        }
    }
}
