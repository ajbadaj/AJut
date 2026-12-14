namespace AJut.UndoRedo
{
    /// <summary>
    /// Interface of an undoable action. An action that also implements <see cref="System.IDisposable"/> is disposed by the
    /// <see cref="UndoRedoManager"/> holding it once it leaves that manager's history for good (trimmed, cleared, or discarded
    /// as a redo when a new action changes the future), so it can release what it holds.
    /// </summary>
    public interface IUndoableAction
    {
        /// <summary>
        /// The name shown for the action, in a history list for instance
        /// </summary>
        string DisplayName { get; }

        /// <summary>
        /// An optional tag for grouping or choosing an icon in a user interface (can be null)
        /// </summary>
        object DisplayTyping { get; }

        /// <summary>
        /// The approximate number of bytes this action holds, counted against <see cref="UndoRedoManager.HistoryMemoryLimit"/>.
        /// An action that does not report a size counts as small (0). The manager reads it once, when the action enters its history.
        /// </summary>
        long ApproximateMemorySize => 0;

        /// <summary>
        /// Performs (or re-performs) the action
        /// </summary>
        void Do ();

        /// <summary>
        /// Reverts the action
        /// </summary>
        void Undo ();
    }
}
