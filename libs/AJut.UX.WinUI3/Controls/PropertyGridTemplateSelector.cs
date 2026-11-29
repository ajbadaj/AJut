namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Markup;
    using AJut;
    using AJut.UX.PropertyInteraction;

    // ===========[ PropertyGridTemplateSelector ]===============================
    // DataTemplateSelector for PropertyGrid rows. Routes each PropertyEditTarget
    // to a DataTemplate keyed by PropertyEditTarget.Editor (a type-name string).
    // Consumers register templates against editor names:
    //   selector.RegisteredTemplates["string"]  = myStringEditorTemplate;
    //   selector.RegisteredTemplates["Single"]  = myFloatEditorTemplate;
    //
    // "Nullable" editor key is handled automatically with a built-in NullableEditor
    // template unless the consumer overrides it via RegisteredTemplates["Nullable"].
    //
    // "DateTime" and "DateTime?" are standard editors, a DateTimeEditIngressControl each,
    // unless the consumer registers its own under those keys. A DateTime? row goes to the
    // "DateTime?" editor whole rather than into the Nullable wrapper (see
    // PropertyGridRowRules.GetNullableEditorKey). A standard editor shows its own read-only view
    // in a read-only row, where the row disables any other editor (see PropertyGridItemRow).

    public class PropertyGridTemplateSelector : SwitchDataTemplateSelector
    {
        private static readonly string kDateTimeEditorKey = nameof(System.DateTime);
        private static readonly string kNullableDateTimeEditorKey = PropertyGridRowRules.GetNullableEditorKey(nameof(System.DateTime));

        private static DataTemplate s_builtInNullableTemplate;
        private static DataTemplate s_builtInButtonTemplate;
        private static DataTemplate s_builtInListTemplate;
        private static DataTemplate s_standardDateTimeTemplate;
        private static DataTemplate s_standardNullableDateTimeTemplate;

        protected override object GetKeyForItem (object item)
            => PropertyGridRowRules.GetEditorKey((PropertyEditTarget)item, this.HasTemplateFor);

        protected override DataTemplate SelectTemplateCore (object item)
        {
            if (item is PropertyEditTarget target)
            {
                // A registered template wins, then a standard editor (DateTime, DateTime?), then the other built-ins
                if (this.TryGetStandardEditorTemplate(target, out DataTemplate standardTemplate))
                {
                    return standardTemplate;
                }

                switch (PropertyGridRowRules.GetBuiltInEditor(target, this.HasTemplateFor))
                {
                    case eBuiltInPropertyEditor.Nullable: return GetOrCreateBuiltInNullableTemplate();
                    case eBuiltInPropertyEditor.Button: return GetOrCreateBuiltInButtonTemplate();
                    case eBuiltInPropertyEditor.List: return GetOrCreateBuiltInListTemplate();
                }
            }

            return base.SelectTemplateCore(item);
        }

        protected override DataTemplate SelectTemplateCore (object item, DependencyObject container)
        {
            return this.SelectTemplateCore(item);
        }

        /// <summary>
        /// Whether a row's editor is one of the standard editors (a DateTimeEditIngressControl for DateTime or DateTime?)
        /// rather than a registered template. A standard editor shows its own read-only view, so the row sets it
        /// read-only instead of disabling it.
        /// </summary>
        internal bool UsesStandardEditor (PropertyEditTarget target) => this.TryGetStandardEditorTemplate(target, out _);

        // The standard editor's template for a target, when no registered template takes its key first
        private bool TryGetStandardEditorTemplate (PropertyEditTarget target, out DataTemplate template)
        {
            template = null;
            string key = PropertyGridRowRules.GetEditorKey(target, this.HasTemplateFor);
            if (!this.RegisteredTemplates.ContainsKey(key))
            {
                if (key == kDateTimeEditorKey)
                {
                    template = GetOrCreateStandardDateTimeTemplate();
                }
                else if (key == kNullableDateTimeEditorKey)
                {
                    template = GetOrCreateStandardNullableDateTimeTemplate();
                }
            }

            return template != null;
        }

        // Whether the grid has an editor for a key: one registered here, or a standard editor AJut supplies itself. A
        // standard editor counts, so a DateTime? row finds the standard "DateTime?" editor and skips the Nullable wrapper.
        private bool HasTemplateFor (string key)
        {
            return this.RegisteredTemplates.ContainsKey(key)
                || key == kDateTimeEditorKey
                || key == kNullableDateTimeEditorKey;
        }

        // A DateTime has no "no value" to write, so its empty text is invalid rather than a clear. The template binds no
        // read-only state, since the row sets IsReadOnly on the control once it is built.
        private static DataTemplate GetOrCreateStandardDateTimeTemplate ()
        {
            if (s_standardDateTimeTemplate != null)
            {
                return s_standardDateTimeTemplate;
            }

            try
            {
                s_standardDateTimeTemplate = (DataTemplate)XamlReader.Load(
                    "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                    "xmlns:local=\"using:AJut.UX.Controls\">" +
                    "<local:DateTimeEditIngressControl EditDateTime=\"{Binding Path=EditValue, Mode=TwoWay}\" TreatEmptyAsInvalid=\"True\"/>" +
                    "</DataTemplate>"
                );
            }
            catch (System.Exception ex)
            {
                Logger.LogError("[WARNING] DateTime standard editor template could not be created via XamlReader. " +
                    "Register selector.RegisteredTemplates[\"DateTime\"] manually.", ex);
            }

            return s_standardDateTimeTemplate;
        }

        // A DateTime? row comes here whole: the control's own empty state is the null, and clearing its text writes it
        private static DataTemplate GetOrCreateStandardNullableDateTimeTemplate ()
        {
            if (s_standardNullableDateTimeTemplate != null)
            {
                return s_standardNullableDateTimeTemplate;
            }

            try
            {
                s_standardNullableDateTimeTemplate = (DataTemplate)XamlReader.Load(
                    "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                    "xmlns:local=\"using:AJut.UX.Controls\">" +
                    "<local:DateTimeEditIngressControl EditDateTime=\"{Binding Path=EditValue, Mode=TwoWay}\"/>" +
                    "</DataTemplate>"
                );
            }
            catch (System.Exception ex)
            {
                Logger.LogError("[WARNING] DateTime? standard editor template could not be created via XamlReader. " +
                    "Register selector.RegisteredTemplates[\"DateTime?\"] manually.", ex);
            }

            return s_standardNullableDateTimeTemplate;
        }

        private static DataTemplate GetOrCreateBuiltInNullableTemplate ()
        {
            if (s_builtInNullableTemplate != null)
            {
                return s_builtInNullableTemplate;
            }

            try
            {
                s_builtInNullableTemplate = (DataTemplate)XamlReader.Load(
                    "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                    "xmlns:local=\"using:AJut.UX.Controls\">" +
                    "<local:NullableEditor/>" +
                    "</DataTemplate>"
                );
            }
            catch (System.Exception ex)
            {
                Logger.LogError("[WARNING] NullableEditor built-in template could not be created via XamlReader. " +
                    "Register selector.RegisteredTemplates[\"Nullable\"] manually.", ex);
            }

            return s_builtInNullableTemplate;
        }

        private static DataTemplate GetOrCreateBuiltInButtonTemplate ()
        {
            if (s_builtInButtonTemplate != null)
            {
                return s_builtInButtonTemplate;
            }

            try
            {
                s_builtInButtonTemplate = (DataTemplate)XamlReader.Load(
                    "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
                    "<Button Content=\"{Binding EditValue}\" Command=\"{Binding EditContext}\" " +
                    "HorizontalAlignment=\"Stretch\" VerticalAlignment=\"Center\"/>" +
                    "</DataTemplate>"
                );
            }
            catch (System.Exception ex)
            {
                Logger.LogError("[WARNING] Button built-in template could not be created via XamlReader. " +
                    "Register selector.RegisteredTemplates[\"Button\"] manually.", ex);
            }

            return s_builtInButtonTemplate;
        }

        private static DataTemplate GetOrCreateBuiltInListTemplate ()
        {
            if (s_builtInListTemplate != null)
            {
                return s_builtInListTemplate;
            }

            try
            {
                s_builtInListTemplate = (DataTemplate)XamlReader.Load(
                    "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                    "xmlns:local=\"using:AJut.UX.Controls\">" +
                    "<local:PropertyGridListEditor/>" +
                    "</DataTemplate>"
                );
            }
            catch (System.Exception ex)
            {
                Logger.LogError("[WARNING] PropertyGridListEditor built-in template could not be created via XamlReader. " +
                    "Register selector.RegisteredTemplates[\"List\"] manually.", ex);
            }

            return s_builtInListTemplate;
        }
    }
}
