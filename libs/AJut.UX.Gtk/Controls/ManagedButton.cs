namespace AJut.UX.Controls
{
    using System;

    // ===========[ ManagedButton ]==============================================
    // The base for AJut's GTK buttons that draw themselves: it tracks which of the four
    // eManagedButtonState states the button is in, turns presses and keys into clicks, and redraws
    // when the state changes. Derived buttons only draw for CurrentState. By itself it draws nothing.
    //
    // The state lives on AJut.UX's ManagedButtonLookState, the state machine every AJut button
    // shares. The button writes three facts to it (enabled, pointer over, pressed) after every
    // event that can move one, so a missed event cannot leave a look behind: the next one re-reads
    // them all.
    //
    // It takes a click the way a stock GTK button does: press, slide off to cancel, release inside
    // to click. Space, Return and Enter click it when it has keyboard focus. A key held down clicks
    // once, since GTK sends its auto repeat as more presses. As with a stock button, a click also
    // takes the focus (SetFocusOnClick(false) turns that off), and enabled is GTK's own Sensitive.
    //
    // A subclass that takes hits on only part of itself (a custom shape) says where in OnContains.
    // GTK asks the same method what is under the pointer, so hover, presses, sliding off and the
    // release all follow it.
    //
    // With IsRepeating set, holding the button down clicks it straight away, again after a short
    // delay, then steadily until it is released: a repeat button. Sliding off pauses the repeats
    // and coming back resumes them; letting go while off clicks nothing. Holding Space repeats the
    // same way. The timing is AJut.UX's RepeatClickSchedule, which every stack's repeat button
    // shares.
    //
    // Every click goes through OnClick, so a subclass can act on one (a toggle flipping) before
    // Clicked is raised.
    //
    // A screen reader hears a button, enabled or not, by the name a subclass gives it
    // (SetAccessibleName, with the text it draws), or by its tooltip when it has none.
    [GObject.Subclass<CustomWidget>]
    public partial class ManagedButton : CustomWidget
    {
        // Made as fields, ahead of Initialize, which GirCore runs from the constructor
        private readonly RepeatClickSchedule m_repeatSchedule = new RepeatClickSchedule();
        private readonly ManagedButtonLookState m_looks = new ManagedButtonLookState();
        private readonly Gtk.GestureClick m_click = Gtk.GestureClick.New();
        private readonly Gtk.EventControllerMotion m_pointer = Gtk.EventControllerMotion.New();
        private uint m_repeatTimer;
        private uint m_heldKey;
        private bool m_isPointerOver;
        private bool m_isPressed;

        // ===========[ Setup/Construction/Teardown ]===========================
        partial void Initialize ()
        {
            this.SetFocusable(true);
            this.AccessibleRole = Gtk.AccessibleRole.Button;

            m_click.OnPressed += WeakRelay.For<ManagedButton, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPointerPressed);
            m_click.OnUpdate += WeakRelay.For<ManagedButton, Gtk.Gesture, Gtk.Gesture.UpdateSignalArgs>(this, OnPointerDragged);
            m_click.OnReleased += WeakRelay.For<ManagedButton, Gtk.GestureClick, Gtk.GestureClick.ReleasedSignalArgs>(this, OnPointerReleased);
            m_click.OnCancel += WeakRelay.For<ManagedButton, Gtk.Gesture, Gtk.Gesture.CancelSignalArgs>(this, OnPressCanceled);
            this.AddController(m_click);

            m_pointer.OnEnter += WeakRelay.For<ManagedButton, Gtk.EventControllerMotion, Gtk.EventControllerMotion.EnterSignalArgs>(this, OnPointerEntered);
            m_pointer.OnLeave += WeakRelay.For<ManagedButton, Gtk.EventControllerMotion>(this, OnPointerLeft);
            this.AddController(m_pointer);

            Gtk.EventControllerKey keys = Gtk.EventControllerKey.New();
            keys.OnKeyPressed += WeakRelay.For<ManagedButton, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnKeyPressed);
            keys.OnKeyReleased += WeakRelay.For<ManagedButton, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyReleasedSignalArgs>(this, OnKeyReleased);
            this.AddController(keys);

            Gtk.EventControllerFocus focus = Gtk.EventControllerFocus.New();
            focus.OnLeave += WeakRelay.For<ManagedButton, Gtk.EventControllerFocus>(this, OnFocusLeft);
            this.AddController(focus);

            // The button's own signals, which live exactly as long as it does
            this.OnStateFlagsChanged += this.OnOwnStateFlagsChanged;
            this.OnUnmap += this.OnOwnUnmap;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised for each click: a press released on the button, Space or Return, or each repeat of a held repeat button</summary>
        public event EventHandler<EventArgs> Clicked;

        private static void OnPointerPressed (ManagedButton self, Gtk.GestureClick click, Gtk.GestureClick.PressedSignalArgs e)
        {
            if (!self.IsSensitive())
            {
                return;
            }

            // Claimed, so nothing the button sits in (a title bar that drags the window, a scrolling page) takes the press too
            click.SetState(Gtk.EventSequenceState.Claimed);
            if (self.GetFocusOnClick() && !self.HasFocus)
            {
                self.GrabFocus();
            }

            self.SetPressed(true);
            if (self.IsRepeating)
            {
                self.BeginRepeatHold();
            }
        }

        // The pointer moved with the button held. GTK keeps sending these wherever it goes until it is let go.
        private static void OnPointerDragged (ManagedButton self, Gtk.Gesture click, Gtk.Gesture.UpdateSignalArgs e)
        {
            if (!self.IsSensitive() || !click.GetPoint(null, out double x, out double y))
            {
                return;
            }

            bool isInside = self.OnContains(x, y);
            self.m_isPointerOver = isInside;
            self.SetPressed(isInside);
            if (self.m_repeatSchedule.IsHeld && (isInside == self.m_repeatSchedule.IsPaused))
            {
                if (isInside)
                {
                    self.m_repeatSchedule.Resume();
                }
                else
                {
                    self.m_repeatSchedule.Pause();
                }

                self.ScheduleRepeatTick();
            }
        }

        private static void OnPointerReleased (ManagedButton self, Gtk.GestureClick click, Gtk.GestureClick.ReleasedSignalArgs e)
        {
            bool isInside = self.OnContains(e.X, e.Y);
            bool isClick = self.m_isPressed && isInside && !self.IsRepeating && self.IsSensitive();
            self.m_isPointerOver = isInside;

            // A repeat button's repeats were its clicks, so there the release is only the end of them
            self.StopRepeating();
            self.SetPressed(false);
            if (isClick)
            {
                self.OnClick();
            }
        }

        // Something else took the press over (a drag, a scroll, the window closing), so its release will never come
        private static void OnPressCanceled (ManagedButton self, Gtk.Gesture click, Gtk.Gesture.CancelSignalArgs e) => self.CancelPress();

        private static void OnPointerEntered (ManagedButton self, Gtk.EventControllerMotion pointer, Gtk.EventControllerMotion.EnterSignalArgs e) => self.SetPointerOver(true);
        private static void OnPointerLeft (ManagedButton self, Gtk.EventControllerMotion pointer) => self.SetPointerOver(false);

        // Answers whether the key was the button's, which stops it going any further
        private static bool OnKeyPressed (ManagedButton self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            const Gdk.ModifierType kShortcutModifiers = Gdk.ModifierType.ControlMask | Gdk.ModifierType.AltMask | Gdk.ModifierType.SuperMask;

            bool isSpace = IsSpace(e.Keyval);
            if ((!isSpace && !IsReturn(e.Keyval))
                || ((e.State & kShortcutModifiers) != 0)
                || !self.IsSensitive())
            {
                return false;
            }

            // The press is the first one only, or a held key would flip a focused toggle many times a second. A repeat button's
            //  own schedule does its repeating.
            if (self.m_heldKey == e.Keyval)
            {
                return true;
            }

            self.m_heldKey = e.Keyval;
            if (isSpace && self.IsRepeating)
            {
                self.RefreshLooks();
                self.BeginRepeatHold();
            }
            else
            {
                self.OnClick();
            }

            return true;
        }

        private static void OnKeyReleased (ManagedButton self, Gtk.EventControllerKey keys, Gtk.EventControllerKey.KeyReleasedSignalArgs e)
        {
            if (self.m_heldKey == e.Keyval)
            {
                self.ReleaseHeldKey();
            }
        }

        // A key held as the focus leaves is let go somewhere else, so its release never gets here
        private static void OnFocusLeft (ManagedButton self, Gtk.EventControllerFocus focus) => self.ReleaseHeldKey();

        // GTK keeps enabled, keyboard focus and whether the window is the active one as flags on every widget, so this hears
        //  about all three, a disabled parent included
        private void OnOwnStateFlagsChanged (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            if (!this.IsSensitive())
            {
                this.CancelPress();
            }

            // Backdrop is a window that isn't the active one. It gets no more keys, so a held one would never see its release.
            bool wasBackdrop = (e.Flags & Gtk.StateFlags.Backdrop) != 0;
            if (!wasBackdrop && ((this.GetStateFlags() & Gtk.StateFlags.Backdrop) != 0))
            {
                this.ReleaseHeldKey();
            }

            this.RefreshLooks();
            this.QueueDraw();
        }

        private void OnOwnUnmap (Gtk.Widget sender, EventArgs e)
        {
            this.CancelPress();
            this.SetPointerOver(false);
        }

        // Each tick is a one shot timer for whatever the schedule says comes next: the delay, then the interval
        private bool OnRepeatTick ()
        {
            m_repeatTimer = 0;
            try
            {
                if (m_repeatSchedule.OnTimerElapsed())
                {
                    this.OnClick();
                }

                this.ScheduleRepeatTick();
            }
            catch (Exception exc)
            {
                // Let out of a GLib callback it would end the app, and repeating it would only throw again
                Logger.LogError("[ManagedButton] A held button's click threw, so it stops repeating", exc);
                this.CancelPress();
            }

            return GLib.Constants.SOURCE_REMOVE;
        }

        // ===========[ Properties ]============================================
        /// <summary>Clicks on the press and keeps clicking while held, like a stepper arrow, instead of once on release</summary>
        public bool IsRepeating { get; set; }

        /// <summary>
        /// With <see cref="IsRepeating"/>, how long a held button waits after its first click before it repeats. Until one is
        /// set it follows the shared default (<see cref="RepeatClickSchedule.DefaultDelay"/>).
        /// </summary>
        public TimeSpan RepeatDelay
        {
            get => m_repeatSchedule.Delay ?? RepeatClickSchedule.DefaultDelay;
            set => m_repeatSchedule.Delay = value;
        }

        /// <summary>
        /// With <see cref="IsRepeating"/>, how often a held button clicks once it is repeating. Until one is set it follows the
        /// shared default (<see cref="RepeatClickSchedule.DefaultInterval"/>).
        /// </summary>
        public TimeSpan RepeatInterval
        {
            get => m_repeatSchedule.Interval ?? RepeatClickSchedule.DefaultInterval;
            set => m_repeatSchedule.Interval = value;
        }

        /// <summary>
        /// The state the button is drawn in right now. A subclass can override it to draw one fixed state, which is how a
        /// theme preview shows pointer over and pressed with no pointer; clicks are still tracked as usual.
        /// </summary>
        public virtual eManagedButtonState CurrentState => m_looks.State;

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
        /// <summary>Clicks the button from code, the way a press does. A disabled one does nothing.</summary>
        public void PerformClick ()
        {
            if (this.IsSensitive())
            {
                this.OnClick();
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// One click, whatever it came from. Raises <see cref="Clicked"/>; a subclass that acts on a click first (a toggle
        /// flipping) does so, then calls the base.
        /// </summary>
        protected virtual void OnClick () => this.Clicked?.Invoke(this, EventArgs.Empty);

        /// <summary>Drops the press being tracked, so its release does not click the button (a press a container took over, say)</summary>
        protected void CancelPress ()
        {
            this.StopRepeating();
            m_heldKey = 0;
            this.SetPressed(false);
        }

        private static bool IsSpace (uint key) => (key == Gdk.Constants.KEY_space) || (key == Gdk.Constants.KEY_KP_Space);
        private static bool IsReturn (uint key) => (key == Gdk.Constants.KEY_Return) || (key == Gdk.Constants.KEY_KP_Enter) || (key == Gdk.Constants.KEY_ISO_Enter);

        private void ReleaseHeldKey ()
        {
            if (m_heldKey == 0)
            {
                return;
            }

            bool wasRepeating = this.IsRepeating && IsSpace(m_heldKey);
            m_heldKey = 0;
            if (wasRepeating)
            {
                this.StopRepeating();
                this.RefreshLooks();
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
            this.StopRepeatTimer();
        }

        // The timer holds the button until it fires, which is never long: the button stops it as it is let go, disabled or
        //  taken out of its window
        private void ScheduleRepeatTick ()
        {
            this.StopRepeatTimer();
            TimeSpan? wait = m_repeatSchedule.TimeUntilNextClick;
            if (wait != null)
            {
                m_repeatTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, (uint)Math.Ceiling(wait.Value.TotalMilliseconds), this.OnRepeatTick);
            }
        }

        private void StopRepeatTimer ()
        {
            if (m_repeatTimer != 0)
            {
                GLib.Functions.SourceRemove(m_repeatTimer);
                m_repeatTimer = 0;
            }
        }

        private void SetPointerOver (bool isPointerOver)
        {
            m_isPointerOver = isPointerOver;
            this.RefreshLooks();
        }

        private void SetPressed (bool isPressed)
        {
            m_isPressed = isPressed;
            this.RefreshLooks();
        }

        // Writes all three facts every time, whichever event brought it here, and redraws when the state moved. Only a held
        //  repeat shows as pressed for a key: any other key click is over as soon as it starts.
        private void RefreshLooks ()
        {
            bool isHeldByKey = this.IsRepeating && (m_heldKey != 0) && IsSpace(m_heldKey);
            if (m_looks.Refresh(this.IsSensitive(), m_isPointerOver, m_isPressed || isHeldByKey))
            {
                this.OnLooksChanged();
            }
        }

        /// <summary>The state the button is drawn in moved. It redraws for that, and a subclass that eases from one look to another starts here.</summary>
        private protected virtual void OnLooksChanged () => this.QueueDraw();
    }
}
