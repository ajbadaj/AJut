namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;

    /// <summary>The model the EditableTextBlock page binds its first sample to</summary>
    public sealed class EditableTextSampleModel : NotifyPropertyChanged
    {
        private string m_name = "Double-click to rename";
        private bool m_isReadOnly;
        private bool m_isEnabled = true;

        public string Name
        {
            get => m_name;
            set => this.SetAndRaiseIfChanged(ref m_name, value);
        }

        public bool IsReadOnly
        {
            get => m_isReadOnly;
            set => this.SetAndRaiseIfChanged(ref m_isReadOnly, value);
        }

        public bool IsEnabled
        {
            get => m_isEnabled;
            set => this.SetAndRaiseIfChanged(ref m_isEnabled, value);
        }
    }

    // One EditableTextBlock bound to a model, with read only and enabled switches, then the other ways an edit starts
    public sealed class EditableTextBlockPage : ShowroomPage
    {
        private readonly EditableTextSampleModel m_model = new EditableTextSampleModel();
        private readonly BindingSet m_bindings = new BindingSet();
        private readonly EditableTextBlock m_bound = MakeTextBlock(_ => { });
        private readonly EditableTextBlock m_manual;
        private readonly AJutButton m_editFromCode = AJutButton.New();

        // ===========[ Setup/Construction/Teardown ]===========================
        public EditableTextBlockPage ()
            : base("EditableTextBlock", "Text that reads as a label until it is double-clicked, then edits in place. Return keeps the edit, Escape puts back what was there, and the edit follows into the model as it is typed. Giving up focus, with Tab or a click into something else, ends the edit the LostFocusEditClose way.")
        {
            // 1. Bound to a model, with the model's switches
            m_bindings.BindText(m_bound, m_model, nameof(EditableTextSampleModel.Name), this.ReadName, this.WriteName);
            m_bindings.BindEnabled(m_bound, m_model, nameof(EditableTextSampleModel.IsEnabled), this.ReadIsEnabled);
            m_bindings.Watch(m_model, nameof(EditableTextSampleModel.IsReadOnly), this.PushIsReadOnly);
            this.AddLabeledDemo("Double-click to rename", m_bound);

            Gtk.Label readout = ShowroomStyle.Understated(String.Empty);
            m_bindings.BindLabel(readout, m_model, nameof(EditableTextSampleModel.Name), this.ReadNameText);
            this.AddLabeledDemo("Model says", readout);

            Gtk.CheckButton readOnlyCheck = Gtk.CheckButton.NewWithLabel("Read only (the text can still be selected)");
            m_bindings.BindChecked(readOnlyCheck, m_model, nameof(EditableTextSampleModel.IsReadOnly), this.ReadIsReadOnly, this.WriteIsReadOnly);
            this.AddDemo(readOnlyCheck);

            Gtk.CheckButton enabledCheck = Gtk.CheckButton.NewWithLabel("Enabled");
            m_bindings.BindChecked(enabledCheck, m_model, nameof(EditableTextSampleModel.IsEnabled), this.ReadIsEnabled, this.WriteIsEnabled);
            this.AddDemo(enabledCheck);

            this.AddCode(
@"EditableTextBlock name = EditableTextBlock.New();
name.NoTextSetMessage = ""Name it"";
bindings.BindText(
    name, model, nameof(Model.Name),
    () => model.Name, value => model.Name = value
);"
            );

            // 2. The other ways in
            this.AddHeading("Other ways to start, and canceling");
            this.AddText("The pointer coming over it starts an edit without taking the focus. Leaving ends it, unless the field was clicked into. This one starts empty, so the message shows faded and italic, and as the field's placeholder.");
            this.AddLabeledDemo("Mouse over", MakeTextBlock(textBlock =>
            {
                textBlock.EditTextInstigatorAction = eEditTextInstigator.MouseOver;
                textBlock.NoTextSetMessage = "Point here to name it";
            }));

            this.AddText("The caret at the end, and an edit that ends any way but Return is canceled. Edit it, then click into something else that takes the focus. Double-click it again, and the canceled edit comes back.");
            this.AddLabeledDemo("Cancels on lost focus", MakeTextBlock(textBlock =>
            {
                textBlock.Text = "Double-click, then click away";
                textBlock.EditTextInitializationBehavior = eEditTextInitializationBehavior.CursorAtEnd;
                textBlock.LostFocusEditClose = eEditTextCloseAction.Cancel;
            }));

            this.AddText("Long text, wrapped onto more lines with IsTextWrapping rather than cut short, and a Font of its own.");
            this.AddLabeledDemo("Cut short", MakeTextBlock(textBlock => textBlock.Text = "A longer name that is cut short when the control is narrower than the text"));
            this.AddLabeledDemo("Wrapping", MakeTextBlock(textBlock =>
            {
                textBlock.Text = "A longer name that wraps onto a second line when the control is narrower than the text";
                textBlock.IsTextWrapping = true;
            }));
            this.AddLabeledDemo("Font", MakeTextBlock(textBlock =>
            {
                textBlock.Text = "Bold, and larger";
                textBlock.Font = Pango.FontDescription.FromString("Sans Bold 15");
            }));

            m_manual = MakeTextBlock(textBlock =>
            {
                textBlock.Text = "Only code starts this one";
                textBlock.EditTextInstigatorAction = eEditTextInstigator.Manually;
            });
            this.AddLabeledDemo("Manually", m_manual);
            m_editFromCode.Title = "IsEditing = true";
            m_editFromCode.Clicked += this.OnEditFromCodeClicked;
            this.AddLabeledDemo("Start it from code", m_editFromCode);
        }

        protected override void OnTeardown ()
        {
            m_editFromCode.Clicked -= this.OnEditFromCodeClicked;
            m_bindings.Dispose();
        }

        // ===========[ Events ]================================================
        private void OnEditFromCodeClicked (object sender, EventArgs e) => m_manual.IsEditing = true;

        // ===========[ Helper Methods ]========================================
        private static EditableTextBlock MakeTextBlock (Action<EditableTextBlock> style)
        {
            const int kControlWidth = 320;

            EditableTextBlock textBlock = EditableTextBlock.New();
            textBlock.SetSizeRequest(kControlWidth, -1);
            style(textBlock);
            return textBlock;
        }

        private string ReadName () => m_model.Name;
        private void WriteName (string value) => m_model.Name = value;
        private string ReadNameText () => $"\"{m_model.Name}\"";
        private bool ReadIsReadOnly () => m_model.IsReadOnly;
        private void WriteIsReadOnly (bool value) => m_model.IsReadOnly = value;
        private bool ReadIsEnabled () => m_model.IsEnabled;
        private void WriteIsEnabled (bool value) => m_model.IsEnabled = value;
        private void PushIsReadOnly () => m_bound.IsReadOnly = m_model.IsReadOnly;
    }
}
