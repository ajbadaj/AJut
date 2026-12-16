namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Linq;

    /// <summary>
    /// The items of a toggle strip and the rules for selecting them, independent of any UI toolkit. A single-select
    /// strip deselects the other items when one is selected; the last selected item cannot be deselected unless the strip
    /// allows no selection; and every change reaches the strip as one <see cref="ToggleStripSelectionChange"/> through
    /// <see cref="IToggleStripHost.OnSelectionChanged"/>, so a single-select swap is reported once, not twice. The strip
    /// keeps the items in step with its items source through <see cref="ResetFromSource"/> and
    /// <see cref="ApplySourceChange"/>.
    /// </summary>
    /// <remarks>
    /// ResetFromSource, ApplySourceChange, SelectData, SelectOnly, FollowSelectionList, FillSelectionList and ResetNames
    /// are for the strip that owns the collection, and are hidden from a consumer's code completion: called from outside,
    /// they would put the items out of step with the strip's ItemsSource and SelectedItems.
    /// </remarks>
    public class ToggleStripItemCollection<TItem> : ObservableCollection<TItem>, IToggleStripItemList
        where TItem : ToggleStripItem
    {
        private readonly Func<object, int, TItem> m_createItem;
        private IEnumerable? m_source;
        private object? m_selectedItem;

        // Set while a source change re-selects an item, so the change reports the selection from before the source
        // change rather than what was left after it.
        private IList? m_previousOverride;

        // The strip's SelectedItems, followed so a change made to it in place selects what it names. Every write the strip
        // or this collection makes to it goes through FillSelectionList, and those changes are not followed: halfway
        // through one (cleared, not yet filled) the list names nothing.
        private IList? m_selectionList;
        private SelectionListFollower? m_selectionListFollower;
        private bool m_isWritingSelectionList;

        // Set while code, not the user, selects an item through its IsSelected, so the change reports IsUserChange false.
        private bool m_isChangingFromCode;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <summary>Makes the collection for <paramref name="host"/>; <paramref name="createItem"/> makes an item from its data and index.</summary>
        public ToggleStripItemCollection (IToggleStripHost host, Func<object, int, TItem> createItem)
        {
            this.Host = host;
            m_createItem = createItem;
        }

        // ===========[ Properties ]===================================
        /// <summary>The strip these items belong to.</summary>
        public IToggleStripHost Host { get; }

        /// <summary>The data of the most recently selected item that is still selected, or null for none.</summary>
        public object? SelectedItem => m_selectedItem;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Rebuilds the items from <paramref name="source"/>, then selects the items whose data the followed selection list
        /// names (see <see cref="FollowSelectionList"/>) and <paramref name="previousSelection"/>, by Equals so boxed
        /// values match, or else the first item unless the strip allows no selection. Null clears the items. The strip
        /// hears of the selection as one change.
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void ResetFromSource (IEnumerable? source, object? previousSelection)
        {
            var keep = new List<object>();
            if (m_selectionList != null)
            {
                keep.AddRange(m_selectionList.Cast<object>());
            }

            if ((previousSelection != null) && !keep.Contains(previousSelection))
            {
                keep.Add(previousSelection);
            }

            this.RebuildItems(source, keep);
        }

        /// <summary>
        /// Selects exactly the items whose data <paramref name="data"/> names (by Equals), and deselects the rest, as one
        /// change, for when the strip's selection is set from outside. Data the strip has no item for is passed over. A
        /// single-select strip selects the item named last. A strip that needs a selection refuses to be left with none,
        /// and keeps what it has. Nothing is reported when the selection is already that.
        /// </summary>
        /// <returns>True when what is selected afterward is exactly what <paramref name="data"/> names.</returns>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool SelectOnly (IEnumerable? data)
        {
            List<object> named = data?.Cast<object>().Distinct().ToList() ?? new List<object>();
            List<TItem> toSelect = this.ItemsNamedBy(named);
            bool isRefused = (toSelect.Count == 0) && (this.Count > 0) && !this.Host.AllowNoSelection;
            if (!isRefused && !this.IsSelectionExactly(toSelect))
            {
                this.ApplySelection(toSelect, this.CaptureSelection());
            }

            IList current = this.CaptureSelection();
            return (current.Count == named.Count) && named.All(current.Contains);
        }

        /// <summary>
        /// Takes <paramref name="list"/> as the strip's SelectedItems: selects exactly what it names (see
        /// <see cref="SelectOnly"/>), and from then on, when the list reports its own changes, selects what it names
        /// after each one. Null, or another list, stops following the last one. The list is followed weakly, so a list
        /// that outlives the strip (a view model's) does not keep the strip alive.
        /// </summary>
        /// <remarks>
        /// When the list names something the strip did not select (data it has no item for, a second item in a
        /// single-select strip, or nothing in a strip that needs a selection), a list given whole is written back with
        /// what is selected, when it can be changed. A change made to the list in place is not written back while the
        /// list is still raising it, since a list may refuse changes then; the list comes back in step with the strip's
        /// next change. While there are no items, nothing is written back: the list says what to select once the items
        /// arrive.
        /// </remarks>
        /// <returns>
        /// True when the selection now matches the list, or the list was written back to match it; false when the strip
        /// has to replace the list with one that says what is selected.
        /// </returns>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool FollowSelectionList (IList? list)
        {
            if (!ReferenceEquals(list, m_selectionList))
            {
                m_selectionListFollower?.Detach();
                m_selectionListFollower = null;
                m_selectionList = list;
                if (list is INotifyCollectionChanged observable)
                {
                    m_selectionListFollower = new SelectionListFollower(this, observable);
                }
            }

            if ((list == null) || (this.Count == 0) || this.SelectOnly(list))
            {
                return true;
            }

            return this.FillSelectionList(list, this.CaptureSelection());
        }

        /// <summary>
        /// Fills <paramref name="list"/> with <paramref name="selection"/> in place, for the strip storing a change into
        /// its SelectedItems, without the followed list's own change notices being taken as a change made from outside.
        /// </summary>
        /// <returns>False, changing nothing, when the list can't be changed.</returns>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool FillSelectionList (IList list, IList selection)
        {
            if (list.IsFixedSize || list.IsReadOnly)
            {
                return false;
            }

            m_isWritingSelectionList = true;
            try
            {
                list.Clear();
                foreach (object data in selection)
                {
                    list.Add(data);
                }
            }
            finally
            {
                m_isWritingSelectionList = false;
            }

            return true;
        }

        /// <summary>The data of every selected item, in strip order, as a new list.</summary>
        public IList CaptureSelection () => this.Where(item => item.IsSelected).Select(item => item.Data).ToList();

        /// <summary>
        /// Applies an incremental change the items source raised, at the index the source reports, so the items stay in
        /// the source's order. A remove or replace with no index falls back to matching by data, an add with no index
        /// goes at the end, and a move with no index is ignored. A reset rebuilds the items from the source last given
        /// to <see cref="ResetFromSource"/>, restoring the selection by value.
        /// </summary>
        /// <remarks>
        /// When the change takes away a selected item, the strip hears of it as a selection change. A strip that needs a
        /// selection (single-select, no empty selection) selects its first item again if nothing selected is left.
        /// </remarks>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void ApplySourceChange (NotifyCollectionChangedEventArgs e)
        {
            IList previous = this.CaptureSelection();
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Reset:
                    this.RebuildFromSource(previous);
                    break;

                case NotifyCollectionChangedAction.Add:
                    this.InsertFromSource(e.NewStartingIndex, e.NewItems);
                    break;

                case NotifyCollectionChangedAction.Remove:
                    this.RemoveFromSource(e.OldStartingIndex, e.OldItems);
                    this.ReportSelectionTakenAway(previous);
                    break;

                case NotifyCollectionChangedAction.Replace:
                    this.RemoveFromSource(e.OldStartingIndex, e.OldItems);
                    this.InsertFromSource(e.NewStartingIndex, e.NewItems);
                    this.ReportSelectionTakenAway(previous);
                    break;

                case NotifyCollectionChangedAction.Move:
                    // Moving the existing items keeps their selection, which removing and re-adding would lose.
                    int count = e.OldItems?.Count ?? 0;
                    if ((e.OldStartingIndex < 0) || (e.NewStartingIndex < 0) || (count == 0))
                    {
                        break;
                    }

                    for (int offset = 0; offset < count; ++offset)
                    {
                        // A multi-item move keeps the block's order: each next item goes after the one moved before it.
                        int from = e.NewStartingIndex > e.OldStartingIndex ? e.OldStartingIndex : e.OldStartingIndex + offset;
                        int to = e.NewStartingIndex > e.OldStartingIndex ? e.NewStartingIndex + count - 1 : e.NewStartingIndex + offset;
                        this.Move(from, to);
                    }

                    break;
            }
        }

        /// <summary>
        /// Selects the item whose data equals <paramref name="data"/>, under the rules a click is, for when the strip's own
        /// selected item is set from outside; the change is reported as code's, not the user's. Returns false when no item
        /// has that data.
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool SelectData (object? data)
        {
            TItem? match = this.FirstOrDefault(item => Equals(item.Data, data));
            if (match == null)
            {
                return false;
            }

            m_isChangingFromCode = true;
            try
            {
                match.IsSelected = true;
            }
            finally
            {
                m_isChangingFromCode = false;
            }

            return true;
        }

        /// <summary>Names every item again, after the strip's DisplayPropertyPath or ItemNameSelector changed.</summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void ResetNames ()
        {
            foreach (TItem item in this)
            {
                item.ResetName();
            }
        }

        // ===========[ ObservableCollection Overrides ]===================================
        protected override void InsertItem (int index, TItem item)
        {
            item.AttachTo(this);
            base.InsertItem(index, item);
        }

        protected override void SetItem (int index, TItem item)
        {
            item.AttachTo(this);
            base.SetItem(index, item);
        }

        // Indexes and first/last flags are brought up to date before anyone listening hears of the change.
        protected override void OnCollectionChanged (NotifyCollectionChangedEventArgs e)
        {
            foreach (TItem item in this)
            {
                item.EvaluateOrder();
            }

            base.OnCollectionChanged(e);
        }

        // ===========[ IToggleStripItemList Implementations ]===================================
        // Counts the items actually selected, so an item the source removed no longer counts.
        bool IToggleStripItemList.CanBeDeselected ()
        {
            return this.Host.AllowNoSelection
                || (this.Count(item => item.IsSelected) > 1);
        }

        void IToggleStripItemList.HandleWasSelected (ToggleStripItem newlySelected)
        {
            // The previous selection is what was selected before this item, captured before a single-select swap
            // deselects anything (or, when a source change took the selection away, what was selected before that).
            IList previous = m_previousOverride ?? this.Where(item => item.IsSelected && (item != newlySelected)).Select(item => item.Data).ToList();
            if (!this.Host.AllowMultiSelect)
            {
                foreach (TItem item in this)
                {
                    if (item != newlySelected)
                    {
                        item.SetSelectionWithoutChecking(false);
                    }
                }
            }

            IList current = this.CaptureSelection();
            m_selectedItem = newlySelected.Data;
            this.Host.OnSelectionChanged(new ToggleStripSelectionChange(m_selectedItem, current, previous, newlySelected, !m_isChangingFromCode));
        }

        void IToggleStripItemList.HandleWasDeselected (ToggleStripItem deselected, bool isPartOfSelectionSwap)
        {
            // The deselect half of a single-select swap is reported with the select half, as one change.
            if (isPartOfSelectionSwap)
            {
                return;
            }

            IList previous = this.Where(item => item.IsSelected || (item == deselected)).Select(item => item.Data).ToList();
            IList current = this.CaptureSelection();

            // The selected item moves to the last one still selected when it is the one deselected.
            if (Equals(m_selectedItem, deselected.Data))
            {
                m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
            }

            this.Host.OnSelectionChanged(new ToggleStripSelectionChange(m_selectedItem, current, previous, null, !m_isChangingFromCode));
        }

        int IToggleStripItemList.IndexOf (ToggleStripItem item) => item is TItem typed ? this.IndexOf(typed) : -1;

        bool IToggleStripItemList.IsLast (ToggleStripItem item) => (this.Count > 0) && ReferenceEquals(this[this.Count - 1], item);

        // ===========[ Helper Methods ]===================================
        // A reset says the source changed in bulk, so the items are rebuilt from it, keeping every item that was selected
        // and is still there.
        private void RebuildFromSource (IList previous) => this.RebuildItems(m_source, previous);

        // Rebuilds the items from the source and selects those named in keep, or else the first item when the strip needs a
        // selection. The strip hears of it as one change from the selection before the rebuild, whenever either holds
        // anything, so a strip given a new source always hears what it now selects.
        private void RebuildItems (IEnumerable? source, IList keep)
        {
            IList previous = this.CaptureSelection();
            m_source = source;
            m_selectedItem = null;
            this.Clear();
            if (source != null)
            {
                int index = 0;
                foreach (object data in source)
                {
                    this.Add(m_createItem(data, index++));
                }
            }

            List<TItem> toSelect = this.ItemsNamedBy(keep);
            if ((toSelect.Count == 0) && (this.Count > 0) && !this.Host.AllowNoSelection)
            {
                toSelect.Add(this[0]);
            }

            if ((toSelect.Count > 0) || (previous.Count > 0))
            {
                this.ApplySelection(toSelect, previous);
            }
        }

        // The items whose data is named, in strip order. A single-select strip takes only the item named last that it has.
        private List<TItem> ItemsNamedBy (IList names)
        {
            if (this.Host.AllowMultiSelect)
            {
                return this.Where(item => names.Cast<object>().Any(name => Equals(item.Data, name))).ToList();
            }

            for (int nameIndex = names.Count - 1; nameIndex >= 0; --nameIndex)
            {
                object name = names[nameIndex];
                TItem? match = this.FirstOrDefault(item => Equals(item.Data, name));
                if (match != null)
                {
                    return new List<TItem> { match };
                }
            }

            return new List<TItem>();
        }

        private bool IsSelectionExactly (List<TItem> toSelect) => this.All(item => item.IsSelected == toSelect.Contains(item));

        // Selects exactly toSelect, past the per-item rules (the caller has applied them to the whole change), and reports it
        // as one change. The selected item becomes the last item newly selected, or stays where it was while that is still
        // selected, or else moves to the last item selected.
        private void ApplySelection (List<TItem> toSelect, IList previous)
        {
            TItem? lastNewlySelected = null;
            foreach (TItem item in this)
            {
                bool shouldBeSelected = toSelect.Contains(item);
                if (item.IsSelected != shouldBeSelected)
                {
                    item.SetSelectionQuietly(shouldBeSelected);
                    if (shouldBeSelected)
                    {
                        lastNewlySelected = item;
                    }
                }
            }

            IList current = this.CaptureSelection();
            if (lastNewlySelected != null)
            {
                m_selectedItem = lastNewlySelected.Data;
            }
            else if ((m_selectedItem == null) || !current.Contains(m_selectedItem))
            {
                m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
            }

            this.Host.OnSelectionChanged(new ToggleStripSelectionChange(m_selectedItem, current, previous, lastNewlySelected, IsUserChange: false));
        }

        private void OnSelectionListChanged ()
        {
            if (!m_isWritingSelectionList)
            {
                this.SelectOnly(m_selectionList);
            }
        }

        // A source remove or replace that took away a selected item is a selection change. A strip that needs a selection
        // selects its first item again when none is left; otherwise the change reports what is left.
        private void ReportSelectionTakenAway (IList previous)
        {
            IList current = this.CaptureSelection();
            if (current.Count == previous.Count)
            {
                return;
            }

            if ((current.Count == 0) && (this.Count > 0) && !this.Host.AllowNoSelection)
            {
                m_previousOverride = previous;
                m_isChangingFromCode = true;
                try
                {
                    this[0].IsSelected = true;
                }
                finally
                {
                    m_previousOverride = null;
                    m_isChangingFromCode = false;
                }

                return;
            }

            if ((m_selectedItem != null) && !current.Contains(m_selectedItem))
            {
                m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
            }

            this.Host.OnSelectionChanged(new ToggleStripSelectionChange(m_selectedItem, current, previous, null, IsUserChange: false));
        }

        private void InsertFromSource (int index, IList? newItems)
        {
            if (newItems == null)
            {
                return;
            }

            int insertAt = ((index >= 0) && (index <= this.Count)) ? index : this.Count;
            foreach (object data in newItems)
            {
                this.Insert(insertAt, m_createItem(data, insertAt));
                ++insertAt;
            }
        }

        private void RemoveFromSource (int index, IList? oldItems)
        {
            if (oldItems == null)
            {
                return;
            }

            // At the reported index when it lines up with the data there, which keeps duplicates straight; by data otherwise.
            if ((index >= 0) && (index + oldItems.Count <= this.Count)
                && Enumerable.Range(0, oldItems.Count).All(offset => Equals(this[index + offset].Data, oldItems[offset])))
            {
                for (int offset = 0; offset < oldItems.Count; ++offset)
                {
                    this.RemoveAt(index);
                }

                return;
            }

            foreach (object data in oldItems)
            {
                TItem? match = this.FirstOrDefault(item => Equals(item.Data, data));
                if (match != null)
                {
                    this.Remove(match);
                }
            }
        }

        // ===========[ Subclasses/structs ]===================================
        // Hears a followed selection list's changes on the collection's behalf, holding the collection weakly. The list holds
        // this follower through its CollectionChanged, so a strong hold would let a list that outlives the strip (a view
        // model's, shown again by a rebuilt view) keep every strip it was ever given alive. Once the collection is gone, the
        // follower unhooks itself on the list's next change.
        private sealed class SelectionListFollower
        {
            private readonly WeakReference<ToggleStripItemCollection<TItem>> m_owner;
            private readonly INotifyCollectionChanged m_list;

            public SelectionListFollower (ToggleStripItemCollection<TItem> owner, INotifyCollectionChanged list)
            {
                m_owner = new WeakReference<ToggleStripItemCollection<TItem>>(owner);
                m_list = list;
                m_list.CollectionChanged += this.OnListChanged;
            }

            public void Detach () => m_list.CollectionChanged -= this.OnListChanged;

            private void OnListChanged (object? sender, NotifyCollectionChangedEventArgs e)
            {
                if (m_owner.TryGetTarget(out ToggleStripItemCollection<TItem>? owner))
                {
                    owner.OnSelectionListChanged();
                }
                else
                {
                    this.Detach();
                }
            }
        }
    }

    /// <summary>A <see cref="ToggleStripItemCollection{TItem}"/> of plain <see cref="ToggleStripItem"/>s, for a strip with no item type of its own.</summary>
    public class ToggleStripItemCollection : ToggleStripItemCollection<ToggleStripItem>
    {
        public ToggleStripItemCollection (IToggleStripHost host)
            : base(host, (data, index) => new ToggleStripItem(host, data, index))
        {
        }
    }
}
