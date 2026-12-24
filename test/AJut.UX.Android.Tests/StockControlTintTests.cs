namespace AJut.UX.Tests
{
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;
    using Android.Widget;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using AndroidColor = Android.Graphics.Color;

    /// <summary>
    /// What StockControlTint tints and what it leaves alone. The colors themselves are looks, judged by eye, so nothing
    /// here checks a value: only that each stock widget it knows takes a tint with the AJut theme loaded, none does
    /// without it, and AJut's own controls are never reached into.
    /// </summary>
    [TestClass]
    public class StockControlTintTests
    {
        // An app's own colors, for the two parts whose key is the same in the plain and the touch palettes
        private static readonly ThemedColor kAppCaret = ThemedColor.FromArgb(MobileLook.StockControls.TextFieldCaret, 0xFF112233, 0xFF112233);
        private static readonly ThemedColor kAppArrow = ThemedColor.FromArgb(MobileLook.StockControls.SpinnerArrow, 0xFF112233, 0xFF112233);

        // Read before any test here changes it, so it can be put back
        private static readonly bool kUsesTouchVariantAtStart = ThemeColors.UsesTouchVariant;

        [TestCleanup]
        public void Teardown ()
        {
            ThemeColors.IsThemeLoaded = false;
            ThemeColors.UsesTouchVariant = kUsesTouchVariantAtStart;
            ThemeColors.RemoveThemedColor(kAppCaret.Key);
            ThemeColors.RemoveThemedColor(kAppArrow.Key);
        }

        [TestMethod]
        public void StockControlTint_Unthemed_LeavesEveryWidgetAsItIs ()
        {
            ThemeColors.IsThemeLoaded = false;
            var check = new CheckBox(TestHost.RequiredContext);
            var toggle = new Switch(TestHost.RequiredContext);

            StockControlTint.Apply(Wrap(check, toggle));

            Assert.IsNull(check.ButtonTintList);
            Assert.IsNull(toggle.TrackTintList);
        }

        [TestMethod]
        public void StockControlTint_Themed_TintsEachStockWidget_ThroughNestedLayouts ()
        {
            ThemeColors.IsThemeLoaded = true;
            var check = new CheckBox(TestHost.RequiredContext);
            var radio = new RadioButton(TestHost.RequiredContext);
            var toggle = new Switch(TestHost.RequiredContext);
            var spinner = new Spinner(TestHost.RequiredContext);

            StockControlTint.Apply(Wrap(check, Wrap(radio, Wrap(toggle, spinner))));

            Assert.IsNotNull(check.ButtonTintList);
            Assert.IsNotNull(radio.ButtonTintList);
            Assert.IsNotNull(toggle.ThumbTintList);
            Assert.IsNotNull(toggle.TrackTintList);
            Assert.IsNotNull(spinner.BackgroundTintList);
        }

        [TestMethod]
        public void StockControlTint_Themed_TintsTheViewItIsGiven ()
        {
            ThemeColors.IsThemeLoaded = true;
            var check = new CheckBox(TestHost.RequiredContext);

            StockControlTint.Apply(check);

            Assert.IsNotNull(check.ButtonTintList);
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesAJutControlsToPaintThemselves ()
        {
            ThemeColors.IsThemeLoaded = true;
            var comboBox = new EnumComboBox(TestHost.RequiredContext) { SelectedItem = System.DayOfWeek.Friday };
            var before = comboBox.Spinner.BackgroundTintList;

            StockControlTint.Apply(Wrap(comboBox));

            Assert.AreSame(before, comboBox.Spinner.BackgroundTintList, "EnumComboBox's own Spinner keeps EnumComboBox's look");
        }

        [TestMethod]
        public void StockControlTint_Themed_GivesAPlainButtonAButtonFaceForEachState ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new Button(TestHost.RequiredContext);

            StockControlTint.Apply(Wrap(button));

            Assert.IsInstanceOfType<Android.Graphics.Drawables.StateListDrawable>(button.Background);
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesABackgroundOfTheAppsOwn ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new Button(TestHost.RequiredContext) { Background = new ColorDrawable(AndroidColor.Purple) };
            var field = new EditText(TestHost.RequiredContext) { Background = new ColorDrawable(AndroidColor.Purple) };

            var bare = new EditText(TestHost.RequiredContext) { Background = null };

            StockControlTint.Apply(Wrap(button, field, bare));

            Assert.IsInstanceOfType<ColorDrawable>(button.Background, "The button keeps the background the app gave it");
            Assert.IsInstanceOfType<ColorDrawable>(field.Background, "The text field keeps the background the app gave it");
            Assert.IsNull(bare.Background, "A text field the app left bare stays bare");
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesAnAppsOwnKindOfAJutControlToPaintItself ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new AppButton(TestHost.RequiredContext);
            var editor = new AppEditor(TestHost.RequiredContext);
            var comboBox = new AppComboBox(TestHost.RequiredContext) { SelectedItem = System.DayOfWeek.Friday };
            Drawable? buttonBefore = button.Background;
            Drawable? fieldBefore = editor.Field.Background;
            ColorStateList? arrowBefore = comboBox.Spinner.BackgroundTintList;

            StockControlTint.Apply(Wrap(button, editor, comboBox));

            Assert.AreSame(buttonBefore, button.Background, "A class made from AJutButton is an AJut button still");
            Assert.AreSame(fieldBefore, editor.Field.Background, "And so is what is inside one made from NumericEditor");
            Assert.AreSame(arrowBefore, comboBox.Spinner.BackgroundTintList, "And the Spinner inside one made from EnumComboBox");
        }

        [TestMethod]
        public void StockControlTint_Themed_TintsWhatAnAppPutsInItsOwnKindOfAJutPanel ()
        {
            ThemeColors.IsThemeLoaded = true;
            var check = new CheckBox(TestHost.RequiredContext);
            var button = new Button(TestHost.RequiredContext);
            var grid = new AppGrid(TestHost.RequiredContext);
            grid.AddView(check);
            grid.AddView(button);

            StockControlTint.Apply(Wrap(grid));

            Assert.IsNotNull(check.ButtonTintList, "The grid is AJut's kind, and the check box in it is the app's");
            Assert.IsInstanceOfType<StateListDrawable>(button.Background);
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesAButtonTheAppColoredWithATint ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new Button(TestHost.RequiredContext) { BackgroundTintList = ColorStateList.ValueOf(AndroidColor.Purple) };
            Drawable? before = button.Background;

            StockControlTint.Apply(button);

            Assert.AreSame(before, button.Background, "Painted over, the tint would turn every state of AJut's face the one color");
        }

        // An activity that handles a light or dark switch itself keeps its views, and applies this over them again
        [TestMethod]
        public void StockControlTint_AppliedAgain_ShowsTheNewPaletteOnWhatItTinted ()
        {
            ThemeColors.IsThemeLoaded = true;
            ThemeColors.UsesTouchVariant = false;
            var button = new Button(TestHost.RequiredContext);
            var field = new EditText(TestHost.RequiredContext);
            var check = new CheckBox(TestHost.RequiredContext);
            var toggle = new Switch(TestHost.RequiredContext);
            var spinner = new Spinner(TestHost.RequiredContext);
            LinearLayout root = Wrap(button, field, check, toggle, spinner);
            StockControlTint.Apply(root);
            Drawable? buttonBefore = button.Background;
            Drawable? fieldBefore = field.Background;
            ColorStateList? checkBefore = check.ButtonTintList;
            ColorStateList? trackBefore = toggle.TrackTintList;
            ColorStateList? arrowBefore = spinner.BackgroundTintList;

            ThemeColors.UsesTouchVariant = true;
            ThemeColors.SetThemedColor(kAppArrow);
            StockControlTint.Apply(root);

            Assert.AreNotSame(buttonBefore, button.Background, "The button still had AJut's face, so it takes the new one");
            Assert.AreNotSame(fieldBefore, field.Background);
            Assert.AreNotSame(checkBefore, check.ButtonTintList);
            Assert.AreNotSame(trackBefore, toggle.TrackTintList);
            Assert.AreNotSame(arrowBefore, spinner.BackgroundTintList);
        }

        [TestMethod]
        public void StockControlTint_AppliedAgain_ColorsTheCaretAFieldAlreadyShows ()
        {
            if (!System.OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                Assert.Inconclusive("Android has no caret to set before 10");
                return;
            }

            ThemeColors.IsThemeLoaded = true;
            var field = new EditText(TestHost.RequiredContext);
            StockControlTint.Apply(field);
            var caret = (GradientDrawable)field.TextCursorDrawable!;

            ThemeColors.SetThemedColor(kAppCaret);
            StockControlTint.Apply(field);

            Assert.AreEqual(unchecked((int)0xFF112233), caret.Color!.DefaultColor, "Android goes on drawing the first caret a field is given, so that one takes the new color");
            Assert.AreSame(caret, field.TextCursorDrawable);
        }

        [TestMethod]
        public void StockControlTint_AppliedAgain_LeavesThePaddingTheAppGaveSince ()
        {
            const int kTop = 40;
            const int kBottom = 10;
            ThemeColors.IsThemeLoaded = true;
            var field = new EditText(TestHost.RequiredContext);
            StockControlTint.Apply(field);

            field.SetPadding(field.PaddingLeft, kTop, field.PaddingRight, kBottom);
            StockControlTint.Apply(field);

            Assert.AreEqual(kTop, field.PaddingTop, "The room is shared out above and below the text once, and is the app's after that");
            Assert.AreEqual(kBottom, field.PaddingBottom);
        }

        [TestMethod]
        public void StockControlTint_AppliedAgain_LeavesATextColorTheAppGaveSince ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new Button(TestHost.RequiredContext);
            var field = new EditText(TestHost.RequiredContext);
            LinearLayout root = Wrap(button, field);
            StockControlTint.Apply(root);

            button.SetTextColor(AndroidColor.Purple);
            field.SetTextColor(AndroidColor.Purple);
            StockControlTint.Apply(root);

            Assert.AreEqual(AndroidColor.Purple.ToArgb(), button.CurrentTextColor, "The face is AJut's still, and the text color is the app's");
            Assert.AreEqual(AndroidColor.Purple.ToArgb(), field.CurrentTextColor);
        }

        // AppThemeManager applies it each time an activity starts, which it does again as the app comes back to the front
        [TestMethod]
        public void StockControlTint_AppliedAgain_LeavesALookTheAppGaveSince ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new Button(TestHost.RequiredContext);
            var toggle = new Switch(TestHost.RequiredContext);
            LinearLayout root = Wrap(button, toggle);
            StockControlTint.Apply(root);
            Assert.IsInstanceOfType<StateListDrawable>(button.Background, "It is tinted first, so the check below means something");

            ColorStateList track = ColorStateList.ValueOf(AndroidColor.Purple)!;
            button.Background = new ColorDrawable(AndroidColor.Purple);
            toggle.TrackTintList = track;
            StockControlTint.Apply(root);

            Assert.IsInstanceOfType<ColorDrawable>(button.Background);
            Assert.AreEqual(track.DefaultColor, toggle.TrackTintList!.DefaultColor);
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesTheInsidesOfAStockControlAlone ()
        {
            ThemeColors.IsThemeLoaded = true;
            var search = new SearchView(TestHost.RequiredContext);
            var number = new NumberPicker(TestHost.RequiredContext);
            EditText searchField = TestViews.Descendants<EditText>(search).First();
            EditText numberField = TestViews.Descendants<EditText>(number).First();

            // Its typed entry is the one of these whose fields have a background to replace
            var time = new TimePicker(TestHost.RequiredContext);
            EditText[] timeFields = TestViews.Descendants<EditText>(time).Where(field => field.Background != null).ToArray();
            Drawable?[] timeBefore = timeFields.Select(field => field.Background).ToArray();
            Assert.AreNotEqual(0, timeFields.Length, "Without such a field the check below means nothing");

            StockControlTint.Apply(Wrap(search, number, time));

            Assert.IsNotInstanceOfType<StateListDrawable>(searchField.Background, "A SearchView draws its own plate, with no box in it");
            Assert.IsNotInstanceOfType<StateListDrawable>(numberField.Background, "A NumberPicker's number has no box");
            CollectionAssert.AreEqual(timeBefore, timeFields.Select(field => field.Background).ToArray(), "A TimePicker's typed hour and minute keep the look it gives them");
        }

        [TestMethod]
        public void StockControlTint_Unthemed_LeavesAPlainButtonsFaceAsItIs ()
        {
            ThemeColors.IsThemeLoaded = false;
            var button = new Button(TestHost.RequiredContext);
            Android.Graphics.Drawables.Drawable? before = button.Background;

            StockControlTint.Apply(Wrap(button));

            Assert.AreSame(before, button.Background);
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesAToggleButtonsFaceAsItIs ()
        {
            ThemeColors.IsThemeLoaded = true;
            var toggle = new ToggleButton(TestHost.RequiredContext);
            Android.Graphics.Drawables.Drawable? before = toggle.Background;

            StockControlTint.Apply(Wrap(toggle));

            Assert.AreSame(before, toggle.Background, "A check-style button is not a plain button face");
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesAnAJutButtonToPaintItself ()
        {
            ThemeColors.IsThemeLoaded = true;
            var button = new AJutButton(TestHost.RequiredContext);
            Android.Graphics.Drawables.Drawable? before = button.Background;

            StockControlTint.Apply(Wrap(button));

            Assert.AreSame(before, button.Background, "AJutButton is a Button, and AJut's own, so it keeps its own face");
        }

        [TestMethod]
        public void StockControlTint_Themed_DrawsAnEditTextAsAnAJutTextBox ()
        {
            ThemeColors.IsThemeLoaded = true;
            var field = new EditText(TestHost.RequiredContext);

            StockControlTint.Apply(Wrap(field));

            Assert.IsInstanceOfType<Android.Graphics.Drawables.StateListDrawable>(field.Background);
        }

        [TestMethod]
        public void StockControlTint_Unthemed_LeavesAnEditTextAsItIs ()
        {
            ThemeColors.IsThemeLoaded = false;
            var field = new EditText(TestHost.RequiredContext);
            Android.Graphics.Drawables.Drawable? before = field.Background;

            StockControlTint.Apply(Wrap(field));

            Assert.AreSame(before, field.Background);
        }

        [TestMethod]
        public void StockControlTint_Themed_LeavesANumericEditorsFieldToItsEditor ()
        {
            ThemeColors.IsThemeLoaded = true;
            var editor = new NumericEditor(TestHost.RequiredContext);
            Android.Graphics.Drawables.Drawable? before = editor.Field.Background;

            StockControlTint.Apply(Wrap(editor));

            Assert.AreSame(before, editor.Field.Background, "NumericEditor's own EditText keeps NumericEditor's look");
        }

        // ===[ Helpers ]===

        private sealed class AppButton : AJutButton
        {
            public AppButton (Context context) : base(context)
            {
            }
        }

        private sealed class AppComboBox : EnumComboBox
        {
            public AppComboBox (Context context) : base(context)
            {
            }
        }

        private sealed class AppGrid : AutoGrid
        {
            public AppGrid (Context context) : base(context)
            {
            }
        }

        private sealed class AppEditor : NumericEditor
        {
            public AppEditor (Context context) : base(context)
            {
            }
        }

        private static LinearLayout Wrap (params Android.Views.View[] children)
        {
            var layout = new LinearLayout(TestHost.RequiredContext);
            foreach (Android.Views.View child in children)
            {
                layout.AddView(child);
            }

            return layout;
        }
    }
}
