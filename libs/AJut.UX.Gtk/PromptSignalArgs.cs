namespace AJut.UX
{
    // ===========[ PromptSignalArgs ]===========================================
    /// <summary>
    /// What a GTK signal carries, let go as soon as its handler is done. For a signal of, or about, something that has to be destroyed when
    /// it is over and not whenever the garbage collector next runs, such as a drag: the surface of its picture goes only with it.
    /// </summary>
    /// <remarks>
    /// GirCore 0.8.1 hands a handler copies of all that a signal carries, the object that raised it among them, and each copy holds its
    /// object until the garbage collector gets to it. That goes for every OnSomething event, even when the handler never looks at what it
    /// was given. See Closure.InternalCallback in https://github.com/gircore/gir.core/blob/0.8.1/src/Libs/GObject-2.0/Public/Closure.cs.
    /// For anything that may as well wait for the collector, the events are simpler and do no harm.
    /// </remarks>
    internal sealed class PromptSignalArgs : GObject.SignalArgs
    {
        /// <summary>What the signal carries, from 0, in the order GTK documents. Not to be kept once the handler is done.</summary>
        public GObject.Value this[int index] => this.Args[index + 1];

        /// <summary>Puts a handler on a signal, by GTK's name for it. Make one that reaches back to an owner with <see cref="WeakRelay"/>.</summary>
        public static void Connect<TSender> (TSender sender, string signalName, GObject.SignalHandler<TSender, PromptSignalArgs> handler)
            where TSender : GObject.NativeObject, GObject.GTypeProvider
        {
            new GObject.Signal<TSender, PromptSignalArgs>(signalName, signalName).Connect(sender, _Run);

            void _Run (TSender from, PromptSignalArgs e)
            {
                try
                {
                    handler(from, e);
                }
                finally
                {
                    e.LetGo();
                }
            }
        }

        /// <summary>Puts a handler on a signal that wants an answer, by GTK's name for it</summary>
        public static void Connect<TSender, TReturn> (TSender sender, string signalName, GObject.ReturningSignalHandler<TSender, PromptSignalArgs, TReturn> handler)
            where TSender : GObject.NativeObject, GObject.GTypeProvider
        {
            new GObject.ReturningSignal<TSender, PromptSignalArgs, TReturn>(signalName, signalName).Connect(sender, _Run);

            TReturn _Run (TSender from, PromptSignalArgs e)
            {
                try
                {
                    return handler(from, e);
                }
                finally
                {
                    e.LetGo();
                }
            }
        }

        private void LetGo ()
        {
            foreach (GObject.Value value in this.Args)
            {
                value.Dispose();
            }
        }
    }
}
