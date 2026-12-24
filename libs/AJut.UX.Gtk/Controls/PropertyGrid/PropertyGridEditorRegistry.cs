namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.CodeBinding;
    using AJut.UX.Helpers;
    using AJut.UX.PropertyInteraction;

    /// <summary>
    /// Builds the editor widget for one property row. <paramref name="target"/> is the row's effective editor target
    /// (read and write its EditValue); bind through <paramref name="bindings"/>, which is disposed when the row goes.
    /// <paramref name="isReadOnly"/> is true when the editor must not take edits: the property has no setter, or the
    /// grid is read-only. The editor applies it itself, usually with SetSensitive(false).
    /// </summary>
    public delegate Gtk.Widget PropertyEditorFactory (PropertyEditTarget target, BindingSet bindings, bool isReadOnly);

    // ===========[ PropertyGridEditorRegistry ]=================================
    // The GTK counterpart of PropertyGridTemplateSelector: editor factories keyed by a target's
    // editor key (its property type name, or a [PGEditor] key). A key with no registered factory
    // gets the built-in editor for it if there is one (Nullable, Button, List; see
    // PropertyGridRowRules), otherwise Default.
    //
    // Nothing beyond those three is registered unless asked: RegisterStandardEditors adds editors
    // for strings, booleans, numbers, enums, colors, and dates, for a grid that should just work.
    public sealed class PropertyGridEditorRegistry
    {
        private static readonly string[] kNumericTypeNames = new[]
        {
            nameof(Byte), nameof(SByte), nameof(Int16), nameof(UInt16), nameof(Int32), nameof(UInt32),
            nameof(Int64), nameof(UInt64), nameof(Single), nameof(Double), nameof(Decimal),
        };

        private readonly Dictionary<string, PropertyEditorFactory> m_factories = new Dictionary<string, PropertyEditorFactory>();

        // ===========[ Properties ]============================================
        /// <summary>The editor for a key with nothing registered and no built-in; null shows no editor</summary>
        public PropertyEditorFactory Default { get; set; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Registers (or replaces) the editor for an editor key</summary>
        public void Register (string editorKey, PropertyEditorFactory factory)
        {
            m_factories[editorKey] = factory;
        }

        public bool Unregister (string editorKey) => m_factories.Remove(editorKey);

        public bool IsRegistered (string editorKey) => m_factories.ContainsKey(editorKey);

        public bool TryGet (string editorKey, out PropertyEditorFactory factory) => m_factories.TryGetValue(editorKey, out factory);

        /// <summary>
        /// Registers editors for the common value types, and sets <see cref="Default"/> to one that edits enums
        /// with an EnumComboBox and shows anything else as read-only text. Keys already registered are kept. A DateTime?
        /// row goes to the date editor whole, under its nullable key, rather than into the Nullable wrapper.
        /// </summary>
        public void RegisterStandardEditors ()
        {
            this.RegisterIfMissing(nameof(String), CreateStringEditor);
            this.RegisterIfMissing(nameof(Boolean), CreateBooleanEditor);
            this.RegisterIfMissing(nameof(ColorArgb), CreateColorEditor);
            this.RegisterIfMissing(nameof(DateTime), CreateDateTimeEditor);
            this.RegisterIfMissing(PropertyGridRowRules.GetNullableEditorKey(nameof(DateTime)), CreateNullableDateTimeEditor);
            foreach (string typeName in kNumericTypeNames)
            {
                this.RegisterIfMissing(typeName, CreateNumericEditor);
            }

            if (this.Default == null)
            {
                this.Default = CreateFallbackEditor;
            }
        }

        // ===========[ Helper Methods ]========================================
        private void RegisterIfMissing (string editorKey, PropertyEditorFactory factory)
        {
            if (!m_factories.ContainsKey(editorKey))
            {
                m_factories.Add(editorKey, factory);
            }
        }

        private static Gtk.Widget CreateStringEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            // GTK's entry asks for room for about 20 characters otherwise, and a row that can't have that scrolls sideways
            const int kFewestCharacters = 4;

            // Read-only is disabled, as WinUI3's row disables its editor, so it shows dimmed rather than as an entry that
            // only refuses typing
            Gtk.Entry entry = Gtk.Entry.New();
            entry.SetWidthChars(kFewestCharacters);
            entry.SetSensitive(!isReadOnly);

            // Commit on Return or leaving the entry, the way a XAML TextBox's default binding does,
            // rather than writing the source on every keystroke
            bindings.BindText(entry, target, nameof(PropertyEditTarget.EditValue), _Read, _Write, commitOnly: true);
            return entry;

            string _Read () => target.EditValue as string ?? String.Empty;

            // A field that shows a null as empty text hands that back when it is left, though nothing was typed
            void _Write (string value)
            {
                if (value != _Read())
                {
                    target.EditValue = value;
                }
            }
        }

        private static Gtk.Widget CreateBooleanEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            // No wider than the box itself, or a click anywhere in the column would toggle it
            Gtk.CheckButton check = Gtk.CheckButton.New();
            check.SetHalign(Gtk.Align.Start);
            check.SetSensitive(!isReadOnly);
            bindings.BindChecked(check, target, nameof(PropertyEditTarget.EditValue), _Read, _Write);
            return check;

            bool _Read () => target.EditValue is bool isOn && isOn;
            void _Write (bool value) => target.EditValue = value;
        }

        private static Gtk.Widget CreateColorEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            ColorEditIngressControl swatch = ColorEditIngressControl.New();
            swatch.IsReadOnly = isReadOnly;
            bindings.BindEditColor(swatch, target, nameof(PropertyEditTarget.EditValue), _Read, _Write);
            return swatch;

            ColorArgb _Read () => target.EditValue is ColorArgb color ? color : default;
            void _Write (ColorArgb value) => target.EditValue = value;
        }

        // A DateTime has no "no value" to write, so its empty text is invalid rather than a clear
        private static Gtk.Widget CreateDateTimeEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            DateTimeEditIngressControl dateControl = DateTimeEditIngressControl.New();
            dateControl.IsReadOnly = isReadOnly;
            dateControl.TreatEmptyAsInvalid = true;
            bindings.BindEditDateTime(dateControl, target, nameof(PropertyEditTarget.EditValue), _Read, _Write);
            return dateControl;

            DateTime? _Read () => target.EditValue as DateTime?;
            void _Write (DateTime? value)
            {
                if (value.HasValue)
                {
                    target.EditValue = value.Value;
                }
            }
        }

        // A DateTime? row comes here whole, so the control's own empty state is the null, and clearing its text writes it
        private static Gtk.Widget CreateNullableDateTimeEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            DateTimeEditIngressControl dateControl = DateTimeEditIngressControl.New();
            dateControl.IsReadOnly = isReadOnly;
            bindings.BindEditDateTime(dateControl, target, nameof(PropertyEditTarget.EditValue), _Read, _Write);
            return dateControl;

            DateTime? _Read () => target.EditValue as DateTime?;
            void _Write (DateTime? value) => target.EditValue = value;
        }

        private static Gtk.Widget CreateNumericEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            NumericEditor editor = NumericEditor.New();
            editor.IsReadOnly = isReadOnly;
            bindings.BindValue(editor, target, nameof(PropertyEditTarget.EditValue), _Read, _Write);
            return editor;

            object _Read () => target.EditValue;
            void _Write (object value) => target.EditValue = value;
        }

        private static Gtk.Widget CreateFallbackEditor (PropertyEditTarget target, BindingSet bindings, bool isReadOnly)
        {
            if (target.EditValue is Enum)
            {
                EnumComboBox comboBox = EnumComboBox.New();
                comboBox.SetSensitive(!isReadOnly);
                bindings.BindSelectedItem(comboBox, target, nameof(PropertyEditTarget.EditValue), _Read, _Write);
                return comboBox;
            }

            Gtk.Label text = PropertyGridRow.CreateText();
            bindings.BindLabel(text, target, nameof(PropertyEditTarget.EditValue), _ReadText);
            return text;

            object _Read () => target.EditValue;
            void _Write (object value) => target.EditValue = value;
            string _ReadText () => target.EditValue?.ToString() ?? String.Empty;
        }
    }
}
