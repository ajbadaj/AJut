namespace AJut.UX.Controls
{
    using AJut.StateMachines;

    /// <summary>
    /// The look state of one AJut button (normal, pointer over, pressed or disabled), on an AJut.Core state machine that
    /// every button shares the definition of. The button writes three facts, read from the platform's own truth, after
    /// every event that can change one (pointer entered, exited, pressed, released, capture lost or canceled, enabled
    /// changed, loaded, window deactivated), and repaints when <see cref="Refresh"/> says the state moved. Nothing here waits
    /// on any one event, so a missed one cannot leave a button stuck in a state: the next event re-reads all three facts
    /// and the state is whatever they give.
    /// </summary>
    /// <remarks>
    /// Checked is not a state here. A toggle looks up its slots by this state and its IsChecked
    /// (<see cref="ManagedButtonRules.IsCheckedSet"/>), so a subclass adds slot sets, never states. Click detection and
    /// repeat timing (<see cref="RepeatClickSchedule"/>) stay the button's own, off the machine.
    ///
    /// One instance per button, made and written on that button's UI thread.
    /// </remarks>
    public sealed class ManagedButtonLookState
    {
        // One definition shared by every button. The conditions are static lambdas over the machine's own parameters and
        //  nothing else, so a shared, app lifetime definition holds on to no button, and the machine always settles again
        //  when a fact changes. Any State's transitions are checked first and in order: disabled wins over everything,
        //  then pressed, then pointer over, and with none of those the button rests.
        private static readonly StateMachineDefinition g_definition;
        private static readonly StateParameter<bool> g_isEnabled;
        private static readonly StateParameter<bool> g_isPointerOver;
        private static readonly StateParameter<bool> g_isPressed;
        private static readonly State g_normal;
        private static readonly State g_pointerOver;
        private static readonly State g_pressed;
        private static readonly State g_disabled;

        private readonly StateMachine m_machine;
        private bool m_didStateChange;

        // ===========[ Setup/Construction/Teardown ]===================================
        static ManagedButtonLookState ()
        {
            var definition = new StateMachineDefinition();
            g_isEnabled = definition.AddParameter("IsEnabled", true);
            g_isPointerOver = definition.AddParameter("IsPointerOver", false);
            g_isPressed = definition.AddParameter("IsPressed", false);

            g_normal = definition.AddState(nameof(eManagedButtonState.Normal));
            g_pointerOver = definition.AddState(nameof(eManagedButtonState.PointerOver));
            g_pressed = definition.AddState(nameof(eManagedButtonState.Pressed));
            g_disabled = definition.AddState(nameof(eManagedButtonState.Disabled));

            definition.AnyState.AddTransition(g_disabled, static m => !m.Get(g_isEnabled));
            definition.AnyState.AddTransition(g_pressed, static m => m.Get(g_isPressed));
            definition.AnyState.AddTransition(g_pointerOver, static m => m.Get(g_isPointerOver));
            definition.AnyState.AddTransition(g_normal, static m => true);

            g_definition = definition;
        }

        public ManagedButtonLookState ()
        {
            m_machine = new StateMachine(g_definition);

            // The machine is this object's own, so the handler lives exactly as long as both and needs no unsubscribe
            m_machine.StateChanged += this.OnMachineStateChanged;
            m_machine.Start();
            this.State = ToManagedState(m_machine.CurrentState);
        }

        // ===========[ Properties ]===================================
        /// <summary>The state the button draws</summary>
        public eManagedButtonState State { get; private set; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Writes the button's three facts, as one settle, and moves the state to whatever they give.
        /// </summary>
        /// <returns>Whether the state moved, so the button repaints</returns>
        public bool Refresh (bool isEnabled, bool isPointerOver, bool isPressed)
        {
            m_didStateChange = false;
            using (m_machine.BeginUpdate())
            {
                m_machine.Set(g_isEnabled, isEnabled);
                m_machine.Set(g_isPointerOver, isPointerOver);
                m_machine.Set(g_isPressed, isPressed);
            }

            return m_didStateChange;
        }

        private static eManagedButtonState ToManagedState (State? state)
        {
            if (state == g_pointerOver)
            {
                return eManagedButtonState.PointerOver;
            }

            if (state == g_pressed)
            {
                return eManagedButtonState.Pressed;
            }

            if (state == g_disabled)
            {
                return eManagedButtonState.Disabled;
            }

            return eManagedButtonState.Normal;
        }

        // ===========[ Events ]===================================
        private void OnMachineStateChanged (object? sender, StateChangedEventArgs e)
        {
            this.State = ToManagedState(e.To);
            m_didStateChange = true;
        }
    }
}
