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
    /// <para>
    /// A strip can show a None and an All choice: added by the strip (<see cref="IToggleStripHost.AddNone"/>,
    /// <see cref="IToggleStripHost.AddAll"/>), or a [Flags] enum's own zero member and its member for every shown flag
    /// combined. They are views of the selection, never part of it: None lights alone while nothing is selected, All
    /// lights beside every item while every item is selected, and picking one selects what it means. Clicking a lit one
    /// does nothing: None is left by picking an item, and All by picking None or deselecting an item. An item's
    /// IsSelected says whether it is selected, and <see cref="CaptureSelection"/> (the strip's SelectedItems) holds
    /// items only.
    /// </para>
    /// <para>
    /// ResetFromSource, ApplySourceChange, SelectData, SelectOnly, FollowSelectionList, FillSelectionList, ResetNames and
    /// RefreshChoices are for the strip that owns the collection, and are hidden from a consumer's code completion: called
    /// from outside, they would put the items out of step with the strip's ItemsSource and SelectedItems.
    /// </para>
    /// </remarks>
    public class ToggleStripItemCollection<TItem> : ObservableCollection<TItem>, IToggleStripItemList
        where TItem : ToggleStripItem
    {
        private readonly Func<object, int, TItem> m_createItem;
        private IEnumerable? m_source;
        private object? m_selectedItem;

        // What the strip was told to select, all of it, while some of it has no item yet: the selection its source was
        // emptied of, or one set before its item arrived. Null while nothing is waited for. Until it is all there the
        // strip lights what it has, or its first item when it needs a selection, and reports nothing: what is lit was
        // not chosen, and a two way binding would write it over the value that was.
        private List<object>? m_awaited;

        // With m_awaited: which of it becomes the selected item, and the selection the strip last heard, which can differ
        // from what is lit
        private object? m_awaitedSelectedItem;
        private IList m_reportedSelection = new List<object>();

        // Set while the strip hears of a change. It stores the empty selection it hears of when the source is emptied, and
        // that is not taken as being told to select nothing.
        private bool m_isReporting;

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

        /// <summary>
        /// The data of the most recently selected item that is still selected, or null for none. An item lit only while the
        /// strip waits for data it was told to select (see <see cref="ApplySourceChange"/>) is not it.
        /// </summary>
        public object? SelectedItem => m_selectedItem;

        /// <summary>The strip's values, in strip order: every item but its None and All choices.</summary>
        public IEnumerable<TItem> ValueItems => this.Where(item => item.Choice == eToggleStripChoice.Item);

        /// <summary>The strip's None choice, added or a [Flags] enum's own zero member, or null when it shows none.</summary>
        public TItem? NoneChoice => this.FirstOrDefault(item => item.Choice == eToggleStripChoice.None);

        /// <summary>The strip's All choice, added or a [Flags] enum's own member for every shown flag, or null when it shows none.</summary>
        public TItem? AllChoice => this.FirstOrDefault(item => item.Choice == eToggleStripChoice.All);

        /// <summary>
        /// Whether the strip can be left with nothing selected: it allows no selection, or it shows a None choice (a [Flags]
        /// enum's own zero member shows whatever AllowNoSelection says, and an empty selection is shown as it).
        /// </summary>
        public bool IsEmptySelectionAllowed => this.Host.AllowNoSelection || (this.NoneChoice != null);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Rebuilds the items from <paramref name="source"/>, then selects the items whose data the followed selection list
        /// names (see <see cref="FollowSelectionList"/>) and <paramref name="previousSelection"/>, by Equals so boxed
        /// values match, or else the first item unless the strip allows no selection. Null clears the items. The strip
        /// hears of the selection as one change.
        /// </summary>
        /// <remarks>
        /// Given the source it already has, for a strip catching up on changes it did not hear (one shown again, say), the
        /// strip only hears of a selection that is not the one it had. Data selected before its item arrived, or lost when
        /// the source was emptied, is selected in place of <paramref name="previousSelection"/> (see
        /// <see cref="ApplySourceChange"/>).
        /// </remarks>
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

            this.RebuildItems(source, keep, isCatchingUp: (source != null) && ReferenceEquals(source, m_source));
        }

        /// <summary>
        /// Selects exactly the items whose data <paramref name="data"/> names (by Equals), and deselects the rest, as one
        /// change, for when the strip's selection is set from outside. Data the strip has no item for is passed over, and
        /// so is a None or All choice's: what it means is what selects it. A single-select strip selects the item named
        /// last. A strip that needs a selection refuses to be left with none, and keeps what it has. Nothing is reported
        /// when the selection is already that. With no items yet, what is named is selected once the items arrive.
        /// </summary>
        /// <returns>True when what is selected afterward is exactly what <paramref name="data"/> names.</returns>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool SelectOnly (IEnumerable? data)
        {
            List<object> named = data?.Cast<object>().Distinct().ToList() ?? new List<object>();
            if (!this.ValueItems.Any())
            {
                if (!m_isReporting || (named.Count > 0))
                {
                    this.Await(named, named.LastOrDefault());
                }

                return named.Count == 0;
            }

            List<TItem> toSelect = this.ItemsNamedBy(named);
            bool isRefused = (toSelect.Count == 0) && !this.IsEmptySelectionAllowed;
            if (!isRefused)
            {
                IList previous = this.ReportedSelection();
                m_awaited = null;
                if (!this.IsSelectionExactly(toSelect) || !IsSameData(previous, this.CaptureSelection()))
                {
                    this.ApplySelection(toSelect, previous);
                }
            }
            else if ((named.Count == 0) && (m_awaited != null) && (m_reportedSelection.Count > 0))
            {
                // Told to select nothing, it keeps what it has, and forgets what it was waiting for
                IList previous = m_reportedSelection;
                m_awaited = null;
                if (!IsSameData(previous, this.CaptureSelection()))
                {
                    this.ApplySelection(this.SelectedValueItems(), previous);
                }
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

            if ((this.Count == 0) && (!m_isReporting || (list?.Count > 0)))
            {
                // The list says what to select once the items arrive, in place of anything waited for until now
                m_awaited = null;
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

        /// <summary>
        /// The data of every selected item, in strip order, as a new list. A None or All choice's own data is never in it:
        /// a lit All has every item selected beside it, and a lit None has none.
        /// </summary>
        public IList CaptureSelection () => this.SelectedValueItems().Select(item => item.Data).ToList();

        /// <summary>
        /// Applies an incremental change the items source raised, at the index the source reports, so the items stay in
        /// the source's order. A remove or replace with no index falls back to matching by data, an add with no index
        /// goes at the end, and a move with no index is ignored. A reset rebuilds the items from the source last given
        /// to <see cref="ResetFromSource"/>, restoring the selection by value.
        /// </summary>
        /// <remarks>
        /// The source's indexes count past the None and All choices the strip adds before its items, and an item added at
        /// the end goes before the ones it adds after them. The choices follow the items: they show only while there are
        /// items, and a [Flags] enum's All stands for every flag shown now. When the change takes away a selected item,
        /// the strip hears of it as a selection change. A strip that needs a selection selects its first item again if
        /// nothing selected is left, and when it is given its first items.
        /// <para>
        /// A source that is emptied leaves nothing selected, which the strip hears of, but what was selected is remembered
        /// and selected again once the source holds it, so clearing and refilling a source brings the selection back. Data
        /// selected before its item arrived (<see cref="SelectData"/>, <see cref="FollowSelectionList"/>) is waited for the
        /// same way. Until all of it is there, the strip hears nothing: a strip that needs a selection lights its first
        /// item meanwhile, and clicking that item picks it.
        /// </para>
        /// </remarks>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void ApplySourceChange (NotifyCollectionChangedEventArgs e)
        {
            List<TItem> previousItems = this.SelectedValueItems();
            IList previous = previousItems.Select(item => item.Data).ToList();
            bool wasEmpty = !this.ValueItems.Any();
            int offset = this.TakeWhile(item => item.IsAddedChoice).Count();
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Reset:
                    this.RebuildFromSource(previous);
                    return;

                case NotifyCollectionChangedAction.Add:
                    this.InsertFromSource(_ToItemIndex(e.NewStartingIndex), e.NewItems);
                    break;

                case NotifyCollectionChangedAction.Remove:
                    this.RemoveFromSource(_ToItemIndex(e.OldStartingIndex), e.OldItems);
                    break;

                case NotifyCollectionChangedAction.Replace:
                    this.RemoveFromSource(_ToItemIndex(e.OldStartingIndex), e.OldItems);
                    this.InsertFromSource(_ToItemIndex(e.NewStartingIndex), e.NewItems);
                    break;

                case NotifyCollectionChangedAction.Move:
                    // Moving the existing items keeps their selection, which removing and re-adding would lose.
                    int count = e.OldItems?.Count ?? 0;
                    if ((e.OldStartingIndex < 0) || (e.NewStartingIndex < 0) || (count == 0))
                    {
                        break;
                    }

                    int oldStart = _ToItemIndex(e.OldStartingIndex);
                    int newStart = _ToItemIndex(e.NewStartingIndex);
                    for (int moved = 0; moved < count; ++moved)
                    {
                        // A multi-item move keeps the block's order: each next item goes after the one moved before it.
                        int from = newStart > oldStart ? oldStart : oldStart + moved;
                        int to = newStart > oldStart ? newStart + count - 1 : newStart + moved;
                        this.Move(from, to);
                    }

                    break;
            }

            // The items still there that were selected stay selected, shown again now the choices have caught up.
            this.PlaceChoices();
            this.ShowSelection(this.ValueItems.Where(previousItems.Contains).ToList());
            if (!this.ValueItems.Any())
            {
                if (!wasEmpty)
                {
                    this.HandleEmptied(previous, this.ReportedSelection(previous), m_selectedItem);
                }

                return;
            }

            if (wasEmpty && (m_awaited == null) && (m_selectionList?.Count > 0))
            {
                this.Await(m_selectionList.Cast<object>().ToList(), m_selectionList[m_selectionList.Count - 1]);
            }

            if (m_awaited != null)
            {
                this.SelectAwaited();
            }
            else if (wasEmpty || (e.Action == NotifyCollectionChangedAction.Remove) || (e.Action == NotifyCollectionChangedAction.Replace))
            {
                this.ReportSelectionTakenAway(previous);
            }

            int _ToItemIndex (int sourceIndex) => sourceIndex < 0 ? sourceIndex : sourceIndex + offset;
        }

        /// <summary>
        /// Selects the item whose data equals <paramref name="data"/>, under the rules a click is, for when the strip's own
        /// selected item is set from outside; the change is reported as code's, not the user's. Data that is already
        /// selected changes nothing. Returns false when no item has that data, which is then selected once one does.
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool SelectData (object? data)
        {
            TItem? match = this.FirstOrDefault(item => Equals(item.Data, data));
            if (match == null)
            {
                if (data != null)
                {
                    // On a multi-select strip it joins what is selected, as a click would have it
                    List<object> named = this.Host.AllowMultiSelect ? this.NamedSelection() : new List<object>();
                    named.Add(data);
                    this.Await(named, data);
                }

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

        /// <summary>Names every item again, after the strip's DisplayPropertyPath, ItemNameSelector, NoneLabel or AllLabel changed.</summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void ResetNames ()
        {
            foreach (TItem item in this)
            {
                item.ResetName();
            }
        }

        /// <summary>
        /// Adds, moves or takes away the None and All choices to match the strip's settings, and shows the selection
        /// again with them, keeping what is selected. For the strip to call when AddNone, AddAll, NonePlacement,
        /// AllPlacement, AllowMultiSelect or AllowNoSelection changes.
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void RefreshChoices ()
        {
            List<TItem> selected = this.SelectedValueItems();
            IList previous = selected.Select(item => item.Data).ToList();
            this.PlaceChoices();
            this.ShowSelection(this.ValueItems.Where(selected.Contains).ToList());
            if (m_awaited != null)
            {
                if (this.ValueItems.Any())
                {
                    this.SelectAwaited();
                }

                return;
            }

            // A [Flags] enum's All is a choice only on a multi-select strip, so the switch can turn a selected value into a
            // choice, or the All that stood for every flag into one value; the strip hears of what that changed.
            IList current = this.CaptureSelection();
            if ((current.Count != previous.Count) || !previous.Cast<object>().All(current.Contains))
            {
                if ((m_selectedItem == null) || !current.Contains(m_selectedItem))
                {
                    m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
                }

                this.Report(new ToggleStripSelectionChange(m_selectedItem, current, previous, null, IsUserChange: false));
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
        // Clicking a lit None or All does nothing: what it shows changes only with the selection. An item can be deselected
        // when the strip can be left with nothing, or another item is still selected; this counts the items actually
        // selected, so an item the source removed no longer counts.
        bool IToggleStripItemList.CanBeDeselected (ToggleStripItem item)
        {
            if (item.Choice != eToggleStripChoice.Item)
            {
                return false;
            }

            return this.IsEmptySelectionAllowed
                || (this.ValueItems.Count(valueItem => valueItem.IsSelected) > 1);
        }

        void IToggleStripItemList.HandleWasSelected (ToggleStripItem newlySelected)
        {
            TItem picked = (TItem)newlySelected;

            // 1. The previous selection is what was selected before this item lit.
            IList previous = this.ReportedSelection(this.SelectionBefore(picked));

            // 2. All selects every item and None selects nothing. An item picked on a single-select strip is selected
            //    alone; on a multi-select strip it joins the items already selected (none, while None is lit).
            List<TItem> selected = picked.Choice switch
            {
                eToggleStripChoice.All => this.ValueItems.ToList(),
                eToggleStripChoice.None => new List<TItem>(),
                _ => this.Host.AllowMultiSelect ? this.SelectedValueItems() : new List<TItem> { picked },
            };

            this.ShowSelection(selected);

            // 3. The selected item is the item picked; for All, the last item in strip order; for None, nothing.
            m_selectedItem = picked.Choice switch
            {
                eToggleStripChoice.Item => picked.Data,
                eToggleStripChoice.All => selected.LastOrDefault()?.Data,
                _ => null,
            };

            IList current = this.CaptureSelection();
            this.Report(new ToggleStripSelectionChange(m_selectedItem, current, previous, picked, !m_isChangingFromCode));
        }

        void IToggleStripItemList.HandleWasDeselected (ToggleStripItem deselected)
        {
            IList previous = this.ReportedSelection(this.ValueItems.Where(item => item.IsSelected || (item == deselected)).Select(item => item.Data).ToList());

            // Deselecting the last selected item lights None, where there is one, and deselecting any item puts All out.
            this.ShowSelection(this.SelectedValueItems());
            IList current = this.CaptureSelection();

            // The selected item moves to the last one still selected when it is the one deselected.
            if (Equals(m_selectedItem, deselected.Data))
            {
                m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
            }

            this.Report(new ToggleStripSelectionChange(m_selectedItem, current, previous, null, !m_isChangingFromCode));
        }

        void IToggleStripItemList.HandlePickedWhileLit (ToggleStripItem lit)
        {
            // Nearly always this changes nothing. While something is waited for, though, what is lit was never picked nor
            // reported, and this is the pick.
            if (m_awaited == null)
            {
                return;
            }

            IList current = this.CaptureSelection();
            m_selectedItem = lit.Choice == eToggleStripChoice.Item ? lit.Data : current.Count > 0 ? current[current.Count - 1] : null;
            this.Report(new ToggleStripSelectionChange(m_selectedItem, current, m_reportedSelection, lit, !m_isChangingFromCode));
        }

        int IToggleStripItemList.IndexOf (ToggleStripItem item) => item is TItem typed ? this.IndexOf(typed) : -1;

        bool IToggleStripItemList.IsLast (ToggleStripItem item) => (this.Count > 0) && ReferenceEquals(this[this.Count - 1], item);

        // ===========[ Helper Methods ]===================================
        // A reset says the source changed in bulk, so the items are rebuilt from it, keeping every item that was selected
        // and is still there.
        private void RebuildFromSource (IList previous) => this.RebuildItems(m_source, previous, isCatchingUp: false);

        // Rebuilds the items from the source, with their None and All choices, and selects those named in keep (or in what is
        // waited for), or else the first item when the strip needs a selection. The strip hears of it as one change from the
        // selection before the rebuild, whenever either holds anything, so a strip given a new source always hears what it
        // now selects. A strip catching up with the source it has only hears of a selection that is not the one it had.
        private void RebuildItems (IEnumerable? source, IList keep, bool isCatchingUp)
        {
            IList previous = this.ReportedSelection();
            object? previousSelectedItem = m_selectedItem;
            bool isSameSource = ReferenceEquals(source, m_source);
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

            this.PlaceChoices();
            TItem? firstValue = this.ValueItems.FirstOrDefault();
            if (firstValue == null)
            {
                this.ShowSelection(new List<TItem>());
                this.HandleEmptied(keep, previous, previousSelectedItem);
                return;
            }

            if (isSameSource && (m_awaited != null))
            {
                m_selectedItem = previousSelectedItem;
                this.SelectAwaited();
                return;
            }

            object? preferredSelectedItem = m_awaited != null ? m_awaitedSelectedItem : null;
            List<TItem> toSelect = this.ItemsNamedBy(m_awaited ?? keep);
            m_awaited = null;
            if ((toSelect.Count == 0) && !this.IsEmptySelectionAllowed)
            {
                toSelect.Add(firstValue);
            }

            if (isCatchingUp && IsSameData(previous, toSelect.Select(item => item.Data).ToList()))
            {
                m_selectedItem = previousSelectedItem;
                this.ShowSelection(toSelect);
            }
            else if ((toSelect.Count > 0) || (previous.Count > 0))
            {
                this.ApplySelection(toSelect, previous, preferredSelectedItem);
            }
            else
            {
                // Nothing selected before or after is no change, but None still lights for it
                this.ShowSelection(toSelect);
            }
        }

        // Remembers what to select once every item for it is there; naming nothing waits for nothing
        private void Await (List<object> named, object? selectedItem)
        {
            if (m_awaited == null)
            {
                m_reportedSelection = this.CaptureSelection();
            }

            m_awaited = named.Count > 0 ? named : null;
            m_awaitedSelectedItem = selectedItem;
        }

        // Everything the strip has been told to select, whether or not there are items for it yet
        private List<object> NamedSelection ()
        {
            if (m_awaited != null)
            {
                return new List<object>(m_awaited);
            }

            IList named = (this.ValueItems.Any() ? null : m_selectionList) ?? this.CaptureSelection();
            return named.Cast<object>().ToList();
        }

        // The selection the strip last heard, which is what is lit (or what the caller says was) unless something is waited for
        private IList ReportedSelection (IList? lit = null) => m_awaited != null ? m_reportedSelection : lit ?? this.CaptureSelection();

        // The last item is gone. The strip hears that nothing is selected, and what was (or what was already waited for) is
        // waited for, in case the source is being refilled.
        private void HandleEmptied (IList selected, IList previous, object? selectedItem)
        {
            if (m_awaited == null)
            {
                this.Await(selected.Cast<object>().ToList(), selectedItem);
            }

            m_reportedSelection = new List<object>();
            m_selectedItem = null;
            if (previous.Count > 0)
            {
                this.TellHost(new ToggleStripSelectionChange(null, new List<object>(), previous, null, IsUserChange: false));
            }
        }

        // Selects what is waited for once all of it is there, as one change. Until then, lights the part that is, or keeps
        // what is lit, or lights the first item when the strip needs a selection, and reports nothing.
        private void SelectAwaited ()
        {
            List<object> awaited = m_awaited!;
            List<TItem> toSelect = this.ItemsNamedBy(awaited);
            bool isAllThere = awaited.All(data => this.Any(item => Equals(item.Data, data)));
            if (toSelect.Count == 0)
            {
                toSelect = this.SelectedValueItems();
            }

            if ((toSelect.Count == 0) && !this.IsEmptySelectionAllowed)
            {
                toSelect.Add(this.ValueItems.First());
            }

            if (!isAllThere)
            {
                this.ShowSelection(toSelect);
                return;
            }

            m_awaited = null;
            if (IsSameData(m_reportedSelection, toSelect.Select(item => item.Data).ToList()))
            {
                this.ShowSelection(toSelect);
                m_selectedItem = toSelect.Any(item => Equals(item.Data, m_awaitedSelectedItem)) ? m_awaitedSelectedItem : toSelect.LastOrDefault()?.Data;
            }
            else
            {
                this.ApplySelection(toSelect, m_reportedSelection, m_awaitedSelectedItem);
            }
        }

        // Every change that settles the selection goes to the strip through here, so nothing is waited for after it
        private void Report (ToggleStripSelectionChange change)
        {
            m_awaited = null;
            this.TellHost(change);
        }

        private void TellHost (ToggleStripSelectionChange change)
        {
            bool wasReporting = m_isReporting;
            m_isReporting = true;
            try
            {
                this.Host.OnSelectionChanged(change);
            }
            finally
            {
                m_isReporting = wasReporting;
            }
        }

        private static bool IsSameData (IList first, IList second)
            => (first.Count == second.Count) && first.Cast<object>().All(second.Contains);

        // The items whose data is named, in strip order. A single-select strip takes only the item named last that it has.
        // A None or All choice is never named: what it means is what selects it.
        private List<TItem> ItemsNamedBy (IList names)
        {
            if (this.Host.AllowMultiSelect)
            {
                return this.ValueItems.Where(item => names.Cast<object>().Any(name => Equals(item.Data, name))).ToList();
            }

            for (int nameIndex = names.Count - 1; nameIndex >= 0; --nameIndex)
            {
                object name = names[nameIndex];
                TItem? match = this.ValueItems.FirstOrDefault(item => Equals(item.Data, name));
                if (match != null)
                {
                    return new List<TItem> { match };
                }
            }

            return new List<TItem>();
        }

        private bool IsSelectionExactly (List<TItem> toSelect)
        {
            List<TItem> selected = this.SelectedValueItems();
            return (selected.Count == toSelect.Count) && selected.All(toSelect.Contains);
        }

        // The items selected, in strip order
        private List<TItem> SelectedValueItems () => this.ValueItems.Where(item => item.IsSelected).ToList();

        // What was selected before picked lit: the items selected other than picked
        private IList SelectionBefore (TItem picked)
            => this.ValueItems.Where(item => item.IsSelected && (item != picked)).Select(item => item.Data).ToList();

        // Lights what shows the selection and puts every other item out, quietly, since the caller reports the change once
        // itself. The selected items light; All lights beside them when every item is selected, and None lights alone
        // when none is.
        private void ShowSelection (ICollection<TItem> selected)
        {
            List<TItem> values = this.ValueItems.ToList();
            bool isEveryItemSelected = (values.Count > 0) && values.All(selected.Contains);
            bool isNoItemSelected = !values.Any(selected.Contains);
            foreach (TItem item in this)
            {
                bool shouldLight = item.Choice switch
                {
                    eToggleStripChoice.All => isEveryItemSelected,
                    eToggleStripChoice.None => isNoItemSelected,
                    _ => selected.Contains(item),
                };

                item.SetSelectionQuietly(shouldLight);
            }
        }

        // Marks which items are the strip's None and All choices, then adds or takes away the choices the strip adds to
        // match its host's settings. Reports nothing, and shows nothing: the caller shows the selection again after it.
        private void PlaceChoices ()
        {
            // 1. A [Flags] enum's own members: its zero member is the None choice, and on a multi-select strip, its member
            //    for every other shown flag combined is the All choice. Only the first of each counts, and each stays
            //    where the enum declares it.
            List<TItem> sourceItems = this.Where(item => !item.IsAddedChoice).ToList();
            List<object> shownData = sourceItems.Select(item => item.Data).ToList();
            TItem? declaredNone = null;
            TItem? declaredAll = null;
            foreach (TItem item in sourceItems)
            {
                eToggleStripChoice declared = EnumSelectionOptions.DeclaredChoiceOf(item.Data, shownData, this.Host.AllowMultiSelect);
                if ((declared == eToggleStripChoice.None) && (declaredNone == null))
                {
                    declaredNone = item;
                }
                else if ((declared == eToggleStripChoice.All) && (declaredAll == null))
                {
                    declaredAll = item;
                }

                item.Choice = item == declaredNone ? eToggleStripChoice.None : item == declaredAll ? eToggleStripChoice.All : eToggleStripChoice.Item;
            }

            // 2. The choices the strip adds, in order, None before All at whichever end each goes. They show only while
            //    there are items, and never beside the enum's own.
            bool hasItems = sourceItems.Count > 0;
            var wantedFirst = new List<eToggleStripChoice>();
            var wantedLast = new List<eToggleStripChoice>();
            if (hasItems && this.Host.AddNone && this.Host.AllowNoSelection && (declaredNone == null))
            {
                (this.Host.NonePlacement == eToggleStripChoicePlacement.First ? wantedFirst : wantedLast).Add(eToggleStripChoice.None);
            }

            if (hasItems && this.Host.AddAll && this.Host.AllowMultiSelect && (declaredAll == null))
            {
                (this.Host.AllPlacement == eToggleStripChoicePlacement.First ? wantedFirst : wantedLast).Add(eToggleStripChoice.All);
            }

            // 3. The items are only touched when the added choices are not already where they belong, since every change
            //    to them lays the strip out again.
            IEnumerable<eToggleStripChoice> leading = this.TakeWhile(item => item.IsAddedChoice).Select(item => item.Choice);
            IEnumerable<eToggleStripChoice> trailing = Enumerable.Reverse(this).TakeWhile(item => item.IsAddedChoice).Select(item => item.Choice).Reverse();
            if (!leading.SequenceEqual(wantedFirst) || !trailing.SequenceEqual(wantedLast))
            {
                for (int index = this.Count - 1; index >= 0; --index)
                {
                    if (this[index].IsAddedChoice)
                    {
                        this.RemoveAt(index);
                    }
                }

                for (int index = 0; index < wantedFirst.Count; ++index)
                {
                    this.Insert(index, m_createItem(new ToggleStripAddedChoiceData(wantedFirst[index]), index));
                }

                foreach (eToggleStripChoice choice in wantedLast)
                {
                    this.Add(m_createItem(new ToggleStripAddedChoiceData(choice), this.Count));
                }
            }

            // 4. A label can change with nothing moving
            foreach (TItem item in this)
            {
                if (item.IsAddedChoice)
                {
                    item.ResetName();
                }
            }
        }

        // Selects exactly toSelect, past the per-item rules (the caller has applied them to the whole change), and reports it
        // as one change. The selected item becomes preferredSelectedItem where that is selected, or the last item newly
        // selected, or stays where it was while that is still selected, or else moves to the last item selected.
        private void ApplySelection (List<TItem> toSelect, IList previous, object? preferredSelectedItem = null)
        {
            List<TItem> before = this.SelectedValueItems();
            TItem? lastNewlySelected = toSelect.LastOrDefault(item => !before.Contains(item));
            this.ShowSelection(toSelect);

            IList current = this.CaptureSelection();
            if ((preferredSelectedItem != null) && current.Contains(preferredSelectedItem))
            {
                m_selectedItem = preferredSelectedItem;
            }
            else if (lastNewlySelected != null)
            {
                m_selectedItem = lastNewlySelected.Data;
            }
            else if ((m_selectedItem == null) || !current.Contains(m_selectedItem))
            {
                m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
            }

            this.Report(new ToggleStripSelectionChange(m_selectedItem, current, previous, lastNewlySelected, IsUserChange: false));
        }

        private void OnSelectionListChanged ()
        {
            if (!m_isWritingSelectionList)
            {
                this.SelectOnly(m_selectionList);
            }
        }

        // A source change that took away a selected item is a selection change. A strip that needs a selection selects its
        // first item when none is left, or when it had none (its first items just arrived); otherwise the change reports
        // what is left.
        private void ReportSelectionTakenAway (IList previous)
        {
            IList current = this.CaptureSelection();
            if ((current.Count == 0) && !this.IsEmptySelectionAllowed)
            {
                this.ApplySelection(new List<TItem> { this.ValueItems.First() }, previous);
            }
            else if (current.Count != previous.Count)
            {
                this.ApplySelection(this.SelectedValueItems(), previous);
            }
        }

        // Inserts at index, which counts past the choices added before the items; an index outside the items puts the new
        // ones after the last item, before any choices added after the items.
        private void InsertFromSource (int index, IList? newItems)
        {
            if (newItems == null)
            {
                return;
            }

            int firstItemIndex = this.TakeWhile(item => item.IsAddedChoice).Count();
            int pastLastItemIndex = this.Count - Enumerable.Reverse(this).TakeWhile(item => item.IsAddedChoice).Count();
            if (pastLastItemIndex < firstItemIndex)
            {
                // Only added choices, which never stay without items: the new items go first and the choices follow them
                pastLastItemIndex = 0;
                firstItemIndex = 0;
            }

            int insertAt = ((index >= firstItemIndex) && (index <= pastLastItemIndex)) ? index : pastLastItemIndex;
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
                && Enumerable.Range(0, oldItems.Count).All(offset => !this[index + offset].IsAddedChoice && Equals(this[index + offset].Data, oldItems[offset])))
            {
                for (int offset = 0; offset < oldItems.Count; ++offset)
                {
                    this.RemoveAt(index);
                }

                return;
            }

            foreach (object data in oldItems)
            {
                TItem? match = this.FirstOrDefault(item => !item.IsAddedChoice && Equals(item.Data, data));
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
