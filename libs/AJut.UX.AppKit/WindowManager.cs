namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AppKit;
    using Foundation;

    // ===========[ WindowManager ]==============================================
    // AppKit's WindowManager: AJut.UX's WindowManagerBase, which keeps the activation order and decides when the root's
    // children show and hide, told about each tracked window through AppKit's window notifications. A window's activation
    // is it becoming the key window, and its deactivation is it resigning key. Notifications rather than the window's
    // delegate, so a tracked window keeps its delegate (a ThemedWindow is its own) and nothing here competes with it.
    //
    // What the Mac does differently from Windows, and so what this does and doesn't do:
    //  - Activating a Mac app brings every one of its windows forward, so there is no raising of children over other apps'
    //    windows to do, and raising after an activation only orders the window front within the app.
    //  - A window's theme is its appearance. One with no appearance of its own follows the app's (which AppThemeManager
    //    sets), so a child only needs the root's appearance when the root has one of its own, which ApplyTheme copies,
    //    and keeps copying as the root's changes.
    //  - RootActivationDeactivation hides the children (orders them out) once no tracked window is key, which is when the
    //    app goes to the background or another of its windows takes over, and shows them when the root is key again.
    //  - The children stay above the root in every style, as owned windows do on Windows, by window level (see
    //    ApplyChildLevel).
    //  - RootMinimizationRestoration follows the root into and out of the Dock.
    //  - Minimizing the root to the tray takes the children with it when the root is a ThemedWindow, which says when it happens. AppKit
    //    has no notification for a window being ordered out.
    //  - There are no global accelerators to hand out (WinUI3's GlobalAccelerators) and no commands to retarget (WPF's):
    //    the app's main menu and its key equivalents already reach whichever window is key, through the responder chain.
    //  - A Mac app keeps running when its root window closes, so a closed root ends the manager: its children close, and
    //    it lets go of every window, as Dispose does.
    //
    // Lifetime: every notification watch and the root's appearance watch are held here and disposed when their window
    //  stops being tracked, or on Dispose. Until then the notification center holds this manager, the same as a window's
    //  event holds the WinUI3 and WPF ones, so a manager is disposed when its app is done with it.
    /// <summary>
    /// Tracking and coordination of an AppKit root window and its child windows (tool windows, tearoffs): activation order
    /// for things like drop targeting, the root's appearance on each child, and showing and hiding the children with the
    /// root. The order and the show and hide rules are <see cref="WindowManagerBase{TWindow}"/>'s, shared with every stack.
    /// </summary>
    public class WindowManager : WindowManagerBase<NSWindow>
    {
        private readonly Dictionary<NSWindow, WindowWatch> m_windowWatches = new Dictionary<NSWindow, WindowWatch>();
        private NSObject m_rootMiniaturizeWatch;
        private NSObject m_rootDeminiaturizeWatch;
        private IDisposable m_rootAppearanceWatch;
        private NSObject m_appDidBecomeActiveWatch;
        private NSObject m_appDidResignActiveWatch;

        // Each child's level from before it was tracked, so it gets that back when it stops being tracked
        private readonly Dictionary<NSWindow, NSWindowLevel> m_childLevelsBeforeTracking = new Dictionary<NSWindow, NSWindowLevel>();

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>A manager with no root yet: call <see cref="WindowManagerBase{TWindow}.Setup"/> to give it one</summary>
        public WindowManager ()
        {
        }

        /// <summary>A manager built around <paramref name="root"/></summary>
        public WindowManager (NSWindow root)
        {
            this.Setup(root);
        }

        // ===========[ Events ]================================================
        private void OnWindowDidBecomeKey (object sender, NSNotificationEventArgs e)
        {
            if (e.Notification.Object is NSWindow window)
            {
                this.OnWindowActivated(window);
                this.ApplyTheme(window);
            }
        }

        private void OnWindowDidResignKey (object sender, NSNotificationEventArgs e)
        {
            if (e.Notification.Object is NSWindow window)
            {
                this.OnWindowDeactivated(window);
            }
        }

        private void OnWindowWillClose (object sender, NSNotificationEventArgs e)
        {
            if (e.Notification.Object is not NSWindow window)
            {
                return;
            }

            bool wasRoot = (window == this.Root);
            this.OnWindowClosed(window);
            if (wasRoot)
            {
                this.Dispose();
            }
        }

        private void OnRootDidMiniaturize (object sender, NSNotificationEventArgs e) => this.OnRootMinimized();
        private void OnRootDidDeminiaturize (object sender, NSNotificationEventArgs e) => this.OnRootRestored();

        private void OnRootIsMinimizedToTrayChanged (object sender, EventArgs e)
        {
            if (((ThemedWindow)sender).IsMinimizedToTray)
            {
                this.OnRootMinimizedToTray();
            }
            else
            {
                this.OnRootRestoredFromTray();
            }
        }

        // The children sit above the root only while the app is active (see ApplyChildLevel)
        private void OnAppActiveChanged (object sender, NSNotificationEventArgs e)
        {
            foreach (NSWindow window in this.Items)
            {
                this.ApplyChildLevel(window);
            }
        }

        private void OnRootAppearanceChanged (NSObservedChange change)
        {
            foreach (NSWindow window in this.Items)
            {
                this.ApplyTheme(window);
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Gives <paramref name="window"/> the root's appearance, so it is drawn light or dark as the root is. Called for
        /// each child as it is tracked and as it becomes key, and whenever the root's appearance changes. A root with no
        /// appearance of its own leaves the child following the app's, as the root does.
        /// </summary>
        public void ApplyTheme (NSWindow window)
        {
            if ((this.Root != null) && (window != null) && (window != this.Root))
            {
                window.Appearance = this.Root.Appearance;
            }
        }

        // ===========[ Toolkit Hooks ]=========================================
        protected override void SubscribeTo (NSWindow window)
        {
            m_windowWatches[window] = new WindowWatch(
                NSWindow.Notifications.ObserveDidBecomeKey(window, this.OnWindowDidBecomeKey),
                NSWindow.Notifications.ObserveDidResignKey(window, this.OnWindowDidResignKey),
                NSWindow.Notifications.ObserveWillClose(window, this.OnWindowWillClose)
            );
        }

        protected override void UnsubscribeFrom (NSWindow window)
        {
            if (m_windowWatches.Remove(window, out WindowWatch watch))
            {
                watch.Dispose();
            }
        }

        protected override void OnRootSetup (NSWindow root)
        {
            m_rootMiniaturizeWatch = NSWindow.Notifications.ObserveDidMiniaturize(root, this.OnRootDidMiniaturize);
            m_rootDeminiaturizeWatch = NSWindow.Notifications.ObserveDidDeminiaturize(root, this.OnRootDidDeminiaturize);
            m_rootAppearanceWatch = root.AddObserver("appearance", NSKeyValueObservingOptions.New, this.OnRootAppearanceChanged);
            m_appDidBecomeActiveWatch = NSApplication.Notifications.ObserveDidBecomeActive(this.OnAppActiveChanged);
            m_appDidResignActiveWatch = NSApplication.Notifications.ObserveDidResignActive(this.OnAppActiveChanged);
            if (root is ThemedWindow themedRoot)
            {
                themedRoot.IsMinimizedToTrayChanged += this.OnRootIsMinimizedToTrayChanged;
            }
        }

        protected override void OnRootTeardown (NSWindow root)
        {
            m_rootMiniaturizeWatch?.Dispose();
            m_rootMiniaturizeWatch = null;
            m_rootDeminiaturizeWatch?.Dispose();
            m_rootDeminiaturizeWatch = null;
            m_rootAppearanceWatch?.Dispose();
            m_rootAppearanceWatch = null;
            m_appDidBecomeActiveWatch?.Dispose();
            m_appDidBecomeActiveWatch = null;
            m_appDidResignActiveWatch?.Dispose();
            m_appDidResignActiveWatch = null;
            if (root is ThemedWindow themedRoot)
            {
                themedRoot.IsMinimizedToTrayChanged -= this.OnRootIsMinimizedToTrayChanged;
            }
        }

        protected override void OnChildTracked (NSWindow window)
        {
            this.ApplyTheme(window);
            m_childLevelsBeforeTracking[window] = window.Level;
            this.ApplyChildLevel(window);
        }

        protected override void OnStoppedTracking (NSWindow window)
        {
            if (m_childLevelsBeforeTracking.Remove(window, out NSWindowLevel levelBefore))
            {
                window.Level = levelBefore;
            }
        }

        protected override void PresentWindow (NSWindow window) => window.MakeKeyAndOrderFront(null);

        // A window that just became key is already in front; this keeps the order when the base raises the root over the
        //  children it just showed.
        //
        // The children stay above the root, as owned windows stay above their owner on Windows. There, raising the root
        //  can't cover its children; here they are ordinary windows, and the root raised over them hid them behind it: in
        //  RootActivationDeactivation, coming back to the app by clicking the root showed the hidden children and then put
        //  the root over them. So raising the root raises its visible children back over it, each just above the root,
        //  front most child first, which leaves them in their activation order. Clicking the root comes through here too
        //  (the base raises a window as it activates), so the children come back up over it. While the app is active their
        //  level keeps them above the root anyway (see ApplyChildLevel); this keeps them in their activation order.
        protected override void RaiseToFront (NSWindow window)
        {
            if (!window.IsVisible)
            {
                return;
            }

            window.OrderFront(null);
            if (window != this.Root)
            {
                return;
            }

            this.RaiseChildrenOverRoot();
        }

        protected override void ShowWindow (NSWindow window) => window.OrderFront(null);
        protected override void HideWindow (NSWindow window) => window.OrderOut(null);
        protected override void CloseWindow (NSWindow window) => window.Close();

        // A miniaturized window is in the Dock, not on screen
        protected override bool IsWindowVisible (NSWindow window) => window.IsVisible && !window.IsMiniaturized;

        // One window resigns key before the next becomes key, so the check waits for the next pass of the main run loop
        protected override void RunAfterActivationSettles (Action action) => NSApplication.SharedApplication.BeginInvokeOnMainThread(action);

        // ===========[ Helper Methods ]========================================
        // Window levels are layers: the window server draws every window of a higher level above every window of a lower
        //  one, whatever order they are clicked in. While the app is active each child sits one level above the root, so
        //  nothing can bring the root over it. Ordering alone can't hold that: AppKit orders a window front on every click
        //  in it, and only says so when the click changes which window is key, so a click on a dropdown or a scroll bar
        //  in a root that was already key covered the children, and raising them after the fact showed the root flash in
        //  front first. A child window (addChildWindow) would stay above natively, but it moves with its parent.
        //
        // While the app is in the background each child goes back to the root's level, so it doesn't float over other
        //  apps' windows. The cost: while the app is active the children sit above all of its ordinary windows, not only
        //  the root, where an owned window on Windows is above only its owner. Menus, sheets, alerts and open and save
        //  panels are higher levels, so they still come above the children.
        private void ApplyChildLevel (NSWindow window)
        {
            NSWindow root = this.Root;
            if ((root == null) || (window == root))
            {
                return;
            }

            long rootLevel = (long)root.Level;
            window.Level = (NSWindowLevel)(NSApplication.SharedApplication.Active ? rootLevel + 1 : rootLevel);
        }

        // Each visible child just above the root, front most child first, which leaves them in their activation order
        private void RaiseChildrenOverRoot ()
        {
            NSWindow root = this.Root;
            if ((root == null) || !this.IsWindowVisible(root))
            {
                return;
            }

            nint rootNumber = root.WindowNumber;
            foreach (NSWindow child in this.Items)
            {
                if ((child != root) && this.IsWindowVisible(child))
                {
                    child.OrderWindow(NSWindowOrderingMode.Above, rootNumber);
                }
            }
        }

        // ===========[ Subclasses/structs ]====================================
        // The notification watches on one tracked window, disposed together when it stops being tracked
        private sealed class WindowWatch : IDisposable
        {
            private readonly NSObject[] m_watches;

            public WindowWatch (params NSObject[] watches)
            {
                m_watches = watches;
            }

            public void Dispose ()
            {
                foreach (NSObject watch in m_watches)
                {
                    watch.Dispose();
                }
            }
        }
    }
}
