namespace AJut.UndoRedo
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Diagnostics;
    using System.Linq;

    /// <summary>
    /// Storage and management of <see cref="IUndoableAction"/> actions.
    /// </summary>
    /// <remarks>
    /// History can be bounded with <see cref="HistoryCountLimit"/> and <see cref="HistoryMemoryLimit"/> (both off by default). Any
    /// action that leaves the history for good (trimmed, cleared, discarded as a redo when a new action changes the future, or held
    /// by a substack that is discarded) is disposed if it is <see cref="IDisposable"/>, so it can release what it holds.
    /// </remarks>
    public class UndoRedoManager : NotifyPropertyChanged
    {
        private readonly ObservableCollection<IUndoableAction> m_undoStack = new ObservableCollection<IUndoableAction>();
        private readonly ObservableCollection<IUndoableAction> m_redoStack = new ObservableCollection<IUndoableAction>();
        private readonly Dictionary<Guid, UndoRedoManager> m_subStacks = new Dictionary<Guid, UndoRedoManager>();

        // Each entry's size as it was read when the entry came into this manager's history, so the running total
        //  can't drift if an action's reported size changes afterward
        private readonly Dictionary<IUndoableAction, long> m_recordedSizes = new Dictionary<IUndoableAction, long>(
            ReferenceEqualityComparer.Instance
        );

        private readonly UndoRedoManager m_parent;
        private readonly eSubstackRetention m_retention;
        private Guid? m_substackActingAsPrimary = null;
        private long m_ownMemorySize;
        private int m_historyCountLimit;
        private long m_historyMemoryLimit;

        // ===========[ Setup/Construction/Teardown ]===================================
        public UndoRedoManager () : this(null, eSubstackRetention.KeepAll)
        {
        }

        private UndoRedoManager (UndoRedoManager parent, eSubstackRetention retention)
        {
            m_parent = parent;
            m_retention = retention;
            this.UndoStack = new ReadOnlyObservableCollection<IUndoableAction>(m_undoStack);
            this.RedoStack = new ReadOnlyObservableCollection<IUndoableAction>(m_redoStack);
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// True when there is anything to undo; raises a property change whenever that changes, so an undo button can bind to it
        /// </summary>
        public bool AnyUndos => m_undoStack.Count > 0;

        /// <summary>
        /// True when there is anything to redo; raises a property change whenever that changes, so a redo button can bind to it
        /// </summary>
        public bool AnyRedos => m_redoStack.Count > 0;

        /// <summary>
        /// The undo aspect of this undo/redo stack (index 0 is the most recent)
        /// </summary>
        public ReadOnlyObservableCollection<IUndoableAction> UndoStack { get; }

        /// <summary>
        /// The redo aspect of this undo/redo stack (index 0 is the next to redo)
        /// </summary>
        public ReadOnlyObservableCollection<IUndoableAction> RedoStack { get; }

        /// <summary>
        /// The most entries the history keeps, undos and redos together; 0 (the default) means no limit. Entries in a substack
        /// that is still open do not count, since a batch is one entry once it is committed. Past the limit the oldest undos drop,
        /// then the farthest redos; the newest undo is never dropped. Lowering the limit trims right away.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set on a substack, which is a batch in progress and is never trimmed</exception>
        public int HistoryCountLimit
        {
            get => m_historyCountLimit;
            set
            {
                this.VerifyLimitsCanBeSet(value);
                if (this.SetAndRaiseIfChanged(ref m_historyCountLimit, value))
                {
                    this.TrimToLimits();
                }
            }
        }

        /// <summary>
        /// The most approximate memory, in bytes, the history keeps (see <see cref="ApproximateHistoryMemorySize"/>); 0 (the default)
        /// means no limit. Past the limit the oldest undos drop, then the farthest redos; the newest undo is never dropped, and
        /// nothing is ever dropped from a substack that is still open, so the history can sit over the limit while a large batch is
        /// open. Lowering the limit trims right away.
        /// </summary>
        /// <exception cref="InvalidOperationException">Set on a substack, which is a batch in progress and is never trimmed</exception>
        public long HistoryMemoryLimit
        {
            get => m_historyMemoryLimit;
            set
            {
                this.VerifyLimitsCanBeSet(value);
                if (this.SetAndRaiseIfChanged(ref m_historyMemoryLimit, value))
                {
                    this.TrimToLimits();
                }
            }
        }

        /// <summary>
        /// The approximate memory the history holds, in bytes: the sum of each entry's <see cref="IUndoableAction.ApproximateMemorySize"/>
        /// (as read when it came into the history), undos and redos, including the entries of substacks that are still open
        /// </summary>
        public long ApproximateHistoryMemorySize
        {
            get
            {
                long total = m_ownMemorySize;
                foreach (UndoRedoManager substack in m_subStacks.Values)
                {
                    total += substack.ApproximateHistoryMemorySize;
                }

                return total;
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Clears the undos and the redos, releasing them
        /// </summary>
        public void Clear ()
        {
            this.ClearUndos();
            this.ClearRedos();
        }

        /// <summary>
        /// Clears the undos, releasing them
        /// </summary>
        public void ClearUndos ()
        {
            this.ClearAndRelease(m_undoStack);
        }

        /// <summary>
        /// Clears the redos, releasing them
        /// </summary>
        public void ClearRedos ()
        {
            this.ClearAndRelease(m_redoStack);
        }

        /// <summary>
        /// Creates a substack, substacks executes, can undo, redo, everything. They can be
        /// commited back to the mainstack, though when that is done they are not interleaved,
        /// they are committed as a group.
        /// </summary>
        /// <param name="substackId">The substack's id</param>
        public bool CreateSubsidiaryStack (Guid substackId)
        {
            return this.CreateSubsidiaryStack(substackId, eSubstackRetention.KeepAll);
        }

        /// <summary>
        /// Creates a substack that keeps what <paramref name="retention"/> says of the actions recorded into it (see <see cref="CreateSubsidiaryStack(Guid)"/>)
        /// </summary>
        /// <param name="substackId">The substack's id</param>
        /// <param name="retention">What the substack keeps of the actions recorded into it</param>
        public bool CreateSubsidiaryStack (Guid substackId, eSubstackRetention retention)
        {
            if (m_subStacks.ContainsKey(substackId))
            {
                return false;
            }

            m_subStacks.Add(substackId, new UndoRedoManager(this, retention));
            return true;
        }

        /// <summary>
        /// Creates a substack, substacks executes, can undo, redo, everything. They can be
        /// commited back to the mainstack, though when that is done they are not interleaved,
        /// they are committed as a group.
        /// </summary>
        /// <returns>The id of the substack (used to execute undo/redo)</returns>
        public Guid CreateSubsidiaryStack ()
        {
            return this.CreateSubsidiaryStack(eSubstackRetention.KeepAll);
        }

        /// <summary>
        /// Creates a substack that keeps what <paramref name="retention"/> says of the actions recorded into it (see <see cref="CreateSubsidiaryStack()"/>)
        /// </summary>
        /// <param name="retention">What the substack keeps of the actions recorded into it</param>
        /// <returns>The id of the substack (used to execute undo/redo)</returns>
        public Guid CreateSubsidiaryStack (eSubstackRetention retention)
        {
            Guid id = Guid.NewGuid();
            m_subStacks.Add(id, new UndoRedoManager(this, retention));
            return id;
        }

        /// <summary>
        /// Returns the substack for the given id (if any)
        /// </summary>
        public UndoRedoManager GetSubstack (Guid substackId)
        {
            if (m_subStacks.TryGetValue(substackId, out UndoRedoManager substack))
            {
                return substack;
            }

            return null;
        }

        /// <summary>
        /// Override this stack by forwarding all calls to a substack generated for this purpose, and cleaned up when the override ends.
        /// End it with <see cref="SubstackOverride.CommitAndEndOverride(string, object)"/>, or dispose it to roll the batch back.
        /// While an override is already active, the new substack opens inside the active one, and its commit folds into that batch.
        /// </summary>
        public SubstackOverride OverrideUndoRedoCallsToUseNewSubstack ()
        {
            return this.OverrideUndoRedoCallsToUseNewSubstack(eSubstackRetention.KeepAll);
        }

        /// <summary>
        /// Override this stack by forwarding all calls to a substack generated for this purpose, which keeps what
        /// <paramref name="retention"/> says of the actions recorded into it (see <see cref="OverrideUndoRedoCallsToUseNewSubstack()"/>)
        /// </summary>
        public SubstackOverride OverrideUndoRedoCallsToUseNewSubstack (eSubstackRetention retention)
        {
            // An override already active here nests: the new batch opens inside the active one, so it commits into that batch
            if (m_substackActingAsPrimary != null && m_subStacks.TryGetValue(m_substackActingAsPrimary.Value, out UndoRedoManager actingStack))
            {
                return actingStack.OverrideUndoRedoCallsToUseNewSubstack(retention);
            }

            Guid id = this.CreateSubsidiaryStack(retention);
            m_substackActingAsPrimary = id;
            return new SubstackOverride(this, id, true);
        }

        /// <summary>
        /// Override this stack by forwarding all calls to a substack (that has been previously generated). End it with
        /// <see cref="SubstackOverride.CommitAndEndOverride(string, object)"/>; disposing it uncommitted only ends the routing, since
        /// the substack is not the override's own.
        /// </summary>
        public SubstackOverride OverrideUndoRedoCallsToUse (Guid id)
        {
            if (m_subStacks.ContainsKey(id) && m_substackActingAsPrimary == null)
            {
                m_substackActingAsPrimary = id;
            }

            return new SubstackOverride(this, id, false);
        }

        /// <summary>
        /// Commits the substack as a single entry, that means that this will not interleve the undos,
        /// instead it will put all the undos on the stack as a single grouped undo/redo action. What else the substack held (steps
        /// undone within it, and substacks still open inside it) leaves the history and is released.
        /// </summary>
        /// <param name="name">The undo entry name</param>
        /// <param name="typing">The undo entry typing</param>
        /// <param name="substackId">The substack id</param>
        /// <returns>True if the substack was found, committed, and removed, false otherwise</returns>
        public bool CommitSubstack (Guid substackId, string name, object typing = null)
        {
            if (!m_subStacks.TryGetValue(substackId, out UndoRedoManager substack))
            {
                return false;
            }

            // 1. The substack stops being the one calls route to, and stops counting as an open batch, before its group is
            //    added, so the group lands here and not back inside the substack, and its size is not counted twice
            this.DetachSubstack(substackId, substack);

            // 2. Its undos become the group; everything else it held leaves the history for good
            var dropped = new List<IUndoableAction>();
            substack.CollectEverythingHeld(dropped, includeUndos: false);
            this.ApplySubstackAsSingleUndoableEntry(name, typing, substack);
            ReleaseAll(dropped);
            return true;
        }

        /// <summary>
        /// Discards a substack without committing it: undoes what it did, newest first (batches still open inside it first), then
        /// releases everything it held, and ends any override routing to it
        /// </summary>
        /// <returns>True if the substack was found and discarded, false otherwise</returns>
        public bool DiscardSubstack (Guid substackId)
        {
            if (!m_subStacks.TryGetValue(substackId, out UndoRedoManager substack))
            {
                return false;
            }

            // 1. Undo what the batch did first, so if an undo throws the batch is still here, with what was undone on its redo stack
            substack.UndoEverything();

            // 2. Then it goes, and everything it held is released
            this.DetachSubstack(substackId, substack);
            var dropped = new List<IUndoableAction>();
            substack.CollectEverythingHeld(dropped, includeUndos: true);
            ReleaseAll(dropped);
            return true;
        }

        /// <summary>
        /// Commits the substack as a single entry, that means that this will not interleve the undos,
        /// instead it will put all the undos on the stack as a single grouped undo/redo action.
        /// </summary>
        /// <param name="name">The undo entry name</param>
        /// <param name="type">The undo entry typing</param>
        /// <param name="substack">The substack to commit</param>
        public void ApplySubstackAsSingleUndoableEntry (string name, object type, UndoRedoManager substack)
        {
            // A keep-last batch is built from its first step's undo and its latest step's do, so neither step's name describes
            //  it: it keeps the name it was committed with, rather than being unwrapped down to its one entry like a plain batch
            this.AddAction(
                new UndoableGroupAction(name, type, substack),
                unwrapSingleChildGroup: substack.m_retention != eSubstackRetention.KeepLast
            );
        }

        /// <summary>
        /// Executes an action (calls <see cref="IUndoableAction.Do"/>) and then adds it to the stack for management
        /// </summary>
        public void ExecuteAction (IUndoableAction action)
        {
            action.Do();
            this.AddAction(action);
        }

        /// <summary>
        /// Executes an action on a substack (calls <see cref="IUndoableAction.Do"/>) and then adds it to the stack for management
        /// </summary>
        public void ExecuteAction (Guid substackId, IUndoableAction action)
        {
            this.GetSubstack(substackId)?.ExecuteAction(action);
        }

        /// <summary>
        /// Adds the action to the stack (does not execute). The redos are released, since adding changes the future, and the
        /// history is trimmed to its limits.
        /// </summary>
        public void AddAction (IUndoableAction action)
        {
            this.AddAction(action, unwrapSingleChildGroup: true);
        }

        /// <summary>
        /// Adds an action to a substack's undo/redo
        /// </summary>
        /// <param name="substackId">The id of the substack</param>
        /// <param name="action">The action to add</param>
        public void AddAction (Guid substackId, IUndoableAction action)
        {
            this.GetSubstack(substackId)?.AddAction(action);
        }

        /// <summary>
        /// Performs an undo
        /// </summary>
        /// <returns>False if there weren't any undos, true otherwise</returns>
        public bool Undo ()
        {
            if (m_substackActingAsPrimary != null)
            {
                return this.Undo(m_substackActingAsPrimary.Value);
            }

            if (!this.AnyUndos)
            {
                return false;
            }

            bool hadUndos = this.AnyUndos;
            bool hadRedos = this.AnyRedos;

            // The action runs before it moves, so one that throws stays where it was
            IUndoableAction action = m_undoStack[0];
            action.Undo();
            m_undoStack.RemoveAt(0);
            m_redoStack.Insert(0, action);

            this.RaiseAnyUndosOrRedosChanges(hadUndos, hadRedos);
            return true;
        }

        /// <summary>
        /// Performs an undo on a substack
        /// </summary>
        /// <returns>False if there weren't any undos or any substacks with the given id, true otherwise</returns>
        public bool Undo (Guid substackId)
        {
            return this.GetSubstack(substackId)?.Undo() ?? false;
        }

        /// <summary>
        /// Performs a redo
        /// </summary>
        /// <returns>False if there weren't any redos, true otherwise</returns>
        public bool Redo ()
        {
            if (m_substackActingAsPrimary != null)
            {
                return this.Redo(m_substackActingAsPrimary.Value);
            }

            if (!this.AnyRedos)
            {
                return false;
            }

            bool hadUndos = this.AnyUndos;
            bool hadRedos = this.AnyRedos;

            // The action runs before it moves, so one that throws stays where it was
            IUndoableAction action = m_redoStack[0];
            action.Do();
            m_redoStack.RemoveAt(0);
            m_undoStack.Insert(0, action);

            this.RaiseAnyUndosOrRedosChanges(hadUndos, hadRedos);
            return true;
        }

        /// <summary>
        /// Performs a redo on a substack
        /// </summary>
        /// <returns>False if there weren't any redos, true otherwise</returns>
        public bool Redo (Guid substackId)
        {
            return this.GetSubstack(substackId)?.Redo() ?? false;
        }

        /// <summary>
        /// This is an incase of emergency situation, ideally using the <see cref="SubstackOverride"/> will be used to clear itself
        /// </summary>
        public void EnsureSubstackOverrideIsCleared ()
        {
            m_substackActingAsPrimary = null;
        }

        // ===========[ Helper Methods ]===================================
        /// <summary>
        /// Disposes each action that is <see cref="IDisposable"/>, once it has left the history for good
        /// </summary>
        private static void ReleaseAll (List<IUndoableAction> actions)
        {
            foreach (IUndoableAction action in actions)
            {
                (action as IDisposable)?.Dispose();
            }
        }

        /// <summary>
        /// Adds the action (see <see cref="AddAction(IUndoableAction)"/>). A group with no children is not added, and with
        /// <paramref name="unwrapSingleChildGroup"/> a group with one child is added as that child.
        /// </summary>
        private void AddAction (IUndoableAction action, bool unwrapSingleChildGroup)
        {
            if (action is UndoableGroupAction group)
            {
                // No children, don't save anything
                if (group.Children.Count == 0)
                {
                    return;
                }

                // One child, don't save the group
                if (unwrapSingleChildGroup && group.Children.Count == 1)
                {
                    action = group.Children.First();
                }
            }

            // A substack acting as primary takes the action through its own AddAction, so that a
            //  substack with an override of its own routes it on, the same way Undo and Redo do
            if (m_substackActingAsPrimary != null && m_subStacks.TryGetValue(m_substackActingAsPrimary.Value, out UndoRedoManager actingStack))
            {
                actingStack.AddAction(action, unwrapSingleChildGroup);
                return;
            }

            bool hadUndos = this.AnyUndos;
            bool hadRedos = this.AnyRedos;

            // 1. Adding an action changes the future, so the redos go
            var dropped = new List<IUndoableAction>(m_redoStack);
            m_redoStack.Clear();
            long memoryChange = 0;
            foreach (IUndoableAction redo in dropped)
            {
                memoryChange += this.ForgetSize(redo);
            }

            // 2. A keep-last batch folds the action into the one entry it holds (first and latest), releasing the latest it replaces
            if (m_retention == eSubstackRetention.KeepLast && m_undoStack.Count > 0)
            {
                IUndoableAction top = m_undoStack[0];
                memoryChange += this.ForgetSize(top);
                if (top is KeepLastEntry keepLast)
                {
                    dropped.Add(keepLast.Latest);
                    keepLast.Latest = action;
                    memoryChange += this.RecordSize(keepLast);
                }
                else
                {
                    var entry = new KeepLastEntry(top, action);
                    m_undoStack[0] = entry;
                    memoryChange += this.RecordSize(entry);
                }
            }
            else
            {
                m_undoStack.Insert(0, action);
                memoryChange += this.RecordSize(action);
            }

            // 3. Notify, trim (which happens at the top manager, never inside a batch), and release last, so a release
            //    that throws still leaves the history consistent
            this.RaiseAnyUndosOrRedosChanges(hadUndos, hadRedos);
            this.OnHistoryMemoryChanged(memoryChange, allowTrim: true);
            ReleaseAll(dropped);
        }

        private void VerifyLimitsCanBeSet (long value)
        {
            if (m_parent != null)
            {
                throw new InvalidOperationException(
                    "A substack is a batch in progress and is never trimmed: set history limits on the manager it belongs to."
                );
            }

            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "A history limit can't be negative (0 means no limit).");
            }
        }

        /// <summary>
        /// Raises <see cref="AnyUndos"/> and <see cref="AnyRedos"/> for whichever of them differs from what it was before a change
        /// </summary>
        private void RaiseAnyUndosOrRedosChanges (bool hadUndos, bool hadRedos)
        {
            if (hadUndos != this.AnyUndos)
            {
                this.RaisePropertiesChanged(nameof(AnyUndos));
            }

            if (hadRedos != this.AnyRedos)
            {
                this.RaisePropertiesChanged(nameof(AnyRedos));
            }
        }

        /// <summary>
        /// Records an entry's size as it comes into the history, returning the change to the history's memory
        /// </summary>
        private long RecordSize (IUndoableAction action)
        {
            long size = action.ApproximateMemorySize;
            m_recordedSizes[action] = size;
            m_ownMemorySize += size;
            return size;
        }

        /// <summary>
        /// Forgets an entry's recorded size as it leaves the history, returning the change to the history's memory
        /// </summary>
        private long ForgetSize (IUndoableAction action)
        {
            if (!m_recordedSizes.Remove(action, out long size))
            {
                return 0;
            }

            m_ownMemorySize -= size;
            return -size;
        }

        /// <summary>
        /// Raises <see cref="ApproximateHistoryMemorySize"/> here and up through every manager this one is a substack of, and with
        /// <paramref name="allowTrim"/> (an add) trims the top manager to its limits. An add trims even when it changes no memory,
        /// since the count limit still applies to it.
        /// </summary>
        private void OnHistoryMemoryChanged (long memoryChange, bool allowTrim)
        {
            if (memoryChange != 0)
            {
                this.RaisePropertiesChanged(nameof(ApproximateHistoryMemorySize));
            }

            if (m_parent != null)
            {
                m_parent.OnHistoryMemoryChanged(memoryChange, allowTrim);
            }
            else if (allowTrim)
            {
                this.TrimToLimits();
            }
        }

        private bool IsOverLimits ()
        {
            return (m_historyCountLimit > 0 && m_undoStack.Count + m_redoStack.Count > m_historyCountLimit)
                || (m_historyMemoryLimit > 0 && this.ApproximateHistoryMemorySize > m_historyMemoryLimit);
        }

        /// <summary>
        /// Drops the oldest undos, then the farthest redos, until the history is within its limits, never dropping the newest
        /// undo. Open substacks are never trimmed; while one is open it counts toward the memory limit, so older history makes
        /// room for it, and once nothing older is left the history sits over the limit until the batch is committed.
        /// </summary>
        private void TrimToLimits ()
        {
            if (!this.IsOverLimits())
            {
                return;
            }

            bool hadUndos = this.AnyUndos;
            bool hadRedos = this.AnyRedos;
            var dropped = new List<IUndoableAction>();
            long memoryChange = 0;
            while (this.IsOverLimits())
            {
                ObservableCollection<IUndoableAction> trimFrom;
                if (m_undoStack.Count > 1)
                {
                    trimFrom = m_undoStack;
                }
                else if (m_redoStack.Count > 0)
                {
                    trimFrom = m_redoStack;
                }
                else
                {
                    break;
                }

                int oldestIndex = trimFrom.Count - 1;
                IUndoableAction action = trimFrom[oldestIndex];
                trimFrom.RemoveAt(oldestIndex);
                memoryChange += this.ForgetSize(action);
                dropped.Add(action);
            }

            this.RaiseAnyUndosOrRedosChanges(hadUndos, hadRedos);
            this.OnHistoryMemoryChanged(memoryChange, allowTrim: false);
            ReleaseAll(dropped);
        }

        private void ClearAndRelease (ObservableCollection<IUndoableAction> stack)
        {
            bool hadUndos = this.AnyUndos;
            bool hadRedos = this.AnyRedos;

            var dropped = new List<IUndoableAction>(stack);
            stack.Clear();
            long memoryChange = 0;
            foreach (IUndoableAction action in dropped)
            {
                memoryChange += this.ForgetSize(action);
            }

            this.RaiseAnyUndosOrRedosChanges(hadUndos, hadRedos);
            this.OnHistoryMemoryChanged(memoryChange, allowTrim: false);
            ReleaseAll(dropped);
        }

        /// <summary>
        /// Removes a substack from this manager, ending any override routing to it, and takes its memory out of the history's
        /// </summary>
        private void DetachSubstack (Guid substackId, UndoRedoManager substack)
        {
            if (m_substackActingAsPrimary == substackId)
            {
                m_substackActingAsPrimary = null;
            }

            m_subStacks.Remove(substackId);
            this.OnHistoryMemoryChanged(-substack.ApproximateHistoryMemorySize, allowTrim: false);
        }

        /// <summary>
        /// Collects what this manager, and the substacks still open in it, hold, for release once it has been detached
        /// </summary>
        private void CollectEverythingHeld (List<IUndoableAction> into, bool includeUndos)
        {
            if (includeUndos)
            {
                into.AddRange(m_undoStack);
            }

            into.AddRange(m_redoStack);
            foreach (UndoRedoManager substack in m_subStacks.Values)
            {
                substack.CollectEverythingHeld(into, includeUndos: true);
            }
        }

        /// <summary>
        /// Undoes everything this manager did, newest first: the substacks still open in it hold its most recent work, so they go first
        /// </summary>
        private void UndoEverything ()
        {
            foreach (UndoRedoManager substack in m_subStacks.Values.ToList())
            {
                substack.UndoEverything();
            }

            // Not through Undo, which an override in this manager would route away from its own stack
            while (m_undoStack.Count > 0)
            {
                bool hadUndos = this.AnyUndos;
                bool hadRedos = this.AnyRedos;

                IUndoableAction action = m_undoStack[0];
                action.Undo();
                m_undoStack.RemoveAt(0);
                m_redoStack.Insert(0, action);

                this.RaiseAnyUndosOrRedosChanges(hadUndos, hadRedos);
            }
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// Represents a temporary override to a "main" undoredo stack, where add/remove/undo/redo commands target instead a substack.
        /// This culminates in the substack being committed to the mainstack, ending the override (via <see cref="CommitAndEndOverride(string, object)"/>).
        /// Disposing an override that was not committed rolls its batch back: what the substack did is undone and released, and the
        /// routing ends. That makes a using block safe: anything that throws before the commit leaves state and history as they were.
        /// </summary>
        public class SubstackOverride : IDisposable
        {
            private readonly UndoRedoManager m_owner;
            private readonly bool m_createdSubstack;
            private bool m_isEnded;

            internal SubstackOverride (UndoRedoManager owner, Guid substackId, bool createdSubstack)
            {
                m_owner = owner;
                this.Id = substackId;
                m_createdSubstack = createdSubstack;
            }

            /// <summary>
            /// The substack's id
            /// </summary>
            public Guid Id { get; }

            /// <summary>
            /// Checks if the override is actively being applied
            /// </summary>
            public bool IsActive => m_owner.m_substackActingAsPrimary == this.Id;

            /// <summary>
            /// Commits the substack as a single undoable entry into the stack that generated this override. Returns if it succeeded, but either way this call should only be made once.
            /// </summary>
            /// <param name="name">The name of the undoable group entry</param>
            /// <param name="typing">The optional typing info of the undoable group entry</param>
            /// <returns>true if commit was successful, false otherwise.</returns>
            public bool CommitAndEndOverride (string name, object typing = null)
            {
                if (m_isEnded)
                {
                    return false;
                }

                m_isEnded = true;
                if (!this.IsActive)
                {
                    if (m_createdSubstack && m_owner.m_subStacks.TryGetValue(this.Id, out UndoRedoManager substack))
                    {
                        m_owner.DetachSubstack(this.Id, substack);
                        var dropped = new List<IUndoableAction>();
                        substack.CollectEverythingHeld(dropped, includeUndos: true);
                        ReleaseAll(dropped);
                    }

                    return false;
                }

                return m_owner.CommitSubstack(this.Id, name, typing);
            }

            /// <summary>
            /// Ends the override if it was not committed: an override that created its substack rolls the batch back (see
            /// <see cref="DiscardSubstack(Guid)"/>), and one over an existing substack only ends the routing. Does nothing after a commit.
            /// </summary>
            public void Dispose ()
            {
                if (m_isEnded)
                {
                    return;
                }

                m_isEnded = true;
                if (m_createdSubstack)
                {
                    m_owner.DiscardSubstack(this.Id);
                }
                else if (this.IsActive)
                {
                    m_owner.m_substackActingAsPrimary = null;
                }
            }
        }

        /// <summary>
        /// The one entry a <see cref="eSubstackRetention.KeepLast"/> substack holds: the batch's first action, for its undo, and its
        /// latest action, for its do
        /// </summary>
        [DebuggerDisplay("Keep last: {DisplayName}")]
        private sealed class KeepLastEntry : IUndoableAction, IDisposable
        {
            public KeepLastEntry (IUndoableAction first, IUndoableAction latest)
            {
                this.First = first;
                this.Latest = latest;
            }

            public IUndoableAction First { get; }
            public IUndoableAction Latest { get; set; }

            public string DisplayName => this.First.DisplayName;
            public object DisplayTyping => this.First.DisplayTyping;
            public long ApproximateMemorySize => this.First.ApproximateMemorySize + this.Latest.ApproximateMemorySize;

            public void Do () => this.Latest.Do();
            public void Undo () => this.First.Undo();

            public void Dispose ()
            {
                (this.Latest as IDisposable)?.Dispose();
                (this.First as IDisposable)?.Dispose();
            }
        }
    }
}
