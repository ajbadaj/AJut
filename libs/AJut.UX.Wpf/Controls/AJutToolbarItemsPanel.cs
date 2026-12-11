namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;

    /// <summary>
    /// The panel an <see cref="AJutToolbar"/>'s template lays its items along (its PART_ItemsPanel). It hosts the items it
    /// shows without becoming their logical parent: the bar is, from the moment an item is declared in it, so an item's
    /// bindings, inherited DataContext and resources resolve through the bar whether it is on the bar, hidden in the overflow
    /// menu, or the bar is not templated yet. Outside an AJutToolbar's template it is a plain StackPanel.
    /// </summary>
    public class AJutToolbarItemsPanel : StackPanel
    {
        // A WPF Panel is the logical parent of everything in its Children, and an element can have only one, so a panel in
        //  a template that the bar moves its own items on and off would take them from the bar. Items moved off it (hidden in
        //  the overflow menu) and items declared before the bar was templated (a bar in an unselected tab) were left with no
        //  parent at all: an ElementName binding on one found no name scope, gave up for good, and never looked again once
        //  the item reached the bar. Its inherited DataContext went the same way while it was hidden.
        //
        // WPF's own ToolBarOverflowPanel does what this does, for the same reason: a Children collection with no logical
        //  parent while the panel sits in its owner's template, so the owner stays the items' logical parent.
        //  https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Controls/Primitives/ToolBarOverflowPanel.cs
        // Only right where the owner adds its items as its logical children itself, as AJutToolbar does.
        protected override UIElementCollection CreateUIElementCollection (FrameworkElement logicalParent)
        {
            return base.CreateUIElementCollection(this.TemplatedParent is AJutToolbar ? null : logicalParent);
        }
    }
}
