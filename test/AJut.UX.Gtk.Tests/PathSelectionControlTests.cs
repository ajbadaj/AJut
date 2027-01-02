namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// PathSelectionControl typed in, left, and browsed with GTK's real file dialog. How a path is judged is AJut.UX's, and tested there.
    /// These are about the input getting to it, and what the control does with the answer.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class PathSelectionControlTests
    {
        // Farther across and down the hidden display than the test window reaches
        private const int kClearOfTheWindow = 560;

        private const string kFileName = "notes.txt";
        private const string kFolderName = "sub";

        private readonly List<string> m_paths = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private TestWindow m_secondWindow;
        private PathSelectionControl m_control;
        private Gtk.Entry m_other;
        private string m_root;
        private string m_file;
        private string m_folder;

        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();
            m_root = Directory.CreateTempSubdirectory("ajut-path-").FullName;
            m_folder = Path.Combine(m_root, kFolderName);
            m_file = Path.Combine(m_root, kFileName);
            Directory.CreateDirectory(m_folder);
            File.WriteAllText(m_file, "notes");
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                m_secondWindow?.Dispose();
                ThemedColors.UnloadTheme();
                ThemedColors.ChosenIsDark = null;
            });
            GtkTestThread.WaitUntil(() => FindDialog() == null, "no dialog is left open");
            Directory.Delete(m_root, true);
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, DisplayName = "Themed, light")]
        [DataRow(true, true, DisplayName = "Themed, dark")]
        public void TypedInEveryLook_IsJudgedAtEachKeyAndShowsWhatItIs (bool isThemed, bool isDark)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                ThemedColors.ChosenIsDark = isDark;
            });
            this.Show(control =>
            {
                control.PathType = ePathType.Folder;
                control.TreatNonExistentPathAsInvalid = true;
                control.IsOpenInExplorerButtonAllowed = true;
                control.FixedRootPath = m_root;
                control.SelectedPath = "x";
            });
            int widthBefore = GtkTestThread.Run(m_control.GetWidth);
            Assert.IsFalse(GtkTestThread.Run(() => m_control.IsPathValid));

            this.TypeOver("sub");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == "sub", "the typing reached the path");
            CollectionAssert.AreEqual(new[] { "x", "s", "su", "sub" }, m_paths, "Each key once, and nothing between");
            GtkTestThread.Run(() =>
            {
                Assert.IsTrue(m_control.IsPathValid && m_control.DoesPathExist);
                Assert.AreEqual("sub", m_control.GetTooltipText());
                Assert.IsTrue(m_control.RevealButton.GetVisible());
            });

            HiddenKeyboard.Tap("z");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == "subz", "the next key");
            GtkTestThread.Run(() =>
            {
                Assert.IsFalse(m_control.IsPathValid);
                Assert.AreEqual(m_control.InvalidPathReason, m_control.GetTooltipText());
                Assert.IsFalse(m_control.RevealButton.GetVisible());
                Assert.IsTrue(Gtk.Functions.TestAccessibleHasProperty(m_control.TextField, Gtk.AccessibleProperty.Description), "A screen reader hears why");
            });
            Assert.AreEqual(widthBefore, GtkTestThread.Run(m_control.GetWidth), "What shows and hides fits in the control");
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Return")]
        [DataRow(false, DisplayName = "Leaving the field")]
        public void PathUnderTheFixedRoot_IsShortenedWhenTheEditEnds (bool isReturn)
        {
            this.StartEditingUnderTheFixedRoot();
            Assert.AreEqual(m_file, this.ReadText(), "It is left alone while it is typed");

            if (isReturn)
            {
                HiddenKeyboard.Tap("Return");
            }
            else
            {
                HiddenKeyboard.Focus(m_other);
            }

            GtkTestThread.WaitUntil(() => m_control.SelectedPath == kFileName, "it was shortened");
            Assert.AreEqual(kFileName, this.ReadText());
            Assert.AreEqual(m_file, GtkTestThread.Run(() => m_control.GetFullyExpandedPath()));
            Assert.AreEqual(isReturn, GtkTestThread.Run(() => m_control.TextField.HasFocus));
        }

        [TestMethod]
        public void WindowSwitchedAwayFromAndBack_KeepsTheHalfTypedPath_AndTheCursor ()
        {
            this.StartEditingUnderTheFixedRoot();
            HiddenKeyboard.Tap("Left");
            GtkTestThread.WaitUntil(() => m_control.TextField.GetPosition() == m_file.Length - 1, "the cursor is before the last letter");

            m_secondWindow = HiddenKeyboard.SwitchToNewWindow(m_window.Window);
            Assert.AreEqual(m_file, this.ReadText(), "Going to another window shortened the path");

            HiddenKeyboard.SwitchTo(m_window.Window);
            HiddenKeyboard.Tap("x");
            string expected = m_file.Insert(m_file.Length - 1, "x");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == expected, "the next key went in where the cursor was");

            HiddenPointer.Click(m_other);
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == Path.GetFileName(expected), "leaving the field shortened it");
        }

        // GTK says nothing of the field losing the focus then, since it had none to lose
        [TestMethod]
        public void FieldLeftWhileItsWindowIsNotActive_ShortensThePath ()
        {
            this.StartEditingUnderTheFixedRoot();
            m_secondWindow = HiddenKeyboard.SwitchToNewWindow(m_window.Window);
            GtkTestThread.Run(() => m_other.GrabFocus());
            Assert.AreEqual(kFileName, this.ReadText());
        }

        [TestMethod]
        public void ControlUp_GoesToTheFolderAboveAndOnlyForAFolder ()
        {
            this.Show(control =>
            {
                control.PathType = ePathType.Folder;
                control.SelectedPath = m_folder;
            });
            HiddenKeyboard.Focus(m_control.TextField);
            HiddenKeyboard.Tap("ctrl+Up");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == m_root, "the folder above");
            Assert.AreEqual(m_root, this.ReadText());

            GtkTestThread.Run(() => m_control.PathType = ePathType.File);
            HiddenKeyboard.Tap("ctrl+Up");
            HiddenKeyboard.Tap("End");
            HiddenKeyboard.Tap("x");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == m_root + "x", "the key after found it where it was");
        }

        [TestMethod]
        public void PathTooLongForTheField_ShowsItsEndUnlessItIsBeingEdited ()
        {
            string longPath = "/" + String.Join("/", new string('a', 60), new string('b', 60), "end.txt");
            this.Show(control => control.SelectedPath = longPath);
            GtkTestThread.WaitUntil(() => m_control.TextField.ScrollOffset > 0, "it scrolled to its end");
            int atTheEnd = GtkTestThread.Run(() => m_control.TextField.ScrollOffset);

            HiddenKeyboard.Focus(m_control.TextField);
            HiddenKeyboard.Tap("Home");
            GtkTestThread.WaitUntil(() => m_control.TextField.ScrollOffset == 0, "Home went to its start");
            HiddenKeyboard.Focus(m_other);
            GtkTestThread.WaitUntil(() => m_control.TextField.ScrollOffset == atTheEnd, "it went back to its end");
        }

        [TestMethod]
        public void PathChangedByWhoHearsOfIt_KeepsTheChangeAndTheTypingGoesOn ()
        {
            this.Show(_ => { });
            GtkTestThread.Run(() => m_control.SelectedPathChanged += _NoSpaces);

            this.TypeOver("a b");
            GtkTestThread.WaitUntil(() => m_control.TextField.GetText() == "a_b", "the change showed");
            HiddenKeyboard.Tap("c");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == "a_bc", "the next key went after it");
            Assert.AreEqual("a_bc", this.ReadText());

            void _NoSpaces (object sender, EventArgs e) => m_control.SelectedPath = m_control.SelectedPath.Replace(' ', '_');
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void BrowsedForAFolder_StartsInTheFolderItHasAndTakesThePick (bool isThemed)
        {
            if (isThemed)
            {
                GtkTestThread.Run(ThemedColors.LoadTheme);
            }

            this.Show(control =>
            {
                control.PathType = ePathType.Folder;
                control.BrowsePrompt = "Where to";
                control.InitialBrowseRoot = m_folder;
            });

            // With nothing picked in the dialog, the folder it is in is the pick
            HiddenPointer.Click(m_control.BrowseButton);
            Gtk.FileChooserDialog dialog = this.WaitForDialog(m_folder);
            Assert.AreEqual("Where to", GtkTestThread.Run(dialog.GetTitle));
            Accept(dialog);

            GtkTestThread.WaitUntil(() => m_control.SelectedPath != null, "the pick");
            Assert.AreEqual(m_folder, GtkTestThread.Run(() => m_control.SelectedPath));
            Assert.AreEqual(1, m_paths.Count);
        }

        [TestMethod]
        public void BrowsedForAFileUnderTheFixedRoot_TakesItShortenedOnce ()
        {
            this.Show(control =>
            {
                control.FixedRootPath = m_root;
                control.ShortenPathToFixedRoot = true;
                control.FileFilter = "Text (*.txt)|*.txt;*.md|Pictures|*.png";
            });

            HiddenPointer.Click(m_control.BrowseButton);
            Gtk.FileChooserDialog dialog = this.WaitForDialog(m_root);
            GtkTestThread.Run(() =>
            {
                Assert.AreEqual("Text (*.txt)", dialog.GetFilter()?.GetName(), "The first group, by its description");
                Assert.AreEqual(2u, dialog.GetFilters().GetNItems());
            });
            GtkTestThread.Run(() => dialog.SetFile(Gio.FileHelper.NewForPath(m_file)));
            GtkTestThread.WaitUntil(() => dialog.GetFile()?.GetPath() == m_file, "the file is picked in the dialog");
            Accept(dialog);

            GtkTestThread.WaitUntil(() => m_control.SelectedPath != null, "the pick");
            CollectionAssert.AreEqual(new[] { kFileName }, m_paths);
        }

        [TestMethod]
        public void BrowsedForAFileToSave_OffersTheNameItHasAndTakesOneThatIsNotThere ()
        {
            string there = Path.Combine(m_folder, "new.txt");
            this.Show(control =>
            {
                control.FileDialogType = eFileDialogType.SaveFile;
                control.SelectedPath = there;
            });

            HiddenPointer.Click(m_control.BrowseButton);
            Gtk.FileChooserDialog dialog = this.WaitForDialog(m_folder);
            Assert.AreEqual("new.txt", GtkTestThread.Run(dialog.GetCurrentName));
            GtkTestThread.Run(() => dialog.SetCurrentName("newer.txt"));
            Accept(dialog);

            GtkTestThread.WaitUntil(() => m_control.SelectedPath != there, "the pick");
            Assert.AreEqual(Path.Combine(m_folder, "newer.txt"), GtkTestThread.Run(() => m_control.SelectedPath));
            Assert.IsTrue(GtkTestThread.Run(() => m_control.IsPathValid && !m_control.DoesPathExist));
        }

        [TestMethod]
        public void DialogOpen_TheWindowBehindStillTakesClicks_AndAClickOnBrowseOpensItAgain ()
        {
            this.Show(control => control.SelectedPath = m_file);
            HiddenPointer.Click(m_control.BrowseButton);
            Gtk.FileChooserDialog first = this.WaitForDialog(m_root);

            // A desktop can put the window in front of its dialog, as WSL's does, and the dialog is then out of sight
            GtkTestThread.Run(() => WindowPlacement.Current.Move(first, new DockPoint(kClearOfTheWindow, kClearOfTheWindow)));
            HiddenPointer.Click(m_other);
            GtkTestThread.WaitUntil(() => m_window.Window.GetFocus()?.IsAncestor(m_other) == true, "the entry behind the dialog was clicked");

            HiddenPointer.Click(m_control.BrowseButton);
            GtkTestThread.WaitUntil(() => (FindDialog() is Gtk.Window dialog) && (dialog != first) && dialog.GetMapped() && !first.GetMapped(), "a dialog in front took the place of the first");
            GtkTestThread.Run(() => FindDialog().Close());
            GtkTestThread.WaitUntil(() => FindDialog() == null, "the dialog closed");
            Assert.AreEqual(m_file, GtkTestThread.Run(() => m_control.SelectedPath));
        }

        [TestMethod]
        public void BrowsedAndDismissed_ChangesNothingAndOpensAgain ()
        {
            this.Show(control => control.SelectedPath = m_file);

            HiddenPointer.Click(m_control.BrowseButton);
            Gtk.FileChooserDialog dialog = this.WaitForDialog(m_root);
            GtkTestThread.Run(dialog.Close);
            GtkTestThread.WaitUntil(() => FindDialog() == null, "the dialog closed");

            HiddenKeyboard.Focus(m_control.BrowseButton);
            HiddenKeyboard.Tap("space");
            dialog = this.WaitForDialog(m_root);
            HiddenKeyboard.Focus(GtkTestThread.Run(() => dialog.GetWidgetForResponse((int)Gtk.ResponseType.Cancel)));
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => FindDialog() == null, "Space opened it, and Escape closed it");
            Assert.AreEqual(m_file, GtkTestThread.Run(() => m_control.SelectedPath));
            CollectionAssert.AreEqual(new[] { m_file }, m_paths);
        }

        [TestMethod]
        public void RevealButton_ShowsTheWholePathOfAShortenedOne ()
        {
            RevealRecorder recorder = null;
            this.Show(control =>
            {
                recorder = (RevealRecorder)control;
                control.IsOpenInExplorerButtonAllowed = true;
                control.FixedRootPath = m_root;
                control.SelectedPath = kFileName;
            }, RevealRecorder.Make);

            HiddenPointer.Click(m_control.RevealButton);

            GtkTestThread.WaitUntil(() => recorder.Shown.Count > 0, "the click got there");
            CollectionAssert.AreEqual(new[] { m_file }, recorder.Shown);
        }

        [TestMethod]
        public void RevealButtonThatComesUpUnderThePointer_TakesTheNextClick ()
        {
            RevealRecorder recorder = null;
            this.Show(control =>
            {
                recorder = (RevealRecorder)control;
                control.PathType = ePathType.Folder;
                control.IsOpenInExplorerButtonAllowed = true;
                control.FixedRootPath = m_root;
                control.SelectedPath = kFolderName;
            }, RevealRecorder.Make);

            // Over the button, which then goes. The path is set from code, since any key, its release included, brings a frame of its own,
            // and with it GTK can find the button under the pointer without the control having asked.
            HiddenPointer.MoveTo(m_control.RevealButton);
            this.WaitForPointerOverRevealButton();
            GtkTestThread.Run(() => m_control.SelectedPath = "su");
            Assert.IsFalse(GtkTestThread.Run(m_control.RevealButton.GetMapped), "The button went");
            int frames = 0;
            GtkTestThread.Run(() => m_control.AddTickCallback((widget, clock) => ++frames < 2));
            GtkTestThread.WaitUntil(() => frames >= 2, "the frames that took it away have gone by");

            // It comes back with the pointer where it was, and is mapped before it is laid out. GTK looks under the pointer after that, and
            // a click any earlier goes to the text, which is still what the screen shows there.
            GtkTestThread.Run(() => m_control.SelectedPath = kFolderName);
            this.WaitForPointerOverRevealButton();
            HiddenPointer.Press();
            HiddenPointer.Release();

            GtkTestThread.WaitUntil(() => recorder.Shown.Count > 0, "the click got there");
            CollectionAssert.AreEqual(new[] { m_folder }, recorder.Shown);
        }

        [TestMethod]
        public void Disabled_TakesNoTypingAndDoesNotBrowse ()
        {
            this.Show(control =>
            {
                control.SelectedPath = m_file;
                control.SetSensitive(false);
            });

            HiddenPointer.Click(m_control.BrowseButton);
            HiddenPointer.Click(m_control.TextField);
            HiddenKeyboard.Tap("x");

            // Once this lands in the other field, everything before it has been dealt with
            HiddenKeyboard.Focus(m_other);
            HiddenKeyboard.Tap("y");
            GtkTestThread.WaitUntil(() => m_other.GetText().EndsWith('y'), "the key after");
            Assert.IsNull(GtkTestThread.Run(FindDialog));
            Assert.AreEqual(m_file, this.ReadText());
        }

        [TestMethod]
        public void AccessibleName_IsTheHeaderThenThePromptThenWhatItTakes ()
        {
            this.Show(control => control.PathType = ePathType.Folder);
            GtkTestThread.Run(() =>
            {
                Assert.IsNull(GtkAccessibleNative.CheckName(m_control.TextField, "Folder path"));
                m_control.UnsetTextPrompt = "Pick one";
                Assert.IsNull(GtkAccessibleNative.CheckName(m_control.TextField, "Pick one"));
                m_control.TextBoxHeader = "Output";
                Assert.IsNull(GtkAccessibleNative.CheckName(m_control.TextField, "Output"));
            });
        }

        [TestMethod]
        public void BindSelectedPath_GoesBothWays ()
        {
            var model = new PathSampleModel { DocumentPath = "a.txt" };
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(control => bindings.BindSelectedPath(control, model, nameof(model.DocumentPath), () => model.DocumentPath, value => model.DocumentPath = value));
            Assert.AreEqual("a.txt", this.ReadText());

            this.TypeOver("b");
            GtkTestThread.WaitUntil(() => model.DocumentPath == "b", "the typing reached the source");
            GtkTestThread.Run(() =>
            {
                model.DocumentPath = "c.txt";
                Assert.AreEqual("c.txt", m_control.TextField.GetText());
                bindings.Dispose();
                m_control.SelectedPath = "d.txt";
                Assert.AreEqual("c.txt", model.DocumentPath, "Let go of");
            });
        }

        [TestMethod]
        public void PathSelectionControl_TakenOutWhileTypedIn_IsLetGo ()
        {
            CollectionCheck.IsLetGo(this.MakeForLeakTest, control =>
            {
                HiddenKeyboard.Focus(control.TextField);
                HiddenKeyboard.Tap("End");
                HiddenKeyboard.Tap("z");
                GtkTestThread.WaitUntil(() => !control.IsPathValid, "the typing made it invalid");
            });
        }

        [TestMethod]
        public void PathSelectionControl_TakenOutWithItsDialogOpen_ClosesItAndIsLetGo ()
        {
            CollectionCheck.IsLetGo(this.MakeForLeakTest, control =>
            {
                HiddenPointer.Click(control.BrowseButton);
                this.WaitForDialog(m_folder);
            });
        }

        // ===========[ Helper Methods ]===================================
        private void Show (Action<PathSelectionControl> style, Func<PathSelectionControl> make = null)
        {
            GtkTestThread.Run(() =>
            {
                m_control = (make ?? PathSelectionControl.New)();
                m_control.SelectedPathChanged += this.Control_SelectedPathChanged;
                style(m_control);
                m_other = Gtk.Entry.New();
                m_window = new TestWindow(m_control, m_other);
            });
            GtkTestThread.WaitUntil(() => m_control.GetMapped() && (m_control.GetWidth() > 0), "the control is showing");
        }

        /// <summary>Has the whole path of a file under the fixed root typed, with the edit still going on</summary>
        private void StartEditingUnderTheFixedRoot ()
        {
            this.Show(control =>
            {
                control.FixedRootPath = m_root;
                control.ShortenPathToFixedRoot = true;
                control.SelectedPath = m_file + "x";
            });
            HiddenKeyboard.Focus(m_control.TextField);
            HiddenKeyboard.Tap("End");
            HiddenKeyboard.Tap("BackSpace");
            GtkTestThread.WaitUntil(() => m_control.SelectedPath == m_file, "the key");
        }

        private PathSelectionControl MakeForLeakTest ()
        {
            PathSelectionControl control = PathSelectionControl.New();
            control.PathType = ePathType.Folder;
            control.TreatNonExistentPathAsInvalid = true;
            control.IsOpenInExplorerButtonAllowed = true;
            control.TextBoxHeader = "A folder";
            control.SelectedPath = m_folder;
            return control;
        }

        private void Control_SelectedPathChanged (object sender, EventArgs e) => m_paths.Add(m_control.SelectedPath);
        private string ReadText () => GtkTestThread.Run(m_control.TextField.GetText);

        // Selects what is there and types a key at a time, as a person does
        private void TypeOver (string text)
        {
            HiddenKeyboard.Focus(m_control.TextField);
            HiddenKeyboard.Tap("ctrl+a");
            foreach (char character in text)
            {
                HiddenKeyboard.Tap(character == ' ' ? "space" : character.ToString());
            }
        }

        private void WaitForPointerOverRevealButton ()
        {
            GtkTestThread.WaitUntil(() => m_control.RevealButton.CurrentState == eManagedButtonState.PointerOver, "the button is under the pointer");
        }

        /// <summary>Waits for the dialog to be open and done finding its way to <paramref name="folder"/></summary>
        private Gtk.FileChooserDialog WaitForDialog (string folder)
        {
            GtkTestThread.WaitUntil(() => (FindDialog()?.GetMapped() == true) && (FindDialog().GetCurrentFolder()?.GetPath() == folder), $"the file dialog opened in {folder}");
            return GtkTestThread.Run(FindDialog);
        }

        // The one window that belongs to another
        private static Gtk.FileChooserDialog FindDialog ()
        {
            Gio.ListModel windows = Gtk.Window.GetToplevels();
            for (uint index = 0; index < windows.GetNItems(); ++index)
            {
                if (windows.GetObject(index) is Gtk.FileChooserDialog dialog)
                {
                    return dialog;
                }
            }

            return null;
        }

        private static void Accept (Gtk.FileChooserDialog dialog)
        {
            HiddenPointer.Click(GtkTestThread.Run(() => dialog.GetWidgetForResponse((int)Gtk.ResponseType.Accept)));
        }
    }

    /// <summary>Remembers what it was asked to show, where the real one would open a file manager on the desktop of whoever runs the tests</summary>
    [GObject.Subclass<PathSelectionControl>]
    internal partial class RevealRecorder : PathSelectionControl
    {
        public List<string> Shown { get; } = new List<string>();

        public static PathSelectionControl Make () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());
        internal override void ShowInFileManager (string path) => this.Shown.Add(path);
    }
}
