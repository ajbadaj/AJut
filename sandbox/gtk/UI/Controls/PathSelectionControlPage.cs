namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;

    /// <summary>The model the PathSelectionControl page binds its fixed root sample to</summary>
    public sealed class PathSampleModel : NotifyPropertyChanged
    {
        private string m_documentPath;

        public string DocumentPath
        {
            get => m_documentPath;
            set => this.SetAndRaiseIfChanged(ref m_documentPath, value);
        }
    }

    public sealed class PathSelectionControlPage : ShowroomPage
    {
        private readonly PathSampleModel m_model = new PathSampleModel();
        private readonly BindingSet m_bindings = new BindingSet();
        private readonly PathSelectionControl m_openFile = PathSelectionControl.New();
        private readonly Gtk.Label m_openFileReadout = ShowroomStyle.Understated(String.Empty);

        // ===========[ Setup/Construction/Teardown ]===========================
        public PathSelectionControlPage ()
            : base("PathSelectionControl", "A path field with a browse button that opens the desktop's file dialog, and an optional button that shows the path in the file manager. The path is checked as it is typed: an invalid one gets a red border and a warning sign, with the reason as the tooltip. The rules are the ones every stack's PathSelectionControl follows, so the same path gets the same reason on each.")
        {
            // 1. Open a file: empty and missing both count as invalid, and the file manager can show it once it is there
            m_openFile.PathType = ePathType.File;
            m_openFile.FileDialogType = eFileDialogType.OpenFile;
            m_openFile.UnsetTextPrompt = "Pick or type a file";
            m_openFile.TreatEmptyPathAsInvalid = true;
            m_openFile.TreatNonExistentPathAsInvalid = true;
            m_openFile.IsOpenInExplorerButtonAllowed = true;
            m_openFile.PathEvaluated += this.OpenFile_PathEvaluated;
            this.AddLabeledDemo("Open a file (empty or missing is invalid)", m_openFile);
            this.AddLabeledDemo("It says", m_openFileReadout);
            this.ShowWhatOpenFileSays();

            // 2. A folder: Ctrl+Up goes to the folder above
            this.AddLabeledDemo("A folder (Ctrl+Up goes up)", MakeFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));

            // 3. Save to a text file: the dialog only offers .txt, and a typed path must end in it
            PathSelectionControl saveFile = PathSelectionControl.New();
            saveFile.PathType = ePathType.File;
            saveFile.FileDialogType = eFileDialogType.SaveFile;
            saveFile.FileFilter = "Text files (*.txt)|*.txt";
            saveFile.BrowsePrompt = "Save the notes as";
            saveFile.UnsetTextPrompt = "Somewhere to save notes.txt";
            this.AddLabeledDemo("Save as text (*.txt)", saveFile);

            // 4. Under a fixed root, kept relative to it, and bound to a model
            PathSelectionControl underHome = PathSelectionControl.New();
            underHome.PathType = ePathType.File;
            underHome.FileFilter = "Text|*.txt;*.md|PDF|*.pdf";
            underHome.FixedRootPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            underHome.ShortenPathToFixedRoot = true;
            underHome.TextBoxHeader = "A document in your home folder (.txt, .md, or .pdf)";
            m_bindings.BindSelectedPath(underHome, m_model, nameof(PathSampleModel.DocumentPath), this.ReadDocumentPath, this.WriteDocumentPath);
            this.AddLabeledDemo("Fixed root, shortened", underHome);

            Gtk.Label modelReadout = ShowroomStyle.Understated(String.Empty);
            m_bindings.BindLabel(modelReadout, m_model, nameof(PathSampleModel.DocumentPath), this.ReadDocumentPathText);
            this.AddLabeledDemo("Model says", modelReadout);

            // 5. Disabled
            PathSelectionControl disabled = MakeFolder("/usr/share");
            disabled.SetSensitive(false);
            this.AddLabeledDemo("Disabled", disabled);

            // 6. Compact sizing: the well's height, and the space between it and the text
            PathSelectionControl shortWell = MakeFolder("/usr/share");
            shortWell.TextBoxHeight = 18.0;
            this.AddLabeledDemo("Compact: TextBoxHeight 18", shortWell);

            PathSelectionControl narrowPadding = MakeFolder("/usr/share");
            narrowPadding.TextBoxPadding = new AJutButton.ButtonPadding(2.0, 0.0, 2.0, 0.0);
            this.AddLabeledDemo("Compact: TextBoxPadding 2 across", narrowPadding);

            this.AddCode(
@"PathSelectionControl path = PathSelectionControl.New();
path.PathType = ePathType.File;
path.FileFilter = ""Text|*.txt;*.md|PDF|*.pdf"";
path.FixedRootPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
path.ShortenPathToFixedRoot = true;
bindings.BindSelectedPath(
    path, model, nameof(Model.DocumentPath),
    () => model.DocumentPath, value => model.DocumentPath = value
);"
            );
        }

        protected override void OnTeardown ()
        {
            m_openFile.PathEvaluated -= this.OpenFile_PathEvaluated;
            m_bindings.Dispose();
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>A folder that has to be there, and can be shown in the file manager</summary>
        internal static PathSelectionControl MakeFolder (string path)
        {
            PathSelectionControl folder = PathSelectionControl.New();
            folder.PathType = ePathType.Folder;
            folder.UnsetTextPrompt = "Pick or type a folder";
            folder.TreatNonExistentPathAsInvalid = true;
            folder.IsOpenInExplorerButtonAllowed = true;
            folder.SelectedPath = path;
            return folder;
        }

        private void OpenFile_PathEvaluated (object sender, EventArgs e) => this.ShowWhatOpenFileSays();

        private void ShowWhatOpenFileSays ()
        {
            string valid = m_openFile.DoesPathExist ? "Valid, and there" : "Valid";
            m_openFileReadout.SetText(m_openFile.IsPathValid ? valid : "Invalid: " + m_openFile.InvalidPathReason);
        }

        private string ReadDocumentPath () => m_model.DocumentPath;
        private void WriteDocumentPath (string value) => m_model.DocumentPath = value;
        private string ReadDocumentPathText () => m_model.DocumentPath ?? "(none)";
    }
}
