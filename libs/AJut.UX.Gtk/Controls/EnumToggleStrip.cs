namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;

    // ===========[ EnumToggleStrip ]============================================
    // A ToggleStrip of an enum's values. Set SelectedItem to any value of the enum and the strip
    // fills with that enum's values (filtered and named by AJut.UX's EnumSelectionOptions, the
    // same as every other stack).
    //
    // Selection, by enum kind (EnumSelectionOptions' ApplyValueToItems and ValueFromSelection,
    // the same sync rules every stack's EnumToggleStrip uses):
    //  - Single select, or multi select on a plain enum: SelectedItem is the strip's selected
    //    value (with multi select, the one toggled on last), and SelectedItems holds every
    //    selected value.
    //  - Multi select on a [Flags] enum: SelectedItem is every selected flag combined into one
    //    value, and setting it selects each flag it contains. The enum's zero member is its None
    //    choice, and a member for every shown flag its All choice: None lights alone, All lights
    //    beside every flag, and neither is ever in SelectedItems.
    //  - An added None or All stands for zero or every shown flag, and is never added beside the
    //    enum's own.
    //
    // It is a widget with one ToggleStrip in it, rather than a kind of ToggleStrip, since its
    // SelectedItem means something else. The settings that matter for an enum pass straight
    // through, and the strip itself is public as Strip for anything else. Disabling this disables
    // the strip, as GTK does for anything inside a disabled widget.
    [GObject.Subclass<CustomWidget>]
    public partial class EnumToggleStrip : CustomWidget
    {
        private readonly ToggleStrip m_strip = ToggleStrip.New();
        private Type m_enumType;
        private object m_selectedItem;
        private bool m_isSyncing;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a strip with no values, until <see cref="SelectedItem"/> says which enum it is for</summary>
        public static EnumToggleStrip New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // Measures and places the one child, at this widget's own size
            this.SetLayoutManager(Gtk.BinLayout.New());

            m_strip.ItemNameSelector = EnumSelectionOptions.GetDisplayName;
            m_strip.SelectionChanged += WeakRelay.ForEvent<EnumToggleStrip, ToggleStrip.ToggleStripSelectionChangedEventArgs>(this, OnStripSelectionChanged);
            m_strip.SetParent(this);
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="SelectedItem"/> changes, from a click or from code</summary>
        public event EventHandler<EventArgs> SelectedItemChanged;

        private static void OnStripSelectionChanged (EnumToggleStrip self, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            if (self.m_isSyncing || (self.m_enumType == null))
            {
                return;
            }

            object value = EnumSelectionOptions.ValueFromSelection(self.m_enumType, self.AllowMultiSelect, e.CurrentSelection, self.m_strip.SelectedItem);

            // The items follow the value they made, so picking a [Flags] None turns the other flags off
            if (value is Enum enumValue)
            {
                self.Sync(() => EnumSelectionOptions.ApplyValueToItems(self.m_strip.Items, enumValue, self.AllowMultiSelect));
            }

            self.StoreSelectedItem(value);
        }

        // ===========[ Properties ]============================================
        /// <summary>The strip inside, for settings not passed through here</summary>
        public ToggleStrip Strip => m_strip;

        /// <summary>
        /// The selected value; on a [Flags] enum with multi select, every selected flag combined. Setting a
        /// value of a different enum type relists the strip. A value that is not an enum is ignored.
        /// </summary>
        public object SelectedItem
        {
            get => m_selectedItem;
            set
            {
                if (value is Enum valueOfEnum)
                {
                    this.ApplySelectedItem(valueOfEnum);
                }
            }
        }

        /// <summary>Every selected value, in strip order</summary>
        public IList SelectedItems
        {
            get => m_strip.SelectedItems;
            set => m_strip.SelectedItems = value;
        }

        /// <summary>Whether more than one value can be selected at once</summary>
        public bool AllowMultiSelect
        {
            get => m_strip.AllowMultiSelect;
            set => m_strip.AllowMultiSelect = value;
        }

        /// <summary>Whether the last selected value can be deselected, leaving nothing selected</summary>
        public bool AllowNoSelection
        {
            get => m_strip.AllowNoSelection;
            set => m_strip.AllowNoSelection = value;
        }

        /// <summary>
        /// Adds a None choice; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AddNone"/>. A [Flags] enum's own
        /// zero member is its None choice already, and shows whatever <see cref="AllowNoSelection"/> says.
        /// </summary>
        public bool AddNone
        {
            get => m_strip.AddNone;
            set => this.Sync(() => m_strip.AddNone = value);
        }

        /// <summary>
        /// Adds an All choice; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AddAll"/>. On a [Flags] enum,
        /// All is every shown flag combined, and a member equal to that is the All choice already.
        /// </summary>
        public bool AddAll
        {
            get => m_strip.AddAll;
            set => this.Sync(() => m_strip.AddAll = value);
        }

        /// <summary>The added None choice's text; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.NoneLabel"/></summary>
        public string NoneLabel
        {
            get => m_strip.NoneLabel;
            set => m_strip.NoneLabel = value;
        }

        /// <summary>The added All choice's text; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AllLabel"/></summary>
        public string AllLabel
        {
            get => m_strip.AllLabel;
            set => m_strip.AllLabel = value;
        }

        /// <summary>Where the added None choice goes; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.NonePlacement"/></summary>
        public eToggleStripChoicePlacement NonePlacement
        {
            get => m_strip.NonePlacement;
            set => this.Sync(() => m_strip.NonePlacement = value);
        }

        /// <summary>Where the added All choice goes; the inner <see cref="ToggleStrip"/>'s <see cref="ToggleStrip.AllPlacement"/></summary>
        public eToggleStripChoicePlacement AllPlacement
        {
            get => m_strip.AllPlacement;
            set => this.Sync(() => m_strip.AllPlacement = value);
        }

        /// <summary>What happens when the values do not fit; Clip by default</summary>
        public eToggleStripOverflow OverflowBehavior
        {
            get => m_strip.OverflowBehavior;
            set => m_strip.OverflowBehavior = value;
        }

        /// <summary>Lays the values out left to right (the default) or top to bottom</summary>
        public Gtk.Orientation Orientation
        {
            get => m_strip.Orientation;
            set => m_strip.Orientation = value;
        }

        /// <summary>Makes every value's button as wide as the widest one</summary>
        public bool EnsureUniformSize
        {
            get => m_strip.EnsureUniformSize;
            set => m_strip.EnsureUniformSize = value;
        }

        /// <summary>Width of the strip's outline and of the line between neighboring values, in pixels</summary>
        public double SeparatorThickness
        {
            get => m_strip.SeparatorThickness;
            set => m_strip.SeparatorThickness = value;
        }

        /// <summary>Space around each value's name</summary>
        public AJutButton.ButtonPadding ItemPadding
        {
            get => m_strip.ItemPadding;
            set => m_strip.ItemPadding = value;
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnSnapshot (Gtk.Snapshot snapshot) => this.SnapshotChild(m_strip, snapshot);

        // ===========[ Helper Methods ]========================================
        // The enum type is read from the value itself, at the call that reads its fields: the trim analyzer knows the
        // GetType() of a value typed Enum keeps that enum's public fields (the Object_GetType case in ILLink's
        // HandleCallAction, https://github.com/dotnet/runtime/tree/main/src/tools/illink), and loses that once the type is
        // passed around. The value has to arrive typed Enum: an object cast to Enum in a local still warned.
        private void ApplySelectedItem (Enum value)
        {
            this.Sync(() =>
            {
                if (value.GetType() != m_enumType)
                {
                    m_enumType = value.GetType();
                    m_strip.ItemsSource = new List<Enum>(EnumSelectionOptions.GetSelectableValues(value.GetType()));
                }

                EnumSelectionOptions.ApplyValueToItems(m_strip.Items, value, m_strip.AllowMultiSelect);
            });

            this.StoreSelectedItem(value);
        }

        // Changes the strip without taking what it reports for a pick. Adding or taking away a choice can light a different one,
        //  which the strip reports, and the enum value has not changed.
        private void Sync (Action change)
        {
            m_isSyncing = true;
            try
            {
                change();
            }
            finally
            {
                m_isSyncing = false;
            }
        }

        private void StoreSelectedItem (object value)
        {
            if (!Equals(m_selectedItem, value))
            {
                m_selectedItem = value;
                this.SelectedItemChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
