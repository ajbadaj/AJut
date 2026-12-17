namespace AJut.UX.Controls
{
    using System;
    using System.Collections;

    /// <summary>
    /// What a toggle strip's item model (<see cref="ToggleStripItem"/> and <see cref="ToggleStripItemCollection{TItem}"/>)
    /// needs from the strip that shows it. Each UI toolkit's ToggleStrip implements this. The selection rules live in
    /// the collection, once, so a strip only draws the items, mirrors each selection change into its own state, and
    /// raises its own event.
    /// </summary>
    public interface IToggleStripHost
    {
        /// <summary>The added None choice's text unless the strip says otherwise.</summary>
        public const string kDefaultNoneLabel = "None";

        /// <summary>The added All choice's text unless the strip says otherwise.</summary>
        public const string kDefaultAllLabel = "All";

        /// <summary>Whether more than one item can be selected at once.</summary>
        bool AllowMultiSelect { get; }

        /// <summary>Whether the last selected item can be deselected, leaving nothing selected.</summary>
        bool AllowNoSelection { get; }

        /// <summary>
        /// The property of each item's data to show as its name; empty to name items by their data's ToString. It is read by
        /// reflection, so in an app that trims, a property nothing else reads can be removed and its items named from their
        /// data instead. Give the strip its items through its SetItemsSource&lt;T&gt;, which keeps T's public properties, or
        /// use <see cref="ItemNameSelector"/> there.
        /// </summary>
        string? DisplayPropertyPath { get; }

        /// <summary>
        /// Names an item from its data, and wins over <see cref="DisplayPropertyPath"/> when set. Unlike the path it needs
        /// no reflection, so it keeps working in a trimmed or AOT build. Null to use the path.
        /// </summary>
        Func<object, string?>? ItemNameSelector { get; }

        /// <summary>
        /// Whether the strip adds a None choice, lit while nothing is selected, that deselects everything when picked.
        /// Ignored unless <see cref="AllowNoSelection"/> is true, and when a [Flags] enum's own zero member is shown.
        /// </summary>
        bool AddNone => false;

        /// <summary>
        /// Whether the strip adds an All choice, lit while every item is selected, that selects every item when picked.
        /// Ignored unless <see cref="AllowMultiSelect"/> is true, and when a [Flags] enum's own member for every shown flag
        /// is shown.
        /// </summary>
        bool AddAll => false;

        /// <summary>The added None choice's text.</summary>
        string NoneLabel => kDefaultNoneLabel;

        /// <summary>The added All choice's text.</summary>
        string AllLabel => kDefaultAllLabel;

        /// <summary>Whether the added None choice goes before the items or after them. None always comes before All.</summary>
        eToggleStripChoicePlacement NonePlacement => eToggleStripChoicePlacement.First;

        /// <summary>Whether the added All choice goes before the items or after them. None always comes before All.</summary>
        eToggleStripChoicePlacement AllPlacement => eToggleStripChoicePlacement.First;

        /// <summary>
        /// Called once for each change to the selection, after the collection has applied it (a single-select swap is one
        /// change, not a deselect and a select). The strip stores the change in its own selection state and raises its
        /// selection changed event.
        /// </summary>
        void OnSelectionChanged (ToggleStripSelectionChange change);
    }

    /// <summary>One change to a toggle strip's selection, worked out by its <see cref="ToggleStripItemCollection{TItem}"/>.</summary>
    /// <param name="SelectedItem">The data of the most recently selected item that is still selected, or null for none.</param>
    /// <param name="CurrentSelection">The data of every selected item, in strip order, after the change. A None or All choice is never in it: a lit All puts every item in it, and a lit None leaves it empty.</param>
    /// <param name="PreviousSelection">The data of every item that was selected before the change, in strip order; a copy, which nothing changes afterward. Holds items only, as CurrentSelection does.</param>
    /// <param name="Selected">The item whose selection caused the change (the None or All choice, when one was picked), or null when the change was a deselect.</param>
    /// <param name="IsUserChange">
    /// True when the user made the change, by clicking or tapping an item, or selecting one through assistive technology:
    /// anything that sets an item's IsSelected. False when code did, by setting the strip's SelectedItem or SelectedItems,
    /// or when a change to the items source took selected items away. A view that saves the user's choice can save only
    /// the user's changes, and not hear its own restore as one.
    /// </param>
    public sealed record ToggleStripSelectionChange (object? SelectedItem, IList CurrentSelection, IList PreviousSelection, ToggleStripItem? Selected, bool IsUserChange = true);
}
