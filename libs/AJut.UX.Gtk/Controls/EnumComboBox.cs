namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    // ===========[ EnumComboBox ]===============================================
    // A drop-down listing an enum's values. Set SelectedItem to any value of the enum and the list
    // fills with that enum's values; picking one sets SelectedItem and raises SelectedItemChanged.
    //
    // Which values are listed, and what each is called, come from AJut.UX's EnumSelectionOptions,
    // the same as every other stack: values marked [Browsable(false)] or [ExcludeFromSelection]
    // are left out.
    //
    // It is GTK's own drop-down in a widget of AJut's, so it opens, takes keys and reads out as any
    // other on the desktop does, and takes the AJut palette with the rest of GTK's widgets.
    //
    // With no value yet, or one that isn't listed, it shows nothing selected, as on the other stacks.
    // GTK's drop-down has no way to show that while it has items (it ignores being told to), and
    // says "(None)" when it has none. So the list has one blank row at its end for as long as that
    // lasts, and shows that.
    [GObject.Subclass<CustomWidget>]
    public partial class EnumComboBox : CustomWidget
    {
        private readonly List<object> m_values = new List<object>();
        private readonly Gtk.StringList m_names = Gtk.StringList.New(new[] { String.Empty });
        private Gtk.DropDown m_dropDown;
        private Type m_enumType;
        private object m_selectedItem;
        private bool m_hasBlankRow = true;
        private bool m_isShowingSelection;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a drop-down with no values, until <see cref="SelectedItem"/> says which enum it is for</summary>
        public static EnumComboBox New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            // Measures and places the one child, at this widget's own size
            this.SetLayoutManager(Gtk.BinLayout.New());

            m_dropDown = Gtk.DropDown.New(m_names, null);
            m_dropDown.OnNotify += WeakRelay.For<EnumComboBox, GObject.Object, GObject.Object.NotifySignalArgs>(this, OnDropDownNotify);
            m_dropDown.SetParent(this);

            // GTK's drop-down makes its list with itself, and keeps it
            for (Gtk.Widget child = m_dropDown.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                (child as Gtk.Popover)?.LetGoOfWindowOnceClosed();
            }
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="SelectedItem"/> changes, from a pick or from code</summary>
        public event EventHandler<EventArgs> SelectedItemChanged;

        private static void OnDropDownNotify (EnumComboBox self, GObject.Object dropDown, GObject.Object.NotifySignalArgs e)
        {
            const string kSelectedProperty = "selected";
            if (self.m_isShowingSelection || (e.Pspec.GetName() != kSelectedProperty))
            {
                return;
            }

            // The blank row is past the values, and picking it picks nothing
            uint index = self.m_dropDown.GetSelected();
            if (index < self.m_values.Count)
            {
                self.SelectedItem = self.m_values[(int)index];
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The selected enum value. Setting a value of a different enum type relists the drop-down with that
        /// type's values. A value that is not an enum is ignored.
        /// </summary>
        public object SelectedItem
        {
            get => m_selectedItem;
            set
            {
                if (value is not Enum valueOfEnum)
                {
                    return;
                }

                this.ShowSelection(valueOfEnum);
                if (!Equals(m_selectedItem, value))
                {
                    m_selectedItem = value;
                    this.SelectedItemChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>The values listed, in order</summary>
        public IReadOnlyList<object> Values => m_values;

        /// <summary>GTK's drop-down inside, for tests to work</summary>
        internal Gtk.DropDown DropDown => m_dropDown;

        // ===========[ Public Interface Methods ]==============================
        protected override void OnSnapshot (Gtk.Snapshot snapshot) => this.SnapshotChild(m_dropDown, snapshot);

        // ===========[ Helper Methods ]========================================
        // Puts the drop-down on a value, listing its enum first if that is a new one. GTK reports each step of this the way it
        //  reports a pick, a new list selecting its first row included, so none of it is listened to.
        private void ShowSelection (Enum value)
        {
            m_isShowingSelection = true;
            try
            {
                // The enum type is read from the value itself, at the call that reads its fields: the trim analyzer knows the
                //  GetType() of a value typed Enum keeps that enum's public fields, and loses that once the type is passed around
                if (value.GetType() != m_enumType)
                {
                    m_enumType = value.GetType();
                    m_values.Clear();
                    m_values.AddRange(EnumSelectionOptions.GetSelectableValues(value.GetType()));
                    m_names.Splice(0, ((Gio.ListModel)m_names).GetNItems(), m_values.Select(EnumSelectionOptions.GetDisplayName).ToArray());
                    m_hasBlankRow = false;
                }

                int index = m_values.IndexOf(value);
                if (index == -1)
                {
                    this.SetHasBlankRow(true);
                    m_dropDown.SetSelected((uint)m_values.Count);
                    return;
                }

                m_dropDown.SetSelected((uint)index);
                this.SetHasBlankRow(false);
            }
            finally
            {
                m_isShowingSelection = false;
            }
        }

        private void SetHasBlankRow (bool hasBlankRow)
        {
            if (m_hasBlankRow != hasBlankRow)
            {
                m_hasBlankRow = hasBlankRow;
                m_names.Splice((uint)m_values.Count, hasBlankRow ? 0u : 1u, hasBlankRow ? new[] { String.Empty } : Array.Empty<string>());
            }
        }
    }
}
