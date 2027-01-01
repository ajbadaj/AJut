namespace AJut.UX.Controls
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using AJut.UX.CodeBinding;
    using AJut.UX.Helpers;
    using AJut.UX.PropertyInteraction;
    using AJut.UX.Theming;

    public partial class PropertyGrid
    {
        // ===========[ Subclasses/structs ]====================================
        // The built-in editor for a Nullable<T> property: the inner type's own editor, through a
        // proxy target (AJut.UX's NullableEditorContext.BuildProxyTarget), plus Set and Unset, laid out
        // as WinUI3's NullableEditor is. While the value is null the inner editor is dimmed and
        // disabled under a shade that takes its clicks, with "Not set" and the Set button on the shade.
        // While it has a value, Unset sits beside the editor.
        //
        // It puts GTK's widgets together and isn't one itself. The row's bindings hold it, until the row goes.
        private sealed class NullableEditor
        {
            private const double kDimmedOpacity = 0.4;
            private const double kFullOpacity = 1.0;

            private readonly PropertyEditTarget m_outer;
            private readonly bool m_isReadOnly;
            private readonly NullableEditorContext m_context;
            private readonly PropertyEditTarget m_proxy;
            private readonly Gtk.Widget m_innerEditor;
            private readonly ThemedView m_nullShade = ThemedView.New();
            private readonly AJutButton m_set = CreateTextButton("Set");
            private readonly AJutButton m_unset = CreateTextButton("Unset");

            [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
            [UnconditionalSuppressMessage("AOT", "IL3050", Justification = PropertyGridTrimming.kSourceCarriesTheWarning)]
            public NullableEditor (PropertyGrid owner, PropertyEditTarget outer, BindingSet bindings, bool isReadOnly)
            {
                // WinUI3's: "Not set" at 0.9, starting 8 in, and 8 from the Set button
                const double kNotSetOpacity = 0.9;
                const int kShadeInset = 8;
                const int kShadeSpacing = 8;
                const int kUnsetSpacing = 6;

                m_outer = outer;
                m_context = outer.EditContext as NullableEditorContext;
                m_proxy = NullableEditorContext.BuildProxyTarget(outer, m_context);

                // 1. The inner editor
                m_innerEditor = owner.CreateEditor(m_proxy, bindings) ?? Gtk.Box.New(Gtk.Orientation.Horizontal, 0);

                // A type with no editor shows as plain text, and Set would only write a default nobody could then change
                m_isReadOnly = isReadOnly || (m_innerEditor is Gtk.Label);
                m_innerEditor.SetValign(Gtk.Align.Center);

                // 2. The null shade over it, as big as the editor and never smaller than what is on it
                Gtk.Label notSet = Gtk.Label.New("Not set");
                notSet.AddCssClass(StockWidgetTheme.kPropertyNotSetClass);
                notSet.SetOpacity(kNotSetOpacity);

                Gtk.Box shadeRow = Gtk.Box.New(Gtk.Orientation.Horizontal, kShadeSpacing);
                shadeRow.SetMarginStart(kShadeInset);
                shadeRow.Append(notSet);
                shadeRow.Append(m_set);
                bindings.BindCommand(m_set, new ActionCommand(this.SetToInnerDefault));

                m_nullShade.BackgroundColorKey = AJutThemeKeys.NullableEditor_OverlayBackground;
                m_nullShade.Child = shadeRow;

                Gtk.Overlay editorHost = Gtk.Overlay.New();
                editorHost.SetChild(m_innerEditor);
                editorHost.AddOverlay(m_nullShade);
                editorHost.SetMeasureOverlay(m_nullShade, true);
                editorHost.SetHexpand(true);

                // 3. Unset, beside the editor while it has a value
                bindings.BindCommand(m_unset, new ActionCommand(this.Unset));
                Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, kUnsetSpacing);
                row.Append(editorHost);
                row.Append(m_unset);
                this.View = row;

                bindings.Watch(outer, nameof(PropertyEditTarget.EditValue), this.OnOuterValueChanged);
            }

            /// <summary>What goes in the row</summary>
            public Gtk.Widget View { get; }

            // The proxy reads the inner type's default while the outer value is null, so going null to 0
            // and back leaves its cached value at 0 both times; force the raise so the inner editor
            // always refreshes
            private void OnOuterValueChanged ()
            {
                m_proxy.ForceRaiseEditValueChanged();

                bool isNull = m_outer.EditValue == null;
                m_innerEditor.SetOpacity(isNull ? kDimmedOpacity : kFullOpacity);
                m_innerEditor.SetSensitive(!isNull && !m_isReadOnly);
                m_nullShade.SetVisible(isNull);
                m_set.SetVisible(!m_isReadOnly);
                m_unset.SetVisible(!isNull && !m_isReadOnly);
            }

            // The trimmer can't see that InnerType keeps a parameterless constructor. It only creates one for a
            // value type, and every value type has its default value with nothing for the trimmer to remove.
            [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Only value types are created, and a value type's default needs no constructor metadata")]
            private void SetToInnerDefault ()
            {
                Type innerType = m_context?.InnerType;
                m_outer.EditValue = ((innerType != null) && innerType.IsValueType) ? Activator.CreateInstance(innerType) : null;
            }

            private void Unset () => m_outer.EditValue = null;

            // Padded 3 by 8, as WinUI3's NullableEditor pads them
            private static AJutButton CreateTextButton (string title)
            {
                AJutButton button = AJutButton.New();
                button.Title = title;
                button.Padding = new AJutButton.ButtonPadding(8, 3, 8, 3);
                button.SetValign(Gtk.Align.Center);
                return button;
            }
        }
    }
}
