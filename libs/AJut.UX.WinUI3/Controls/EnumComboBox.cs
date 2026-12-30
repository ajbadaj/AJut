namespace AJut.UX.Controls
{
    using System;
    using System.Linq;
    using System.Diagnostics;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Data;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using DPUtils = AJut.UX.DPUtils<EnumComboBox>;
    using System.Collections.Generic;

    /// <summary>
    /// Adds a <see cref="ComboBox"/> child (so style isn't effected) and infers options from selected item (item must always be selected).
    /// </summary>
    [TemplatePart(Name = nameof(PART_ComboBox), Type = typeof(ComboBox))]
    public class EnumComboBox : Control
    {
        private Type m_determenedItemType = null;
        private UIElement m_comboBoxFace;
        private long m_comboBoxTemplateChangedToken;
        private bool m_isWheelLeftToThePage;

        public EnumComboBox ()
        {
            this.DefaultStyleKey = typeof(EnumComboBox);
            this.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(this.OnAnyPointerWheelChanged), handledEventsToo: true);
        }

        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            if (this.PART_ComboBox != null)
            {
                this.PART_ComboBox.SelectionChanged -= this.ComboBox_OnSelectionChanged;
                this.PART_ComboBox.UnregisterPropertyChangedCallback(TemplateProperty, m_comboBoxTemplateChangedToken);
                this.StopWatchingComboBoxFace();
            }

            // A new combo box starts empty, so the options are built for it whatever enum type the last one listed
            this.PART_ComboBox = (ComboBox)this.GetTemplateChild(nameof(PART_ComboBox));
            m_determenedItemType = null;
            if (this.SelectedItem is Enum)
            {
                this.OnSelectedItemWasChanged(this.SelectedItem);
            }

            this.PART_ComboBox.SelectionChanged -= this.ComboBox_OnSelectionChanged;
            this.PART_ComboBox.SelectionChanged += this.ComboBox_OnSelectionChanged;
            m_comboBoxTemplateChangedToken = this.PART_ComboBox.RegisterPropertyChangedCallback(TemplateProperty, this.ComboBox_OnTemplateChanged);
            this.WatchComboBoxFace();
        }

        private void ComboBox_OnSelectionChanged (object sender, SelectionChangedEventArgs e)
        {
            if (this.PART_ComboBox.SelectedItem is EnumItemStorage internalSelectedItem)
            {
                this.SelectedItem = internalSelectedItem.Value;
            }
        }

        // ------ The mouse wheel over a closed list goes to the page
        //
        // WinUI's ComboBox answers the wheel whenever it has the focus: with its list closed it moves its selection a value
        // per notch, and it marks the wheel handled, so the ScrollViewer around it never hears it. Picking a value and then
        // turning the wheel to read on would change the value with every notch. See ComboBox::OnPointerWheelChanged:
        // https://github.com/microsoft/microsoft-ui-xaml/blob/main/dxaml/xcp/dxaml/lib/ComboBox_Partial.cpp
        //
        // That answer is an override, which WinUI skips for an event that is already handled. So the wheel is marked handled
        // on its way up to the combo box, in the first element of the combo box's own template (its face), and unmarked once
        // it is past the combo box, here on EnumComboBox. The page then gets it as if the combo box had never been asked.
        // With the list open, or the focus elsewhere, nothing is marked, and the combo box answers as WinUI has it.
        //
        // A class derived from ComboBox with the override left out reads simpler, and loses the look: WinUI finds an implicit
        // style by the exact type, so neither the style XamlControlsResources has for ComboBox nor one of the app's reaches a
        // derived class. Use that way only where the control brings a style of its own.

        // A new style brings a new face, and the combo box can keep the focus through it
        private void ComboBox_OnTemplateChanged (DependencyObject sender, DependencyProperty property) => this.WatchComboBoxFace();

        private void WatchComboBoxFace ()
        {
            this.StopWatchingComboBoxFace();

            this.PART_ComboBox.ApplyTemplate();
            if (VisualTreeHelper.GetChildrenCount(this.PART_ComboBox) > 0)
            {
                m_comboBoxFace = VisualTreeHelper.GetChild(this.PART_ComboBox, 0) as UIElement;
                if (m_comboBoxFace != null)
                {
                    m_comboBoxFace.PointerWheelChanged += this.ComboBoxFace_OnPointerWheelChanged;
                }
            }
        }

        private void StopWatchingComboBoxFace ()
        {
            if (m_comboBoxFace != null)
            {
                m_comboBoxFace.PointerWheelChanged -= this.ComboBoxFace_OnPointerWheelChanged;
                m_comboBoxFace = null;
            }
        }

        private void ComboBoxFace_OnPointerWheelChanged (object sender, PointerRoutedEventArgs e)
        {
            if (!this.PART_ComboBox.IsDropDownOpen && this.IsFocusInComboBox())
            {
                e.Handled = true;
                m_isWheelLeftToThePage = true;
            }
        }

        // Where the combo box would answer the wheel: the focus on it, or inside it as in the text box of an editable one
        private bool IsFocusInComboBox ()
        {
            return FocusManager.GetFocusedElement(this.XamlRoot) is DependencyObject focused
                && focused.SearchParentsOf<ComboBox>(includeSelf: true).Contains(this.PART_ComboBox);
        }

        private void OnAnyPointerWheelChanged (object sender, PointerRoutedEventArgs e)
        {
            if (m_isWheelLeftToThePage)
            {
                m_isWheelLeftToThePage = false;
                e.Handled = false;
            }
        }

        public ComboBox PART_ComboBox { get; private set; }

        public static readonly DependencyProperty SelectedItemProperty = DPUtils.Register(_ => _.SelectedItem, (d,e)=>d.OnSelectedItemWasChanged(e.NewValue));
        public object SelectedItem
        {
            get => this.GetValue(SelectedItemProperty);
            set
            {
                // WinUI3 takes a new box of the same enum value as a change to a custom dependency property, whether the
                // property is typed object, as this one is, or typed as the enum, and raises it. That matters for a
                // two-way x:Bind straight to another dependency property (SelectedItem="{x:Bind Other.Value,
                // Mode=TwoWay}"): the generated code copies each change across through the other side's CLR setter and
                // compares nothing, and every copy is a new box. If neither side skips an equal value, the two trade it
                // back and forth until the stack overflows.
                //
                // The guard lives here in the CLR setter, not the change handler, because x:Bind sets SelectedItem
                // through it, and by the time the change handler runs, the change has already been raised. It ends the
                // round trip on this side whatever the other property does. Code that calls SetValue on the property
                // directly goes around the guard.
                if (!Equals(this.SelectedItem, value))
                {
                    this.SetValue(SelectedItemProperty, value);
                }
            }
        }

        /// <summary>
        /// The selected item property was changed outside of here - that could me determining a new item type (and items source for the combo box).
        /// </summary>
        /// <param name="newValue"></param>
        private void OnSelectedItemWasChanged (object newValue)
        {
            if (this.PART_ComboBox == null || newValue is not Enum enumValue)
            {
                return;
            }

            Type itemType = newValue.GetType();
            Debug.Assert(itemType.IsEnum);

            if (m_determenedItemType != itemType)
            {
                this.PART_ComboBox.ItemsSource = EnumItemStorage.BuildOptions(itemType);
                m_determenedItemType = itemType;
            }

            this.PART_ComboBox.SelectedItem = ((IEnumerable<EnumItemStorage>)this.PART_ComboBox.ItemsSource).FirstOrDefault(e => ((Enum)e.Value).Equals(enumValue));
        }

        public class EnumItemStorage
        {
            public EnumItemStorage (Enum value)
            {
                this.Value = value;
                this.Name = value.ToString();
            }
            public object Value { get; }
            public string Name { get; }

            // The options the combo box lists for an enum type: AJut.UX's EnumSelectionOptions, which leaves out values
            // marked [Browsable(false)] or [ExcludeFromSelection], the same as EnumToggleStrip. It lives here rather than
            // on EnumComboBox so the list can be checked without making a control.
            internal static EnumItemStorage[] BuildOptions (Type enumType)
            {
                return EnumSelectionOptions.GetSelectableValues(enumType).Select(o => new EnumItemStorage(o)).ToArray();
            }
        }
    }
}
