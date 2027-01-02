namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.PropertyInteraction;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The property grid under a real mouse and keyboard: each standard editor, lists, resets, the label splitter, and what it lets go of</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class PropertyGridTests
    {
        private const double kLabelColumnWidth = 160.0;

        private ErrorLog m_errors;
        private TestWindow m_window;
        private TestWindow m_secondWindow;
        private PropertyGrid m_grid;
        private Settings m_settings;
        private BindingSet m_bindings;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                m_secondWindow?.Dispose();
                m_bindings?.Dispose();
                ApplyLook(isThemed: false, isDark: false, isTouch: false);
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Editors ]==============================================
        [TestMethod]
        [DataRow(false, false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, false, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, false, DisplayName = "Themed, light")]
        [DataRow(true, true, false, DisplayName = "Themed, dark")]
        [DataRow(true, true, true, DisplayName = "Themed, dark touch")]
        public void PropertyGrid_StandardEditorsWorkedInEveryLook_WriteTheSource (bool isThemed, bool isDark, bool isTouch)
        {
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark, isTouch));
            this.ShowSettings();
            int edits = 0;
            GtkTestThread.Run(() => m_grid.PropertyTreeChanged += (_, _) => ++edits);

            // 1. Text is written by Return, and not before
            this.TypeOver(this.FindRow("Title").Editor, "New");
            GtkTestThread.WaitUntil(() => ((Gtk.Entry)this.FindRowNow("Title").Editor).GetText() == "New", "the entry took the text");
            Assert.AreEqual("Old", GtkTestThread.Run(() => m_settings.Title));
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_settings.Title == "New", "Return wrote the text");

            // 2. A check box
            HiddenPointer.Click(this.FindRow("Enabled").Editor);
            GtkTestThread.WaitUntil(() => m_settings.Enabled, "the click wrote the check");

            // 3. A number, of the property's own type
            this.TypeOver(((NumericEditor)this.FindRow("Count").Editor).TextField, "42");
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_settings.Count == 42, "Return wrote the number");

            // 4. An enum. Its list doesn't take the hidden display's keys, and GTK reports a pick from code the same way.
            GtkTestThread.Run(() => ((EnumComboBox)this.FindRowNow("Size").Editor).DropDown.SetSelected((uint)eSize.Large));
            GtkTestThread.WaitUntil(() => m_settings.Size == eSize.Large, "the pick wrote the enum");
            Assert.IsGreaterThanOrEqualTo(4, GtkTestThread.Run(() => edits), "Each edit is reported");
        }

        [TestMethod]
        public void PropertyGrid_KeyboardLeavesAnEntry_WritesItsText ()
        {
            this.ShowSettings();
            this.TypeOver(this.FindRow("Title").Editor, "Left");
            HiddenKeyboard.Focus(((NumericEditor)this.FindRow("Count").Editor).TextField);
            GtkTestThread.WaitUntil(() => m_settings.Title == "Left", "leaving the entry wrote the text");
        }

        [TestMethod]
        public void PropertyGrid_WindowClosedWhileTyping_HasWrittenItByClosing ()
        {
            string seenAtClosing = null;
            ThemedWindow window = GtkTestThread.Run(() =>
            {
                m_settings = new Settings();
                m_grid = MakeGrid();
                m_grid.SetSingleItemSource(m_settings);
                ThemedWindow made = ThemedWindow.New();
                made.SetDefaultSize(500, 400);
                made.WindowContents = m_grid;
                made.Closing += (sender, e) => seenAtClosing = m_settings.Title;
                made.Present();
                return made;
            });
            var entry = (Gtk.Entry)this.FindRow("Title").Editor;
            this.TypeOver(entry, "Typed");
            GtkTestThread.WaitUntil(() => entry.GetText() == "Typed", "it was typed");

            GtkTestThread.Run(window.RequestClose);
            Assert.AreEqual("Typed", seenAtClosing);
        }

        [TestMethod]
        public void PropertyGrid_SourceChangedByTheApp_EditorsShowIt ()
        {
            this.ShowSettings();
            GtkTestThread.Run(() =>
            {
                m_settings.Title = "From the app";
                m_settings.Enabled = true;
                m_settings.Count = 7;
                m_settings.Size = eSize.Small;
            });

            GtkTestThread.WaitUntil(() => ((Gtk.Entry)this.FindRowNow("Title").Editor).GetText() == "From the app", "the text");
            GtkTestThread.WaitUntil(() => ((Gtk.CheckButton)this.FindRowNow("Enabled").Editor).GetActive(), "the check");
            GtkTestThread.WaitUntil(() => Equals(((NumericEditor)this.FindRowNow("Count").Editor).Value, 7), "the number");
            GtkTestThread.WaitUntil(() => Equals(((EnumComboBox)this.FindRowNow("Size").Editor).SelectedItem, eSize.Small), "the enum");
        }

        [TestMethod]
        public void PropertyGrid_NullableSetEditedAndUnset_WritesEach ()
        {
            this.ShowSettings();
            AJutButton set = this.FindInRow<AJutButton>("Scale", button => button.Title == "Set");
            AJutButton unset = this.FindInRow<AJutButton>("Scale", button => button.Title == "Unset");
            NumericEditor inner = this.FindInRow<NumericEditor>("Scale", _ => true);
            Assert.IsFalse(GtkTestThread.Run(inner.IsSensitive), "Nothing to edit while it has no value");

            HiddenPointer.Click(set);
            GtkTestThread.WaitUntil(() => m_settings.Scale == 0.0f, "Set wrote the type's default");
            this.TypeOver(inner.TextField, "1.5");
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_settings.Scale == 1.5f, "its editor wrote the value");
            HiddenPointer.Click(unset);
            GtkTestThread.WaitUntil(() => m_settings.Scale == null, "Unset wrote null");
            GtkTestThread.WaitUntil(() => set.GetMapped() && !unset.GetMapped() && !inner.IsSensitive(), "it is back to not set");
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void PropertyGrid_ColorPickedInItsDialog_WritesTheSource (bool isThemed)
        {
            var settings = new ColorSettings();
            GtkTestThread.Run(() =>
            {
                ApplyLook(isThemed, isDark: false, isTouch: false);
                m_grid = MakeGrid();
                m_grid.SetSingleItemSource(settings);
                m_window = new TestWindow(m_grid);
            });

            // 1. A color
            ColorArgb before = settings.Tint;
            _PickAColor((ColorEditIngressControl)this.FindRow("Tint").Editor);
            GtkTestThread.WaitUntil(() => settings.Tint != before, "the pick wrote the color");

            // 2. One that starts with no value
            AJutButton set = this.FindInRow<AJutButton>("Glow", button => button.Title == "Set");
            ColorEditIngressControl inner = this.FindInRow<ColorEditIngressControl>("Glow", _ => true);
            HiddenPointer.Click(set);
            GtkTestThread.WaitUntil(() => settings.Glow == default(ColorArgb), "Set wrote the type's default");
            _PickAColor(inner);
            GtkTestThread.WaitUntil(() => settings.Glow != default(ColorArgb), "the pick wrote the color");
            Assert.IsNotNull(settings.Glow);

            // 3. The app's own change shows, and a read-only grid's swatch can't be opened
            GtkTestThread.Run(() =>
            {
                settings.Tint = before;
                Assert.AreEqual(before, ((ColorEditIngressControl)this.FindRowNow("Tint").Editor).EditColor);
                m_grid.IsReadOnly = true;
            });
            Assert.IsTrue(GtkTestThread.Run(() => ((ColorEditIngressControl)this.FindRowNow("Tint").Editor).IsReadOnly));

            void _PickAColor (ColorEditIngressControl swatch)
            {
                HiddenPointer.Click(swatch);
                Gtk.Widget dialog = ColorEditIngressControlTests.WaitForDialog();
                HiddenPointer.Click(GtkTestThread.Run(() => ColorEditIngressControlTests.FindAnyColor(dialog)));
                ColorEditIngressControlTests.ClickInDialog(dialog, "Select");
                GtkTestThread.WaitUntil(() => !swatch.ShowEditDisplay, "the dialog closed");
            }
        }

        [TestMethod]
        public void PropertyGrid_TypesWithNoEditor_ShowAsTextWithNothingToSet ()
        {
            this.ShowSettings();
            string shown = GtkTestThread.Run(() => ((Gtk.Label)this.FindRowNow("Length").Editor).GetText());
            Assert.AreEqual(m_settings.Length.ToString(), shown);

            // Set would write no time at all, with no way to change it from there
            AJutButton set = this.FindInRow<AJutButton>("Pause", button => button.Title == "Set");
            Assert.IsFalse(GtkTestThread.Run(set.GetVisible));
        }

        [TestMethod]
        public void PropertyGrid_DatesTyped_AreWritten_AndOnlyTheNullableOneCanBeCleared ()
        {
            this.ShowSettings();
            _Type("Started", "2026-05-06");
            GtkTestThread.WaitUntil(() => m_settings.Started == new DateTime(2026, 5, 6), "the date was written");
            _Type("Due", "2026-07-08");
            GtkTestThread.WaitUntil(() => m_settings.Due == new DateTime(2026, 7, 8), "the nullable date was written");

            _Type("Started", String.Empty);
            GtkTestThread.WaitUntil(() => !((DateTimeEditIngressControl)this.FindRowNow("Started").Editor).IsTextValid, "a date can't be left empty");
            _Type("Due", String.Empty);
            GtkTestThread.WaitUntil(() => m_settings.Due == null, "the nullable date was cleared");
            Assert.AreEqual(new DateTime(2026, 5, 6), m_settings.Started);

            void _Type (string row, string text)
            {
                this.FindRow(row);
                HiddenKeyboard.Focus(GtkTestThread.Run(() => ((DateTimeEditIngressControl)this.FindRowNow(row).Editor).TextField));
                HiddenKeyboard.Tap("ctrl+a");
                HiddenKeyboard.Tap("BackSpace");
                foreach (char character in text)
                {
                    HiddenKeyboard.Tap(character == '-' ? "minus" : character.ToString());
                }

                HiddenKeyboard.Tap("Return");
            }
        }

        [TestMethod]
        public void PropertyGrid_EditorRegisteredForAType_TakesItsRowsInPlaceOfTheStandardOne ()
        {
            this.ShowSettings(editors => editors.Register(nameof(Boolean), (target, bindings, isReadOnly) => Gtk.Label.New("Mine")));
            Assert.IsInstanceOfType<Gtk.Label>(this.FindRow("Enabled").Editor);
        }

        [TestMethod]
        public void PropertyGrid_ButtonRowClicked_RunsItsMethod ()
        {
            this.ShowSettings();
            HiddenPointer.Click(this.FindRow("Press").Editor);
            GtkTestThread.WaitUntil(() => m_settings.Presses == 1, "the click ran the method");
        }

        [TestMethod]
        public void PropertyGrid_ShowIfTurnedOnAndOff_RowComesAndGoes ()
        {
            this.ShowSettings();
            Assert.IsNull(GtkTestThread.Run(() => this.FindRowNow("Secret")));
            HiddenPointer.Click(this.FindRow("Enabled").Editor);
            this.FindRow("Secret");
            GtkTestThread.WaitUntil(() => this.FindRowNow("Enabled").Editor.GetWidth() > 0, "the check box is laid out again");
            HiddenDisplay.RunXDoTool("click", "1");
            GtkTestThread.WaitUntil(() => this.FindRowNow("Secret") == null, "the row went");
        }

        // ===========[ Rows ]=================================================
        [TestMethod]
        public void PropertyGrid_SubObjectOpenedAndEdited_WritesIt ()
        {
            this.ShowSettings();
            HiddenPointer.Click(this.FindTreeRow("Offset").Expander);
            this.TypeOver(((NumericEditor)this.FindRow("X").Editor).TextField, "3");
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_settings.Offset.X == 3.0, "the number inside the sub-object was written");
        }

        [TestMethod]
        public void PropertyGrid_ListElementsAddedRemovedAndDragged_ChangeTheList ()
        {
            this.ShowSettings();
            HiddenPointer.Click(this.FindTreeRow("Numbers").Expander);
            this.WaitForNumbers(1, 2, 3);

            // 1. Add, then remove the first
            HiddenPointer.Click(this.FindInRow<AJutButton>("Numbers", button => button.Title == "+"));
            this.WaitForNumbers(1, 2, 3, 0);
            GtkTestThread.WaitUntil(() => this.FindInRowNow<Gtk.Label>("Numbers", label => label.GetText() == "Elements (4)") != null, "the count follows");
            HiddenPointer.Click(this.FindNumberRow(1).RemoveButton);
            this.WaitForNumbers(2, 3, 0);

            // 2. Drag the first below the second, by its label
            PropertyGridRow from = this.FindNumberRow(2);
            PropertyGridRow to = this.FindNumberRow(3);
            HiddenPointer.MoveTo(from.Label);
            HiddenPointer.Press();
            HiddenPointer.MoveTo(to.Label, 0.5, 0.8);
            GtkTestThread.WaitUntil(() => m_grid.Tree.IsDragging, "the drag started");
            HiddenPointer.MoveTo(to.Label, 0.5, 0.9);
            HiddenPointer.Release();
            this.WaitForNumbers(3, 2, 0);
        }

        [TestMethod]
        public void PropertyGrid_ValueAwayFromItsDefault_IsBoldAndRightClickResetsIt ()
        {
            this.ShowSettings();
            GtkTestThread.Run(() => m_settings.Count = 9);
            GtkTestThread.WaitUntil(() => this.FindRowNow("Count").Label.IsBold, "the name is bold");

            // On the editor, which GTK would open its own menu for
            HiddenPointer.MoveTo(this.FindRow("Count").Editor);
            HiddenDisplay.RunXDoTool("click", "3");
            GtkTestThread.WaitUntil(() => this.FindRowNow("Count").SetToDefaultButton?.GetMapped() == true, "the menu opened");
            HiddenPointer.Click(this.FindRow("Count").SetToDefaultButton);
            GtkTestThread.WaitUntil(() => m_settings.Count == 5, "the value went back to its default");
            GtkTestThread.WaitUntil(() => !this.FindRowNow("Count").Label.IsBold && !this.FindRowNow("Count").Menu.GetMapped(), "the name is plain and the menu closed");
        }

        [TestMethod]
        public void PropertyGrid_RowMenuClosed_LetsGoOfItsWindowAndOpensAgain ()
        {
            this.ShowSettings();
            GtkTestThread.Run(() => m_settings.Count = 9);
            for (int opening = 0; opening < 2; ++opening)
            {
                Assert.IsTrue(GtkTestThread.Run(() => this.FindRowNow("Count").ShowMenu()));
                GtkTestThread.WaitUntil(() => this.FindRowNow("Count").Menu.GetMapped(), "the menu opened");
                GtkTestThread.Run(() => this.FindRowNow("Count").Menu.Popdown());
                GtkTestThread.WaitUntil(() => !this.FindRowNow("Count").Menu.GetMapped(), "the menu closed");
                PopoverCheck.WaitUntilClosedOnesAreLetGo(GtkTestThread.Run(() => this.FindRowNow("Count")));
            }
        }

        [TestMethod]
        public void PropertyGrid_SetToDefault_FollowsTheValueAsItIsWhenTheMenuOpens ()
        {
            this.ShowSettings();
            this.FindRow("Count");
            Assert.IsFalse(GtkTestThread.Run(() => this.FindRowNow("Count").ShowMenu()), "The row was built with the value at its default");

            GtkTestThread.Run(() => m_settings.Count = 9);
            Assert.IsTrue(GtkTestThread.Run(() => this.FindRowNow("Count").ShowMenu()), "The value has left its default since");

            GtkTestThread.Run(() =>
            {
                this.FindRowNow("Count").Menu.Popdown();
                m_settings.Count = 5;
            });
            Assert.IsFalse(GtkTestThread.Run(() => this.FindRowNow("Count").ShowMenu()), "The value is back at its default");
        }

        [TestMethod]
        [DataRow("Menu")]
        [DataRow("shift+F10")]
        public void PropertyGrid_MenuKeyOnTheSelectedRow_OpensItsMenu (string key)
        {
            this.ShowSettings();
            GtkTestThread.Run(() => m_settings.Count = 9);
            HiddenPointer.Click(this.FindRow("Count").Label);
            GtkTestThread.WaitUntil(() => m_grid.SelectedTarget?.DisplayName == "Count", "the click selected");
            HiddenKeyboard.Focus(this.FindTreeRow("Count").GetParent());
            HiddenKeyboard.Tap(key);
            GtkTestThread.WaitUntil(() => this.FindRowNow("Count").Menu?.GetMapped() == true, "the menu opened");
        }

        [TestMethod]
        public void PropertyGrid_ReadOnly_TakesNoEditsAndStillSelects ()
        {
            this.ShowSettings();
            HiddenPointer.Click(this.FindTreeRow("Numbers").Expander);
            this.FindNumberRow(1);
            GtkTestThread.Run(() =>
            {
                m_settings.Count = 9;
                m_grid.IsReadOnly = true;
            });
            GtkTestThread.WaitUntil(() => this.FindRowNow("Enabled").Editor.GetWidth() > 0, "the new editor is laid out");

            // 1. Clicks on what would edit change nothing, and select the row they are in
            HiddenPointer.Click(this.FindRow("Enabled").Editor);
            GtkTestThread.WaitUntil(() => m_grid.SelectedTarget?.DisplayName == "Enabled", "the click went to the row");
            Assert.IsFalse(m_settings.Enabled);
            Assert.IsFalse(GtkTestThread.Run(() => this.FindRowNow("Title").Editor.IsSensitive()));
            Assert.IsFalse(GtkTestThread.Run(() => this.FindRowNow("Press").Editor.IsSensitive()));
            Assert.IsFalse(GtkTestThread.Run(() => this.FindInRowNow<AJutButton>("Scale", button => button.Title == "Set").GetVisible()));
            Assert.IsTrue(GtkTestThread.Run(() => ((NumericEditor)this.FindRowNow("Count").Editor).IsReadOnly));

            // 2. Nothing to remove, or to reset
            Assert.IsNull(this.FindNumberRow(1).RemoveButton);
            Assert.IsFalse(GtkTestThread.Run(() => this.FindRowNow("Count").ShowMenu()));

            // 3. And back
            GtkTestThread.Run(() => m_grid.IsReadOnly = false);
            GtkTestThread.WaitUntil(() => this.FindRowNow("Press").Editor.GetWidth() > 0, "the new editor is laid out");
            HiddenPointer.Click(this.FindRow("Press").Editor);
            GtkTestThread.WaitUntil(() => m_settings.Presses == 1, "the button works again");
        }

        [TestMethod]
        public void PropertyGrid_PropertyWithNoSetter_CantBeEdited ()
        {
            this.ShowSettings();
            Assert.IsTrue(GtkTestThread.Run(() => ((NumericEditor)this.FindRowNow("Presses").Editor).IsReadOnly));
        }

        // ===========[ Selection and sources ]================================
        [TestMethod]
        public void PropertyGrid_ListOfObjects_SelectionSaysWhichOneTheRowIsIn ()
        {
            var owner = new OffsetList();
            Offset first = owner.Offsets[0];
            Offset second = owner.Offsets[1];
            int targetChanges = 0;
            int sourceChanges = 0;
            GtkTestThread.Run(() =>
            {
                m_grid = MakeGrid();
                m_grid.SetSingleItemSource(owner);
                m_grid.SelectedTargetChanged += (_, _) => ++targetChanges;
                m_grid.SelectedSourceObjectChanged += (_, _) => ++sourceChanges;
                m_window = new TestWindow(m_grid);
            });
            GtkTestThread.WaitUntil(() => m_grid.LiveRows.Count > 0, "the rows are there");

            Assert.IsTrue(GtkTestThread.Run(() => m_grid.TrySelectSourceObject(second)));
            Assert.AreSame(second, GtkTestThread.Run(() => m_grid.SelectedSourceObject));
            Assert.IsTrue(GtkTestThread.Run(() => m_grid.TrySelectSourceObject(first)));
            Assert.AreSame(first, GtkTestThread.Run(() => m_grid.SelectedSourceObject));
            Assert.IsFalse(GtkTestThread.Run(() => m_grid.TrySelectSourceObject(new Offset())));
            Assert.AreEqual(2, targetChanges);
            Assert.AreEqual(2, sourceChanges);
        }

        [TestMethod]
        public void PropertyGrid_OutOfItsWindowAndBack_CatchesUpAndKeepsTheSelection ()
        {
            this.ShowSettings();
            HiddenPointer.Click(this.FindTreeRow("Offset").Expander);
            HiddenPointer.Click(this.FindRow("Y").Label);
            GtkTestThread.WaitUntil(() => m_grid.SelectedTarget?.DisplayName == "Y", "the click selected");

            this.TypeOver(this.FindRow("Title").Editor, "Typed");
            GtkTestThread.Run(() => m_window.Remove(m_grid));
            Assert.AreEqual("Typed", m_settings.Title, "What was being typed is written");
            Assert.AreEqual(0, GtkTestThread.Run(() => m_grid.LiveRows.Count), "Its rows are torn down");
            GtkTestThread.Run(() =>
            {
                m_settings.Title = "While away";
                m_window.Add(m_grid);
            });

            GtkTestThread.WaitUntil(() => (this.FindRowNow("Title")?.Editor as Gtk.Entry)?.GetText() == "While away", "it caught up");
            GtkTestThread.WaitUntil(() => this.FindRowNow("Y")?.Label.IsSelected == true, "the row is still open and marked");
            Assert.AreEqual("Y", GtkTestThread.Run(() => m_grid.SelectedTarget?.DisplayName));
        }

        // ===========[ Label splitter ]=======================================
        [TestMethod]
        public void PropertyGrid_LabelSplitterDragged_SizesTheLabelsOfEveryRow ()
        {
            this.ShowSettings();
            PropertyGridRow title = this.FindRow("Title");
            int before = GtkTestThread.Run(title.Label.GetWidth);
            double justInside = 1.0 - (2.0 / before);

            HiddenPointer.MoveTo(title.Label, justInside, 0.5);
            GtkTestThread.WaitUntil(() => m_grid.IsLabelSplitterShown, "the line shows");
            HiddenPointer.Press();
            HiddenPointer.MoveTo(title.Label, justInside + (40.0 / before), 0.5);
            GtkTestThread.WaitUntil(() => m_grid.LabelColumnWidth == kLabelColumnWidth + 40.0, "the drag moved the column");
            HiddenPointer.Release();
            GtkTestThread.WaitUntil(() => m_grid.LiveRows.All(row => !row.GetMapped() || (row.ShownLabelColumnWidth == kLabelColumnWidth + 40.0)), "every row took it");
            Assert.IsNull(GtkTestThread.Run(() => m_grid.SelectedTarget), "The press was the splitter's, not the row's");

            // Over an editor there is no line
            HiddenPointer.MoveTo(title.Editor);
            GtkTestThread.WaitUntil(() => !m_grid.IsLabelSplitterShown, "the line went");
        }

        [TestMethod]
        public void PropertyGrid_LabelSplitterDoubleClicked_FitsTheWidestLabel ()
        {
            this.ShowSettings();
            GtkTestThread.Run(() => m_grid.LabelColumnWidth = 60.0);
            PropertyGridRow title = this.FindRow("Title");
            GtkTestThread.WaitUntil(() => title.ShownLabelColumnWidth == 60.0, "the labels are narrow");

            HiddenPointer.MoveTo(title.Label, 1.0 - (2.0 / GtkTestThread.Run(title.Label.GetWidth)), 0.5);
            HiddenDisplay.RunXDoTool("click", "--repeat", "2", "--delay", "40", "1");
            GtkTestThread.WaitUntil(() => m_grid.LabelColumnWidth > 60.0, "the column grew");

            // Exactly the widest of them, so one label has just the room it wants and none has less
            GtkTestThread.WaitUntil(
                () => m_grid.LiveRows.Where(row => row.IsShownIn(m_grid)).Max(row => row.MeasureFittingLabelColumnWidth()) == m_grid.LabelColumnWidth,
                "the column fits the widest label"
            );
        }

        [TestMethod]
        public void PropertyGrid_LabelSplitterClickedOnce_LeavesAnAutoSizedColumnAlone ()
        {
            this.ShowSettings();
            GtkTestThread.Run(() => m_grid.LabelColumnWidth = Double.NaN);
            PropertyGridRow enabled = this.FindRow("Enabled");
            GtkTestThread.WaitUntil(() => enabled.Label.GetWidth() == enabled.Label.MeasureWholeText(), "the label is as wide as its text");

            HiddenPointer.MoveTo(enabled.Label, 1.0 - (2.0 / GtkTestThread.Run(enabled.Label.GetWidth)), 0.5);
            HiddenDisplay.RunXDoTool("click", "1");
            HiddenPointer.Click(enabled.Editor);
            GtkTestThread.WaitUntil(() => m_settings.Enabled, "the next click arrived");
            Assert.IsTrue(Double.IsNaN(GtkTestThread.Run(() => m_grid.LabelColumnWidth)));
        }

        // ===========[ Letting go ]===========================================
        // The source lives on, as an app's settings do, and the grid is used first: a row that was clicked, an editor that had the
        //  keyboard and an open menu are each something GTK holds on to
        [TestMethod]
        public void PropertyGrid_OutOfItsWindowAndDropped_IsCollectedThoughItsSourceLivesOn ()
        {
            var settings = new Settings();
            CollectionCheck.IsLetGo(_Make, _Use);
            GC.KeepAlive(settings);

            PropertyGrid _Make ()
            {
                PropertyGrid grid = MakeGrid();
                grid.SetSingleItemSource(settings);
                return grid;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            void _Use (PropertyGrid grid)
            {
                m_grid = grid;
                HiddenPointer.Click(this.FindTreeRow("Numbers").Expander);
                HiddenPointer.Click(this.FindNumberRow(1).Label);
                GtkTestThread.WaitUntil(() => grid.SelectedTarget != null, "the click selected");
                HiddenPointer.Click(this.FindRow("Enabled").Editor);
                GtkTestThread.WaitUntil(() => settings.Enabled, "the click edited");
                GtkTestThread.Run(() => settings.Count = 9);
                HiddenPointer.MoveTo(this.FindRow("Count").Label);
                HiddenDisplay.RunXDoTool("click", "3");
                GtkTestThread.WaitUntil(() => this.FindRowNow("Count").SetToDefaultButton?.GetMapped() == true, "the menu opened");
                HiddenPointer.Click(this.FindRow("Count").SetToDefaultButton);
                GtkTestThread.WaitUntil(() => !this.FindRowNow("Count").Menu.GetMapped(), "the menu closed");
                this.TypeOver(this.FindRow("Title").Editor, "Typed");
                m_grid = null;
            }
        }

        // ===========[ Text still being typed ]================================
        [TestMethod]
        public void PropertyGrid_SavedByAShortcutWhileTyping_SavesTheText_AndTypingGoesOn ()
        {
            var saves = new List<string>();
            this.ShowSettings();
            GtkTestThread.Run(() =>
            {
                Gtk.ShortcutController shortcuts = Gtk.ShortcutController.New();
                shortcuts.SetScope(Gtk.ShortcutScope.Global);
                shortcuts.AddShortcut(Gtk.Shortcut.New(Gtk.ShortcutTrigger.ParseString("<Control>s"), Gtk.CallbackAction.New(_Save)));
                m_grid.AddController(shortcuts);
            });
            var entry = (Gtk.Entry)this.FindRow("Title").Editor;
            this.TypeOver(entry, "Tped");
            GtkTestThread.WaitUntil(() => entry.GetText() == "Tped", "it was typed");
            GtkTestThread.Run(() => entry.SetPosition(1));

            HiddenKeyboard.Tap("ctrl+s");
            GtkTestThread.WaitUntil(() => saves.Count == 1, "the shortcut saved");
            Assert.AreEqual("Tped", saves[0]);

            // The keyboard and the cursor stayed, so the next key goes in where the last ones did
            HiddenKeyboard.Tap("y");
            GtkTestThread.WaitUntil(() => entry.GetText() == "Typed", "the entry kept the keyboard, and its place in the text");
            HiddenKeyboard.Tap("ctrl+s");
            GtkTestThread.WaitUntil(() => saves.Count == 2, "the shortcut saved again");
            Assert.AreEqual("Typed", saves[1]);

            bool _Save (Gtk.Widget widget, GLib.Variant args)
            {
                m_grid.CommitPendingEdit();
                saves.Add(m_settings.Title);
                return true;
            }
        }

        // An app with several windows can save this one's edits from another
        [TestMethod]
        [DataRow("Title", "Typed")]
        [DataRow("Started", "2026-12-24")]
        public void PropertyGrid_WindowSwitchedAwayFrom_WritesNothing_UntilCommitPendingEdit (string row, string typed)
        {
            var texts = new TextSettings();
            this.ShowGridOf(grid => grid.SetSingleItemSource(texts));
            var field = (Gtk.Editable)this.FindTextField(row);
            this.TypeOver((Gtk.Widget)field, typed);
            GtkTestThread.WaitUntil(() => field.GetText() == typed, "it was typed");

            m_secondWindow = HiddenKeyboard.SwitchToNewWindow(m_window.Window);
            GtkTestThread.Run(() =>
            {
                Assert.AreEqual(0, texts.WriteCount, "Going to another window wrote the source");
                m_grid.CommitPendingEdit();
                Assert.AreEqual(1, texts.WriteCount);
                Assert.AreEqual(typed, (row == "Title") ? texts.Title : texts.Started.ToString("yyyy-MM-dd"));
            });
        }

        [TestMethod]
        public void PropertyGrid_CommitPendingEditBeforeItsPageIsTakenOut_KeepsTheText ()
        {
            this.ShowSettings();
            var entry = (Gtk.Entry)this.FindRow("Title").Editor;
            this.TypeOver(entry, "Typed");
            GtkTestThread.WaitUntil(() => entry.GetText() == "Typed", "it was typed");

            string savedWithThePage = GtkTestThread.Run(() =>
            {
                m_grid.CommitPendingEdit();
                string saved = m_settings.Title;
                m_window.Remove(m_grid);
                return saved;
            });
            Assert.AreEqual("Typed", savedWithThePage);
        }

        [TestMethod]
        public void PropertyGrid_CommitPendingEdit_SeveralItems_WritesThemAll_WithTheSelectionKept ()
        {
            var items = new[] { new Settings(), new Settings { Title = "Other" } };
            this.ShowGridOf(grid => grid.SetItemsSource(items));
            var entry = (Gtk.Entry)this.FindRow("Title").Editor;
            this.TypeOver(entry, "Typed");
            GtkTestThread.WaitUntil(() => entry.GetText() == "Typed", "it was typed");

            GtkTestThread.Run(() =>
            {
                entry.SelectRegion(1, 3);
                m_grid.CommitPendingEdit();
                CollectionAssert.AreEqual(new[] { "Typed", "Typed" }, items.Select(item => item.Title).ToArray());
                Assert.IsTrue(entry.GetSelectionBounds(out int start, out int end), "The selection is still there");
                Assert.AreEqual((1, 3), (start, end));
            });
        }

        [TestMethod]
        public void PropertyGrid_CommitPendingEdit_DateBeingTyped_IsWritten_AndTextThatIsNoDateIsLeft ()
        {
            this.ShowSettings();
            var date = (DateTimeEditIngressControl)this.FindRow("Started").Editor;
            this.TypeOver(GtkTestThread.Run(() => date.TextField), "2026-12-24");
            GtkTestThread.WaitUntil(() => date.TextField.GetText() == "2026-12-24", "the date was typed");
            GtkTestThread.Run(m_grid.CommitPendingEdit);
            Assert.AreEqual(new DateTime(2026, 12, 24), m_settings.Started);

            this.TypeOver(GtkTestThread.Run(() => date.TextField), "soonish");
            GtkTestThread.WaitUntil(() => date.TextField.GetText() == "soonish", "text that is no date was typed");
            GtkTestThread.Run(m_grid.CommitPendingEdit);
            Assert.AreEqual(new DateTime(2026, 12, 24), m_settings.Started, "Text that is no date is refused");
            Assert.AreEqual("soonish", GtkTestThread.Run(date.TextField.GetText), "And it stays as typed, to be fixed");
        }

        [TestMethod]
        public void PropertyGrid_CommitPendingEdit_TextTheSourceCoerces_IsShownAsItWasKept_WithTheCursorInPlace ()
        {
            var texts = new TextSettings();
            this.ShowGridOf(grid => grid.SetSingleItemSource(texts));
            var entry = (Gtk.Entry)this.FindRow("Code").Editor;

            // The second time the text comes to what the source has already, so the row shows it again a moment later rather than at once
            for (int time = 0; time < 2; ++time)
            {
                this.TypeOver(entry, "abc");
                GtkTestThread.WaitUntil(() => entry.GetText() == "abc", "it was typed");
                GtkTestThread.Run(() =>
                {
                    entry.SetPosition(2);
                    m_grid.CommitPendingEdit();
                });
                GtkTestThread.WaitUntil(() => entry.GetText() == "ABC", "the row shows what the source kept");
                Assert.AreEqual("ABC", texts.Code);
                Assert.AreEqual(2, GtkTestThread.Run(entry.GetPosition));
            }
        }

        [TestMethod]
        [DataRow("Title")]
        [DataRow("Note")]
        [DataRow("Started")]
        public void PropertyGrid_CommitPendingEdit_NothingTyped_WritesAndRaisesNothing (string focusedRow)
        {
            var texts = new TextSettings();
            this.ShowGridOf(grid => grid.SetSingleItemSource(texts));
            int edits = 0;
            HiddenKeyboard.Focus(this.FindTextField(focusedRow));
            GtkTestThread.Run(() =>
            {
                m_grid.PropertyTreeChanged += (_, _) => ++edits;
                texts.WriteCount = 0;
                m_grid.CommitPendingEdit();
                Assert.AreEqual(0, edits);
                Assert.AreEqual(0, texts.WriteCount);
                Assert.IsNull(texts.Note, "Text with no value yet is still that, not empty text");
            });
        }

        [TestMethod]
        public void PropertyGrid_CommitPendingEdit_KeyboardOutsideTheGrid_LeavesItAlone ()
        {
            var texts = new TextSettings();
            Gtk.Entry outside = GtkTestThread.Run(Gtk.Entry.New);
            this.ShowSettings();
            GtkTestThread.Run(() =>
            {
                m_bindings = new BindingSet();
                m_bindings.BindText(outside, texts, nameof(TextSettings.Title), () => texts.Title, value => texts.Title = value, commitOnly: true);
                m_window.Add(outside);
            });
            this.TypeOver(outside, "Typed");
            GtkTestThread.WaitUntil(() => outside.GetText() == "Typed", "it was typed");

            GtkTestThread.Run(m_grid.CommitPendingEdit);
            Assert.AreEqual("Old", texts.Title, "An entry of the app's own is the app's to write");
        }

        // It writes every key as it is typed, and closes when the keyboard leaves, so there is nothing to write and an edit to keep open
        [TestMethod]
        public void PropertyGrid_CommitPendingEdit_EditableTextBlockBeingTypedIn_StaysOpen ()
        {
            this.ShowSettings(editors => editors.Register(nameof(String), _CreateEditor));
            var text = (EditableTextBlock)this.FindRow("Title").Editor;
            GtkTestThread.Run(() => text.IsEditing = true);
            this.TypeOver(GtkTestThread.Run(() => text.Field), "Typed");
            GtkTestThread.WaitUntil(() => m_settings.Title == "Typed", "each key was written");

            GtkTestThread.Run(m_grid.CommitPendingEdit);
            Assert.IsTrue(GtkTestThread.Run(() => text.IsEditing));
            Assert.AreEqual("Typed", m_settings.Title);

            static Gtk.Widget _CreateEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
            {
                EditableTextBlock made = EditableTextBlock.New();
                bindings.BindText(made, target, nameof(PropertyEditTarget.EditValue), () => target.EditValue as string, value => target.EditValue = value);
                return made;
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void ApplyLook (bool isThemed, bool isDark, bool isTouch)
        {
            ThemedColors.ChosenIsDark = isDark ? true : null;
            ThemedColors.UsesTouchVariant = isTouch;
            if (isThemed)
            {
                ThemedColors.LoadTheme();
            }
            else
            {
                ThemedColors.UnloadTheme();
            }
        }

        private static PropertyGrid MakeGrid (Action<PropertyGridEditorRegistry> registerFirst = null)
        {
            PropertyGrid grid = PropertyGrid.New();
            grid.SetSizeRequest(440, 640);
            grid.LabelColumnWidth = kLabelColumnWidth;
            registerFirst?.Invoke(grid.Editors);
            grid.Editors.RegisterStandardEditors();
            return grid;
        }

        private void ShowSettings (Action<PropertyGridEditorRegistry> registerFirst = null)
        {
            m_settings = new Settings();
            this.ShowGridOf(grid => grid.SetSingleItemSource(m_settings), registerFirst);
        }

        private void ShowGridOf (Action<PropertyGrid> setSource, Action<PropertyGridEditorRegistry> registerFirst = null)
        {
            GtkTestThread.Run(() =>
            {
                m_grid = MakeGrid(registerFirst);
                setSource(m_grid);
                m_window = new TestWindow(m_grid);
            });
            this.FindRow("Title");
        }

        private Gtk.Widget FindTextField (string name)
        {
            Gtk.Widget editor = this.FindRow(name).Editor;
            return GtkTestThread.Run(() => (editor as DateTimeEditIngressControl)?.TextField ?? editor);
        }

        /// <summary>Replaces what is in an entry by typing, and leaves the keyboard in it</summary>
        private void TypeOver (Gtk.Widget field, string text)
        {
            HiddenKeyboard.Focus(field);
            HiddenKeyboard.Tap("ctrl+a");
            HiddenDisplay.RunXDoTool("type", text);
        }

        private PropertyGridRow FindRowNow (string name) => m_grid.LiveRows.FirstOrDefault(row => row.Target.DisplayName == name);

        private PropertyGridRow FindRow (string name)
        {
            PropertyGridRow found = null;
            GtkTestThread.WaitUntil(() => ((found = this.FindRowNow(name)) != null) && found.GetMapped(), $"{name} has a row");
            return found;
        }

        private FlatTreeRow FindTreeRow (string name)
        {
            PropertyGridRow row = this.FindRow(name);
            return GtkTestThread.Run(() => (FlatTreeRow)row.GetParent());
        }

        // The row of a list element, by its value
        private PropertyGridRow FindNumberRow (int number)
        {
            PropertyGridRow found = null;
            GtkTestThread.WaitUntil(
                () =>
                {
                    found = m_grid.LiveRows.FirstOrDefault(row => (row.Item.TreeDepth == 1) && row.GetMapped() && Equals((row.Editor as NumericEditor)?.Value, number));
                    return found != null;
                },
                $"the element {number} has a row"
            );
            return found;
        }

        private void WaitForNumbers (params int[] numbers)
        {
            GtkTestThread.WaitUntil(() => m_settings.Numbers.SequenceEqual(numbers), $"the list is {String.Join(", ", numbers)}");
            foreach (int number in numbers)
            {
                this.FindNumberRow(number);
            }
        }

        private T FindInRow<T> (string name, Predicate<T> isMatch)
            where T : Gtk.Widget
        {
            this.FindRow(name);
            return GtkTestThread.Run(() => this.FindInRowNow(name, isMatch));
        }

        private T FindInRowNow<T> (string name, Predicate<T> isMatch)
            where T : Gtk.Widget
        {
            return _Find(this.FindRowNow(name).Editor);

            T _Find (Gtk.Widget widget)
            {
                if (widget is T match && isMatch(match))
                {
                    return match;
                }

                for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
                {
                    if (_Find(child) is T found)
                    {
                        return found;
                    }
                }

                return null;
            }
        }

        // ===========[ Subclasses/structs ]====================================
        public enum eSize
        {
            Small,
            Medium,
            Large,
        }

        public sealed class Offset : NotifyPropertyChanged
        {
            private double m_x;
            private double m_y;

            public double X { get => m_x; set => this.SetAndRaiseIfChanged(ref m_x, value); }
            public double Y { get => m_y; set => this.SetAndRaiseIfChanged(ref m_y, value); }
        }

        public sealed class OffsetList
        {
            [PGList]
            public List<Offset> Offsets { get; set; } = new List<Offset> { new Offset { X = 1 }, new Offset { X = 2 } };
        }

        public sealed class ColorSettings : NotifyPropertyChanged
        {
            private ColorArgb m_tint = new ColorArgb(0xFF, 0x12, 0x34, 0x56);
            private ColorArgb? m_glow;

            public ColorArgb Tint { get => m_tint; set => this.SetAndRaiseIfChanged(ref m_tint, value); }
            public ColorArgb? Glow { get => m_glow; set => this.SetAndRaiseIfChanged(ref m_glow, value); }
        }

        /// <summary>Rows that are typed in, counting every write</summary>
        public sealed class TextSettings : NotifyPropertyChanged
        {
            private string m_title = "Old";
            private string m_note;
            private string m_code = "X";
            private DateTime m_started = new DateTime(2026, 1, 2);

            [PGHidden]
            public int WriteCount { get; set; }

            public string Title { get => m_title; set => this.Write(ref m_title, value, nameof(Title)); }
            public string Note { get => m_note; set => this.Write(ref m_note, value, nameof(Note)); }

            [PGCoerce(nameof(ToUpper))]
            public string Code { get => m_code; set => this.Write(ref m_code, value, nameof(Code)); }

            public DateTime Started { get => m_started; set => this.Write(ref m_started, value, nameof(Started)); }

            private object ToUpper (object value) => ((string)value).ToUpperInvariant();

            private void Write<T> (ref T field, T value, string propertyName)
            {
                ++this.WriteCount;
                this.SetAndRaiseIfChanged(ref field, value, propertyName);
            }
        }

        /// <summary>One of most kinds of row</summary>
        public sealed class Settings : NotifyPropertyChanged
        {
            private string m_title = "Old";
            private bool m_enabled;
            private int m_count = 5;
            private eSize m_size = eSize.Medium;
            private float? m_scale;
            private int m_presses;

            public string Title { get => m_title; set => this.SetAndRaiseIfChanged(ref m_title, value); }
            public bool Enabled { get => m_enabled; set => this.SetAndRaiseIfChanged(ref m_enabled, value); }

            [PGOverrideDefault(5)]
            public int Count { get => m_count; set => this.SetAndRaiseIfChanged(ref m_count, value); }

            public eSize Size { get => m_size; set => this.SetAndRaiseIfChanged(ref m_size, value); }
            public float? Scale { get => m_scale; set => this.SetAndRaiseIfChanged(ref m_scale, value); }
            public DateTime Started { get; set; } = new DateTime(2026, 1, 2);
            public DateTime? Due { get; set; }
            public TimeSpan Length { get; set; } = TimeSpan.FromMinutes(5);
            public TimeSpan? Pause { get; set; }

            [PGShowIf(nameof(Enabled))]
            public string Secret { get; set; } = "Shown while enabled";

            public Offset Offset { get; set; } = new Offset();

            [PGList]
            public List<int> Numbers { get; set; } = new List<int> { 1, 2, 3 };

            [PGShowReadonly]
            public int Presses => m_presses;

            [PGButton("Press")]
            public void Press ()
            {
                ++m_presses;
                this.RaisePropertiesChanged(nameof(Presses));
            }
        }
    }
}
