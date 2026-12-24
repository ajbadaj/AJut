namespace AJut.UX.Tests
{
    using System;
    using System.Collections;
    using System.Globalization;
    using System.Windows;
    using AJut.UX.Converters;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The WPF ContainsConverter compares by value, so it finds a number, an enum or a string equal to its Target</summary>
    [TestClass]
    public class WpfContainsConverterTests
    {
        [TestMethod]
        public void WpfContainsConverter_ValueEqualToTheTarget_IsFound ()
        {
            Assert.IsTrue(Contains(new[] { 1, 2, 3 }, 2));
            Assert.IsTrue(Contains(new[] { Visibility.Hidden, Visibility.Collapsed }, Visibility.Collapsed));
            Assert.IsTrue(Contains(new[] { "left", "right" }, new string("right".ToCharArray())));
        }

        [TestMethod]
        public void WpfContainsConverter_NothingEqualToTheTarget_IsNotFound ()
        {
            Assert.IsFalse(Contains(new[] { 1, 2, 3 }, 4));
            Assert.IsFalse(Contains(new[] { 1, 2, 3 }, "2"));
            Assert.IsFalse(Contains(new[] { "left", "right" }, null));
        }

        private static bool Contains (IEnumerable items, object target)
            => (bool)new ContainsConverter { Target = target }.Convert(items, typeof(bool), null, CultureInfo.InvariantCulture);
    }
}
