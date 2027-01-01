namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Android.Content;
    using Android.Graphics;
    using Android.Views;
    using Android.Widget;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// An app gives its font to its activity theme (android:fontFamily), and AJut's text takes it as a stock widget's does.
    /// The theme here has a monospace font, so text in it can be told from Android's default by measuring.
    /// </summary>
    [TestClass]
    public class AppFontTests
    {
        private const int kHeightDp = 400;

        [TestMethod]
        public void StockAndAJutText_TakesTheThemesFont ()
        {
            Context context = MakeContext();
            AssertIsTheAppsFont(new CheckBox(context));
            AssertIsTheAppsFont(new EditText(context));
            AssertIsTheAppsFont(new AJutButton(context));
            AssertIsTheAppsFont(new AJutToggleButton(context));
            AssertIsTheAppsFont(new NumericEditor(context).Field);
            AssertIsTheAppsFont(new DateTimeEditIngressControl(context).TextField);
            AssertIsTheAppsFont(new BusyWait(context).TextLabel);
        }

        [TestMethod]
        public async Task PropertyGrid_NamesAndSubtitles_TakeTheThemesFont ()
        {
            var grid = new PropertyGrid(MakeContext());
            grid.Editors.RegisterStandardEditors();
            grid.SetSingleItemSource(new Settings());
            using (TestViews.AttachSized(grid, kHeightDp))
            {
                await TestViews.LayOutAsync(grid);
                TextView name = Find(Settings.kLabel);
                TextView subtitle = Find(Settings.kSubtitle);

                AssertIsTheAppsFont(name);
                AssertIsTheAppsFont(subtitle);
                Assert.IsTrue(subtitle.Typeface!.IsItalic, "The subtitle is still italic");
            }

            TextView Find (string text) => TestViews.Descendants<TextView>(grid).First(view => view.Text == text);
        }

        [TestMethod]
        public async Task PageStack_PageCount_TakesTheThemesFont ()
        {
            int inDefaultFont = await MeasurePageCountAsync(TestHost.RequiredContext);
            int inAppFont = await MeasurePageCountAsync(MakeContext());

            Assert.AreNotEqual(inDefaultFont, inAppFont, "The count is drawn in the theme's font, whose digits have another width");
        }

        // ===========[ Helper Methods ]===================================
        private static Context MakeContext () => new ContextThemeWrapper(TestHost.RequiredContext, Resource.Style.TestAppFont);

        // Every letter of a monospace font is as wide as the next, bold and italic included
        private static void AssertIsTheAppsFont (TextView view)
        {
            Paint paint = view.Paint!;
            Assert.AreEqual(paint.MeasureText("WWWW"), paint.MeasureText("iiii"), 0.5f, $"{view.GetType().Name} '{view.Text}' is not in the theme's font");
        }

        private static async Task<int> MeasurePageCountAsync (Context context)
        {
            const string kPageCountViewName = "PageCountView";
            var stack = new PageStack(context) { TransitionDuration = TimeSpan.Zero, ShowPageCount = true };
            for (int index = 0; index < 4; ++index)
            {
                stack.Children.Add(new View(context));
            }

            using (TestViews.AttachSized(stack, kHeightDp))
            {
                await TestViews.LayOutAsync(stack);
                int width = TestViews.Descendants<View>(stack).First(view => view.GetType().Name == kPageCountViewName).MeasuredWidth;
                Assert.IsTrue(width > 0, "The count is shown");
                return width;
            }
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class Settings
        {
            public const string kLabel = "A name";
            public const string kSubtitle = "What it is for";

            [PGLabel(kLabel, kSubtitle)]
            public string Name { get; set; } = "Grid";
        }
    }
}
