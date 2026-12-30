namespace AJut.UX.WinUI3.Tests
{
    using System.Collections.Generic;
    using AJut.UX.Converters;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>What a <see cref="StringSwitchConverter{T}"/> gives for a string it has a case for, and for none at all</summary>
    [TestClass]
    public class StringSwitchConverterTests
    {
        [TestMethod]
        public void Convert_NullString_GivesTheDefault ()
        {
            // What a binding hands over before its source has a value
            object converted = XamlTestThread.Run(() => MakeSwitch().Convert(null, typeof(string), null, ""));

            Assert.AreEqual("other", converted);
        }

        [TestMethod]
        public void Convert_StringWithACase_GivesThatCase ()
        {
            object converted = XamlTestThread.Run(() => MakeSwitch().Convert("Busy", typeof(string), null, ""));

            Assert.AreEqual("red", converted);
        }

        // ===========[ Helper Methods ]===================================
        private static StringToStringSwitch MakeSwitch ()
        {
            return new StringToStringSwitch { Cases = new Dictionary<string, string> { { "Busy", "red" } } };
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed partial class StringToStringSwitch : StringSwitchConverter<string>
        {
            public StringToStringSwitch () : base("other") { }
        }
    }
}
