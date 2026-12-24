// ePathType and eFileDialogType moved to AJut.UX, in the same namespace, so every stack's PathSelectionControl and the
// rules they share use one of each. These forward anything built against them here to where they are now.
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(AJut.UX.Controls.ePathType))]
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(AJut.UX.Controls.eFileDialogType))]

namespace AJut.UX.Controls
{
    using AJut;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Input;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.Windows.Storage.Pickers;
    using DPUtils = AJut.UX.DPUtils<PathSelectionControl>;

    // ===========[ PathSelectionControl ]==============================================
    // WinUI3 path selection control. Shows a TextBox for path entry and a browse
    // button that opens a file or folder picker. Optional "show in explorer" button.
    //
    // Visual feedback: the outer border turns red when the path is invalid and
    // accent-colored when the control is focused (using VSM BorderStates group).
    // The text box's own focused look is a separate group (TextBoxFocusStates),
    // so it stays while focus is inside, even with an invalid path.
    //
    // Template parts:
    //   PART_Root              - outer Border (receives border-brush VSM changes)
    //   PART_PathTextBox       - inner TextBox (path entry + Ctrl+Up in Folder mode)
    //   PART_BrowseButton      - Button that opens the OS picker
    //   PART_ShowInExplorerButton - Button that opens Explorer at the path (optional)

    [TemplatePart(Name = nameof(PART_Root), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_PathTextBox), Type = typeof(TextBox))]
    [TemplatePart(Name = nameof(PART_BrowseButton), Type = typeof(ButtonBase))]
    [TemplatePart(Name = nameof(PART_ShowInExplorerButton), Type = typeof(ButtonBase))]
    public class PathSelectionControl : Control
    {
        // ===========[ Const/Static ]=============================================
        private const string kAllFilesName = "All files";

        // ===========[ Instance fields ]==========================================
        private Border PART_Root;
        private TextBox PART_PathTextBox;
        private ButtonBase PART_BrowseButton;
        private ButtonBase PART_ShowInExplorerButton;

        private bool m_blockPathSync;
        private bool m_isFocused;

        // ===========[ Construction ]=============================================
        public PathSelectionControl()
        {
            this.DefaultStyleKey = typeof(PathSelectionControl);
            this.GotFocus += this.OnGotFocus;
            this.LostFocus += this.OnLostFocus;
            this.EvaluatePath(null);
        }

        // ===========[ Dependency Properties ]====================================

        public static readonly DependencyProperty PathTypeProperty = DPUtils.Register(
            _ => _.PathType,
            (d, e) => d.EvaluatePath(d.SelectedPath));
        public ePathType PathType
        {
            get => (ePathType)this.GetValue(PathTypeProperty);
            set => this.SetValue(PathTypeProperty, value);
        }

        public static readonly DependencyProperty FileFilterProperty = DPUtils.Register(_ => _.FileFilter, "*.*", (d, e) => d.EvaluatePath(d.SelectedPath));
        public string FileFilter
        {
            get => (string)this.GetValue(FileFilterProperty);
            set => this.SetValue(FileFilterProperty, value);
        }

        public static readonly DependencyProperty FileDialogTypeProperty = DPUtils.Register(_ => _.FileDialogType, eFileDialogType.OpenFile);
        public eFileDialogType FileDialogType
        {
            get => (eFileDialogType)this.GetValue(FileDialogTypeProperty);
            set => this.SetValue(FileDialogTypeProperty, value);
        }

        public static readonly DependencyProperty SelectedPathProperty = DPUtils.Register(_ => _.SelectedPath, (d, e) => d.OnSelectedPathChanged(e.NewValue));
        public string SelectedPath
        {
            get => (string)this.GetValue(SelectedPathProperty);
            set => this.SetValue(SelectedPathProperty, value);
        }

        public static readonly DependencyProperty IsPathValidProperty = DPUtils.Register(_ => _.IsPathValid, false, (d,e) => d.OnIsPathValidChanged(e));
        public bool IsPathValid
        {
            get => (bool)this.GetValue(IsPathValidProperty);
            private set => this.SetValue(IsPathValidProperty, value);
        }


        public static readonly DependencyProperty DoesPathExistProperty = DPUtils.Register(_ => _.DoesPathExist, false);
        public bool DoesPathExist
        {
            get => (bool)this.GetValue(DoesPathExistProperty);
            private set => this.SetValue(DoesPathExistProperty, value);
        }

        public static readonly DependencyProperty InvalidPathReasonProperty = DPUtils.Register(_ => _.InvalidPathReason);
        public string InvalidPathReason
        {
            get => (string)this.GetValue(InvalidPathReasonProperty);
            private set => this.SetValue(InvalidPathReasonProperty, value);
        }

        public static readonly DependencyProperty TreatEmptyPathAsInvalidProperty = DPUtils.Register(_ => _.TreatEmptyPathAsInvalid, (d, e) => d.EvaluatePath(d.SelectedPath));
        public bool TreatEmptyPathAsInvalid
        {
            get => (bool)this.GetValue(TreatEmptyPathAsInvalidProperty);
            set => this.SetValue(TreatEmptyPathAsInvalidProperty, value);
        }

        public static readonly DependencyProperty TreatNonExistentPathAsInvalidProperty = DPUtils.Register(_ => _.TreatNonExistentPathAsInvalid, (d, e) => d.EvaluatePath(d.SelectedPath));
        public bool TreatNonExistentPathAsInvalid
        {
            get => (bool)this.GetValue(TreatNonExistentPathAsInvalidProperty);
            set => this.SetValue(TreatNonExistentPathAsInvalidProperty, value);
        }

        public static readonly DependencyProperty FixedRootPathProperty = DPUtils.Register(_ => _.FixedRootPath, (d, e) => d.EvaluatePath(d.SelectedPath));
        /// <summary>A directory that the SelectedPath must be located under.</summary>
        public string FixedRootPath
        {
            get => (string)this.GetValue(FixedRootPathProperty);
            set => this.SetValue(FixedRootPathProperty, value);
        }

        public static readonly DependencyProperty InitialBrowseRootProperty = DPUtils.Register(
            _ => _.InitialBrowseRoot);
        /// <summary>Starting directory for the picker when no valid path is selected.</summary>
        public string InitialBrowseRoot
        {
            get => (string)this.GetValue(InitialBrowseRootProperty);
            set => this.SetValue(InitialBrowseRootProperty, value);
        }

        public static readonly DependencyProperty ShortenPathToFixedRootProperty = DPUtils.Register(_ => _.ShortenPathToFixedRoot, (d, e) => d.EvaluatePath(d.SelectedPath));
        /// <summary>When true, SelectedPath is stored relative to FixedRootPath.</summary>
        public bool ShortenPathToFixedRoot
        {
            get => (bool)this.GetValue(ShortenPathToFixedRootProperty);
            set => this.SetValue(ShortenPathToFixedRootProperty, value);
        }

        public static readonly DependencyProperty BrowsePromptProperty = DPUtils.Register(_ => _.BrowsePrompt, "Select");
        public string BrowsePrompt
        {
            get => (string)this.GetValue(BrowsePromptProperty);
            set => this.SetValue(BrowsePromptProperty, value);
        }

        public static readonly DependencyProperty UnsetTextPromptProperty = DPUtils.Register(_ => _.UnsetTextPrompt);
        public string UnsetTextPrompt
        {
            get => (string)this.GetValue(UnsetTextPromptProperty);
            set => this.SetValue(UnsetTextPromptProperty, value);
        }

        public static readonly DependencyProperty IsReadOnlyProperty = DPUtils.Register(_ => _.IsReadOnly, (d, e) => d.UpdateVisualState());
        /// <summary>
        /// Shows the path without letting it change: it takes no typing, the browse button is off, and Ctrl+Up doesn't move
        /// to the parent folder. Showing the path in Explorer still works, since that changes nothing. A read-only
        /// PropertyGrid disables its rows' editors outright, so this is for a path shown read-only anywhere else.
        /// </summary>
        public bool IsReadOnly
        {
            get => (bool)this.GetValue(IsReadOnlyProperty);
            set => this.SetValue(IsReadOnlyProperty, value);
        }

        public static readonly DependencyProperty IsOpenInExplorerButtonAllowedProperty = DPUtils.Register(_ => _.IsOpenInExplorerButtonAllowed, (d, e) => d.UpdateVisualState());
        public bool IsOpenInExplorerButtonAllowed
        {
            get => (bool)this.GetValue(IsOpenInExplorerButtonAllowedProperty);
            set => this.SetValue(IsOpenInExplorerButtonAllowedProperty, value);
        }

        public static readonly DependencyProperty DefaultButtonMDL2IconProperty = DPUtils.Register(_ => _.DefaultButtonMDL2Icon, "\xE712");
        public string DefaultButtonMDL2Icon
        {
            get => (string)this.GetValue(DefaultButtonMDL2IconProperty);
            set => this.SetValue(DefaultButtonMDL2IconProperty, value);
        }

        public static readonly DependencyProperty OpenInExplorerMDL2IconProperty = DPUtils.Register(_ => _.OpenInExplorerMDL2Icon, "\xE8A7");
        public string OpenInExplorerMDL2Icon
        {
            get => (string)this.GetValue(OpenInExplorerMDL2IconProperty);
            set => this.SetValue(OpenInExplorerMDL2IconProperty, value);
        }

        public static readonly DependencyProperty TextBoxHeaderProperty = DPUtils.Register(_ => _.TextBoxHeader);
        public string TextBoxHeader
        {
            get => (string)this.GetValue(TextBoxHeaderProperty);
            set => this.SetValue(TextBoxHeaderProperty, value);
        }

        public static readonly DependencyProperty TextBoxHeightProperty = DPUtils.Register(_ => _.TextBoxHeight, double.NaN);
        /// <summary>
        /// The fixed height of the well the path text box sits in, 22 in the default style, as NumericEditor's. NaN sizes it
        /// to the text: FontSize plus TextBoxPadding. The text stays centered in a taller well, and a shorter one clips the
        /// padding first, evenly top and bottom.
        /// </summary>
        public double TextBoxHeight
        {
            get => (double)this.GetValue(TextBoxHeightProperty);
            set => this.SetValue(TextBoxHeightProperty, value);
        }

        public static readonly DependencyProperty TextBoxPaddingProperty = DPUtils.Register(_ => _.TextBoxPadding);
        public Thickness TextBoxPadding
        {
            get => (Thickness)this.GetValue(TextBoxPaddingProperty);
            set => this.SetValue(TextBoxPaddingProperty, value);
        }

        public static readonly DependencyProperty CurrentToolTipProperty = DPUtils.Register(_ => _.CurrentToolTip);
        public string CurrentToolTip
        {
            get => (string)this.GetValue(CurrentToolTipProperty);
            set => this.SetValue(CurrentToolTipProperty, value);
        }

        // ===========[ Template application ]=====================================
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            // Unhook previous template children
            if (this.PART_PathTextBox != null)
            {
                this.PART_PathTextBox.KeyDown -= this.PathTextBox_OnKeyDown;
                this.PART_PathTextBox.LostFocus -= this.PathTextBox_OnLostFocus;
                this.PART_PathTextBox.TextChanged -= this.PathTextBox_OnTextChanged;
            }

            if (this.PART_BrowseButton != null)
            {
                this.PART_BrowseButton.Click -= this.BrowseButton_OnClick;
            }

            if (this.PART_ShowInExplorerButton != null)
            {
                this.PART_ShowInExplorerButton.Click -= this.ShowInExplorerButton_OnClick;
            }

            this.PART_Root = (Border)this.GetTemplateChild(nameof(PART_Root));
            this.PART_PathTextBox = (TextBox)this.GetTemplateChild(nameof(PART_PathTextBox));
            this.PART_BrowseButton = (ButtonBase)this.GetTemplateChild(nameof(PART_BrowseButton));
            this.PART_ShowInExplorerButton = (ButtonBase)this.GetTemplateChild(nameof(PART_ShowInExplorerButton));

            if (this.PART_PathTextBox != null)
            {
                // Sync current SelectedPath value -> TextBox (handles template-applied-after-value case)
                m_blockPathSync = true;
                try
                {
                    this.PART_PathTextBox.Text = this.SelectedPath ?? string.Empty;
                }
                finally
                {
                    m_blockPathSync = false;
                }

                this.PART_PathTextBox.KeyDown += this.PathTextBox_OnKeyDown;
                this.PART_PathTextBox.LostFocus += this.PathTextBox_OnLostFocus;
                this.PART_PathTextBox.TextChanged += this.PathTextBox_OnTextChanged;
            }

            if (this.PART_BrowseButton != null)
            {
                this.PART_BrowseButton.Click += this.BrowseButton_OnClick;
            }

            if (this.PART_ShowInExplorerButton != null)
            {
                this.PART_ShowInExplorerButton.Click += this.ShowInExplorerButton_OnClick;
            }

            this.UpdateVisualState();
        }

        // ===========[ Public helpers ]============================================
        public string GetFullyExpandedPath(string path = null)
        {
            return PathSelectionRules.GetFullyExpandedPath(path ?? this.SelectedPath ?? string.Empty, this.FixedRootPath);
        }

        // ===========[ Property change handlers ]================================
        private void OnSelectedPathChanged(string newPath)
        {
            if (m_blockPathSync)
            {
                return;
            }

            if (this.PART_PathTextBox != null)
            {
                m_blockPathSync = true;
                try
                {
                    this.PART_PathTextBox.Text = newPath ?? string.Empty;
                    // Scroll to end so the file/folder name (not the drive letter) is visible
                    this.DispatcherQueue?.TryEnqueue(
                        Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                        () => this.PART_PathTextBox.Select(this.PART_PathTextBox.Text.Length, 0));
                }
                finally
                {
                    m_blockPathSync = false;
                }
            }

            this.EvaluatePath(newPath);
        }

        // ===========[ TextBox event handlers ]===================================
        private void PathTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (m_blockPathSync)
            {
                return;
            }

            string text = this.PART_PathTextBox.Text;
            m_blockPathSync = true;
            try
            {
                this.SelectedPath = text;
            }
            finally
            {
                m_blockPathSync = false;
            }

            // The guard above is what stops OnSelectedPathChanged from writing the text back out
            // from under the caret, but it also makes it bail before it evaluates - so a typed path
            // has to be evaluated from here or it never gets validated at all.
            this.EvaluatePath(text);
        }

        private void PathTextBox_OnKeyDown(object sender, KeyRoutedEventArgs e)
        {
            // Ctrl+Up: navigate to parent directory (Folder mode only), which changes the path, so never while read-only
            if (this.IsReadOnly
                || (this.PathType != ePathType.Folder)
                || (e.Key != Windows.System.VirtualKey.Up))
            {
                return;
            }

            var ctrlState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(
                Windows.System.VirtualKey.Control);
            bool isCtrlDown = (ctrlState & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;
            if (!isCtrlDown)
            {
                return;
            }

            if (PathSelectionRules.TryGetParentFolder(this.SelectedPath, this.FixedRootPath, out string parentFolder))
            {
                this.SelectedPath = parentFolder;
                e.Handled = true;
            }
        }

        private void PathTextBox_OnLostFocus(object sender, RoutedEventArgs e) => this.CommitText();

        /// <summary>Ends an edit, as focus leaving the text box does: the path was written as it was typed, and is shortened now if it is to be</summary>
        internal void CommitText ()
        {
            string path = this.SelectedPath;
            if (this.TryToApplyPathShorteningIfAny(ref path))
            {
                this.SelectedPath = path;
            }
        }

        // ===========[ Button event handlers ]====================================
        private async void BrowseButton_OnClick(object sender, RoutedEventArgs e)
        {
            // The read-only state disables the button, but a click raised from code still lands here
            if (this.IsReadOnly)
            {
                return;
            }

            string userSelectedPath = null;
            Microsoft.UI.WindowId owner = this.GetWindowId();

            try
            {
                if (this.PathType == ePathType.File)
                {
                    userSelectedPath = await this.PickFileAsync(owner);
                }
                else
                {
                    userSelectedPath = await this.PickFolderAsync(owner);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("PathSelectionControl: OS file picker failed", ex);
            }

            if (userSelectedPath != null)
            {
                this.TryToApplyPathShorteningIfAny(ref userSelectedPath);
                this.SelectedPath = userSelectedPath;
            }
        }

        private void ShowInExplorerButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (!this.IsPathValid)
            {
                return;
            }

            string path = this.GetFullyExpandedPath();
            if (this.PathType == ePathType.File)
            {
                System.Diagnostics.Process.Start("explorer", $"/select,\"{path}\"");
            }
            else
            {
                System.Diagnostics.Process.Start("explorer", $"/n,{path}");
            }
        }

        // ===========[ Focus state handlers ]=====================================
        private void OnGotFocus(object sender, RoutedEventArgs e) { m_isFocused = true; this.UpdateVisualState(); }
        private void OnLostFocus(object sender, RoutedEventArgs e) { m_isFocused = false; this.UpdateVisualState(); }

        // ===========[ Path evaluation ]==========================================

        // The rules are every stack's, so the same path gets the same answer and reason on each one
        private void EvaluatePath(string path)
        {
            PathSelectionRules.Evaluation evaluation = PathSelectionRules.Evaluate(path, this.PathType, this.FileFilter, this.FixedRootPath, this.TreatEmptyPathAsInvalid, this.TreatNonExistentPathAsInvalid);
            this.DoesPathExist = evaluation.DoesPathExist;
            this.IsPathValid = evaluation.IsPathValid;
            this.InvalidPathReason = evaluation.InvalidPathReason;
            this.UpdateVisualState();

            if (!evaluation.IsPathValid)
            {
                this.CurrentToolTip = evaluation.InvalidPathReason;
            }
        }

        // ===========[ Visual state management ]===================================

        private void OnIsPathValidChanged(DependencyPropertyChangedEventArgs<bool> e)
        {
            if (e.NewValue)
            {
                this.SetBinding(CurrentToolTipProperty, this.CreateBinding(nameof(SelectedPath), Microsoft.UI.Xaml.Data.BindingMode.OneWay));
            }
            else
            {
                this.SetBinding(CurrentToolTipProperty, this.CreateBinding(nameof(InvalidPathReason), Microsoft.UI.Xaml.Data.BindingMode.OneWay));
            }
        }

        private void UpdateVisualState()
        {
            // Invalid path takes priority over focused border
            string borderState = !this.IsPathValid && !string.IsNullOrEmpty(this.SelectedPath)
                ? "PathInvalid"
                : m_isFocused ? "Focused" : "Normal";
            VisualStateManager.GoToState(this, borderState, false);

            // The text box keeps its focused look while focus is inside it, valid or not, so the error border above
            // shows on top of it instead of replacing it mid-edit
            VisualStateManager.GoToState(this, m_isFocused ? "TextBoxFocused" : "TextBoxUnfocused", false);

            // Warning icon
            VisualStateManager.GoToState(this,
                !this.IsPathValid && !string.IsNullOrEmpty(this.SelectedPath)
                    ? "WarningShown" : "WarningHidden",
                false);

            // Explorer button - visible only when allowed and path is valid
            VisualStateManager.GoToState(this,
                this.IsOpenInExplorerButtonAllowed && this.IsPathValid
                    ? "ExplorerButtonShown" : "ExplorerButtonHidden",
                false);

            VisualStateManager.GoToState(this, this.IsReadOnly ? "ReadOnly" : "Editable", false);
        }

        // ===========[ OS picker helpers ]=========================================
        // The Windows App SDK's own pickers, rather than the ones of the same names in Windows.Storage.Pickers: those take a
        //  start location only as one of a few known places, so they can't open where the path points. SuggestedFolder is the
        //  one of their folder properties that holds every time. SuggestedStartFolder and SuggestedStartLocation only count
        //  until something was picked, and the dialog opens in that folder from then on.
        private async System.Threading.Tasks.Task<string> PickFileAsync(Microsoft.UI.WindowId owner)
        {
            if (this.FileDialogType == eFileDialogType.OpenFile)
            {
                var picker = new FileOpenPicker(owner);
                this.StartInBrowseFolder(_folder => picker.SuggestedFolder = _folder);
                List<FileTypeChoice> choices = ReadOpenFileTypeChoices(this.FileFilter, out int initialIndex);
                foreach (FileTypeChoice choice in choices)
                {
                    picker.FileTypeChoices.Add(choice.Name, choice.Extensions);
                }

                picker.InitialFileTypeIndex = initialIndex;
                PickFileResult file = await picker.PickSingleFileAsync();
                return file?.Path;
            }
            else
            {
                var picker = new FileSavePicker(owner);
                this.StartInBrowseFolder(_folder => picker.SuggestedFolder = _folder);
                foreach (FileTypeChoice choice in ReadFileTypeChoices(this.FileFilter))
                {
                    picker.FileTypeChoices.Add(choice.Name, choice.Extensions);
                }

                PickFileResult file = await picker.PickSaveFileAsync();
                return file?.Path;
            }
        }

        private async System.Threading.Tasks.Task<string> PickFolderAsync(Microsoft.UI.WindowId owner)
        {
            var picker = new FolderPicker(owner);
            this.StartInBrowseFolder(_folder => picker.SuggestedFolder = _folder);
            PickFolderResult folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }

        // The start folder follows the same rule on every stack. With nothing to go by, it's the desktop.
        private void StartInBrowseFolder(Action<string> setStartFolder)
        {
            string folder = PathSelectionRules.FindBrowseStartFolder(this.SelectedPath, this.PathType, this.InitialBrowseRoot, this.FixedRootPath)
                ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            try
            {
                setStartFolder(folder);
            }
            catch (Exception e)
            {
                // The pickers refuse some folders that are there, ones past the shell's length limit for one. A dialog that
                //  opens somewhere else is still of use.
                Logger.LogError($"PathSelectionControl: the file picker can't start in '{folder}'", e);
            }
        }

        private Microsoft.UI.WindowId GetWindowId() => this.XamlRoot?.ContentIslandEnvironment?.AppWindowId ?? default;

        // ===========[ Path helpers ]=============================================
        private bool TryToApplyPathShorteningIfAny(ref string target)
        {
            if (this.ShortenPathToFixedRoot && PathSelectionRules.TryShortenToFixedRoot(target, this.FixedRootPath, out string shortenedPath))
            {
                target = shortenedPath;
                return true;
            }

            return false;
        }

        /// <summary>
        /// The filter's groups, as the pickers take them: each one's description and its extensions, "*" for any. None at all
        /// for a filter that takes any file, which the pickers read the same way. The pickers list a name once, so groups that
        /// share one share a choice.
        /// </summary>
        internal static List<FileTypeChoice> ReadFileTypeChoices(string filter)
        {
            var choices = new List<FileTypeChoice>();
            if (string.IsNullOrEmpty(filter) || filter == "*.*" || filter == "*")
            {
                return choices;
            }

            string[] parts = filter.Split('|');
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                string name = parts[i].Trim();
                var extensions = new List<string>();
                foreach (string pattern in parts[i + 1].Split(';'))
                {
                    string ext = pattern.Trim();
                    if (ext == "*.*" || ext == "*")
                    {
                        extensions.Add("*");
                    }
                    else if (ext.StartsWith("*."))
                    {
                        extensions.Add(ext.Substring(1));
                    }
                }

                AddFileTypes(choices, name, extensions);
            }

            if (choices.Count == 0)
            {
                AddFileTypes(choices, kAllFilesName, ["*"]);
            }

            return choices;
        }

        /// <summary>
        /// The choices the open dialog lists, and the one it starts on (-1 when there are none). It starts on everything the
        /// filter takes, so no file that could be picked looks as if it isn't there: on a choice for any file when there is one,
        /// else on one added last with the types of all the others.
        /// </summary>
        internal static List<FileTypeChoice> ReadOpenFileTypeChoices(string filter, out int initialIndex)
        {
            List<FileTypeChoice> choices = ReadFileTypeChoices(filter);
            initialIndex = choices.FindIndex(_choice => _choice.Extensions.Contains("*"));
            if (initialIndex == -1 && choices.Count > 0)
            {
                if (choices.Count > 1)
                {
                    AddFileTypes(choices, kAllFilesName, choices.SelectMany(_choice => _choice.Extensions).ToArray());
                }

                initialIndex = choices.FindIndex(_choice => _choice.Name == kAllFilesName);
                initialIndex = (initialIndex == -1) ? 0 : initialIndex;
            }

            return choices;
        }

        private static void AddFileTypes(List<FileTypeChoice> choices, string name, IReadOnlyList<string> extensions)
        {
            if (extensions.Count == 0)
            {
                return;
            }

            int index = choices.FindIndex(_choice => _choice.Name == name);
            if (index == -1)
            {
                index = choices.Count;
                choices.Add(new FileTypeChoice(name, new List<string>()));
            }

            choices[index].Extensions.AddRange(extensions.Except(choices[index].Extensions).ToArray());
        }

        // ===========[ Subclasses/structs ]=======================================
        /// <summary>One line of a dialog's file types: what it says, and the extensions it shows (".txt", or "*" for any)</summary>
        internal readonly record struct FileTypeChoice(string Name, List<string> Extensions);
    }
}
