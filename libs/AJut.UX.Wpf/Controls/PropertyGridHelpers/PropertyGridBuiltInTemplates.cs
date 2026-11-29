namespace AJut.UX.Controls
{
    using System;
    using System.Windows;
    using AJut.UX.PropertyInteraction;

    /// <summary>
    /// The PropertyGrid's built-in row templates, declared in XAML and read out sealed: the Nullable, Button and List
    /// editors, and the standard DateTime and DateTime? editors. Only <see cref="PropertyGridTemplateSelector"/> builds
    /// one, once.
    /// </summary>
    internal partial class PropertyGridBuiltInTemplates : ResourceDictionary
    {
        private static readonly string kDateTimeEditorKey = nameof(DateTime);
        private static readonly string kNullableDateTimeEditorKey = PropertyGridRowRules.GetNullableEditorKey(nameof(DateTime));

        // ===========[ Setup/Construction/Teardown ]==========================
        public PropertyGridBuiltInTemplates ()
        {
            this.InitializeComponent();
            this.NullableTemplate = this.TakeSealed("NullableTemplate");
            this.ButtonTemplate = this.TakeSealed("ButtonTemplate");
            this.ListTemplate = this.TakeSealed("ListTemplate");
            this.DateTimeTemplate = this.TakeSealed("DateTimeTemplate");
            this.NullableDateTimeTemplate = this.TakeSealed("NullableDateTimeTemplate");
        }

        // ===========[ Properties ]===========================================
        /// <summary>A <see cref="NullableEditor"/> for a Nullable&lt;T&gt; property's row</summary>
        public DataTemplate NullableTemplate { get; }

        /// <summary>A button showing the row's EditValue that runs its EditContext command, disabled in a read-only grid</summary>
        public DataTemplate ButtonTemplate { get; }

        /// <summary>A <see cref="PropertyGridListEditor"/> for a list property's row</summary>
        public DataTemplate ListTemplate { get; }

        /// <summary>A <see cref="DateTimeEditIngressControl"/> for a DateTime property's row, where empty text is invalid</summary>
        public DataTemplate DateTimeTemplate { get; }

        /// <summary>A <see cref="DateTimeEditIngressControl"/> that takes a DateTime? property's row whole, where empty text is null</summary>
        public DataTemplate NullableDateTimeTemplate { get; }

        // ===========[ Public Interface Methods ]=============================
        /// <summary>Whether the key is one of the standard editors' keys, "DateTime" or "DateTime?"</summary>
        public static bool IsStandardEditorKey (string key) => key == kDateTimeEditorKey || key == kNullableDateTimeEditorKey;

        /// <summary>The standard editor's template for a key, or null when the key isn't a standard editor's</summary>
        public DataTemplate GetStandardEditorTemplate (string key)
        {
            if (key == kDateTimeEditorKey)
            {
                return this.DateTimeTemplate;
            }

            if (key == kNullableDateTimeEditorKey)
            {
                return this.NullableDateTimeTemplate;
            }

            return null;
        }

        // ===========[ Helper Methods ]=======================================
        // Sealing a template also frees it from the thread that loaded it, so grids on every UI thread share these
        private DataTemplate TakeSealed (string key)
        {
            var template = (DataTemplate)this[key];
            template.Seal();
            return template;
        }
    }
}
