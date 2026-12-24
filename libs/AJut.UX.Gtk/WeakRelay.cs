namespace AJut.UX
{
    using System;

    /// <summary>
    /// Makes the handler that a control, a page or a window puts on some other GTK object: a widget inside it, an event
    /// controller, a list model, the settings. The other object only gets a weak hold on the owner, so it never keeps the owner
    /// alive. Use it whenever a handler reaches back to an owner that should be let go before the app closes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is what lets such an owner be collected at all. While GTK holds an object, GirCore keeps that object's C# half
    /// alive, along with every handler ever connected to it. An owner holds its children and controllers, so a plain
    /// handler on one of them that reaches back to the owner closes a loop through GTK, where the garbage collector can't
    /// see it, and the owner is never let go. Taking the handler off again with -= does not help: GirCore keeps what the
    /// handler held until the object it was on goes away.
    /// </para>
    /// <para>
    /// Hand it a static method that takes the owner as its first argument, never an instance method or a lambda that
    /// captures something, which would put the strong hold straight back:
    /// </para>
    /// <code>
    /// m_save.OnClicked += WeakRelay.For&lt;SettingsPage, Gtk.Button&gt;(this, OnSaveClicked);
    /// m_click.OnPressed += WeakRelay.For&lt;SettingsPage, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs&gt;(this, OnPressed);
    ///
    /// private static void OnSaveClicked (SettingsPage page, Gtk.Button sender) => page.Save();
    /// </code>
    /// <para>
    /// There is no matching -= to write when the object belongs to the owner, since the two go together. For an object that
    /// outlives the owner, keep what this returns and take it off with -=, or an empty handler stays behind on it.
    /// </para>
    /// <para>
    /// Something else has to hold the owner, since this doesn't. GTK holds a widget for as long as it is in a window. A page that
    /// is a plain class needs a field somewhere, or it can be collected while it still shows, and its handlers then do nothing.
    /// </para>
    /// <para>
    /// It isn't needed for a widget's handler on its own signals, which can be a plain instance method, or for a handler that only
    /// reaches what lives as long as the app does. A command bound through a BindingSet is let go when the set is disposed.
    /// </para>
    /// </remarks>
    public static class WeakRelay
    {
        /// <summary>A handler for a signal that carries nothing, such as a button's OnClicked</summary>
        public static GObject.SignalHandler<TSender> For<TOwner, TSender> (TOwner owner, Action<TOwner, TSender> handler)
            where TOwner : class
            where TSender : GObject.NativeObject, GObject.GTypeProvider
        {
            var relay = new Relay<TOwner, Action<TOwner, TSender>>(owner, handler);
            return relay.Run;
        }

        /// <summary>A handler for a signal that carries arguments</summary>
        public static GObject.SignalHandler<TSender, TArgs> For<TOwner, TSender, TArgs> (TOwner owner, Action<TOwner, TSender, TArgs> handler)
            where TOwner : class
            where TSender : GObject.NativeObject, GObject.GTypeProvider
            where TArgs : GObject.SignalArgs, new()
        {
            var relay = new Relay<TOwner, Action<TOwner, TSender, TArgs>>(owner, handler);
            return relay.Run;
        }

        /// <summary>A handler for a signal that carries arguments and wants an answer. Once the owner is gone the answer is the type's default.</summary>
        public static GObject.ReturningSignalHandler<TSender, TArgs, TReturn> For<TOwner, TSender, TArgs, TReturn> (TOwner owner, Func<TOwner, TSender, TArgs, TReturn> handler)
            where TOwner : class
            where TSender : GObject.NativeObject, GObject.GTypeProvider
            where TArgs : GObject.SignalArgs, new()
        {
            var relay = new Relay<TOwner, Func<TOwner, TSender, TArgs, TReturn>>(owner, handler);
            return relay.Run;
        }

        /// <summary>
        /// A handler for a C# event of a widget the owner holds, such as an AJut button's Clicked. GTK keeps that widget's C# half for as
        /// long as it is in the owner, and its events with it, so a plain handler there keeps the owner just as a signal's does.
        /// </summary>
        public static EventHandler<TArgs> ForEvent<TOwner, TArgs> (TOwner owner, Action<TOwner, TArgs> handler)
            where TOwner : class
        {
            var relay = new Relay<TOwner, Action<TOwner, TArgs>>(owner, handler);
            return relay.RunEvent;
        }

        // ===========[ Helper Methods ]===================================
        private static void Run<TOwner, TSender> (this Relay<TOwner, Action<TOwner, TSender>> relay, TSender sender, EventArgs e)
            where TOwner : class
        {
            if (relay.Owner.TryGetTarget(out TOwner owner))
            {
                relay.Handler(owner, sender);
            }
        }

        private static void Run<TOwner, TSender, TArgs> (this Relay<TOwner, Action<TOwner, TSender, TArgs>> relay, TSender sender, TArgs e)
            where TOwner : class
        {
            if (relay.Owner.TryGetTarget(out TOwner owner))
            {
                relay.Handler(owner, sender, e);
            }
        }

        private static void RunEvent<TOwner, TArgs> (this Relay<TOwner, Action<TOwner, TArgs>> relay, object sender, TArgs e)
            where TOwner : class
        {
            if (relay.Owner.TryGetTarget(out TOwner owner))
            {
                relay.Handler(owner, e);
            }
        }

        private static TReturn Run<TOwner, TSender, TArgs, TReturn> (this Relay<TOwner, Func<TOwner, TSender, TArgs, TReturn>> relay, TSender sender, TArgs e)
            where TOwner : class
        {
            return relay.Owner.TryGetTarget(out TOwner owner) ? relay.Handler(owner, sender, e) : default;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>All that the other object ends up holding: the owner, weakly, and a static method</summary>
        private sealed class Relay<TOwner, THandler>
            where TOwner : class
        {
            public Relay (TOwner owner, THandler handler)
            {
                this.Owner = new WeakReference<TOwner>(owner);
                this.Handler = handler;
            }

            public WeakReference<TOwner> Owner { get; }
            public THandler Handler { get; }
        }
    }
}
