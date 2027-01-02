// eChildWindowDisplayCoordinationStyle moved to AJut.UX, in the same namespace, so every stack's WindowManager and the
// rules they share use one. This forwards anything built against it here to where it is now.
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(AJut.UX.eChildWindowDisplayCoordinationStyle))]

namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.InteropServices;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Input;

    /// <summary>
    /// Advanced tracking and coordination of windows, to be used in conjunction with a main window (ie main window and tools windows). One of the main functions
    /// of the WindowManager is to preserve activation order, which can be useful for drop targeting. It also keeps each child window on the root's theme, and
    /// makes the <see cref="GlobalAccelerators"/> work in every child window.
    /// </summary>
    /// <remarks>
    /// The order and the showing and hiding of child windows are <see cref="WindowManagerBase{TWindow}"/>'s, shared with every stack; this class reports
    /// WinUI3's window events to it, and adds what only WinUI3 needs: the root's theme on each child, and the global accelerators.
    /// </remarks>
    /// <example>
    /// ===[ Window Order Tracking ]===
    /// If you want to have a fast cursor based action (like drop preview) that allows you to know which of several windows (who are potentially overlapping), you
    /// might be over, then you need window order tracking and to go from beginning to end.
    /// </example>
    public class WindowManager : WindowManagerBase<Window>
    {
        private GivenAccelerators m_givenAccelerators;
        private FrameworkElement m_rootElement;

        // ===========[ Events ]================================================
        // WinUI3 reports both activation and deactivation through Activated. The root's content may not exist yet when Setup
        //  runs (before InitializeComponent), so each root activation tries again to capture it for theme tracking.
        private void Window_Activated (object sender, WindowActivatedEventArgs e)
        {
            if (sender is not Window window)
            {
                return;
            }

            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                this.OnWindowDeactivated(window);
                return;
            }

            if (window == this.Root)
            {
                this.TryInitRootElement();
            }

            this.OnWindowActivated(window);
            this.ApplyTheme(window);
            if (window != this.Root)
            {
                this.QueueMovingAccelerators(window.DispatcherQueue);
            }
        }

        private void Window_OnClosed (object sender, WindowEventArgs e)
        {
            this.OnWindowClosed((Window)sender);
        }

        private void OnRootVisibilityChanged (object sender, WindowVisibilityChangedEventArgs e)
        {
            if (e.Visible)
            {
                this.OnRootRestoredFromTray();
                this.OnRootRestored();
            }
            else if (this.Root.IsMinimizedToTray())
            {
                this.OnRootMinimizedToTray();
            }
            else
            {
                this.OnRootMinimized();
            }
        }

        private void OnRootThemeChanged (FrameworkElement sender, object args)
        {
            if (m_rootElement == null)
            {
                return;
            }

            foreach (Window window in this.Items)
            {
                this.ApplyTheme(window);
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// Keyboard accelerators that work in whichever tracked child window is active. They are the app's own objects, so
        /// <see cref="KeyboardAccelerator.Invoked"/> is raised by the accelerator put here, and a change to its key, modifiers or
        /// <see cref="KeyboardAccelerator.IsEnabled"/> counts at once in every window. An accelerator added to or removed from this
        /// list, or new content set on a window, counts from the next time a child window is activated.
        /// </summary>
        /// <remarks>
        /// An accelerator can be on one element at a time, so one that is also on an element of the app's own stays there, and no
        /// child window gets it. The root window isn't given them: an app that wants the same keys there puts accelerators of its
        /// own on the root's content.
        /// </remarks>
        public List<KeyboardAccelerator> GlobalAccelerators { get; } = new List<KeyboardAccelerator>();

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Puts <paramref name="window"/> on the root window's theme (the root's own theme is the app's to set). Called for each
        /// child as it is tracked, as it activates, and whenever the root's theme changes.
        /// </summary>
        public void ApplyTheme (Window window)
        {
            this.TryInitRootElement();
            if (m_rootElement != null && window != this.Root && window.Content is FrameworkElement windowRoot)
            {
                windowRoot.RequestedTheme = m_rootElement.ActualTheme;
            }
        }

        // ===========[ Toolkit Hooks ]=========================================
        protected override void SubscribeTo (Window window)
        {
            window.Activated += this.Window_Activated;
            window.Closed += this.Window_OnClosed;
        }

        protected override void UnsubscribeFrom (Window window)
        {
            window.Closed -= this.Window_OnClosed;
            window.Activated -= this.Window_Activated;
        }

        protected override void OnRootSetup (Window root)
        {
            root.VisibilityChanged += this.OnRootVisibilityChanged;

            // Captured now if the root's content is already there; otherwise the root's first activation tries again
            this.TryInitRootElement();
        }

        protected override void OnRootTeardown (Window root)
        {
            root.VisibilityChanged -= this.OnRootVisibilityChanged;
        }

        protected override void OnDisposed ()
        {
            if (m_rootElement != null)
            {
                m_rootElement.ActualThemeChanged -= this.OnRootThemeChanged;
                m_rootElement = null;
            }
        }

        protected override void OnChildTracked (Window window)
        {
            this.ApplyTheme(window);
            this.QueueMovingAccelerators(window.DispatcherQueue);
        }

        // The window may have closed already: disposing after the root window has closed stops tracking the root again. A closed
        //  WinUI3 window throws when asked for its Content (COMException 0x800710DD), so the accelerators come off the content
        //  they were given to, and the window isn't asked.
        protected override void OnStoppedTracking (Window window)
        {
            if (m_givenAccelerators?.Window == window)
            {
                this.TakeAcceleratorsBack();
            }
        }

        protected override void PresentWindow (Window window)
        {
            if (!window.AppWindow.IsVisible)
            {
                window.AppWindow.Show();
            }

            window.BringToFront();

            // Giving focus is also what makes this the active window, so the element that has it already is given it again
            object focused = GetFocusedElement(window);
            if (focused is UIElement focusedElement)
            {
                focusedElement.Focus(focusedElement.FocusState == FocusState.Unfocused ? FocusState.Programmatic : focusedElement.FocusState);
            }
            else if (focused == null)
            {
                window.Content?.Focus(FocusState.Programmatic);
            }
        }

        protected override void RaiseToFront (Window window) => window.BringToFront();

        // A window keeps its focused element while another one is active, and gets it back as it activates. Focusing the
        //  content then would move it to the first thing in the window that can take it, off the control being typed in.
        protected override void FocusWindow (Window window)
        {
            if (GetFocusedElement(window) == null)
            {
                window.Content?.Focus(FocusState.Programmatic);
            }
        }

        // WindowXT's Show restores a minimized window, and its Hide minimizes, so a minimized window counts as hidden
        protected override void ShowWindow (Window window) => window.Show();
        protected override void HideWindow (Window window) => window.Hide();
        protected override void CloseWindow (Window window) => window.Close();
        protected override bool IsWindowVisible (Window window) => window.AppWindow.IsVisible && (window.GetWindowState() != eWindowState.Minimized);

        // A minimized window still has its taskbar button, so it is hidden as well, and comes back minimized
        protected override bool MinimizeWindowToTray (Window window)
        {
            if (!window.AppWindow.IsVisible)
            {
                return false;
            }

            window.AppWindow.Hide();
            return true;
        }

        protected override void RestoreWindowFromTray (Window window) => window.AppWindow.Show(false);

        // Deactivating one window comes before activating the next, so the check waits for the dispatcher to get past both
        protected override void RunAfterActivationSettles (Action action)
        {
            this.Root?.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, new DispatcherQueueHandler(action));
        }

        // ===========[ Helper Methods ]========================================
        // Null for a window whose content isn't loaded, or where nothing has had focus yet
        private static object GetFocusedElement (Window window)
        {
            XamlRoot xamlRoot = window.Content?.XamlRoot;
            return xamlRoot == null ? null : FocusManager.GetFocusedElement(xamlRoot);
        }

        private void TryInitRootElement ()
        {
            if (m_rootElement == null && this.Root?.Content is FrameworkElement rootElement)
            {
                m_rootElement = rootElement;
                m_rootElement.ActualThemeChanged += this.OnRootThemeChanged;
            }
        }

        // WinUI3 lets an accelerator be on one element at a time, and there is no copying one for each window: only the
        //  accelerator the app made can raise the Invoked the app subscribed to. Only the active window gets keys, though, so
        //  the app's own accelerators go to each child window as it becomes active.
        // The move waits for the dispatcher because an accelerator's Invoked handler may well be what opened or activated the
        //  window, and moving them from inside it would change the accelerators WinUI3 is going through at the time. It also
        //  lets Track finish bringing the window to the front first.
        private void QueueMovingAccelerators (DispatcherQueue dispatcher)
        {
            dispatcher.TryEnqueue(DispatcherQueuePriority.High, this.MoveAcceleratorsToActiveChild);
        }

        private void MoveAcceleratorsToActiveChild ()
        {
            // Which window is active is asked now, since it may have changed while this waited, and tracking a window doesn't
            //  always make it the active one. With no child active they stay where they are, and the next one to be activated
            //  gets them.
            nint active = NativeMethods.GetActiveWindow();
            Window window = this.Items.FirstOrDefault(w => w != this.Root && w.GetHWND() == active);
            if (window == null)
            {
                return;
            }

            this.TakeAcceleratorsBack();
            if (window.Content is not UIElement content)
            {
                return;
            }

            // Only the ones that go on are remembered, so an accelerator the app put on this same content is never taken off it
            var given = new List<KeyboardAccelerator>();
            m_givenAccelerators = new GivenAccelerators(window, content, given);
            foreach (KeyboardAccelerator accelerator in this.GlobalAccelerators.Where(a => a != null).ToList())
            {
                try
                {
                    content.KeyboardAccelerators.Add(accelerator);
                    given.Add(accelerator);
                }
                catch (COMException exc)
                {
                    // Nothing on an accelerator tells that it is on an element already; adding it is the only way to find out.
                    //  This runs from the dispatcher, with no caller to catch it, and the other accelerators can still go on.
                    Logger.LogError($"The global accelerator for {accelerator.Modifiers} {accelerator.Key} is on another element, so it only works there", exc);
                }
            }
        }

        private void TakeAcceleratorsBack ()
        {
            if (m_givenAccelerators != null)
            {
                m_givenAccelerators.Content.KeyboardAccelerators.RemoveEach(m_givenAccelerators.Accelerators);
                m_givenAccelerators = null;
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>The child window that has the global accelerators, the content they went on, and which ones they were</summary>
        private sealed record GivenAccelerators (Window Window, UIElement Content, List<KeyboardAccelerator> Accelerators);

        private static class NativeMethods
        {
            /// <summary>The active window of the calling thread, or 0 while another app has the foreground</summary>
            [DllImport("user32.dll")]
            public static extern nint GetActiveWindow ();
        }
    }
}
