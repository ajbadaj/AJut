namespace AJut.Core.UnitTests
{
    using System;
    using System.Linq;
    using System.Text.RegularExpressions;
    using AJut.Text;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class StringXT_Tests
    {
        private static int g_hashcodeForTest = Environment.Is64BitProcess ? 696679732 : -274170572; // generated from string "This works well"

        [TestMethod]
        public void Extensions_GenerateStableHashCode_ProducesExpectedResults ()
        {
            Assert.AreEqual(g_hashcodeForTest, "This works well".GenerateStableHashCode());

            // Silly but still, should be fast and easy to verify
            Assert.AreNotEqual(g_hashcodeForTest, "this works well".GenerateStableHashCode());
            Assert.AreNotEqual(g_hashcodeForTest, "Txis works well".GenerateStableHashCode());
            Assert.AreNotEqual(g_hashcodeForTest, "Thisworkswell".GenerateStableHashCode());
        }

        [TestMethod]
        public void Extensions_Replace_ProducesExpectedResults()
        {
            string source = "AJ is not awesome!";
            Assert.AreEqual("AJ is super awesome!", source.Replace(6, 8, "super"));
        }


        [TestMethod]
        public void Extensions_Replace_ReplacingLastCharsProducesExpectedResults()
        {
            string source = "Hello Dude!";
            Assert.AreEqual("Hello dude.", source.Replace(6, 10, "dude."));
        }


        [TestMethod]
        public void Extensions_SubstringIndex_ProducesExpectedResults()
        {
            string source = "Dude I am so super-duper smart!";
            Assert.AreEqual("super-duper", source.SubstringWithIndices(13, 23));
        }

        [TestMethod]
        public void Extensions_FindIndexRange_Simple()
        {
            string source = "This (is) sweet.";
            Tuple<int,int> range = source.FindIndexRange(0, '(', ')');
            Assert.AreEqual(5, range.Item1);
            Assert.AreEqual(8, range.Item2);
        }

        [TestMethod]
        public void Extensions_FindIndexRange_Invalid()
        {
            string source = "This (is) sweet.";
            Tuple<int, int> range = source.FindIndexRange(0, '[', ']');
            Assert.IsNull(range);
        }

        [TestMethod]
        public void Extensions_FindIndexRange_Complex()
        {
            string source = "func test(r1, r2, sweet(3,4), sweet(5,6), 8)";
            Tuple<int, int> range = source.FindIndexRange(0, '(', ')');
            Assert.AreEqual(9, range.Item1);
            Assert.AreEqual(43, range.Item2);
        }

        [TestMethod]
        public void Extensions_FindCapitalsEn_BasicTest()
        {
            string eval = "This Is A Test";
            var found = eval.FindCapitalsEn().ToArray();
            Assert.AreEqual(4, found.Length);
            Assert.AreEqual('T', found[0]);
            Assert.AreEqual('I', found[1]);
            Assert.AreEqual('A', found[2]);
            Assert.AreEqual('T', found[3]);
        }

        [TestMethod]
        public void Extensions_FindCapitalsEn_ContiguousUppers ()
        {
            string eval = "And THIS is A Test";
            var found = eval.FindCapitalsEn().ToArray();
            Assert.AreEqual(7, found.Length);
            Assert.AreEqual('A', found[0]);
            Assert.AreEqual('T', found[1]);
            Assert.AreEqual('H', found[2]);
            Assert.AreEqual('I', found[3]);
            Assert.AreEqual('S', found[4]);
            Assert.AreEqual('A', found[5]);
            Assert.AreEqual('T', found[6]);
        }

        [TestMethod]
        [DataRow("apple", "an apple")]
        [DataRow("Umbrella", "an Umbrella")]
        [DataRow("dog", "a dog")]
        [DataRow("yellow dog", "a yellow dog")]
        public void Extensions_PrefixWithAorAn_UsesAnBeforeAVowel (string source, string expected)
        {
            Assert.AreEqual(expected, source.PrefixWithAorAn(false));
            Assert.AreEqual("A" + expected.Substring(1), source.PrefixWithAorAn(true));
        }

        [TestMethod]
        public void Extensions_Shorten_TakingFromTheMiddle_KeepsBothEndsWithinTheLimit ()
        {
            const string kAlphabet = "abcdefghijklmnopqrstuvwxyz";
            Assert.AreEqual("abcd...xyz", kAlphabet.Shorten(10, eStringShortening.TakeFromMiddle));
            Assert.AreEqual("abcd...wxyz", kAlphabet.Shorten(11, eStringShortening.TakeFromMiddle));
        }

        [TestMethod]
        public void Extensions_ReverseIndexOf_FindsTheLastPlaceTheTextStarts ()
        {
            const string kTwice = "abcabc";
            Assert.AreEqual(3, kTwice.ReverseIndexOf("abc"));
            Assert.AreEqual(3, kTwice.ReverseIndexOf("ABC", StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual(-1, kTwice.ReverseIndexOf("cba"));

            // From a start, only what comes before it is searched
            Assert.AreEqual(0, kTwice.ReverseIndexOf("abc", 5));
            Assert.AreEqual(0, kTwice.ReverseIndexOf("ABC", 5, StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual(3, kTwice.ReverseIndexOf("abc", 6, 3));
            Assert.AreEqual(-1, kTwice.ReverseIndexOf("abc", 5, 3));
            Assert.AreEqual(3, kTwice.ReverseIndexOf("ABC", 6, 3, StringComparison.OrdinalIgnoreCase));

            // By index, the range counts back from the end
            Assert.AreEqual(3, kTwice.ReverseIndexOfByInd("abc", 0, 2));
            Assert.AreEqual(0, kTwice.ReverseIndexOfByInd("ABC", 1, 5, StringComparison.OrdinalIgnoreCase));
        }

        [TestMethod]
        public void Extensions_ReverseIndexOf_OneCharacter_FindsItsLastPlace ()
        {
            Assert.AreEqual(5, "abcabc".ReverseIndexOf("c"));
            Assert.AreEqual(1, "abcabc".ReverseIndexOf("b", 4));
            Assert.AreEqual(-1, "abcabc".ReverseIndexOf("d"));
        }

        [TestMethod]
        [DataRow(1, "1st")]
        [DataRow(2, "2nd")]
        [DataRow(3, "3rd")]
        [DataRow(4, "4th")]
        [DataRow(11, "11th")]
        [DataRow(12, "12th")]
        [DataRow(13, "13th")]
        [DataRow(21, "21st")]
        [DataRow(111, "111th")]
        [DataRow(122, "122nd")]
        [DataRow(-11, "-11th")]
        [DataRow(-1, "-1st")]
        public void ReadabilityHelpersEn_NumberToSuffixedString_KnowsTheTeens (int number, string expected)
        {
            Assert.AreEqual(expected, ReadabilityHelpersEn.NumberToSuffixedString(number));
        }

        [TestMethod]
        public void RegexHelper_Match_UsesTheOptionsItIsGiven ()
        {
            Assert.IsTrue(RegexHelper.Match("Hello", RegexOptions.IgnoreCase, "^hello$").Success);

            // Lines still match on their own whatever is asked for
            Assert.IsTrue(RegexHelper.Match("first\nSecond", RegexOptions.IgnoreCase, "^second$").Success);
        }
    }
}
