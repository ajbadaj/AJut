namespace AJut.UX.CodeBinding
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Windows.Input;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    // ===========[ GtkBindings ]================================================
    // The GTK half of BindingSet: which property each GTK widget shows a value through, and which
    // signal means it changed. Everything else (watching the source, the main-thread hop, the echo
    // guard, writing only when the value differs, undoing it all on Dispose) is BindingSet's.
    //
    // GTK raises these signals for a change from code too, not only for the user's. A binding's own
    // push is ignored by the channel. A widget set directly from code does write the source, so set
    // the source instead.
    //
    // An entry that has its own text written back into it loses its caret, which is why
    // BindingSet's write-only-when-different rule matters here.
    //
    // Dispose the set when what it binds goes away. A live binding is a handler on the widget that
    // reaches the source and whatever its readers captured, and GTK keeps handlers for as long as
    // it keeps the widget. GirCore also holds on to a handler after -= takes it off, so each link
    // below lets go of what it reaches when it is disposed, as well as unhooking.
    public static class GtkBindings
    {
        private const string kActiveProperty = "active";
        private const string kSelectedProperty = "selected";
        private const int kNothingSelected = -1;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Binds the text of an entry, or anything else GTK edits text in, both ways. With <paramref name="commitOnly"/> false,
        /// every keystroke writes the source; with it true, only Return or leaving the field does. Going to another window isn't leaving it.
        /// </summary>
        public static BindingSet.TwoWayChannel BindText (this BindingSet set, Gtk.Editable field, INotifyPropertyChanged source, string propertyName, Func<string> readSource, Action<string> writeSource, bool commitOnly = false)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(
                source, propertyName,
                readSource, writeSource,
                field.ReadText, field.WriteText
            );

            set.Add(commitOnly ? new TextCommitLink(field, channel.OnTargetEdited) : new TextChangedLink(field, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>
        /// Binds an EditableTextBlock's text both ways: an edit writes the source on every keystroke, and a change in the source shows. The
        /// source raising the property is a new item's text, so an edit canceled before is not offered again.
        /// </summary>
        public static BindingSet.TwoWayChannel BindText (this BindingSet set, EditableTextBlock textBlock, INotifyPropertyChanged source, string propertyName, Func<string> readSource, Action<string> writeSource)
        {
            bool isWriting = false;
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, _WriteSource, textBlock.ReadEditableText, textBlock.WriteEditableText);
            set.Add(new EditableTextLink(textBlock, channel.OnTargetEdited));
            textBlock.NoteItem(source, propertyName);

            // The channel leaves the text alone when a new item's is the same as the last one's, so this is said apart from it
            set.Watch(source, propertyName, _OnSourceChanged);
            return channel;

            void _WriteSource (string value)
            {
                isWriting = true;
                try
                {
                    writeSource(value);
                }
                finally
                {
                    isWriting = false;
                }
            }

            // A cancel writes the source as well, and the source then raises the property. That is still the same item.
            void _OnSourceChanged ()
            {
                if (!isWriting)
                {
                    textBlock.ForgetCanceledEdit();
                }
            }
        }

        /// <summary>Shows a source string in a label</summary>
        public static void BindLabel (this BindingSet set, Gtk.Label label, INotifyPropertyChanged source, string propertyName, Func<string> readSource)
        {
            set.Watch(source, propertyName, Push);

            void Push ()
            {
                string text = readSource() ?? String.Empty;
                if (label.GetText() != text)
                {
                    label.SetText(text);
                }
            }
        }

        /// <summary>Binds a check box or radio button's checked state both ways</summary>
        public static BindingSet.TwoWayChannel BindChecked (this BindingSet set, Gtk.CheckButton button, INotifyPropertyChanged source, string propertyName, Func<bool> readSource, Action<bool> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, button.GetActive, button.SetActive);
            set.Add(new PropertyLink(button, kActiveProperty, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds a stock toggle button's pressed in state both ways</summary>
        public static BindingSet.TwoWayChannel BindChecked (this BindingSet set, Gtk.ToggleButton button, INotifyPropertyChanged source, string propertyName, Func<bool> readSource, Action<bool> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, button.GetActive, button.SetActive);
            set.Add(new PropertyLink(button, kActiveProperty, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds a switch's on/off state both ways</summary>
        public static BindingSet.TwoWayChannel BindChecked (this BindingSet set, Gtk.Switch toggle, INotifyPropertyChanged source, string propertyName, Func<bool> readSource, Action<bool> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, toggle.GetActive, toggle.SetActive);
            set.Add(new PropertyLink(toggle, kActiveProperty, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds an AJutToggleButton's checked state both ways</summary>
        public static BindingSet.TwoWayChannel BindChecked (this BindingSet set, AJutToggleButton button, INotifyPropertyChanged source, string propertyName, Func<bool> readSource, Action<bool> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, button.ReadIsChecked, button.WriteIsChecked);
            set.Add(new AJutToggleLink(button, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>
        /// Binds a slider's value both ways, writing the source while it is dragged. Pass <see cref="BindingComparers.Tolerance"/>
        /// as <paramref name="comparer"/>, so rounding noise in its value is not pushed back and forth.
        /// </summary>
        public static BindingSet.TwoWayChannel BindDoubleValue (this BindingSet set, Gtk.Range slider, INotifyPropertyChanged source, string propertyName, Func<double> readSource, Action<double> writeSource, IEqualityComparer<double> comparer = null)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, slider.GetValue, slider.SetValue, comparer);
            set.Add(new SliderLink(slider, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds a spin button's value both ways</summary>
        public static BindingSet.TwoWayChannel BindDoubleValue (this BindingSet set, Gtk.SpinButton spinner, INotifyPropertyChanged source, string propertyName, Func<double> readSource, Action<double> writeSource, IEqualityComparer<double> comparer = null)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, spinner.GetValue, spinner.SetValue, comparer);
            set.Add(new SpinnerLink(spinner, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>
        /// Binds a drop-down's selected index both ways. It is -1 while the drop-down has no items. GTK keeps one selected whenever
        /// there are any, so a -1 from the source then leaves the selection as it was.
        /// </summary>
        public static BindingSet.TwoWayChannel BindSelectedIndex (this BindingSet set, Gtk.DropDown dropDown, INotifyPropertyChanged source, string propertyName, Func<int> readSource, Action<int> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, dropDown.ReadSelectedIndex, dropDown.WriteSelectedIndex);
            set.Add(new PropertyLink(dropDown, kSelectedProperty, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds a ToggleStrip's selected item both ways</summary>
        public static BindingSet.TwoWayChannel BindSelectedItem (this BindingSet set, ToggleStrip strip, INotifyPropertyChanged source, string propertyName, Func<object> readSource, Action<object> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, strip.ReadSelectedItem, strip.WriteSelectedItem);
            set.Add(new ToggleStripLink(strip, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds an EnumToggleStrip's selected value (combined flags, for a multi select [Flags] enum) both ways</summary>
        public static BindingSet.TwoWayChannel BindSelectedItem (this BindingSet set, EnumToggleStrip strip, INotifyPropertyChanged source, string propertyName, Func<object> readSource, Action<object> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, strip.ReadSelectedItem, strip.WriteSelectedItem);
            set.Add(new EnumToggleStripLink(strip, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds an EnumComboBox's selected value both ways</summary>
        public static BindingSet.TwoWayChannel BindSelectedItem (this BindingSet set, EnumComboBox comboBox, INotifyPropertyChanged source, string propertyName, Func<object> readSource, Action<object> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, comboBox.ReadSelectedItem, comboBox.WriteSelectedItem);
            set.Add(new EnumComboBoxLink(comboBox, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>
        /// Binds a NumericEditor's value both ways. The editor keeps the value's numeric type, so read and write
        /// the model's own type through <paramref name="readSource"/> and <paramref name="writeSource"/> (boxed).
        /// </summary>
        public static BindingSet.TwoWayChannel BindValue (this BindingSet set, NumericEditor editor, INotifyPropertyChanged source, string propertyName, Func<object> readSource, Action<object> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, editor.ReadValue, editor.WriteValue);
            set.Add(new NumericEditorLink(editor, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Shows a widget while the source says so. Hidden, it takes no room.</summary>
        public static void BindVisible (this BindingSet set, Gtk.Widget widget, INotifyPropertyChanged source, string propertyName, Func<bool> readIsVisible)
        {
            set.Watch(source, propertyName, Push);

            void Push () => widget.SetVisible(readIsVisible());
        }

        /// <summary>Enables a widget, and everything in it, while the source says so</summary>
        public static void BindEnabled (this BindingSet set, Gtk.Widget widget, INotifyPropertyChanged source, string propertyName, Func<bool> readIsEnabled)
        {
            set.Watch(source, propertyName, Push);

            void Push () => widget.SetSensitive(readIsEnabled());
        }

        /// <summary>Binds a ColorEditIngressControl's color both ways. The source is written once per edit, when the color dialog is accepted.</summary>
        public static BindingSet.TwoWayChannel BindEditColor (this BindingSet set, ColorEditIngressControl swatch, INotifyPropertyChanged source, string propertyName, Func<ColorArgb> readSource, Action<ColorArgb> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, swatch.ReadEditColor, swatch.WriteEditColor);
            set.Add(new ColorEditLink(swatch, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds a PathSelectionControl's path both ways; the source sees every keystroke, a browse, and the path shortened</summary>
        public static BindingSet.TwoWayChannel BindSelectedPath (this BindingSet set, PathSelectionControl pathControl, INotifyPropertyChanged source, string propertyName, Func<string> readSource, Action<string> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, pathControl.ReadSelectedPath, pathControl.WriteSelectedPath);
            set.Add(new SelectedPathLink(pathControl, channel.OnTargetEdited));
            return channel;
        }

        /// <summary>Binds a DateTimeEditIngressControl's value both ways; the source sees typed text once it is taken, and each pick as it is made</summary>
        public static BindingSet.TwoWayChannel BindEditDateTime (this BindingSet set, DateTimeEditIngressControl dateControl, INotifyPropertyChanged source, string propertyName, Func<DateTime?> readSource, Action<DateTime?> writeSource)
        {
            BindingSet.TwoWayChannel channel = set.TwoWay(source, propertyName, readSource, writeSource, dateControl.ReadEditDateTime, dateControl.WriteEditDateTime);
            set.Add(new EditDateTimeLink(dateControl, channel.OnTargetEdited));

            // The channel leaves a control alone that holds the value already, but something may be typed in it for another item
            set.Watch(source, propertyName, _ReplaceTypedText);
            return channel;

            void _ReplaceTypedText () => dateControl.EditDateTime = readSource();
        }

        /// <summary>Runs a command when the button is clicked, and enables the button only while the command can execute</summary>
        public static BindingSet.CommandChannel BindCommand (this BindingSet set, Gtk.Button button, ICommand command, object parameter = null)
        {
            BindingSet.CommandChannel channel = set.Command(command, parameter, button.SetSensitive);
            set.Add(new ButtonLink(button, channel.OnActivated));
            return channel;
        }

        /// <summary>Runs a command when an AJut button is clicked, and enables the button only while the command can execute</summary>
        public static BindingSet.CommandChannel BindCommand (this BindingSet set, ManagedButton button, ICommand command, object parameter = null)
        {
            BindingSet.CommandChannel channel = set.Command(command, parameter, button.SetSensitive);
            set.Add(new AJutButtonLink(button, channel.OnActivated));
            return channel;
        }

        // ===========[ Helper Methods ]========================================
        // Target reads and writes as named methods, so each binding above hands BindingSet a method group rather than a lambda.
        //  BindingSet only stores and invokes these, never subscribes them.
        private static string ReadText (this Gtk.Editable field) => field.GetText() ?? String.Empty;

        // GTK puts the cursor at the start of a text it is given, so it goes back where it was. Past the end of a shorter text is its end.
        private static void WriteText (this Gtk.Editable field, string value)
        {
            int position = field.GetPosition();
            field.SetText(value ?? String.Empty);
            field.SetPosition(position);
        }

        private static string ReadEditableText (this EditableTextBlock textBlock) => textBlock.Text;
        private static void WriteEditableText (this EditableTextBlock textBlock, string value) => textBlock.Text = value;
        private static bool ReadIsChecked (this AJutToggleButton button) => button.IsChecked;
        private static void WriteIsChecked (this AJutToggleButton button, bool value) => button.IsChecked = value;

        private static object ReadSelectedItem (this ToggleStrip strip) => strip.SelectedItem;
        private static void WriteSelectedItem (this ToggleStrip strip, object value) => strip.SelectedItem = value;
        private static object ReadSelectedItem (this EnumToggleStrip strip) => strip.SelectedItem;
        private static void WriteSelectedItem (this EnumToggleStrip strip, object value) => strip.SelectedItem = value;
        private static object ReadSelectedItem (this EnumComboBox comboBox) => comboBox.SelectedItem;
        private static void WriteSelectedItem (this EnumComboBox comboBox, object value) => comboBox.SelectedItem = value;
        private static object ReadValue (this NumericEditor editor) => editor.Value;
        private static void WriteValue (this NumericEditor editor, object value) => editor.Value = value;
        private static ColorArgb ReadEditColor (this ColorEditIngressControl swatch) => swatch.EditColor;
        private static void WriteEditColor (this ColorEditIngressControl swatch, ColorArgb value) => swatch.EditColor = value;
        private static string ReadSelectedPath (this PathSelectionControl pathControl) => pathControl.SelectedPath;
        private static void WriteSelectedPath (this PathSelectionControl pathControl, string path) => pathControl.SelectedPath = path;

        private static DateTime? ReadEditDateTime (this DateTimeEditIngressControl dateControl) => dateControl.EditDateTime;
        private static void WriteEditDateTime (this DateTimeEditIngressControl dateControl, DateTime? value) => dateControl.EditDateTime = value;

        private static int ReadSelectedIndex (this Gtk.DropDown dropDown)
        {
            uint selected = dropDown.GetSelected();
            return selected == Gtk.Constants.INVALID_LIST_POSITION ? kNothingSelected : (int)selected;
        }

        private static void WriteSelectedIndex (this Gtk.DropDown dropDown, int value)
        {
            dropDown.SetSelected(value < 0 ? Gtk.Constants.INVALID_LIST_POSITION : (uint)value);
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>One widget's signals hooked for one binding. Disposing it unhooks them and lets go of the binding.</summary>
        private abstract class WidgetLink<TWidget> : IDisposable
            where TWidget : class
        {
            private TWidget m_widget;
            private Action m_onChanged;

            protected WidgetLink (TWidget widget, Action onChanged)
            {
                m_widget = widget;
                m_onChanged = onChanged;
                this.Hook(widget);
            }

            public void Dispose ()
            {
                if (m_widget != null)
                {
                    this.Unhook(m_widget);
                    m_widget = null;
                    m_onChanged = null;
                }
            }

            /// <summary>Hooks the widget's signals, each to a method that calls <see cref="Report"/>. Runs from the base constructor.</summary>
            protected abstract void Hook (TWidget widget);
            protected abstract void Unhook (TWidget widget);

            protected void Report () => m_onChanged?.Invoke();
        }

        /// <summary>Every change to the text</summary>
        private sealed class TextChangedLink (Gtk.Editable field, Action onChanged) : WidgetLink<Gtk.Editable>(field, onChanged)
        {
            protected override void Hook (Gtk.Editable field) => field.OnChanged += this.Field_OnChanged;
            protected override void Unhook (Gtk.Editable field) => field.OnChanged -= this.Field_OnChanged;
            private void Field_OnChanged (Gtk.Editable sender, EventArgs e) => this.Report();
        }

        /// <summary>Return, and the keyboard focus leaving the field for another place in its window</summary>
        private sealed class TextCommitLink (Gtk.Editable field, Action onChanged) : WidgetLink<Gtk.Editable>(field, onChanged)
        {
            private FieldLeaveWatch m_leaveWatch;
            private Gtk.EventControllerKey m_keys;

            protected override void Hook (Gtk.Editable field)
            {
                // The field only has a weak hold on the watch. This keeps it, and the key handler below has the field keep this.
                var widget = (Gtk.Widget)field;
                m_leaveWatch = new FieldLeaveWatch(widget, this.Report);

                // Each kind of entry has an activate signal of its own, and Gtk.Editable has none, so the key itself is watched for on
                //  the way down to the text inside
                m_keys = Gtk.EventControllerKey.New();
                m_keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
                m_keys.OnKeyPressed += this.Keys_OnKeyPressed;
                widget.AddController(m_keys);
            }

            protected override void Unhook (Gtk.Editable field)
            {
                m_leaveWatch.Dispose();
                m_keys.OnKeyPressed -= this.Keys_OnKeyPressed;
                ((Gtk.Widget)field).RemoveController(m_keys);
            }

            private bool Keys_OnKeyPressed (Gtk.EventControllerKey sender, Gtk.EventControllerKey.KeyPressedSignalArgs e)
            {
                if (e.Keyval is Gdk.Constants.KEY_Return or Gdk.Constants.KEY_KP_Enter or Gdk.Constants.KEY_ISO_Enter)
                {
                    this.Report();
                }

                // Never taken: the entry still has its own use for it, such as pressing the window's default button
                return false;
            }
        }

        private sealed class EditableTextLink (EditableTextBlock textBlock, Action onChanged) : WidgetLink<EditableTextBlock>(textBlock, onChanged)
        {
            protected override void Hook (EditableTextBlock textBlock) => textBlock.TextChanged += this.TextBlock_TextChanged;
            protected override void Unhook (EditableTextBlock textBlock) => textBlock.TextChanged -= this.TextBlock_TextChanged;
            private void TextBlock_TextChanged (object sender, EventArgs<string> e) => this.Report();
        }

        /// <summary>A change to one GObject property, for a widget whose own signal covers less than its property does, or has none</summary>
        private sealed class PropertyLink (Gtk.Widget widget, string propertyName, Action onChanged) : WidgetLink<Gtk.Widget>(widget, onChanged)
        {
            protected override void Hook (Gtk.Widget widget) => widget.OnNotify += this.Widget_OnNotify;
            protected override void Unhook (Gtk.Widget widget) => widget.OnNotify -= this.Widget_OnNotify;

            private void Widget_OnNotify (GObject.Object sender, GObject.Object.NotifySignalArgs e)
            {
                if (e.Pspec.GetName() == propertyName)
                {
                    this.Report();
                }
            }
        }

        private sealed class SliderLink (Gtk.Range slider, Action onChanged) : WidgetLink<Gtk.Range>(slider, onChanged)
        {
            protected override void Hook (Gtk.Range slider) => slider.OnValueChanged += this.Slider_OnValueChanged;
            protected override void Unhook (Gtk.Range slider) => slider.OnValueChanged -= this.Slider_OnValueChanged;
            private void Slider_OnValueChanged (Gtk.Range sender, EventArgs e) => this.Report();
        }

        private sealed class SpinnerLink (Gtk.SpinButton spinner, Action onChanged) : WidgetLink<Gtk.SpinButton>(spinner, onChanged)
        {
            protected override void Hook (Gtk.SpinButton spinner) => spinner.OnValueChanged += this.Spinner_OnValueChanged;
            protected override void Unhook (Gtk.SpinButton spinner) => spinner.OnValueChanged -= this.Spinner_OnValueChanged;
            private void Spinner_OnValueChanged (Gtk.SpinButton sender, EventArgs e) => this.Report();
        }

        private sealed class ButtonLink (Gtk.Button button, Action onClicked) : WidgetLink<Gtk.Button>(button, onClicked)
        {
            protected override void Hook (Gtk.Button button) => button.OnClicked += this.Button_OnClicked;
            protected override void Unhook (Gtk.Button button) => button.OnClicked -= this.Button_OnClicked;
            private void Button_OnClicked (Gtk.Button sender, EventArgs e) => this.Report();
        }

        private sealed class AJutButtonLink (ManagedButton button, Action onClicked) : WidgetLink<ManagedButton>(button, onClicked)
        {
            protected override void Hook (ManagedButton button) => button.Clicked += this.Button_Clicked;
            protected override void Unhook (ManagedButton button) => button.Clicked -= this.Button_Clicked;
            private void Button_Clicked (object sender, EventArgs e) => this.Report();
        }

        private sealed class AJutToggleLink (AJutToggleButton button, Action onChanged) : WidgetLink<AJutToggleButton>(button, onChanged)
        {
            protected override void Hook (AJutToggleButton button) => button.IsCheckedChanged += this.Button_IsCheckedChanged;
            protected override void Unhook (AJutToggleButton button) => button.IsCheckedChanged -= this.Button_IsCheckedChanged;
            private void Button_IsCheckedChanged (object sender, EventArgs e) => this.Report();
        }

        private sealed class ToggleStripLink (ToggleStrip strip, Action onChanged) : WidgetLink<ToggleStrip>(strip, onChanged)
        {
            protected override void Hook (ToggleStrip strip) => strip.SelectionChanged += this.Strip_SelectionChanged;
            protected override void Unhook (ToggleStrip strip) => strip.SelectionChanged -= this.Strip_SelectionChanged;
            private void Strip_SelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => this.Report();
        }

        private sealed class EnumToggleStripLink (EnumToggleStrip strip, Action onChanged) : WidgetLink<EnumToggleStrip>(strip, onChanged)
        {
            protected override void Hook (EnumToggleStrip strip) => strip.SelectedItemChanged += this.Strip_SelectedItemChanged;
            protected override void Unhook (EnumToggleStrip strip) => strip.SelectedItemChanged -= this.Strip_SelectedItemChanged;
            private void Strip_SelectedItemChanged (object sender, EventArgs e) => this.Report();
        }

        private sealed class EnumComboBoxLink (EnumComboBox comboBox, Action onChanged) : WidgetLink<EnumComboBox>(comboBox, onChanged)
        {
            protected override void Hook (EnumComboBox comboBox) => comboBox.SelectedItemChanged += this.ComboBox_SelectedItemChanged;
            protected override void Unhook (EnumComboBox comboBox) => comboBox.SelectedItemChanged -= this.ComboBox_SelectedItemChanged;
            private void ComboBox_SelectedItemChanged (object sender, EventArgs e) => this.Report();
        }

        private sealed class NumericEditorLink (NumericEditor editor, Action onChanged) : WidgetLink<NumericEditor>(editor, onChanged)
        {
            protected override void Hook (NumericEditor editor) => editor.ValueChanged += this.Editor_ValueChanged;
            protected override void Unhook (NumericEditor editor) => editor.ValueChanged -= this.Editor_ValueChanged;
            private void Editor_ValueChanged (object sender, EventArgs e) => this.Report();
        }

        private sealed class ColorEditLink (ColorEditIngressControl swatch, Action onChanged) : WidgetLink<ColorEditIngressControl>(swatch, onChanged)
        {
            protected override void Hook (ColorEditIngressControl swatch) => swatch.EditColorChanged += this.Swatch_EditColorChanged;
            protected override void Unhook (ColorEditIngressControl swatch) => swatch.EditColorChanged -= this.Swatch_EditColorChanged;
            private void Swatch_EditColorChanged (object sender, EventArgs e) => this.Report();
        }

        private sealed class EditDateTimeLink (DateTimeEditIngressControl dateControl, Action onChanged) : WidgetLink<DateTimeEditIngressControl>(dateControl, onChanged)
        {
            protected override void Hook (DateTimeEditIngressControl dateControl) => dateControl.EditDateTimeChanged += this.DateControl_EditDateTimeChanged;
            protected override void Unhook (DateTimeEditIngressControl dateControl) => dateControl.EditDateTimeChanged -= this.DateControl_EditDateTimeChanged;
            private void DateControl_EditDateTimeChanged (object sender, EventArgs e) => this.Report();
        }

        private sealed class SelectedPathLink (PathSelectionControl pathControl, Action onChanged) : WidgetLink<PathSelectionControl>(pathControl, onChanged)
        {
            protected override void Hook (PathSelectionControl pathControl) => pathControl.SelectedPathChanged += this.PathControl_SelectedPathChanged;
            protected override void Unhook (PathSelectionControl pathControl) => pathControl.SelectedPathChanged -= this.PathControl_SelectedPathChanged;
            private void PathControl_SelectedPathChanged (object sender, EventArgs e) => this.Report();
        }
    }
}
