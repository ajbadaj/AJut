namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Docking;

    // ===========[ WindowManager ]==============================================
    // GTK's WindowManager: AJut.UX's WindowManagerBase, which keeps the activation order and decides when the root's children
    // show and hide, told about each tracked window through GTK's own signals.
    //
    // What a Linux desktop does differently, and so what this does and doesn't do:
    //  - The children stay above the root, as owned windows do on Windows, by being transient for it (SetTransientFor). The
    //    window manager or compositor does the rest, so there are no levels or raising to look after. A desktop also leaves
    //    transient windows out of its task bar, and most minimize them along with the root by themselves.
    //  - An app may only ask for a window to be brought forward (Present). A desktop can answer by marking it as wanting
    //    attention instead.
    //  - X11 forgets where a hidden window was, so a child is put back where it was as it is shown again. On Wayland the
    //    compositor places it, and an app has no say.
    //  - RootMinimizationRestoration needs to be told the root was minimized, and Wayland does not say. The children still
    //    go with the root there on a desktop that minimizes transient windows with it.
    //  - Dark or light and the palette are one choice for the whole app, so there is no theme to hand to a child.
    //
    // Lifetime: a tracked window does not keep its manager, so hold on to the manager for as long as it is wanted, and
    //  dispose it when done with it.
    /// <summary>
    /// Tracking and coordination of a GTK root window and its child windows (tool windows, tearoffs): activation order, for
    /// things like drop targeting, and showing and hiding the children with the root. The order and the show and hide rules are
    /// <see cref="WindowManagerBase{TWindow}"/>'s, shared with every stack.
    /// </summary>
    public class WindowManager : WindowManagerBase<Gtk.Window>
    {
        private readonly Dictionary<Gtk.Window, WindowWatch> m_windowWatches = new Dictionary<Gtk.Window, WindowWatch>();
        private readonly Dictionary<Gtk.Window, DockPoint> m_placesBeforeHiding = new Dictionary<Gtk.Window, DockPoint>();
        private RootWatch m_rootWatch;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>A manager with no root yet: call <see cref="WindowManagerBase{TWindow}.Setup"/> to give it one</summary>
        public WindowManager ()
        {
        }

        /// <summary>A manager built around <paramref name="root"/></summary>
        public WindowManager (Gtk.Window root)
        {
            this.Setup(root);
        }

        // ===========[ Events ]================================================
        private static void OnWindowPropertyChanged (WindowManager self, GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            if (e.Pspec.GetName() != "is-active")
            {
                return;
            }

            var window = (Gtk.Window)sender;
            if (window.GetIsActive())
            {
                self.OnWindowActivated(window);
            }
            else
            {
                self.OnWindowDeactivated(window);
            }
        }

        // A window gives up its surface when it closes, however it was closed, and not when it is only hidden
        private static void OnWindowUnrealized (WindowManager self, Gtk.Widget sender)
        {
            var window = (Gtk.Window)sender;
            bool wasRoot = window == self.Root;
            self.OnWindowClosed(window);
            if (wasRoot)
            {
                self.Dispose();
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>Told each window this hides, and where on the screen it was, where that can be known</summary>
        internal Action<Gtk.Window, DockPoint> WindowHidden { get; set; }

        // ===========[ Toolkit Hooks ]=========================================
        protected override void SubscribeTo (Gtk.Window window) => m_windowWatches[window] = new WindowWatch(this, window);

        protected override void UnsubscribeFrom (Gtk.Window window)
        {
            if (m_windowWatches.Remove(window, out WindowWatch watch))
            {
                watch.Dispose();
            }
        }

        protected override void OnRootSetup (Gtk.Window root) => m_rootWatch = new RootWatch(this, root);

        protected override void OnRootTeardown (Gtk.Window root)
        {
            m_rootWatch?.Dispose();
            m_rootWatch = null;
        }

        protected override void OnChildTracked (Gtk.Window window)
        {
            m_windowWatches[window].TransientForBefore = window.GetTransientFor();
            window.SetTransientFor(this.Root);
        }

        protected override void PresentWindow (Gtk.Window window)
        {
            window.Present();
            this.PutBack(window);
        }

        // The desktop has already brought forward a window the user made active, or left it where it is if they have it set that way.
        //  This is for the root losing its place to the children it has just shown.
        protected override void RaiseToFront (Gtk.Window window)
        {
            if (window.GetVisible() && !window.GetIsActive())
            {
                window.Present();
            }
        }

        protected override void ShowWindow (Gtk.Window window)
        {
            window.SetVisible(true);
            this.PutBack(window);
        }

        protected override void HideWindow (Gtk.Window window)
        {
            if (WindowPlacement.Current.TryGetPosition(window, out DockPoint place))
            {
                m_placesBeforeHiding[window] = place;
                this.WindowHidden?.Invoke(window, place);
            }

            window.SetVisible(false);
        }

        // Destroy, where Close asks the window first
        protected override void CloseWindow (Gtk.Window window) => window.Destroy();

        protected override bool IsWindowVisible (Gtk.Window window) => window.GetVisible() && !IsMinimized(window);

        // One window hears it is no longer active before the next hears that it is. The two come from the desktop one after the other,
        //  so the next pass of the main loop can fall between them, and this gives the second time to arrive.
        protected override void RunAfterActivationSettles (Action action)
        {
            const uint kSettleMilliseconds = 50;
            GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, kSettleMilliseconds, _Run);

            bool _Run ()
            {
                // An exception let out of a timeout ends the app
                try
                {
                    action();
                }
                catch (Exception exc)
                {
                    Logger.LogError("[WindowManager] Could not follow a change of active window", exc);
                }

                return GLib.Constants.SOURCE_REMOVE;
            }
        }

        // ===========[ Helper Methods ]========================================
        private void PutBack (Gtk.Window window)
        {
            if (m_placesBeforeHiding.Remove(window, out DockPoint place))
            {
                WindowPlacement.Current.Move(window, place);
            }
        }

        private static bool IsMinimized (Gtk.Window window)
        {
            return (window.GetSurface() is Gdk.Toplevel toplevel) && ((toplevel.GetState() & Gdk.ToplevelState.Minimized) != 0);
        }

        // ===========[ Subclasses/structs ]====================================
        // The handlers on one tracked window. They hold the manager weakly: GirCore keeps what a handler held for as long as the window
        //  lives, even once it is taken off.
        private sealed class WindowWatch : IDisposable
        {
            private readonly WindowManager m_owner;
            private readonly Gtk.Window m_window;
            private readonly GObject.SignalHandler<GObject.Object, GObject.Object.NotifySignalArgs> m_propertyChanged;
            private readonly GObject.SignalHandler<Gtk.Widget> m_unrealized;
            private bool m_wasChild;
            private Gtk.Window m_transientForBefore;

            public WindowWatch (WindowManager owner, Gtk.Window window)
            {
                m_owner = owner;
                m_window = window;
                m_propertyChanged = WeakRelay.For<WindowManager, GObject.Object, GObject.Object.NotifySignalArgs>(owner, OnWindowPropertyChanged);
                m_unrealized = WeakRelay.For<WindowManager, Gtk.Widget>(owner, OnWindowUnrealized);
                window.OnNotify += m_propertyChanged;
                window.OnUnrealize += m_unrealized;
            }

            /// <summary>What a child was transient for before it was tracked, which it gets back when it stops being tracked</summary>
            public Gtk.Window TransientForBefore
            {
                set
                {
                    m_wasChild = true;
                    m_transientForBefore = value;
                }
            }

            public void Dispose ()
            {
                m_window.OnNotify -= m_propertyChanged;
                m_window.OnUnrealize -= m_unrealized;
                m_owner.m_placesBeforeHiding.Remove(m_window);
                if (m_wasChild)
                {
                    m_window.SetTransientFor(m_transientForBefore);
                    m_transientForBefore = null;
                }
            }
        }

        // Hears the root minimized and restored. That is its surface's state, and it has no surface until it is first shown.
        private sealed class RootWatch : IDisposable
        {
            private readonly WindowManager m_owner;
            private readonly Gtk.Window m_root;
            private readonly GObject.SignalHandler<Gtk.Widget> m_realized;
            private readonly GObject.SignalHandler<GObject.Object, GObject.Object.NotifySignalArgs> m_surfaceChanged;
            private Gdk.Surface m_surface;
            private bool m_isMinimized;

            public RootWatch (WindowManager owner, Gtk.Window root)
            {
                m_owner = owner;
                m_root = root;
                m_realized = WeakRelay.For<RootWatch, Gtk.Widget>(this, OnRealized);
                m_surfaceChanged = WeakRelay.For<RootWatch, GObject.Object, GObject.Object.NotifySignalArgs>(this, OnSurfaceChanged);
                root.OnRealize += m_realized;
                this.WatchSurface(root.GetSurface());
            }

            public void Dispose ()
            {
                m_root.OnRealize -= m_realized;
                this.WatchSurface(null);
            }

            private static void OnRealized (RootWatch self, Gtk.Widget sender) => self.WatchSurface(self.m_root.GetSurface());

            private static void OnSurfaceChanged (RootWatch self, GObject.Object sender, GObject.Object.NotifySignalArgs e)
            {
                if (e.Pspec.GetName() != "state")
                {
                    return;
                }

                bool isMinimized = IsMinimized(self.m_root);
                if (isMinimized == self.m_isMinimized)
                {
                    return;
                }

                self.m_isMinimized = isMinimized;
                if (isMinimized)
                {
                    self.m_owner.OnRootMinimized();
                }
                else
                {
                    self.m_owner.OnRootRestored();
                }
            }

            private void WatchSurface (Gdk.Surface surface)
            {
                if (m_surface != null)
                {
                    m_surface.OnNotify -= m_surfaceChanged;
                }

                m_surface = surface;
                if (m_surface != null)
                {
                    m_surface.OnNotify += m_surfaceChanged;
                }
            }
        }
    }
}
