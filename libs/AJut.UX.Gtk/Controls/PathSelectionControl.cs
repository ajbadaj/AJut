namespace AJut.UX.Controls
{
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using AJut;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using static AJut.UX.Controls.AJutButton;

    // ===========[ PathSelectionControl ]=======================================
    // A path field with a browse button and an optional show in the file manager button, the GTK
    // counterpart of the control of the same name on WinUI3, WPF, and AppKit. Whether the path is
    // valid, and why not, whether it is there, where browsing starts, how it is kept relative to
    // FixedRootPath and the folder above it are all AJut.UX's PathSelectionRules, which every
    // stack's control follows, so a path gets the same answer and reason on each. This class shows
    // the result and runs GTK's file dialog.
    //
    // The look is WinUI3's: a bordered row (thicker along the bottom, rounded at every corner)
    // holding the text in a well that lights up while focused, the warning sign while the path is
    // invalid, then the buttons. The border is the accent while the text has the focus, and the
    // invalid color while the path is invalid and not empty, which wins.
    //
    // Editing, as on the other stacks:
    //  - Every keystroke sets SelectedPath and judges it again.
    //  - Leaving the field, or Return, makes the path relative to FixedRootPath when
    //    ShortenPathToFixedRoot is set. Going to another window isn't leaving the field.
    //  - Ctrl+Up in Folder mode goes to the folder above.
    //  - A browse puts the pick in, shortened the same way.
    //
    // Out of editing, a path too long for the field shows its end (the file or folder's name), as
    // on WinUI3. The caret is what does it: a Gtk.Text always keeps its caret in view, so it goes
    // to the end.
    //
    // The dialog belongs to the control's window, which goes on working while it is open, and a click
    // elsewhere in the window leaves it open. Another click on the browse button closes it and opens a
    // new one in front. A control taken out of its window closes the dialog with nothing chosen.
    //
    // The path is a Gtk.Text, GTK's editable text with no frame of its own, so selecting, copying,
    // undo and input methods are GTK's. It takes the AJut palette through the "ajut-path" rules in
    // StockWidgetTheme. Everything put on it and on the buttons goes through WeakRelay, or the
    // control would never be collected.
    /// <summary>
    /// A file or folder path field with a browse button that opens the desktop's file dialog, and an optional button that shows
    /// the path in the file manager. It judges the path as it is typed (syntax, the fixed root, the filter, whether it is there)
    /// and shows an invalid one with a red border, a warning sign and the reason as its tooltip.
    /// </summary>
    [GObject.Subclass<CustomWidget>]
    public partial class PathSelectionControl : CustomWidget
    {
        private const int kButtonWidth = 26;
        private const double kBorderThickness = SnapshotXT.kFieldBorderThickness;
        private const double kWellMargin = 3.0;
        private const int kWarningWidth = 22;
        private const int kHeaderSpacing = 4;

        // GTK's own class for what is dimmed. Unthemed it is all that dims the path; the themed rules take over from it.
        private const string kDimClass = "dim-label";

        private readonly Gtk.Text m_text = Gtk.Text.New();
        private readonly PathSelectionButton m_revealButton = PathSelectionButton.New(isBrowse: false);
        private readonly PathSelectionButton m_browseButton = PathSelectionButton.New(isBrowse: true);

        private string m_selectedPath;
        private ePathType m_pathType = ePathType.File;
        private string m_fileFilter = "*.*";
        private string m_fixedRootPath;
        private bool m_shortenPathToFixedRoot;
        private bool m_treatEmptyPathAsInvalid;
        private bool m_treatNonExistentPathAsInvalid;
        private string m_browsePrompt = "Select";
        private string m_unsetTextPrompt;
        private bool m_isOpenInExplorerButtonAllowed;
        private string m_textBoxHeader;
        private double m_textBoxHeight = 22.0;
        private ButtonPadding m_textBoxPadding = new ButtonPadding(7.0, 2.0, 7.0, 2.0);
        private bool m_isFocused;
        private bool m_isShowingText;
        private FieldLeaveWatch m_textLeaveWatch;
        private Gio.Cancellable m_openDialog;
        private PathSelectionRules.Evaluation m_evaluation;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a control with no path yet, for a file to open</summary>
        public static PathSelectionControl New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kFewestCharacters = 8;
            const int kUsualCharacters = 32;

            // 1. The path. Monospace is GTK's own class.
            m_text.AddCssClass("ajut-path");
            m_text.AddCssClass("monospace");
            m_text.SetWidthChars(kFewestCharacters);
            m_text.SetMaxWidthChars(kUsualCharacters);
            m_text.OnChanged += WeakRelay.For<PathSelectionControl, Gtk.Editable>(this, OnTextChanged);

            Gtk.EventControllerFocus focus = Gtk.EventControllerFocus.New();
            focus.OnEnter += WeakRelay.For<PathSelectionControl, Gtk.EventControllerFocus>(this, OnTextFocused);
            focus.OnLeave += WeakRelay.For<PathSelectionControl, Gtk.EventControllerFocus>(this, OnTextUnfocused);
            m_text.AddController(focus);
            m_textLeaveWatch = new FieldLeaveWatch(m_text, this.OnTextLeft);

            // Ahead of the text. Return is watched for here because, with GirCore 0.8.1, a handler on Gtk.Text's own activate signal has GTK
            //  report a misuse (g_value_type_compatible) at each Return.
            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            keys.OnKeyPressed += WeakRelay.For<PathSelectionControl, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnTextKeyPressed);
            m_text.AddController(keys);
            m_text.SetParent(this);

            // 2. The buttons
            m_revealButton.SetTooltipText("Show in the file manager");
            m_revealButton.Clicked += WeakRelay.ForEvent<PathSelectionControl, EventArgs>(this, OnRevealClicked);
            m_revealButton.SetParent(this);
            m_browseButton.SetTooltipText(m_browsePrompt);
            m_browseButton.Clicked += WeakRelay.ForEvent<PathSelectionControl, EventArgs>(this, OnBrowseClicked);
            m_browseButton.SetParent(this);

            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
            this.OnUnrealize += this.OnOwnUnrealize;

            this.SayWhatItIs();
            this.Evaluate();
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="SelectedPath"/> changes: from typing, a browse, Ctrl+Up, shortening or code</summary>
        public event EventHandler<EventArgs> SelectedPathChanged;

        /// <summary>
        /// Raised each time the path has been judged, so <see cref="IsPathValid"/>, <see cref="DoesPathExist"/> and
        /// <see cref="InvalidPathReason"/> are current: after the path or any setting it is judged by changes
        /// </summary>
        public event EventHandler<EventArgs> PathEvaluated;

        private static void OnTextChanged (PathSelectionControl self, Gtk.Editable text)
        {
            if (!self.m_isShowingText)
            {
                self.SelectedPath = self.m_text.GetText();
            }
        }

        private static void OnTextFocused (PathSelectionControl self, Gtk.EventControllerFocus focus) => self.SetFocused(true);

        private static void OnTextUnfocused (PathSelectionControl self, Gtk.EventControllerFocus focus) => self.SetFocused(false);

        private void OnTextLeft ()
        {
            this.ApplyPathShorteningIfAny();
            this.ShowEndOfText();
        }

        private static bool OnTextKeyPressed (PathSelectionControl self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            if (e.Keyval is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter or Gdk.Constants.KEY_ISO_Enter)
            {
                // Keeps the field focused, and makes the path relative to the fixed root, as leaving it does
                self.ApplyPathShorteningIfAny();
                return true;
            }

            bool isUp = e.Keyval is Gdk.Constants.KEY_Up or Gdk.Constants.KEY_KP_Up;
            return isUp && ((e.State & Gdk.ModifierType.ControlMask) != 0) && self.TryStepUpAFolder();
        }

        private static void OnRevealClicked (PathSelectionControl self, EventArgs e) => self.Reveal();
        private static void OnBrowseClicked (PathSelectionControl self, EventArgs e) => self.Browse();

        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            if (this.IsSensitive())
            {
                m_text.RemoveCssClass(kDimClass);
            }
            else
            {
                m_text.AddCssClass(kDimClass);
            }

            this.QueueDraw();
        }

        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => this.CloseDialog();

        // ===========[ Properties ]============================================
        /// <summary>Whether the path names a file (the default) or a folder, which decides the dialog and the checks</summary>
        public ePathType PathType
        {
            get => m_pathType;
            set
            {
                m_pathType = value;
                this.SayWhatItIs();
                this.Evaluate();
            }
        }

        /// <summary>
        /// The file filter, as Description|*.ext;*.ext2 (groups separated by '|') or just its patterns (*.ext), applied to the
        /// dialog and to a typed path. *.*, the default, takes any file.
        /// </summary>
        public string FileFilter
        {
            get => m_fileFilter;
            set
            {
                m_fileFilter = value;
                this.Evaluate();
            }
        }

        /// <summary>Whether browsing for a file opens it (the default) or saves to it. Only for <see cref="ePathType.File"/>.</summary>
        public eFileDialogType FileDialogType { get; set; } = eFileDialogType.OpenFile;

        /// <summary>The path, as typed or picked; relative to <see cref="FixedRootPath"/> once shortened</summary>
        public string SelectedPath
        {
            get => m_selectedPath;
            set
            {
                if (m_selectedPath == value)
                {
                    return;
                }

                m_selectedPath = value;
                this.ShowText(value);
                this.Evaluate();
                this.SelectedPathChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Whether the path can be used: an empty path counts, unless <see cref="TreatEmptyPathAsInvalid"/></summary>
        public bool IsPathValid => m_evaluation.IsPathValid;

        /// <summary>Whether the path is there, as the kind of thing <see cref="PathType"/> says</summary>
        public bool DoesPathExist => m_evaluation.DoesPathExist;

        /// <summary>Why the path can't be used, or null while it can</summary>
        public string InvalidPathReason => m_evaluation.InvalidPathReason;

        /// <summary>What the control's tooltip shows: the path while it is valid, else why it isn't</summary>
        public string CurrentToolTip => m_evaluation.IsPathValid ? m_selectedPath : m_evaluation.InvalidPathReason;

        /// <summary>Whether an empty path is invalid, rather than just unset</summary>
        public bool TreatEmptyPathAsInvalid
        {
            get => m_treatEmptyPathAsInvalid;
            set
            {
                m_treatEmptyPathAsInvalid = value;
                this.Evaluate();
            }
        }

        /// <summary>Whether a path that isn't there is invalid</summary>
        public bool TreatNonExistentPathAsInvalid
        {
            get => m_treatNonExistentPathAsInvalid;
            set
            {
                m_treatNonExistentPathAsInvalid = value;
                this.Evaluate();
            }
        }

        /// <summary>A folder a rooted path must be under; a relative path is taken to be under it</summary>
        public string FixedRootPath
        {
            get => m_fixedRootPath;
            set
            {
                m_fixedRootPath = value;
                this.Evaluate();
            }
        }

        /// <summary>The folder browsing starts in while no path is selected (<see cref="FixedRootPath"/> comes first, when there is one)</summary>
        public string InitialBrowseRoot { get; set; }

        /// <summary>Whether a path under <see cref="FixedRootPath"/> is kept relative to it: after a browse, and when typing ends</summary>
        public bool ShortenPathToFixedRoot
        {
            get => m_shortenPathToFixedRoot;
            set
            {
                m_shortenPathToFixedRoot = value;
                this.Evaluate();
            }
        }

        /// <summary>The dialog's title, and the browse button's tooltip</summary>
        public string BrowsePrompt
        {
            get => m_browsePrompt;
            set
            {
                m_browsePrompt = value;
                m_browseButton.SetTooltipText(value);
            }
        }

        /// <summary>The prompt the field shows while no path is set</summary>
        public string UnsetTextPrompt
        {
            get => m_unsetTextPrompt;
            set
            {
                m_unsetTextPrompt = value;
                m_text.SetPlaceholderText(value);
                this.SayWhatItIs();
            }
        }

        /// <summary>Whether the show in the file manager button is offered. It shows while the path is valid and there.</summary>
        public bool IsOpenInExplorerButtonAllowed
        {
            get => m_isOpenInExplorerButtonAllowed;
            set
            {
                m_isOpenInExplorerButtonAllowed = value;
                this.QueueResize();
                this.ShowEvaluation();
            }
        }

        /// <summary>A header shown above the field, or null for none</summary>
        public string TextBoxHeader
        {
            get => m_textBoxHeader;
            set
            {
                m_textBoxHeader = String.IsNullOrEmpty(value) ? null : value;
                this.SayWhatItIs();
                this.QueueResize();
            }
        }

        /// <summary>The height of the field's well, in pixels</summary>
        public double TextBoxHeight
        {
            get => m_textBoxHeight;
            set
            {
                m_textBoxHeight = value;
                this.QueueResize();
            }
        }

        /// <summary>The space between the field's well and its text: 2 above and below and 7 across by default, which keeps the text clear of the frame</summary>
        public ButtonPadding TextBoxPadding
        {
            get => m_textBoxPadding;
            set
            {
                m_textBoxPadding = value;
                this.QueueResize();
            }
        }

        /// <summary>The text field inside, for anything not passed through here</summary>
        public Gtk.Text TextField => m_text;

        internal PathSelectionButton BrowseButton => m_browseButton;
        internal PathSelectionButton RevealButton => m_revealButton;

        // An empty path that isn't allowed is invalid too, but a field nobody has filled in yet isn't shown as a mistake
        private bool IsShowingInvalid => !m_evaluation.IsPathValid && !String.IsNullOrEmpty(m_selectedPath);

        private int FrameHeight => (int)Math.Ceiling(m_textBoxHeight + (2.0 * kWellMargin) + (3.0 * kBorderThickness));

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// <paramref name="path"/> (the selected path when null) as a rooted path: a relative path is taken to be under
        /// <see cref="FixedRootPath"/>
        /// </summary>
        public string GetFullyExpandedPath (string path = null)
        {
            return PathSelectionRules.GetFullyExpandedPath(path ?? m_selectedPath ?? String.Empty, m_fixedRootPath);
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            // The buttons take what they are given, and GTK wants every child asked
            m_revealButton.Measure(orientation, -1, out _, out _, out _, out _);
            m_browseButton.Measure(orientation, -1, out _, out _, out _, out _);
            m_text.Measure(orientation, -1, out int textMinimum, out int textNatural, out _, out _);
            this.MeasureHeader(out int headerWidth, out int headerHeight);
            if (orientation == Gtk.Orientation.Vertical)
            {
                minimum = headerHeight + this.FrameHeight;
                natural = minimum;
                return;
            }

            // Always with room for the warning sign and each button there can be, so showing one never changes the control's size
            double around = (2.0 * (kBorderThickness + kWellMargin)) + m_textBoxPadding.Left + m_textBoxPadding.Right + kWarningWidth + kButtonWidth;
            if (m_isOpenInExplorerButtonAllowed)
            {
                around += kButtonWidth;
            }

            minimum = textMinimum + (int)Math.Ceiling(around);
            natural = Math.Max(headerWidth, textNatural + (int)Math.Ceiling(around));
            natural = Math.Max(minimum, natural);
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            // 1. The buttons, inside the frame's border, from the end
            int frameTop = height - this.FrameHeight;
            double rowTop = frameTop + kBorderThickness;
            double rowHeight = this.FrameHeight - (3.0 * kBorderThickness);
            double end = width - kBorderThickness - kButtonWidth;
            PlaceChild(m_browseButton, end, rowTop, kButtonWidth, rowHeight);
            if (m_revealButton.ShouldLayout())
            {
                PlaceChild(m_revealButton, end - kButtonWidth, rowTop, kButtonWidth, rowHeight);
            }

            // 2. The text, which puts itself in the middle of the height it gets. A well shorter than a line of it still gets a whole
            //  line, around the same middle, and cuts it off when it draws.
            Box well = this.FindWell(width, height);
            m_text.Measure(Gtk.Orientation.Vertical, -1, out int lineHeight, out _, out _, out _);
            double roomTop = well.Y + m_textBoxPadding.Top;
            double roomHeight = well.Height - m_textBoxPadding.Top - m_textBoxPadding.Bottom;
            double textHeight = Math.Max(lineHeight, roomHeight);
            PlaceChild(
                m_text,
                well.X + m_textBoxPadding.Left,
                roomTop + ((roomHeight - textHeight) / 2.0),
                well.Width - m_textBoxPadding.Left - m_textBoxPadding.Right,
                textHeight
            );
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kWarningSize = 14.0;

            int width = this.GetWidth();
            int height = this.GetHeight();
            int frameHeight = this.FrameHeight;
            int frameTop = height - frameHeight;
            bool isEnabled = this.IsSensitive();
            Box well = this.FindWell(width, height);

            // 1. The header
            if (m_textBoxHeader != null)
            {
                using (Pango.Layout header = this.CreatePangoLayout(m_textBoxHeader))
                {
                    header.SetWidth(Pango.Functions.UnitsFromDouble(width));
                    header.SetEllipsize(Pango.EllipsizeMode.End);
                    snapshot.AppendText(header, 0.0, 0.0, ThemedColors.Get(isEnabled ? MobileLook.NumericEditor.Label : MobileLook.NumericEditor.ReadOnlyText));
                }
            }

            // 2. The frame's surface and everything on it, cut to its rounded corners
            snapshot.PushFieldFrame(isEnabled ? MobileLook.NumericEditor.FrameSurface : MobileLook.NumericEditor.FrameSurfaceDisabled, frameTop, width, frameHeight);
            if (m_isFocused)
            {
                snapshot.AppendInsetWell(AJutThemeKeys.PathSelectionControl_FocusedTextBoxBackgroundBrush, well.X, well.Y, well.Width, well.Height);
            }

            if (this.IsShowingInvalid)
            {
                double start = well.X + well.Width + kWellMargin + ((kWarningWidth - kWarningSize) / 2.0);
                double top = well.Y + ((well.Height - kWarningSize) / 2.0);
                snapshot.AppendWarningSign(start, top, kWarningSize, ThemedColors.Get(AJutThemeKeys.PathSelectionControl_WarningIconForeground));
            }

            using (Graphene.Rect textRoom = SnapshotXT.MakeRect(well.X, well.Y, well.Width, well.Height))
            {
                snapshot.PushClip(textRoom);
                this.SnapshotChild(m_text, snapshot);
                snapshot.Pop();
            }

            this.SnapshotChild(m_revealButton, snapshot);
            this.SnapshotChild(m_browseButton, snapshot);
            snapshot.Pop();

            // 3. The border
            snapshot.AppendFieldBorder(this.PickBorderKey(isEnabled), frameTop, width, frameHeight);
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// Shows a path that is there in the desktop's file manager: a file selected in the folder it is in, or a folder opened. It does not
        /// wait, and a desktop with no file manager to ask only leaves a line in the log.
        /// </summary>
        internal virtual void ShowInFileManager (string path) => _ = ShowInFileManagerAsync(path, m_pathType == ePathType.Folder, this.GetRoot() as Gtk.Window);

        private static async Task ShowInFileManagerAsync (string path, bool isFolder, Gtk.Window window)
        {
            try
            {
                using (Gtk.FileLauncher launcher = Gtk.FileLauncher.New(Gio.FileHelper.NewForPath(path)))
                {
                    await (isFolder ? launcher.LaunchAsync(window) : launcher.OpenContainingFolderAsync(window));
                }
            }
            catch (Exception e)
            {
                Logger.LogError($"[PathSelectionControl] The file manager could not show '{path}'", e);
            }
        }

        private void Evaluate ()
        {
            m_evaluation = PathSelectionRules.Evaluate(m_selectedPath, m_pathType, m_fileFilter, m_fixedRootPath, m_treatEmptyPathAsInvalid, m_treatNonExistentPathAsInvalid);
            this.ShowEvaluation();
            this.PathEvaluated?.Invoke(this, EventArgs.Empty);
        }

        private void ShowEvaluation ()
        {
            this.SetTooltipText(this.CurrentToolTip);
            m_text.SetAccessibleDescription(m_evaluation.InvalidPathReason);

            // A file manager can only show what is there, so its button waits for the path to be there
            bool isRevealing = m_isOpenInExplorerButtonAllowed && m_evaluation.IsPathValid && m_evaluation.DoesPathExist;
            if (m_revealButton.GetVisible() != isRevealing)
            {
                // The button comes up in room the text had, under a pointer that may not have moved
                m_revealButton.SetVisible(isRevealing);
                this.AimPointerAgain();
            }

            // The warning sign and that button take their room from the text's, so nothing outside the control moves
            this.QueueAllocate();
            this.QueueDraw();
        }

        // The invalid border wins over the focused one, but only for a path that has something in it. The well follows the focus alone.
        private string PickBorderKey (bool isEnabled)
        {
            if (!isEnabled)
            {
                return MobileLook.NumericEditor.FrameBorderDisabled;
            }

            if (this.IsShowingInvalid)
            {
                return MobileLook.NumericEditor.FrameBorderError;
            }

            return m_isFocused ? AJutThemeKeys.PathSelectionControl_FocusedBorderBrush : AJutThemeKeys.PathSelectionControl_NormalBorderBrush;
        }

        private void SetFocused (bool isFocused)
        {
            m_isFocused = isFocused;
            this.QueueDraw();
        }

        // New text loses the caret, so only a difference is written: a keystroke's own path is already there, and a different one set while
        //  handling it (a binding writing back) still gets in. GTK takes the old text out and then puts the new in, and says it changed
        //  after each, so what it says meanwhile is not an edit.
        //
        // It also forgets what there was to undo. GTK does that for every change from code, DeleteText and InsertText included, so going up
        //  a folder or shortening can't be undone here, as it can on AppKit.
        private void ShowText (string text)
        {
            text = text ?? String.Empty;
            if (m_text.GetText() == text)
            {
                return;
            }

            m_isShowingText = true;
            m_text.SetText(text);
            m_isShowingText = false;
            this.ShowEndOfText();
        }

        private void ShowEndOfText () => m_text.SetPosition(-1);

        private void ApplyPathShorteningIfAny ()
        {
            if (m_shortenPathToFixedRoot && PathSelectionRules.TryShortenToFixedRoot(m_selectedPath, m_fixedRootPath, out string shortenedPath))
            {
                this.SelectedPath = shortenedPath;
            }
        }

        private void ApplyPickedPath (string path)
        {
            if (m_shortenPathToFixedRoot && PathSelectionRules.TryShortenToFixedRoot(path, m_fixedRootPath, out string shortenedPath))
            {
                path = shortenedPath;
            }

            this.SelectedPath = path;
        }

        private bool TryStepUpAFolder ()
        {
            if ((m_pathType != ePathType.Folder) || !PathSelectionRules.TryGetParentFolder(m_selectedPath, m_fixedRootPath, out string parentFolder))
            {
                return false;
            }

            this.SelectedPath = parentFolder;
            return true;
        }

        private void Reveal ()
        {
            if (m_evaluation.IsPathValid && m_evaluation.DoesPathExist)
            {
                this.ShowInFileManager(Path.GetFullPath(this.GetFullyExpandedPath()));
            }
        }

        private void Browse ()
        {
            if (!(this.GetRoot() is Gtk.Window window))
            {
                return;
            }

            // 1. What every kind of dialog takes. It isn't modal, since a desktop can put the window in front of it, and a window that waited
            //     for a dialog nobody can see would look like it hung. Under WSL a click on the window does that, and WSL then puts the same
            //     dialog back in front, which can look like it closed and opened again (ColorEditIngressControl.OpenDialog says how). One that
            //     is open already may still be out of sight, and there is no way to ask every desktop to raise it, so a new one takes its place.
            this.CloseDialog();
            Gtk.FileDialog dialog = Gtk.FileDialog.New();
            dialog.SetModal(false);
            if (!String.IsNullOrEmpty(m_browsePrompt))
            {
                dialog.SetTitle(m_browsePrompt);
            }

            string startFolder = PathSelectionRules.FindBrowseStartFolder(m_selectedPath, m_pathType, this.InitialBrowseRoot, m_fixedRootPath);
            if (startFolder != null)
            {
                dialog.SetInitialFolder(Gio.FileHelper.NewForPath(startFolder));
            }

            // 2. Each dialog has its own cancellable, which is also how an answer is told from one that comes after its dialog was given up on
            Gio.Cancellable session = Gio.Cancellable.New();
            m_openDialog = session;
            if (m_pathType == ePathType.Folder)
            {
                dialog.ChooseFolder(window, session, _OnClosed);
                return;
            }

            dialog.OfferFilter(m_fileFilter);
            if (this.FileDialogType == eFileDialogType.OpenFile)
            {
                dialog.ChooseFileToOpen(window, session, _OnClosed);
                return;
            }

            string fileName = Path.GetFileName(this.GetFullyExpandedPath());
            if (!String.IsNullOrEmpty(fileName))
            {
                dialog.SetInitialName(fileName);
            }

            dialog.ChooseFileToSave(window, session, _OnClosed);

            void _OnClosed (string path)
            {
                if (m_openDialog != session)
                {
                    return;
                }

                m_openDialog = null;
                if (!String.IsNullOrEmpty(path))
                {
                    this.ApplyPickedPath(path);
                }
            }
        }

        private void CloseDialog ()
        {
            Gio.Cancellable session = m_openDialog;
            if (session != null)
            {
                m_openDialog = null;
                session.Cancel();
            }
        }

        // What a screen reader calls the field: its header, or its prompt, or what it takes
        private void SayWhatItIs ()
        {
            string whatItTakes = (m_pathType == ePathType.Folder) ? "Folder path" : "File path";
            string prompt = String.IsNullOrEmpty(m_unsetTextPrompt) ? whatItTakes : m_unsetTextPrompt;
            m_text.SetAccessibleName(m_textBoxHeader ?? prompt);
        }

        private void MeasureHeader (out int width, out int heightWithSpacing)
        {
            width = 0;
            heightWithSpacing = 0;
            if (m_textBoxHeader != null)
            {
                using (Pango.Layout header = this.CreatePangoLayout(m_textBoxHeader))
                {
                    header.GetPixelSize(out width, out int height);
                    heightWithSpacing = height + kHeaderSpacing;
                }
            }
        }

        // The well runs from the frame's start to whatever comes first after it: the warning sign, or a button
        private Box FindWell (int width, int height)
        {
            double inset = kBorderThickness + kWellMargin;
            double end = width - kBorderThickness - kButtonWidth - kWellMargin;
            if (m_revealButton.GetVisible())
            {
                end -= kButtonWidth;
            }

            if (this.IsShowingInvalid)
            {
                end -= kWarningWidth;
            }

            return new Box(inset, height - this.FrameHeight + inset, Math.Max(0.0, end - inset), Math.Max(0.0, m_textBoxHeight));
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A place in the control, in pixels from its top left corner</summary>
        private readonly record struct Box (double X, double Y, double Width, double Height);
    }
}
