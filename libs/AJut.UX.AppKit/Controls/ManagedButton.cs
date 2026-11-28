namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AppKit;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;

    // ===========[ ManagedButton ]==============================================
    // The base for AJut's AppKit buttons that draw themselves: it tracks which of the four
    // eManagedButtonState states the button is in, and redraws when that changes. Derived
    // buttons only draw for CurrentState.
    //
    // The state lives on AJut.UX's ManagedButtonLookState, the state machine every AJut button
    // shares. The button keeps three facts (enabled, pointer over, pressed) and writes all three
    // to it after every mouse event, enabled change, move into a window, and the app going or
    // coming back, so a missed event cannot leave a look behind: the next one re-reads them all.
    //
    // It takes a click the usual Mac way: press, drag off to cancel, release inside to activate.
    // Space or Return activates it when it has keyboard focus. Activating fires the standard
    // NSControl target-action (Activated in C#), so BindingSet.BindCommand works on any of them.
    //
    // Hover is tracked only while the app is active, which is how stock Mac buttons behave.
    // Mouse dragged and mouse up go to the view that took the mouse down, so a press is tracked
    // across all three without capturing anything. A subclass that takes hits on only part of
    // itself (a custom shape) says where through ContainsHitPoint, and hover, drags and the
    // release all follow it.
    //
    // With IsRepeating set, holding the button down activates it straight away, again after a
    // short delay, then steadily until it is released: a repeat button. Dragging off it pauses
    // the repeats, and dragging back resumes them at the interval; letting go off it activates
    // nothing. Holding Space repeats the same way. The timing is AJut.UX's RepeatClickSchedule,
    // which every stack's repeat button shares, with AppKit's own timing once RunOnetimeSetup
    // has run (ApplicationUtilities.SetPlatformDefaults).
    //
    // Every activation goes through OnClick, so a subclass can act on a click (a toggle flipping)
    // before the action is sent.
    //
    // A custom NSControl with no cell is not an accessibility element by default, so VoiceOver
    // would skip it. Each ManagedButton reports itself as a button, enabled or not, labeled with
    // whatever AccessibilityLabel was set to, else the text it draws (DefaultAccessibilityLabel),
    // else its tooltip, and VoiceOver's press activates it the same way a click does.
    public abstract class ManagedButton : NSControl
    {
        private const string kSpace = " ";
        private const string kReturn = "\r";

        private readonly RepeatClickSchedule m_repeatSchedule = new RepeatClickSchedule();
        private readonly ManagedButtonLookState m_looks = new ManagedButtonLookState();
        private NSTimer m_repeatTimer;
        private bool m_isPointerOver;
        private bool m_isPressed;
        private bool m_isSpaceHeld;

        // ===========[ Setup/Construction/Teardown ]===========================
        protected ManagedButton ()
        {
            this.Enabled = true;

            // One tracking area for the button's whole life, never rebuilt. With InVisibleRect, AppKit keeps the area in
            // step with the button's visible rect by itself (the rect given here is ignored), through moves, resizes, and
            // scrolling. Rebuilding an area in UpdateTrackingAreas is the pattern for one with a fixed rect, and it is
            // wrong for this one: AppKit calls UpdateTrackingAreas whenever the visible rect changes, a removed area gets
            // no MouseExited, and a new area made with the pointer outside it only reports the pointer coming in. That is
            // how a button that a scroll slid out from under a still pointer could keep its pointer-over look, never
            // hearing that the pointer left. ThemedWindow's caption button watcher makes its area once the same way.
            // MouseMoved is asked for too, so a button that takes hits on only part of itself (ContainsHitPoint) shows
            // its pointer-over look only over that part.
            // https://developer.apple.com/documentation/appkit/nstrackingarea
            this.AddTrackingArea(new NSTrackingArea(
                CGRect.Empty,
                NSTrackingAreaOptions.MouseEnteredAndExited | NSTrackingAreaOptions.MouseMoved | NSTrackingAreaOptions.ActiveInActiveApp | NSTrackingAreaOptions.InVisibleRect,
                this,
                null
            ));
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls: the native button keeps the tracking area it has.
        /// None of its managed state survives a dispose, so a call that needs that state can still fail: dispose it only
        /// once AppKit is done with it.
        /// </summary>
        protected ManagedButton (NativeHandle handle) : base(handle)
        {
        }

        protected override void Dispose (bool disposing)
        {
            if (disposing)
            {
                this.StopRepeating();
                AppWatch.Remove(this);
            }

            base.Dispose(disposing);
        }

        // ===========[ Events ]================================================
        // Each tick is a one shot timer for whatever the schedule says comes next: the delay, then the interval
        private void OnRepeatTick (NSTimer timer)
        {
            m_repeatTimer = null;
            if (!this.Enabled)
            {
                m_repeatSchedule.Release();
            }

            if (m_repeatSchedule.OnTimerElapsed())
            {
                this.OnClick();
            }

            this.ScheduleRepeatTick();
        }

        // The app going to the background takes the mouse with it: the release of a press lands in another app, so the press
        //  is dropped here, a held repeat stops, and hover goes too (the tracking area only works while the app is active)
        private void OnAppResignedActive ()
        {
            this.CancelPress();
            this.RefreshPointerOver();
        }

        // Coming back may find the pointer anywhere
        private void OnAppBecameActive ()
        {
            this.RefreshPointerOver();
        }

        // A window that stops being key stops getting key events, so a held Space would never see its key up
        private void OnWindowResignedKey ()
        {
            if (m_isSpaceHeld)
            {
                m_isSpaceHeld = false;
                this.StopRepeating();
                this.RefreshLooks();
            }
        }

        // ===========[ Properties ]============================================
        public override bool IsFlipped => true;
        public override bool AcceptsFirstResponder () => this.Enabled;
        public override bool AcceptsFirstMouse (NSEvent theEvent) => true;

        /// <summary>Activates on press and keeps activating while held, like a stepper arrow, instead of once on release</summary>
        public bool IsRepeating { get; set; }

        /// <summary>
        /// With <see cref="IsRepeating"/>, how long a held button waits after its first activation before it repeats. Until
        /// one is set it follows the shared default (<see cref="RepeatClickSchedule.DefaultDelay"/>), which is AppKit's own
        /// timing once RunOnetimeSetup has run.
        /// </summary>
        public TimeSpan RepeatDelay
        {
            get => m_repeatSchedule.Delay ?? RepeatClickSchedule.DefaultDelay;
            set => m_repeatSchedule.Delay = value;
        }

        /// <summary>
        /// With <see cref="IsRepeating"/>, how often a held button activates once it is repeating. Until one is set it
        /// follows the shared default (<see cref="RepeatClickSchedule.DefaultInterval"/>).
        /// </summary>
        public TimeSpan RepeatInterval
        {
            get => m_repeatSchedule.Interval ?? RepeatClickSchedule.DefaultInterval;
            set => m_repeatSchedule.Interval = value;
        }

        /// <summary>
        /// The state the button is drawn in right now. A subclass can override it to draw one fixed state, which is how
        /// a theme preview shows pointer over and pressed with no pointer; clicks are still tracked as usual.
        /// </summary>
        public virtual eManagedButtonState CurrentState => m_looks.State;

        public override bool Enabled
        {
            get => base.Enabled;
            set
            {
                base.Enabled = value;
                if (!value)
                {
                    m_isPressed = false;
                    m_isSpaceHeld = false;
                    this.StopRepeating();
                }

                this.RefreshLooks();
                this.NeedsDisplay = true;
            }
        }

        // The focus ring follows the button's bounds, which is also its hit area
        public override CGRect FocusRingMaskBounds => this.Bounds;

        public override bool AccessibilityElement => true;
        public override string AccessibilityRole => NSAccessibilityRoles.ButtonRole;
        public override bool AccessibilityEnabled => this.Enabled;

        /// <summary>The label VoiceOver reads: whatever was set, else the text the button draws, else its tooltip</summary>
        public override string AccessibilityLabel
        {
            get
            {
                string label = base.AccessibilityLabel;
                if (String.IsNullOrEmpty(label))
                {
                    label = this.DefaultAccessibilityLabel;
                }

                return String.IsNullOrEmpty(label) ? this.ToolTip : label;
            }
            set => base.AccessibilityLabel = value;
        }

        /// <summary>The text the button draws, if any, which names it to VoiceOver when no AccessibilityLabel is set</summary>
        protected virtual string DefaultAccessibilityLabel => null;

        /// <summary>The button's own delay, or null while it follows the shared default</summary>
        internal TimeSpan? OwnRepeatDelay
        {
            get => m_repeatSchedule.Delay;
            set => m_repeatSchedule.Delay = value;
        }

        /// <summary>The button's own interval, or null while it follows the shared default</summary>
        internal TimeSpan? OwnRepeatInterval
        {
            get => m_repeatSchedule.Interval;
            set => m_repeatSchedule.Interval = value;
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Activates the button as a click does, firing its action</summary>
        public override void PerformClick (NSObject sender)
        {
            if (this.Enabled)
            {
                this.OnClick();
            }
        }

        /// <summary>VoiceOver's press, which activates the button the way a click does</summary>
        public override bool AccessibilityPerformPress ()
        {
            if (!this.Enabled)
            {
                return false;
            }

            this.PerformClick(this);
            return true;
        }

        public override void MouseEntered (NSEvent theEvent) => this.SetPointerOver(this.IsInside(theEvent));
        public override void MouseMoved (NSEvent theEvent) => this.SetPointerOver(this.IsInside(theEvent));
        public override void MouseExited (NSEvent theEvent) => this.SetPointerOver(false);

        public override void MouseDown (NSEvent theEvent)
        {
            if (!this.Enabled)
            {
                return;
            }

            this.SetPressed(true);
            if (this.IsRepeating)
            {
                this.BeginRepeatHold();
            }
        }

        public override void MouseDragged (NSEvent theEvent)
        {
            if (!this.Enabled)
            {
                return;
            }

            bool isInside = this.IsInside(theEvent);
            this.SetPressed(isInside);
            if (this.IsRepeating && m_repeatSchedule.IsHeld && (isInside == m_repeatSchedule.IsPaused))
            {
                if (isInside)
                {
                    m_repeatSchedule.Resume();
                }
                else
                {
                    m_repeatSchedule.Pause();
                }

                this.ScheduleRepeatTick();
            }
        }

        public override void MouseUp (NSEvent theEvent)
        {
            bool wasPressed = m_isPressed;
            this.SetPressed(false);
            if (this.IsRepeating)
            {
                // The repeats were the clicks, so the release is only the end of them
                this.StopRepeating();
                return;
            }

            if (wasPressed && this.Enabled && this.IsInside(theEvent))
            {
                this.OnClick();
            }
        }

        public override void KeyDown (NSEvent theEvent)
        {
            string characters = theEvent.Characters;
            bool isActivationKey = (characters == kSpace) || (characters == kReturn);

            // A held key sends more key downs of its own; the press is the first one only, or a held Space would flip a
            //  focused toggle many times a second. A repeat button's own schedule does the repeating.
            if (this.Enabled && isActivationKey && theEvent.IsARepeat)
            {
                return;
            }

            if (this.Enabled && (characters == kSpace) && this.IsRepeating)
            {
                // A held Space repeats on the press's own schedule
                if (!m_isSpaceHeld)
                {
                    m_isSpaceHeld = true;
                    this.RefreshLooks();
                    this.BeginRepeatHold();
                }

                return;
            }

            if (this.Enabled && isActivationKey)
            {
                this.PerformClick(this);
                return;
            }

            base.KeyDown(theEvent);
        }

        public override void KeyUp (NSEvent theEvent)
        {
            if (m_isSpaceHeld && (theEvent.Characters == kSpace))
            {
                m_isSpaceHeld = false;
                this.StopRepeating();
                this.RefreshLooks();
                return;
            }

            base.KeyUp(theEvent);
        }

        /// <summary>Losing focus mid hold lets go of a held Space, which would otherwise never see its key up</summary>
        public override bool ResignFirstResponder ()
        {
            if (m_isSpaceHeld)
            {
                m_isSpaceHeld = false;
                this.StopRepeating();
                this.RefreshLooks();
            }

            return base.ResignFirstResponder();
        }

        public override void ViewDidMoveToWindow ()
        {
            base.ViewDidMoveToWindow();
            if (this.Window == null)
            {
                AppWatch.Remove(this);
                this.StopRepeating();
                m_isPressed = false;
                m_isSpaceHeld = false;
                this.SetPointerOver(false);
                return;
            }

            AppWatch.Add(this);
            this.RefreshPointerOver();
        }

        public override void ViewDidChangeEffectiveAppearance ()
        {
            base.ViewDidChangeEffectiveAppearance();
            this.NeedsDisplay = true;
        }

        public override void DrawFocusRingMask ()
        {
            NSBezierPath.FillRect(this.Bounds);
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// One activation: a click, a keyboard or VoiceOver press, or a repeat. Sends the action; a subclass that acts on a
        /// click first (a toggle flipping) does so, then calls the base.
        /// </summary>
        protected virtual void OnClick () => this.SendActionIfSet();

        /// <summary>
        /// Whether a point, in this view's own coordinates, is on the button: where it takes hits, shows its pointer-over
        /// look, and counts a release as a click. The whole bounds by default; a subclass that takes hits on only part of
        /// itself narrows it, and narrows HitTest to match.
        /// </summary>
        protected virtual bool ContainsHitPoint (CGPoint pointInView) => this.Bounds.Contains(pointInView);

        /// <summary>Drops the press being tracked, so its release does not activate the button (a press a container took over, say)</summary>
        protected void CancelPress ()
        {
            this.StopRepeating();
            m_isSpaceHeld = false;
            this.SetPressed(false);
        }

        /// <summary>
        /// Reads whether the pointer is over the button now, and redraws if that changed. For after something else had the
        /// mouse (a menu's tracking loop, say), while the button heard no entered or exited from its tracking area.
        /// </summary>
        protected void RefreshPointerOver ()
        {
            // The visible rect, not the bounds, since that is what the tracking area follows: a button partly scrolled out
            //  of view must not take the pointer over its hidden part as over it, or no exited would ever come to undo it
            NSWindow window = this.Window;
            bool isPointerOver = false;
            if ((window != null) && NSApplication.SharedApplication.Active)
            {
                CGPoint point = this.ConvertPointFromView(window.MouseLocationOutsideOfEventStream, null);
                isPointerOver = this.VisibleRect().Contains(point) && this.ContainsHitPoint(point);
            }

            this.SetPointerOver(isPointerOver);
        }

        /// <summary>
        /// Sends the button's action the way -[NSControl sendAction:to:] does: nothing with no action set, and up the
        /// responder chain with no target. The bindings' NSControl.SendAction throws on a null action or target instead,
        /// which a button with no handler, or one aimed at the responder chain, would hit on every click.
        /// </summary>
        protected void SendActionIfSet ()
        {
            Selector action = this.Action;
            if (action != null)
            {
                NSApplication.SharedApplication.SendAction(action, this.Target, this);
            }
        }

        // A repeat button acts on the press, not the release
        private void BeginRepeatHold ()
        {
            if (m_repeatSchedule.Press())
            {
                this.OnClick();
            }

            this.ScheduleRepeatTick();
        }

        private void StopRepeating ()
        {
            m_repeatSchedule.Release();
            this.InvalidateRepeatTimer();
        }

        private void ScheduleRepeatTick ()
        {
            this.InvalidateRepeatTimer();
            TimeSpan? wait = m_repeatSchedule.TimeUntilNextClick;
            if (wait != null)
            {
                m_repeatTimer = NSTimer.CreateScheduledTimer(wait.Value, this.OnRepeatTick);
            }
        }

        private void InvalidateRepeatTimer ()
        {
            if (m_repeatTimer != null)
            {
                m_repeatTimer.Invalidate();
                m_repeatTimer = null;
            }
        }

        private void SetPointerOver (bool isPointerOver)
        {
            if (m_isPointerOver != isPointerOver)
            {
                m_isPointerOver = isPointerOver;
                this.NeedsDisplay = true;
            }

            this.RefreshLooks();
        }

        private void SetPressed (bool isPressed)
        {
            if (m_isPressed != isPressed)
            {
                m_isPressed = isPressed;
                this.NeedsDisplay = true;
            }

            this.RefreshLooks();
        }

        // Writes all three facts every time, whichever event brought it here, and redraws when the state moved
        private void RefreshLooks ()
        {
            if (m_looks.Refresh(this.Enabled, m_isPointerOver, m_isPressed || m_isSpaceHeld))
            {
                this.NeedsDisplay = true;
            }
        }

        private bool IsInside (NSEvent theEvent)
        {
            CGPoint point = this.ConvertPointFromView(theEvent.LocationInWindow, null);
            return this.Bounds.Contains(point) && this.ContainsHitPoint(point);
        }

        // ===========[ Subclasses/structs ]====================================
        // The app and window notifications every managed button in a window hears. The notification center holds an
        // observer for as long as it is registered, and one registered per button would hold that button for as long. So
        // the process registers one observer per notification, once, on static methods, and they reach the buttons
        // through weak references: being watched never keeps a button alive, and one dropped without leaving its window
        // is pruned the next time a notification comes. Buttons join as they move into a window and leave as they move
        // out of one or are disposed. Every notification here is posted on the main thread, where the buttons live.
        private static class AppWatch
        {
            private static readonly List<WeakReference<ManagedButton>> g_buttons = new List<WeakReference<ManagedButton>>();
            private static bool g_isObserving;

            public static void Add (ManagedButton button)
            {
                StartObserving();
                foreach (WeakReference<ManagedButton> entry in g_buttons)
                {
                    if (entry.TryGetTarget(out ManagedButton watched) && (watched == button))
                    {
                        return;
                    }
                }

                g_buttons.Add(new WeakReference<ManagedButton>(button));
            }

            public static void Remove (ManagedButton button)
            {
                for (int index = g_buttons.Count - 1; index >= 0; --index)
                {
                    if (!g_buttons[index].TryGetTarget(out ManagedButton watched) || (watched == button))
                    {
                        g_buttons.RemoveAt(index);
                    }
                }
            }

            // The observers are for the life of the process, so their tokens are never needed to remove them
            private static void StartObserving ()
            {
                if (g_isObserving)
                {
                    return;
                }

                NSNotificationCenter center = NSNotificationCenter.DefaultCenter;
                center.AddObserver(NSApplication.DidResignActiveNotification, OnAppResignedActive);
                center.AddObserver(NSApplication.DidBecomeActiveNotification, OnAppBecameActive);
                center.AddObserver(NSWindow.DidResignKeyNotification, OnWindowResignedKey);
                g_isObserving = true;
            }

            private static void OnAppResignedActive (NSNotification notification)
            {
                foreach (ManagedButton button in TakeLiveButtons())
                {
                    button.OnAppResignedActive();
                }
            }

            private static void OnAppBecameActive (NSNotification notification)
            {
                foreach (ManagedButton button in TakeLiveButtons())
                {
                    button.OnAppBecameActive();
                }
            }

            private static void OnWindowResignedKey (NSNotification notification)
            {
                NSWindow window = notification.Object as NSWindow;
                foreach (ManagedButton button in TakeLiveButtons())
                {
                    if (button.Window == window)
                    {
                        button.OnWindowResignedKey();
                    }
                }
            }

            // The live buttons copied out first, pruning the dropped ones, since a button's response can add or remove one.
            //  A new list each time: these notifications are rare, and a kept list would hold its buttons.
            private static List<ManagedButton> TakeLiveButtons ()
            {
                var live = new List<ManagedButton>(g_buttons.Count);
                for (int index = g_buttons.Count - 1; index >= 0; --index)
                {
                    if (g_buttons[index].TryGetTarget(out ManagedButton button))
                    {
                        live.Add(button);
                    }
                    else
                    {
                        g_buttons.RemoveAt(index);
                    }
                }

                return live;
            }
        }
    }
}
