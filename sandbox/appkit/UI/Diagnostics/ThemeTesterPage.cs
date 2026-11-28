namespace AJutShowRoomAppKit.UI.Diagnostics
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using Foundation;

    /// <summary>
    /// Every control the AJut theme styles, in each state side by side and labeled, so a palette can be judged in one
    /// look: switch Dark, Light, System, the AJut theme and Touch in the theme bar and watch every state at once. The same
    /// sections as the Android and UIKit showrooms' Theme Tester.
    /// </summary>
    /// <remarks>
    /// A desktop has one pointer, so pointer over and pressed are drawn by subclasses that pin CurrentState (every AJut
    /// AppKit button draws from it). Disabled is the real thing. Focus is the page's one real focus. What AppKit can't
    /// pin is said where it would go, with a live sample to try by hand.
    /// </remarks>
    public sealed class ThemeTesterPage : ShowroomPage
    {
        private const string kNotchedShape = "M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z";
        private static readonly string[] kStripItems = new[] { "One", "Two", "Three" };
        private static readonly string[] kManyItems = new[] { "January", "February", "March", "April", "May", "June", "July" };

        // The date and time every DateTimeEditIngressControl sample shows
        private static readonly DateTime kSampleDateTime = new DateTime(2026, 11, 25, 14, 30, 0);

        private readonly NumericEditor m_focusedEditor;

        // ===========[ Setup/Construction/Teardown ]===========================
        public ThemeTesterPage ()
            : base("Theme Tester", "Every control the AJut theme styles, in each of its states side by side. Use the theme bar to switch the look, the AJut theme and Touch, and judge every state at once. The \"Rest\" samples are live: move over and press them too.")
        {
            // 1. Buttons, every state pinned
            this.AddHeading("AJutButton");
            this.AddStates(
                new StateSample("Rest", new AJutButton { Title = "Button" }),
                new StateSample("Pointer over", new PinnedButton(eManagedButtonState.PointerOver) { Title = "Button" }),
                new StateSample("Pressed", new PinnedButton(eManagedButtonState.Pressed) { Title = "Button" }),
                new StateSample("Disabled", new AJutButton { Title = "Button", Enabled = false })
            );

            this.AddHeading("AJutButton, the theme's accent (SystemAccentColor) as its PropagatedAccentColor");
            this.AddStates(
                new StateSample("Rest", Accented(new AJutButton { Title = "Button" })),
                new StateSample("Pointer over", Accented(new PinnedButton(eManagedButtonState.PointerOver) { Title = "Button" })),
                new StateSample("Pressed", Accented(new PinnedButton(eManagedButtonState.Pressed) { Title = "Button" })),
                new StateSample("Disabled", Accented(new AJutButton { Title = "Button", Enabled = false }))
            );

            this.AddHeading("AJutToggleButton, checked");
            this.AddStates(
                new StateSample("Rest", new AJutToggleButton { Title = "Toggle", IsChecked = true }),
                new StateSample("Pointer over", new PinnedToggleButton(eManagedButtonState.PointerOver) { Title = "Toggle", IsChecked = true }),
                new StateSample("Pressed", new PinnedToggleButton(eManagedButtonState.Pressed) { Title = "Toggle", IsChecked = true }),
                new StateSample("Disabled", new AJutToggleButton { Title = "Toggle", IsChecked = true, Enabled = false })
            );

            this.AddHeading("AJutButton, IsSymbolColored");
            this.AddStates(
                new StateSample("Rest", new AJutButton { Title = "Symbol", IsSymbolColored = true }),
                new StateSample("Pointer over", new PinnedButton(eManagedButtonState.PointerOver) { Title = "Symbol", IsSymbolColored = true }),
                new StateSample("Pressed", new PinnedButton(eManagedButtonState.Pressed) { Title = "Symbol", IsSymbolColored = true }),
                new StateSample("Checked", new AJutToggleButton { Title = "Symbol", IsSymbolColored = true, IsChecked = true }),
                new StateSample("Disabled", new AJutButton { Title = "Symbol", IsSymbolColored = true, Enabled = false })
            );

            this.AddHeading("AJutButton, CustomShape outlined, with a title");
            this.AddStates(
                new StateSample("Rest", MakeShape(new AJutButton())),
                new StateSample("Pointer over", MakeShape(new PinnedButton(eManagedButtonState.PointerOver))),
                new StateSample("Pressed", MakeShape(new PinnedButton(eManagedButtonState.Pressed))),
                new StateSample("Disabled", MakeShape(new AJutButton { Enabled = false }))
            );

            this.AddHeading("Docking toolbar buttons");
            this.AddStates(
                new StateSample("Add, rest", new DockPanelAddButton { Title = "Add Panel" }),
                new StateSample("Add, pointer over", new PinnedDockPanelAddButton(eManagedButtonState.PointerOver) { Title = "Add Panel" }),
                new StateSample("Add, pressed", new PinnedDockPanelAddButton(eManagedButtonState.Pressed) { Title = "Add Panel" }),
                new StateSample("Toggle, off", new DockPanelShowHideToggleButton { Title = "Panel" }),
                new StateSample("Toggle, on", new DockPanelShowHideToggleButton { Title = "Panel", IsChecked = true }),
                new StateSample("Toggle, on, pointer over", new PinnedDockPanelToggleButton(eManagedButtonState.PointerOver) { Title = "Panel", IsChecked = true })
            );

            // 2. ToggleStrip: its items are drawn inside the strip, so only selection can be set from here
            this.AddHeading("ToggleStrip");
            this.AddStates(
                new StateSample("Rest, with Two picked", new ToggleStrip { ItemsSource = kStripItems, SelectedItem = kStripItems[1] }),
                new StateSample("OverflowPopup (the chevron)", MakeNarrowStrip(eToggleStripOverflow.OverflowPopup)),
                new StateSample("Scroll (the end arrows)", MakeNarrowStrip(eToggleStripOverflow.Scroll)),
                new StateSample("Disabled, with Two picked", new ToggleStrip { ItemsSource = kStripItems, SelectedItem = kStripItems[1], Enabled = false }),
                new StateSample("EnumToggleStrip, disabled", new EnumToggleStrip { SelectedItem = eAppThemeConfiguration.Dark, Enabled = false })
            );
            this.AddText("A strip draws its own items, so their pointer over and pressed looks can't be pinned on AppKit: move over and press the items above. Disabled, a strip looks like a disabled ComboBox, as on every stack: AJut_Brush_ControlBackgroundDisabled, outlined and divided with AJut_Brush_TextBoxBorder, with its items' fills kept and their names dimmed. No stack has a focused look for a strip. A Scroll strip on the Mac takes the desktop's bump buttons at its ends, as BumpStack's: an arrow dims at the end it can't go further toward, brightens under the pointer, and repeats while held.");

            // 3. NumericEditor
            this.AddHeading("NumericEditor");
            m_focusedEditor = new NumericEditor { Value = 42 };
            var outOfBounds = new NumericEditor { Value = 10, Minimum = 0, Maximum = 10, OutOfBoundsResponse = eOutOfBoundsResponse.ErrorAndToolTip };
            ShowAsTyped(outOfBounds, "42");
            this.AddStates(
                new StateSample("Rest", MakeEditorSized(new NumericEditor { Value = 42 })),
                new StateSample("Focused", MakeEditorSized(m_focusedEditor)),
                new StateSample("Out of bounds (0 to 10)", MakeEditorSized(outOfBounds)),
                new StateSample("Read-only", MakeEditorSized(new NumericEditor { Value = 42, IsReadOnly = true })),
                new StateSample("With a label", MakeEditorSized(new NumericEditor { Value = 42, Label = "Size" }))
            );
            this.AddText("The editor is the flagship look, WinUI3's: a frame on the pop-out surface with the number in a sunk well, and a column on the right that is increase over its top half and decrease over its bottom half, with a # under both. Focused holds while the page keeps its focus; click another sample's field to move it. Move over a frame to see its border brighten, over the top or bottom of the column for the bright highlight, and press one for the dark sheen.");

            // 4. ColorEditIngressControl
            this.AddHeading("ColorEditIngressControl");
            this.AddStates(
                new StateSample("Rest (click: open)", new ColorEditIngressControl { EditColor = new ColorArgb(0xFF, 0x21, 0x96, 0xF3) }),
                new StateSample("Read-only", new ColorEditIngressControl { EditColor = new ColorArgb(0xFF, 0x21, 0x96, 0xF3), IsReadOnly = true })
            );
            this.AddText("While its Colors panel is open, the swatch's border takes the highlight.");

            // 5. DateTimeEditIngressControl
            this.AddHeading("DateTimeEditIngressControl");
            this.AddStates(
                new StateSample("Date", new DateTimeEditIngressControl { EditDateTime = kSampleDateTime }),
                new StateSample("Date and time", new DateTimeEditIngressControl { IncludeTime = true, EditDateTime = kSampleDateTime }),
                new StateSample("Empty, so invalid", new DateTimeEditIngressControl { TreatEmptyAsInvalid = true, EditDateTime = null }),
                new StateSample("Read-only", new DateTimeEditIngressControl { EditDateTime = kSampleDateTime, IsReadOnly = true })
            );
            this.AddText("Click into a field to see the focused border, and type something that isn't a date to see the invalid border and the warning glyph.");

            // 6. The stock macOS controls, drawn the AJut way by AJut's themed versions
            this.AddHeading("ThemedCheckBox, ThemedTextField and EnumComboBox (a ThemedPopUpButton)");
            this.AddStates(
                new StateSample("Check box, on", MakeCheckBox(isOn: true, isEnabled: true)),
                new StateSample("Check box, off", MakeCheckBox(isOn: false, isEnabled: true)),
                new StateSample("Check box, disabled", MakeCheckBox(isOn: true, isEnabled: false)),
                new StateSample("Text field", MakeTextFieldSized(new ThemedTextField { StringValue = "Text" })),
                new StateSample("EnumComboBox (a pop-up button)", new EnumComboBox { SelectedItem = eAppThemeConfiguration.Dark })
            );

            this.AddCode(
@"// Every AJut AppKit button draws from CurrentState, so overriding it draws one state with no pointer
class PressedButton : AJutButton
{
    public override eManagedButtonState CurrentState => eManagedButtonState.Pressed;
}"
            );
        }

        // ===========[ Events ]================================================
        // The page's one focus, given once the page is in the window that owns it
        public override void ViewDidMoveToWindow ()
        {
            base.ViewDidMoveToWindow();
            this.Window?.MakeFirstResponder(m_focusedEditor.TextField);
        }

        // ===========[ Helper Methods ]========================================
        // One heading's samples in a row, each over its label. The row wraps: a row as wide as all its samples set the page's
        // smallest width, and so the window's, which a long row put past the screen's edge with nothing left to shrink.
        private void AddStates (params StateSample[] samples)
        {
            const double kSampleSpacing = 18.0;
            const double kLineSpacing = 12.0;

            var row = new SimpleWrapPanel { HorizontalSpacing = kSampleSpacing, VerticalSpacing = kLineSpacing };
            foreach (StateSample sample in samples)
            {
                var column = new FillStack(NSUserInterfaceLayoutOrientation.Vertical, spacing: 6.0);
                NSTextField caption = ShowroomStyle.Understated(sample.Label);
                column.Add(sample.View, alignment: eFillStackCrossAlignment.Start);
                column.Add(caption, alignment: eFillStackCrossAlignment.Start);

                // Start alignment only keeps the sample and its caption inside the column, and the row has no grower, so
                // nothing ties a column's width to what it holds: any column could take the row's spare width, and a
                // relayout (a theme switch) could hand it to a different one. A zero width at a low priority pulls each
                // column in to its content. It sits just under the caption's horizontal compression resistance, which
                // is low so the caption can wrap; above it, the hug would beat the caption and wrap it to its sample's width.
                NSLayoutConstraint hugContent = column.WidthAnchor.ConstraintEqualTo((nfloat)0);
                hugContent.Priority = caption.GetContentCompressionResistancePriority(NSLayoutConstraintOrientation.Horizontal) - 1f;
                hugContent.Active = true;
                row.AddSubview(column);
            }

            this.AddDemo(row);
        }

        private static AJutButton Accented (AJutButton button)
        {
            button.PropagatedAccentColor = ThemedColors.Get(ThemedColorKeys.AutoBrushButton_Accent);
            return button;
        }

        private static AJutButton MakeShape (AJutButton button)
        {
            const double kShapeWidth = 90.0;
            const double kShapeHeight = 60.0;

            button.CustomShape = PathMarkup.Parse(kNotchedShape);
            button.CustomShapeStretch = ePathStretch.Fill;
            button.Title = "Shape";
            button.ToolTip = "Notched shape";
            button.TranslatesAutoresizingMaskIntoConstraints = false;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                button.WidthAnchor.ConstraintEqualTo((nfloat)kShapeWidth),
                button.HeightAnchor.ConstraintEqualTo((nfloat)kShapeHeight),
            });
            return button;
        }

        private static ToggleStrip MakeNarrowStrip (eToggleStripOverflow overflow)
        {
            const double kNarrowStripWidth = 150.0;

            var strip = new ToggleStrip { ItemsSource = kManyItems, SelectedItem = kManyItems[0], OverflowBehavior = overflow };
            strip.TranslatesAutoresizingMaskIntoConstraints = false;
            strip.WidthAnchor.ConstraintEqualTo((nfloat)kNarrowStripWidth).Active = true;
            return strip;
        }

        private static NumericEditor MakeEditorSized (NumericEditor editor)
        {
            const double kEditorWidth = 130.0;

            editor.TranslatesAutoresizingMaskIntoConstraints = false;
            editor.WidthAnchor.ConstraintEqualTo((nfloat)kEditorWidth).Active = true;
            return editor;
        }

        // An editable text field has no width of its own (only a label does), and a FillStack gives a Start aligned
        // child no more width than it holds, so the field is given one
        private static NSTextField MakeTextFieldSized (NSTextField field)
        {
            const double kTextFieldWidth = 130.0;

            field.TranslatesAutoresizingMaskIntoConstraints = false;
            field.WidthAnchor.ConstraintEqualTo((nfloat)kTextFieldWidth).Active = true;
            return field;
        }

        // Puts text in an editor the way typing does. The editor learns of typing from its field's text-did-change
        // notification, which its field's delegate receives; setting the text from code posts nothing, so this posts it.
        private static void ShowAsTyped (NumericEditor editor, string text)
        {
            editor.TextField.StringValue = text;
            NSNotificationCenter.DefaultCenter.PostNotificationName(NSControl.TextDidChangeNotification, editor.TextField);
        }

        private static ThemedCheckBox MakeCheckBox (bool isOn, bool isEnabled)
        {
            var check = new ThemedCheckBox { Title = "Check box", Enabled = isEnabled };
            check.State = isOn ? NSCellStateValue.On : NSCellStateValue.Off;
            return check;
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed record StateSample (string Label, NSView View);

        // Each draws one pinned state; clicks still work, and nothing here is bound to them
        private sealed class PinnedButton : AJutButton
        {
            private readonly eManagedButtonState m_state;
            public PinnedButton (eManagedButtonState state) => m_state = state;
            public override eManagedButtonState CurrentState => m_state;
        }

        private sealed class PinnedToggleButton : AJutToggleButton
        {
            private readonly eManagedButtonState m_state;
            public PinnedToggleButton (eManagedButtonState state) => m_state = state;
            public override eManagedButtonState CurrentState => m_state;
        }

        private sealed class PinnedDockPanelAddButton : DockPanelAddButton
        {
            private readonly eManagedButtonState m_state;
            public PinnedDockPanelAddButton (eManagedButtonState state) => m_state = state;
            public override eManagedButtonState CurrentState => m_state;
        }

        private sealed class PinnedDockPanelToggleButton : DockPanelShowHideToggleButton
        {
            private readonly eManagedButtonState m_state;
            public PinnedDockPanelToggleButton (eManagedButtonState state) => m_state = state;
            public override eManagedButtonState CurrentState => m_state;
        }
    }
}
