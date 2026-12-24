namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.PropertyInteraction;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// What <see cref="PropertyGrid.RowMenuOpening"/> hands over: the row whose menu is about to open, and the
    /// <see cref="Items"/> to add to it
    /// </summary>
    public class PropertyGridRowMenuOpeningEventArgs : EventArgs
    {
        internal PropertyGridRowMenuOpeningEventArgs (PropertyEditTarget target, bool isGridReadOnly)
        {
            this.Target = target;
            this.IsGridReadOnly = isGridReadOnly;
        }

        /// <summary>
        /// What the row shows as its menu opens. Rows are reused for other targets, so keep this one for an item's click
        /// rather than reading it from the row later. Its IsReadOnly is true for a property with no setter, and for a button,
        /// whatever the grid is. On a row that shows a sub-object's property in the sub-object's place
        /// ([PGElevateChildProperty] or [PGElevateAsParent]) this is the sub-object's target, and its EffectiveEditorTarget is
        /// the one the row edits, so read the value and IsReadOnly from that.
        /// </summary>
        public PropertyEditTarget Target { get; }

        /// <summary>True when the whole grid is read-only (<see cref="PropertyGrid.IsReadOnly"/>)</summary>
        public bool IsGridReadOnly { get; }

        /// <summary>
        /// The items to add to this menu, empty to start: any MenuFlyoutItem, MenuFlyoutSeparator or MenuFlyoutSubItem. They
        /// show in this order, after "Set to default" and a separator when the row offers that, or alone when it doesn't.
        /// Make new ones each time, since WinUI holds on to a menu's items for a moment after it closes, and an item can only be
        /// in one menu.
        /// </summary>
        public IList<MenuFlyoutItemBase> Items { get; } = new List<MenuFlyoutItemBase>();
    }
}
