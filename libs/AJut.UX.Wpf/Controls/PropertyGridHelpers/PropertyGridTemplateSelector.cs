namespace AJut.UX.Controls
{
    using System;
    using System.Windows;
    using AJut.UX.PropertyInteraction;

    public class PropertyGridTemplateSelector : SwitchTemplateSelector
    {
        // The built-in row templates, loaded the first time a row needs one that the grid has no template of its own
        //  registered for, and shared by every grid after that
        private static readonly Lazy<PropertyGridBuiltInTemplates> g_builtInTemplates = new Lazy<PropertyGridBuiltInTemplates>(() => new PropertyGridBuiltInTemplates());

        protected override object GetKeyForItem (object item) => PropertyGridRowRules.GetEditorKey((PropertyEditTarget)item, this.HasTemplateFor);

        public override DataTemplate SelectTemplate (object item, DependencyObject container)
        {
            if (item is PropertyEditTarget target)
            {
                // A registered template wins, then a standard editor (DateTime, DateTime?), then the other built-ins
                string key = PropertyGridRowRules.GetEditorKey(target, this.HasTemplateFor);
                if (!this.RegisteredTemplates.ContainsKey(key) && PropertyGridBuiltInTemplates.IsStandardEditorKey(key))
                {
                    return g_builtInTemplates.Value.GetStandardEditorTemplate(key);
                }

                switch (PropertyGridRowRules.GetBuiltInEditor(target, this.HasTemplateFor))
                {
                    case eBuiltInPropertyEditor.Nullable: return g_builtInTemplates.Value.NullableTemplate;
                    case eBuiltInPropertyEditor.Button: return g_builtInTemplates.Value.ButtonTemplate;
                    case eBuiltInPropertyEditor.List: return g_builtInTemplates.Value.ListTemplate;
                }
            }

            return base.SelectTemplate(item, container);
        }

        // Whether the grid has an editor for a key: one registered here, or a standard editor AJut supplies itself. A
        //  standard editor counts, so a DateTime? row finds the standard "DateTime?" editor and skips the Nullable wrapper.
        private bool HasTemplateFor (string key) => this.RegisteredTemplates.ContainsKey(key) || PropertyGridBuiltInTemplates.IsStandardEditorKey(key);
    }
}
