namespace AJut.UX.Controls
{
    using System;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;

    using DPUtils = AJut.UX.DPUtils<EnumComboBox>;

    /// <summary>
    /// Adds a <see cref="ComboBox"/> child (so style isn't effected) and infers options from selected item (item must always be selected).
    /// </summary>
    [TemplatePart(Name = nameof(PART_ComboBox), Type = typeof(ComboBox))]
    public class EnumComboBox : Control
    {
        bool m_ignoreSelectionChange;
        static EnumComboBox ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(EnumComboBox), new FrameworkPropertyMetadata(typeof(EnumComboBox)));
        }

        public override void OnApplyTemplate ()
        {
            if (this.PART_ComboBox != null)
            {
                this.PART_ComboBox.SelectionChanged -= this.OnUserSelectedNewItem;
            }

            this.PART_ComboBox = (ComboBox)this.GetTemplateChild(nameof(PART_ComboBox));
            this.PART_ComboBox.SelectionChanged += this.OnUserSelectedNewItem;
            this.OnNewSelectedItem(this.SelectedItem);
        }
        

        public ComboBox PART_ComboBox { get; private set; }

        public static readonly DependencyProperty SelectedItemProperty = DPUtils.Register(_ => _.SelectedItem, (d,e)=>d.OnNewSelectedItem(e.NewValue));
        public object SelectedItem
        {
            get => this.GetValue(SelectedItemProperty);
            set => this.SetValue(SelectedItemProperty, value);
        }

        private void OnNewSelectedItem (object newValue)
        {
            if (this.PART_ComboBox == null || newValue is not Enum enumValue)
            {
                return;
            }

            // The options are AJut.UX's EnumSelectionOptions, the same as every other enum picker's: values marked
            // [Browsable(false)] or [ExcludeFromSelection] are left out, and the rest are in the order they are declared.
            Enum[] options = EnumSelectionOptions.GetSelectableValues(enumValue.GetType()).ToArray();

            m_ignoreSelectionChange = true;
            try
            {
                this.PART_ComboBox.ItemsSource = options;

                // A value the list leaves out shows as nothing picked. The combo box ignores being given an item it does not
                // list, so it has to be cleared, or the value before this one would go on showing.
                this.PART_ComboBox.SelectedItem = options.Contains(enumValue) ? enumValue : null;
            }
            finally { m_ignoreSelectionChange = false; }
        }

        private void OnUserSelectedNewItem (object sender, SelectionChangedEventArgs e)
        {
            // Nothing picked is how a hidden value shows, never a value to set
            if (!m_ignoreSelectionChange && this.PART_ComboBox.SelectedItem != null)
            {
                this.SetCurrentValue(SelectedItemProperty, this.PART_ComboBox.SelectedItem);
            }
        }
    }
}
