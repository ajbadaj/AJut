namespace AJut.UndoRedo
{
    using System;
    using System.Diagnostics;

    /// <summary>
    /// An undoable action which is populated by providing an <see cref="Action"/> (function)
    /// </summary>
    [DebuggerDisplay("Lambda: {DisplayName}")]
    public class LambdaUndoableAction : IUndoableAction, IDisposable
    {
        private Action m_do;
        private Action m_undo;
        private Action m_release;

        /// <summary>
        /// Creates the action from its do and undo
        /// </summary>
        /// <param name="typing">An optional tag for grouping or choosing an icon (see <see cref="IUndoableAction.DisplayTyping"/>)</param>
        /// <param name="approximateMemorySize">The approximate number of bytes the action holds (see <see cref="IUndoableAction.ApproximateMemorySize"/>)</param>
        /// <param name="release">Called once, when the action leaves undo history for good (or is disposed), to release what it holds</param>
        public LambdaUndoableAction (
            string name,
            Action doAction,
            Action undoAction,
            object typing = null,
            long approximateMemorySize = 0,
            Action release = null
        )
        {
            this.DisplayName = name;
            this.DisplayTyping = typing;
            this.ApproximateMemorySize = approximateMemorySize;
            m_do = doAction;
            m_undo = undoAction;
            m_release = release;
        }

        public string DisplayName { get; }

        public object DisplayTyping { get; }

        public long ApproximateMemorySize { get; }

        public void Do () => m_do();
        public void Undo () => m_undo();

        /// <summary>
        /// Runs the release callback given at construction, if any. Only the first call runs it.
        /// </summary>
        public void Dispose ()
        {
            Action release = m_release;
            m_release = null;
            release?.Invoke();
        }
    }
}
