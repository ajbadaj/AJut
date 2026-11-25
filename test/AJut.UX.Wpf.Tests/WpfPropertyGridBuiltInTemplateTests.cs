namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Windows;
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The rows a WPF PropertyGrid builds itself for the Nullable, List, DateTime and DateTime? editors when it has no
    /// template of its own registered for them. The selector is made in code with no application resources around it, and
    /// nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfPropertyGridBuiltInTemplateTests
    {
        [TestMethod]
        public void WpfPropertyGrid_BuiltInNullableRow_IsANullableEditor ()
        {
            StaTestThread.Run(() =>
            {
                PropertyEditTarget target = TargetFor(nameof(Source.Count));
                Assert.AreEqual(PropertyGridRowRules.kNullableEditorKey, target.Editor);

                object row = SelectTemplate(target).LoadContent();
                Assert.IsInstanceOfType(row, typeof(NullableEditor));
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_BuiltInListRow_IsAListEditor ()
        {
            StaTestThread.Run(() =>
            {
                PropertyEditTarget target = TargetFor(nameof(Source.Tags));
                Assert.AreEqual(PropertyGridRowRules.kListEditorKey, target.Editor);

                object row = SelectTemplate(target).LoadContent();
                Assert.IsInstanceOfType(row, typeof(PropertyGridListEditor));
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_StandardDateTimeRow_IsADateEditorThatRefusesEmptyText ()
        {
            StaTestThread.Run(() =>
            {
                PropertyEditTarget target = TargetFor(nameof(Source.Started));
                var editor = (DateTimeEditIngressControl)SelectTemplate(target).LoadContent();
                Assert.IsTrue(editor.TreatEmptyAsInvalid, "A DateTime has no null to write, so empty text should be invalid");
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_StandardNullableDateTimeRow_IsADateEditorTakingTheRowWhole ()
        {
            StaTestThread.Run(() =>
            {
                PropertyEditTarget target = TargetFor(nameof(Source.Due));
                Assert.AreEqual(PropertyGridRowRules.kNullableEditorKey, target.Editor);

                // The date editor itself, not a NullableEditor wrapping one
                var editor = (DateTimeEditIngressControl)SelectTemplate(target).LoadContent();
                Assert.IsFalse(editor.TreatEmptyAsInvalid, "A DateTime? clears to null, so empty text should be allowed");
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_RegisteredTemplates_BeatTheStandardDateEditors ()
        {
            StaTestThread.Run(() =>
            {
                var mine = new DataTemplate();
                var mineNullable = new DataTemplate();
                var selector = new PropertyGridTemplateSelector();
                selector.RegisteredTemplates.Add("DateTime", mine);
                selector.RegisteredTemplates.Add("DateTime?", mineNullable);

                Assert.AreSame(mine, selector.SelectTemplate(TargetFor(nameof(Source.Started)), null));
                Assert.AreSame(mineNullable, selector.SelectTemplate(TargetFor(nameof(Source.Due)), null));
            });
        }

        // ===========[ Helpers ]===============================================
        private static PropertyEditTarget TargetFor (string propertyName)
            => PropertyEditTarget.GenerateForPropertiesOf(new Source()).First(t => t.PropertyPathTarget == propertyName);

        private static DataTemplate SelectTemplate (PropertyEditTarget target)
        {
            DataTemplate template = new PropertyGridTemplateSelector().SelectTemplate(target, null);
            Assert.IsNotNull(template, $"No built-in template for the {target.Editor} editor");
            return template;
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class Source
        {
            public int? Count { get; set; } = 3;

            public DateTime Started { get; set; } = new DateTime(2026, 11, 2);

            public DateTime? Due { get; set; }

            [PGList]
            public List<string> Tags { get; set; } = new List<string> { "alpha", "beta" };
        }
    }
}
