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
    /// lights alone while every item is, picking one selects what it means, and a lit one is left by picking another
    /// choice. So while one is in play an item's IsSelected says whether it is lit, and what is selected comes from
    /// <see cref="CaptureSelection"/> (the strip's SelectedItems), where a lit All puts every item.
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
        /// change, for when the strip's selection is set from outside. Data the strip has no item for is passed over, and
        /// so is a None or All choice's: what it means is what selects it. A single-select strip selects the item named
        /// last. A strip that needs a selection refuses to be left with none, and keeps what it has. Nothing is reported
        /// when the selection is already that.
        /// </summary>
        /// <returns>True when what is selected afterward is exactly what <paramref name="data"/> names.</returns>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool SelectOnly (IEnumerable? data)
        {
            List<object> named = data?.Cast<object>().Distinct().ToList() ?? new List<object>();
            List<TItem> toSelect = this.ItemsNamedBy(named);
            bool isRefused = (toSelect.Count == 0) && this.ValueItems.Any() && !this.IsEmptySelectionAllowed;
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

        /// <summary>
        /// The data of every selected item, in strip order, as a new list: every item while All is lit, none while None
        /// is, and otherwise the lit items. A None or All choice's own data is never in it.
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
        /// the strip hears of it as a selection change. A strip that needs a selection (single-select, no empty
        /// selection) selects its first item again if nothing selected is left.
        /// </remarks>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void ApplySourceChange (NotifyCollectionChangedEventArgs e)
        {
            List<TItem> previousItems = this.SelectedValueItems();
            IList previous = previousItems.Select(item => item.Data).ToList();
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
            if ((e.Action == NotifyCollectionChangedAction.Remove) || (e.Action == NotifyCollectionChangedAction.Replace))
            {
                this.ReportSelectionTakenAway(previous);
            }

            int _ToItemIndex (int sourceIndex) => sourceIndex < 0 ? sourceIndex : sourceIndex + offset;
        }

        /// <summary>
        /// Selects the item whose data equals <paramref name="data"/>, under the rules a click is, for when the strip's own
        /// selected item is set from outside; the change is reported as code's, not the user's. Data that is already
        /// selected (an item a lit All stands for, say) changes nothing. Returns false when no item has that data.
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public bool SelectData (object? data)
        {
            TItem? match = this.FirstOrDefault(item => Equals(item.Data, data));
            if (match == null)
            {
                return false;
            }

            if ((match.Choice == eToggleStripChoice.Item) && this.SelectedValueItems().Contains(match))
            {
                return true;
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

            // A [Flags] enum's All is a choice only on a multi-select strip, so the switch can turn a selected value into a
            // choice, or the All that stood for every flag into one value; the strip hears of what that changed.
            IList current = this.CaptureSelection();
            if ((current.Count != previous.Count) || !previous.Cast<object>().All(current.Contains))
            {
                if ((m_selectedItem == null) || !current.Contains(m_selectedItem))
                {
                    m_selectedItem = current.Count > 0 ? current[current.Count - 1] : null;
                }

                this.Host.OnSelectionChanged(new ToggleStripSelectionChange(m_selectedItem, current, previous, null, IsUserChange: false));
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
        // A lit None or All is left by picking another choice, never by deselecting it. An item can be deselected when the
        // strip can be left with nothing, or another item is still selected; this counts the items actually selected, so
        // an item the source removed no longer counts.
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

            // 1. The previous selection is what was selected before this item lit (or, when a source change took the
            //    selection away, what was selected before that).
            IList previous = m_previousOverride ?? this.SelectionBefore(picked);

            // 2. All selects every item and None selects nothing. An item picked while a choice is lit, or on a
            //    single-select strip, is selected alone; on a multi-select strip it joins the items already lit.
            List<TItem> selected;
            switch (picked.Choice)
            {
                case eToggleStripChoice.All:
                    selected = this.ValueItems.ToList();
                    break;

                case eToggleStripChoice.None:
                    selected = new List<TItem>();
                    break;

                default:
                    bool isChoiceLit = this.Any(item => (item.Choice != eToggleStripChoice.Item) && item.IsSelected);
                    selected = (!this.Host.AllowMultiSelect || isChoiceLit)
                        ? new List<TItem> { picked }
                        : this.ValueItems.Where(item => item.IsSelected).ToList();
                    break;
            }

            this.ShowSelection(selected);

            // 3. The selected item is the item picked; for All, the last item in strip order; for None, nothing.
            m_selectedItem = picked.Choice switch
            {
                eToggleStripChoice.Item => picked.Data,
                eToggleStripChoice.All => selected.LastOrDefault()?.Data,
                _ => null,
            };

            IList current = this.CaptureSelection();
            this.Host.OnSelectionChanged(new ToggleStripSelectionChange(m_selectedItem, current, previous, picked, !m_isChangingFromCode));
        }

        void IToggleStripItemList.HandleWasDeselected (ToggleStripItem deselected)
        {
            IList previous = this.ValueItems.Where(item => item.IsSelected || (item == deselected)).Select(item => item.Data).ToList();

            // Unlighting the last lit item lights None, where there is one.
            this.ShowSelection(this.ValueItems.Where(item => item.IsSelected).ToList());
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

        // Rebuilds the items from the source, with their None and All choices, and selects those named in keep, or else the
        // first item when the strip needs a selection. The strip hears of it as one change from the selection before the
        // rebuild, whenever either holds anything, so a strip given a new source always hears what it now selects.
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

            this.PlaceChoices();
            List<TItem> toSelect = this.ItemsNamedBy(keep);
            TItem? firstValue = this.ValueItems.FirstOrDefault();
            if ((toSelect.Count == 0) && (firstValue != null) && !this.IsEmptySelectionAllowed)
            {
                toSelect.Add(firstValue);
            }

            if ((toSelect.Count > 0) || (previous.Count > 0))
            {
                this.ApplySelection(toSelect, previous);
            }
            else
            {
                // Nothing selected before or after is no change, but None still lights for it
                this.ShowSelection(toSelect);
            }
        }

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

        // The items selected, in strip order: every item while All is lit, or else the lit items.
        private List<TItem> SelectedValueItems ()
        {
            bool isAllLit = this.AllChoice?.IsSelected == true;
            return this.ValueItems.Where(item => isAllLit || item.IsSelected).ToList();
        }

        // What was selected before picked lit: every item while All was lit (picked itself included), or else the items lit
        // other than picked.
        private IList SelectionBefore (TItem picked)
        {
            TItem? all = this.AllChoice;
            bool wasAllLit = (all != null) && (all != picked) && all.IsSelected;
            return this.ValueItems.Where(item => wasAllLit || (item.IsSelected && (item != picked))).Select(item => item.Data).ToList();
        }

        // Lights what shows the selection and puts every other item out, quietly, since the caller reports the change once
        // itself. Every item selected lights All alone where there is one, nothing selected lights None alone where there
        // is one, and otherwise the selected items light.
        private void ShowSelection (ICollection<TItem> selected)
        {
            List<TItem> values = this.ValueItems.ToList();
            TItem? none = this.NoneChoice;
            TItem? all = this.AllChoice;
            TItem? litChoice = null;
            if ((all != null) && (values.Count > 0) && values.All(selected.Contains))
            {
                litChoice = all;
            }
            else if ((none != null) && !values.Any(selected.Contains))
            {
                litChoice = none;
            }

            foreach (TItem item in this)
            {
                bool shouldLight = (litChoice != null)
                    ? (item == litChoice)
                    : ((item.Choice == eToggleStripChoice.Item) && selected.Contains(item));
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
        // as one change. The selected item becomes the last item newly selected, or stays where it was while that is still
        // selected, or else moves to the last item selected.
        private void ApplySelection (List<TItem> toSelect, IList previous)
        {
            List<TItem> before = this.SelectedValueItems();
            TItem? lastNewlySelected = toSelect.LastOrDefault(item => !before.Contains(item));
            this.ShowSelection(toSelect);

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

            TItem? firstValue = this.ValueItems.FirstOrDefault();
            if ((current.Count == 0) && (firstValue != null) && !this.IsEmptySelectionAllowed)
            {
                m_previousOverride = previous;
                m_isChangingFromCode = true;
                try
                {
                    firstValue.IsSelected = true;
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
