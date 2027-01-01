namespace AJut.UX.Controls
{
    using System;

    /// <summary>One row of a <see cref="FlatTreeListView"/> as GTK's list model holds it, which takes only GTK's own objects: a box around the row's item</summary>
    [GObject.Subclass<GObject.Object>]
    internal partial class FlatTreeRowItem : GObject.Object
    {
        public static FlatTreeRowItem New (FlatTreeItem item)
        {
            FlatTreeRowItem row = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            row.Item = item;
            return row;
        }

        /// <summary>The item, or null once the tree has left its window: GTK keeps this object, and it may not keep the item</summary>
        public FlatTreeItem Item { get; set; }
    }
}
