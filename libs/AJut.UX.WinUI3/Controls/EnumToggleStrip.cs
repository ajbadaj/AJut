namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Markup;
    using Microsoft.UI.Xaml.Media;

    using DPUtils = AJut.UX.DPUtils<EnumToggleStrip>;

    // Wraps a ToggleStrip and infers the option list from the enum type of SelectedItem
    // (works the same way EnumComboBox does for ComboBox). The options come from AJut.UX's
    // EnumSelectionOptions, which hides values marked:
    //  * [Browsable(false)] from System.ComponentModel
    //  * [ExcludeFromSelection] from AJut
    //
    // Selection semantics:
    //  * Single-select (default): SelectedItem is the chosen value.
    //  * Multi-select on a [Flags] enum: SelectedItem is the OR'd combined value, SelectedItems is the per-bit list.
    //    The enum's zero member is its None choice and a member for every shown flag its All choice: None lights alone,
    //    All lights beside every flag, and neither is ever in SelectedItems. Picking None makes SelectedItem zero and
    //    turns the flags off.
    //  * AddNone, AddAll, NoneLabel, AllLabel, NonePlacement and AllPlacement pass to the inner strip; on a [Flags] enum
    //    an added None or All stands for zero or every shown flag, and is never added beside the enum's own.
    //  * Multi-select on a non-[Flags] enum: SelectedItem is the most recently toggled value (OR is meaningless),
    //    SelectedItems is still the full list.
    [TemplatePart(Name = nameof(PART_ToggleStrip), Type = typeof(ToggleStrip))]
    public class EnumToggleStrip : Control
    {
        // ===========[ Instance fields ]==========================================
        private Type m_determinedItemType;
        private bool m_syncing;

        // ===========[ Construction ]=============================================
        public EnumToggleStrip ()
        {
            this.DefaultStyleKey = typeof(EnumToggleStrip);
        }

        // ===========[ Dependency Properties ]====================================
        public static readonly DependencyProperty SelectedItemProperty = DPUtils.Register(_ => _.SelectedItem, (d, e) => d.OnSelectedItemChanged(e.NewValue));
        public object SelectedItem
        {
            get => this.GetValue(SelectedItemProperty);
            set => this.SetValue(SelectedItemProperty, value);
        }

        public static readonly DependencyProperty SelectedItemsProperty = DPUtils.Register(_ => _.SelectedItems);
        public IList SelectedItems
        {
            get => (IList)this.GetValue(SelectedItemsProperty);
            set => this.SetValue(SelectedItemsProperty, value);
        }

        public static readonly DependencyProperty AllowMultiSelectProperty = DPUtils.Register(_ => _.AllowMultiSelect, false, (d, e) => d.RebuildItems());
        public bool AllowMultiSelect
        {
            get => (bool)this.GetValue(AllowMultiSelectProperty);
            set => this.SetValue(AllowMultiSelectProperty, value);
        }

        public static readonly DependencyProperty AllowNoSelectionProperty = DPUtils.Register(_ => _.AllowNoSelection, false, (d, e) => d.RebuildItems());
        public bool AllowNoSelection
        {
            get => (bool)this.GetValue(AllowNoSelectionProperty);
            set => this.SetValue(AllowNoSelectionProperty, value);
        }

        // ----- Forwarded styling DPs (mirror ToggleStrip - flow through via TemplateBinding in our template) -----

        public static readonly DependencyProperty ItemTemplateProperty = DPUtils.Register(_ => _.ItemTemplate);
        public DataTemplate ItemTemplate
        {
            get => (DataTemplate)this.GetValue(ItemTemplateProperty);
            set => this.SetValue(ItemTemplateProperty, value);
        }

        public static readonly DependencyProperty SeparatorThicknessProperty = DPUtils.Register(_ => _.SeparatorThickness, 1.0);
        public double SeparatorThickness
        {
            get => (double)this.GetValue(SeparatorThicknessProperty);
            set => this.SetValue(SeparatorThicknessProperty, value);
        }

        public static readonly DependencyProperty ItemPaddingProperty = DPUtils.Register(_ => _.ItemPadding, new Thickness(8, 4, 8, 4));
        public Thickness ItemPadding
        {
            get => (Thickness)this.GetValue(ItemPaddingProperty);
            set => this.SetValue(ItemPaddingProperty, value);
        }

        public static readonly DependencyProperty ToggleButtonItemStyleProperty = DPUtils.Register(_ => _.ToggleButtonItemStyle);
        public Style ToggleButtonItemStyle
        {
            get => (Style)this.GetValue(ToggleButtonItemStyleProperty);
            set => this.SetValue(ToggleButtonItemStyleProperty, value);
        }

        /// <summary>
        /// Lays the options out left to right (Horizontal, the default) or top to bottom (Vertical); the inner
        /// <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.Orientation"/>.
        /// </summary>
        public static readonly DependencyProperty OrientationProperty = DPUtils.Register(_ => _.Orientation, Orientation.Horizontal, (d, e) => d.PushLayoutSettings());
        public Orientation Orientation
        {
            get => (Orientation)this.GetValue(OrientationProperty);
            set => this.SetValue(OrientationProperty, value);
        }

        /// <summary>
        /// What happens to the options that do not fit: clipped, scrolled, moved to a popup, or wrapped onto a next row; the
        /// inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.OverflowBehavior"/>.
        /// </summary>
        public static readonly DependencyProperty OverflowBehaviorProperty = DPUtils.Register(_ => _.OverflowBehavior, eToggleStripOverflow.Clip, (d, e) => d.PushLayoutSettings());
        public eToggleStripOverflow OverflowBehavior
        {
            get => (eToggleStripOverflow)this.GetValue(OverflowBehaviorProperty);
            set => this.SetValue(OverflowBehaviorProperty, value);
        }

        /// <summary>
        /// Grows every option to the longest one along the strip; the inner <see cref="ToggleStrip"/>'s
        /// <see cref="ToggleStrip.EnsureUniformSize"/>.
        /// </summary>
        public static readonly DependencyProperty EnsureUniformSizeProperty = DPUtils.Register(_ => _.EnsureUniformSize, false, (d, e) => d.PushLayoutSettings());
        public bool EnsureUniformSize
        {
            get => (bool)this.GetValue(EnsureUniformSizeProperty);
            set => this.SetValue(EnsureUniformSizeProperty, value);
        }

        // Pushed from code rather than TemplateBinding: a value set before the template is applied would not
        // reach the inner strip through a TemplateBinding, and a push from OnApplyTemplate would replace one anyway.
        private void PushLayoutSettings ()
        {
            if (this.PART_ToggleStrip != null)
            {
                this.PART_ToggleStrip.Orientation = this.Orientation;
                this.PART_ToggleStrip.OverflowBehavior = this.OverflowBehavior;
                this.PART_ToggleStrip.EnsureUniformSize = this.EnsureUniformSize;
            }
        }

        /// <summary>
        /// Adds a None choice; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AddNone"/>. A [Flags] enum's own
        /// zero member is its None choice already, and shows whatever <see cref="AllowNoSelection"/> says.
        /// </summary>
        public static readonly DependencyProperty AddNoneProperty = DPUtils.Register(_ => _.AddNone, false, (d, e) => d.PushChoiceSettings());
        public bool AddNone
        {
            get => (bool)this.GetValue(AddNoneProperty);
            set => this.SetValue(AddNoneProperty, value);
        }

        /// <summary>
        /// Adds an All choice; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AddAll"/>. On a [Flags] enum,
        /// All is every shown flag combined, and a member equal to that is the All choice already.
        /// </summary>
        public static readonly DependencyProperty AddAllProperty = DPUtils.Register(_ => _.AddAll, false, (d, e) => d.PushChoiceSettings());
        public bool AddAll
        {
            get => (bool)this.GetValue(AddAllProperty);
            set => this.SetValue(AddAllProperty, value);
        }

        /// <summary>The added None choice's text; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.NoneLabel"/>.</summary>
        public static readonly DependencyProperty NoneLabelProperty = DPUtils.Register(_ => _.NoneLabel, IToggleStripHost.kDefaultNoneLabel, (d, e) => d.PushChoiceSettings());
        public string NoneLabel
        {
            get => (string)this.GetValue(NoneLabelProperty);
            set => this.SetValue(NoneLabelProperty, value);
        }

        /// <summary>The added All choice's text; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AllLabel"/>.</summary>
        public static readonly DependencyProperty AllLabelProperty = DPUtils.Register(_ => _.AllLabel, IToggleStripHost.kDefaultAllLabel, (d, e) => d.PushChoiceSettings());
        public string AllLabel
        {
            get => (string)this.GetValue(AllLabelProperty);
            set => this.SetValue(AllLabelProperty, value);
        }

        /// <summary>Where the added None choice goes; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.NonePlacement"/>.</summary>
        public static readonly DependencyProperty NonePlacementProperty = DPUtils.Register(_ => _.NonePlacement, eToggleStripChoicePlacement.First, (d, e) => d.PushChoiceSettings());
        public eToggleStripChoicePlacement NonePlacement
        {
            get => (eToggleStripChoicePlacement)this.GetValue(NonePlacementProperty);
            set => this.SetValue(NonePlacementProperty, value);
        }

        /// <summary>Where the added All choice goes; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AllPlacement"/>.</summary>
        public static readonly DependencyProperty AllPlacementProperty = DPUtils.Register(_ => _.AllPlacement, eToggleStripChoicePlacement.First, (d, e) => d.PushChoiceSettings());
        public eToggleStripChoicePlacement AllPlacement
        {
            get => (eToggleStripChoicePlacement)this.GetValue(AllPlacementProperty);
            set => this.SetValue(AllPlacementProperty, value);
        }

        // Pushed from code, as the layout settings are, and inside the sync guard: adding or taking away a choice can light
        // a different one, which the inner strip reports, and the enum value has not changed.
        private void PushChoiceSettings ()
        {
            if (this.PART_ToggleStrip == null)
            {
                return;
            }

            m_syncing = true;
            try
            {
                this.PART_ToggleStrip.AddNone = this.AddNone;
                this.PART_ToggleStrip.AddAll = this.AddAll;
                this.PART_ToggleStrip.NoneLabel = this.NoneLabel;
                this.PART_ToggleStrip.AllLabel = this.AllLabel;
                this.PART_ToggleStrip.NonePlacement = this.NonePlacement;
                this.PART_ToggleStrip.AllPlacement = this.AllPlacement;
            }
            finally
            {
                m_syncing = false;
            }
        }

        /// <summary>The inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.DisabledBackground"/>: its surface while disabled.</summary>
        public static readonly DependencyProperty DisabledBackgroundProperty = DPUtils.Register(_ => _.DisabledBackground);
        public Brush DisabledBackground
        {
            get => (Brush)this.GetValue(DisabledBackgroundProperty);
            set => this.SetValue(DisabledBackgroundProperty, value);
        }

        /// <summary>The inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.DisabledBorderBrush"/>: its outline while disabled.</summary>
        public static readonly DependencyProperty DisabledBorderBrushProperty = DPUtils.Register(_ => _.DisabledBorderBrush);
        public Brush DisabledBorderBrush
        {
            get => (Brush)this.GetValue(DisabledBorderBrushProperty);
            set => this.SetValue(DisabledBorderBrushProperty, value);
        }

        /// <summary>The inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.DisabledForeground"/>: every option's text while disabled.</summary>
        public static readonly DependencyProperty DisabledForegroundProperty = DPUtils.Register(_ => _.DisabledForeground);
        public Brush DisabledForeground
        {
            get => (Brush)this.GetValue(DisabledForegroundProperty);
            set => this.SetValue(DisabledForegroundProperty, value);
        }

        // ===========[ Properties ]===============================================
        public ToggleStrip PART_ToggleStrip { get; private set; }

        // ===========[ Public Interface Methods ]=================================
        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            if (this.PART_ToggleStrip != null)
            {
                this.PART_ToggleStrip.SelectionChanged -= this.PART_ToggleStrip_OnSelectionChanged;
            }

            this.PART_ToggleStrip = (ToggleStrip)this.GetTemplateChild(nameof(PART_ToggleStrip));
            if (this.PART_ToggleStrip != null)
            {
                this.PART_ToggleStrip.SelectionChanged += this.PART_ToggleStrip_OnSelectionChanged;

                // WinUI3 TemplateBinding does not backfill values established before OnApplyTemplate -
                // push the forwarded styling DPs through manually so initial values land on the inner strip.
                this.PART_ToggleStrip.ItemTemplate = this.ItemTemplate;
                this.PART_ToggleStrip.SeparatorThickness = this.SeparatorThickness;
                this.PART_ToggleStrip.ItemPadding = this.ItemPadding;
                this.PART_ToggleStrip.ToggleButtonItemStyle = this.ToggleButtonItemStyle;
                this.PushLayoutSettings();
                this.PushChoiceSettings();

                if (this.SelectedItem is Enum existing)
                {
                    m_determinedItemType = existing.GetType();
                }

                this.RebuildItems();
            }
        }

        // ===========[ Private helpers ]==========================================
        private void OnSelectedItemChanged (object newValue)
        {
            if (m_syncing || this.PART_ToggleStrip == null || newValue is not Enum enumValue)
            {
                return;
            }

            Type itemType = enumValue.GetType();
            if (itemType != m_determinedItemType)
            {
                m_determinedItemType = itemType;
                this.RebuildItems();
                return;
            }

            this.PushSelectionFromValue(enumValue);
        }

        private void RebuildItems ()
        {
            if (this.PART_ToggleStrip == null || m_determinedItemType == null)
            {
                return;
            }

            m_syncing = true;
            try
            {
                this.PART_ToggleStrip.AllowMultiSelect = this.AllowMultiSelect;
                this.PART_ToggleStrip.AllowNoSelection = this.AllowNoSelection;
                this.PART_ToggleStrip.ItemsSource = EnumSelectionOptions.GetSelectableValues(m_determinedItemType).ToArray();
            }
            finally
            {
                m_syncing = false;
            }

            if (this.SelectedItem is Enum currentValue && currentValue.GetType() == m_determinedItemType)
            {
                this.PushSelectionFromValue(currentValue);
            }
        }

        private void PushSelectionFromValue (Enum value)
        {
            m_syncing = true;
            try
            {
                // The shared rules: [Flags] multi-select sets each flag (select first, deselect after), otherwise
                // this value is turned on.
                EnumSelectionOptions.ApplyValueToItems(this.PART_ToggleStrip.Items, value, this.AllowMultiSelect);

                this.SelectedItems = this.PART_ToggleStrip.Items.CaptureSelection();
            }
            finally
            {
                m_syncing = false;
            }
        }

        private void PART_ToggleStrip_OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            if (m_syncing || m_determinedItemType == null)
            {
                return;
            }

            m_syncing = true;
            try
            {
                object value = EnumSelectionOptions.ValueFromSelection(m_determinedItemType, this.AllowMultiSelect, e.CurrentSelection, this.PART_ToggleStrip.SelectedItem);

                // The items follow the value they made, so picking a [Flags] None turns the other flags off
                if (value is Enum enumValue)
                {
                    EnumSelectionOptions.ApplyValueToItems(this.PART_ToggleStrip.Items, enumValue, this.AllowMultiSelect);
                }

                this.SelectedItems = this.PART_ToggleStrip.Items.CaptureSelection();
                this.SelectedItem = value;
            }
            finally
            {
                m_syncing = false;
            }
        }
    }
}
