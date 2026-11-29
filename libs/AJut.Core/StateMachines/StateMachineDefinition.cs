// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    using System;
    using System.Collections.Generic;

    // ===========[ StateMachineDefinition ]=====================================
    // The graph of a condition-driven state machine, built once and shared by every StateMachine made from it. The
    //  shape is drawn from Unity's Animator Controller, as far as it applies outside animation:
    //  * Parameters are typed facts the host writes, and triggers are one-off events the host fires
    //  * Transitions are taken on conditions over those, re-checked every time one of them changes, so the state is
    //    always what the current facts give and a missed event cannot leave a machine stuck
    //  * Any State holds transitions checked from every state, ahead of the current state's own
    //  * A transition can wait on time in state, the way an Animator transition waits on exit time
    //  * The definition and the running instance are split, the way an Animator Controller asset is shared by every
    //    Animator that plays it, so the graph is built and allocated once however many machines run it
    // Not carried over: blending, poses, layers, sub-state machines, and any per-frame requirement. A machine only does
    //  work when it is written to (see StateMachine).
    //
    // The definition locks when the first machine is made from it, and adding anything after that throws, so every
    //  machine made from it runs the same graph. That includes its two limits, MaxStepsPerSettle and MaxTickDelta.
    /// <summary>
    /// The graph of a condition-driven state machine: parameters, triggers, states and transitions. Built once, then
    /// shared by every <see cref="StateMachine"/> made from it. It locks when the first machine is made, and adding to it
    /// afterwards throws.
    /// </summary>
    public sealed class StateMachineDefinition
    {
        private const int kDefaultMaxStepsPerSettle = 32;

        private readonly object m_lockGate = new object();
        private readonly Dictionary<string, object> m_inputsByName = new Dictionary<string, object>(StringComparer.Ordinal);
        private readonly Dictionary<string, State> m_statesByName = new Dictionary<string, State>(StringComparer.Ordinal);
        private readonly List<State> m_states = new List<State>();
        private readonly List<long> m_defaultValues = new List<long>();
        private readonly List<StateTrigger> m_triggers = new List<StateTrigger>();
        private volatile bool m_isLocked;
        private long[] m_lockedDefaultValues = Array.Empty<long>();
        private int[] m_lockedTriggerSlots = Array.Empty<int>();
        private int m_maxStepsPerSettle = kDefaultMaxStepsPerSettle;
        private long m_maxTickDelta;

        // ===========[ Setup/Construction/Teardown ]===========================
        public StateMachineDefinition ()
        {
            const string kAnyStateName = "Any State";
            this.AnyState = new State(this, kAnyStateName, isAnyState: true);
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// Holds the transitions checked from every state, ahead of the current state's own. Its first transition that
        /// passes wins, unless it would enter the state the machine is already in, in which case Any State moves nothing
        /// and the current state's own transitions are checked.
        /// </summary>
        public State AnyState { get; }

        /// <summary>The state every machine starts in: the first one added, or null while there is none</summary>
        public State? StartState => m_states.Count > 0 ? m_states[0] : null;

        /// <summary>The states, in the order they were added (not counting <see cref="AnyState"/>)</summary>
        public IReadOnlyList<State> States => m_states;

        /// <summary>Whether a machine has been made from the definition, which means nothing more can be added to it</summary>
        public bool IsLocked => m_isLocked;

        /// <summary>
        /// How many transitions one settle may take before it throws, 32 unless set. The limit is what turns a definition
        /// that never comes to rest (two states that both pass on the same fact, say) into an exception naming the states
        /// it went through, rather than an owner thread that spins forever. Raise it for a definition that really does
        /// pass through more states than that in one settle, including a timed loop that should take every pass a long
        /// <see cref="StateMachine.Tick"/> carries (see <see cref="MaxTickDelta"/>). Set it before the first machine is
        /// made from the definition.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is less than 1</exception>
        /// <exception cref="InvalidOperationException">A machine has already been made from the definition</exception>
        public int MaxStepsPerSettle
        {
            get => m_maxStepsPerSettle;
            set
            {
                if (value < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "A settle has to be able to take at least one transition");
                }

                lock (m_lockGate)
                {
                    this.ThrowIfLocked();
                    m_maxStepsPerSettle = value;
                }
            }
        }

        /// <summary>
        /// The most time one <see cref="StateMachine.Tick"/> adds, in the units the definition's <c>after</c> values use,
        /// or 0 (the default) for no limit. A larger delta is cut to this, and the rest of it is dropped.
        /// </summary>
        /// <remarks>
        /// A host that ticks from a stopwatch passes everything that has passed since its last tick, and after a stall
        /// (a debugger break, a sleeping machine, a busy UI thread) that can be far more than one timed loop's
        /// <c>after</c>. The machine takes every pass that time is worth, and a loop worth more passes than
        /// <see cref="MaxStepsPerSettle"/> throws. A repeat that fires every 50 ms and is handed two seconds at once takes
        /// 32 passes at the default limit and then throws. Setting this to one interval (50 here) makes that Tick one
        /// pass. There is no default because the definition cannot know what its units are. To take every pass instead,
        /// leave this at 0 and raise <see cref="MaxStepsPerSettle"/>. Set it before the first machine is made from the
        /// definition.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">The value is negative</exception>
        /// <exception cref="InvalidOperationException">A machine has already been made from the definition</exception>
        public long MaxTickDelta
        {
            get => m_maxTickDelta;
            set
            {
                if (value < 0L)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "A tick limit cannot be negative; 0 means no limit");
                }

                lock (m_lockGate)
                {
                    this.ThrowIfLocked();
                    m_maxTickDelta = value;
                }
            }
        }

        /// <summary>Every parameter's default value, by slot, then a 0 for each trigger. Set once locked.</summary>
        internal long[] LockedDefaultValues => m_lockedDefaultValues;

        /// <summary>The slot of each trigger, in the order they were added. Set once locked.</summary>
        internal int[] LockedTriggerSlots => m_lockedTriggerSlots;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Adds a typed parameter: a fact the host writes with <see cref="StateMachine.Set"/>, and conditions read
        /// </summary>
        /// <typeparam name="T">bool, int, long, float or an enum</typeparam>
        /// <param name="name">Unique among the definition's parameters and triggers</param>
        /// <param name="defaultValue">The value every machine made from the definition starts with</param>
        public StateParameter<T> AddParameter<T> (string name, T defaultValue) where T : struct
        {
            if (!ParameterValueCodec.IsSupported<T>())
            {
                throw new ArgumentException($"A state parameter holds bool, int, long, float or an enum, not {typeof(T).Name}", nameof(T));
            }

            lock (m_lockGate)
            {
                this.ThrowIfLockedOrNameMissing(name);
                this.ThrowIfNameTaken(name, m_inputsByName.ContainsKey(name), "parameter or trigger");
                var parameter = new StateParameter<T>(this, name, m_defaultValues.Count, defaultValue);
                m_defaultValues.Add(ParameterValueCodec.Encode(defaultValue));
                m_inputsByName.Add(name, parameter);
                return parameter;
            }
        }

        /// <summary>
        /// Adds a trigger: a one-off event the host fires with <see cref="StateMachine.Fire"/>, true to conditions only
        /// during the settle it was fired in
        /// </summary>
        /// <param name="name">Unique among the definition's parameters and triggers</param>
        public StateTrigger AddTrigger (string name)
        {
            lock (m_lockGate)
            {
                this.ThrowIfLockedOrNameMissing(name);
                this.ThrowIfNameTaken(name, m_inputsByName.ContainsKey(name), "parameter or trigger");
                var trigger = new StateTrigger(this, name, m_defaultValues.Count, m_triggers.Count);
                m_defaultValues.Add(0L);
                m_triggers.Add(trigger);
                m_inputsByName.Add(name, trigger);
                return trigger;
            }
        }

        /// <summary>
        /// Adds a state. The first state added is the one every machine starts in.
        /// </summary>
        /// <param name="name">Unique among the definition's states</param>
        public State AddState (string name)
        {
            lock (m_lockGate)
            {
                this.ThrowIfLockedOrNameMissing(name);
                this.ThrowIfNameTaken(name, m_statesByName.ContainsKey(name), "state");
                var state = new State(this, name, isAnyState: false);
                m_states.Add(state);
                m_statesByName.Add(name, state);
                return state;
            }
        }

        /// <summary>The state named <paramref name="name"/></summary>
        /// <exception cref="KeyNotFoundException">There is no state by that name</exception>
        public State GetState (string name)
        {
            lock (m_lockGate)
            {
                if (m_statesByName.TryGetValue(name, out State? state))
                {
                    return state;
                }
            }

            throw new KeyNotFoundException($"There is no state named '{name}'");
        }

        /// <summary>The parameter named <paramref name="name"/>, which must hold <typeparamref name="T"/></summary>
        /// <exception cref="KeyNotFoundException">There is no parameter or trigger by that name</exception>
        /// <exception cref="ArgumentException">The name is a trigger's, or the parameter holds another type</exception>
        public StateParameter<T> GetParameter<T> (string name) where T : struct
        {
            object input = this.GetInput(name);
            if (input is StateParameter<T> parameter)
            {
                return parameter;
            }

            if (input is StateTrigger)
            {
                throw new ArgumentException($"'{name}' is a trigger, not a parameter", nameof(name));
            }

            throw new ArgumentException($"Parameter '{name}' does not hold {typeof(T).Name}", nameof(T));
        }

        /// <summary>The trigger named <paramref name="name"/></summary>
        /// <exception cref="KeyNotFoundException">There is no parameter or trigger by that name</exception>
        /// <exception cref="ArgumentException">The name is a parameter's</exception>
        public StateTrigger GetTrigger (string name)
        {
            if (this.GetInput(name) is StateTrigger trigger)
            {
                return trigger;
            }

            throw new ArgumentException($"'{name}' is a parameter, not a trigger", nameof(name));
        }

        // ===========[ Helpers ]===============================================
        /// <summary>
        /// Locks the definition, which the first machine made from it does. Safe to call from more than one thread, and
        /// more than once.
        /// </summary>
        internal void Lock ()
        {
            if (m_isLocked)
            {
                return;
            }

            lock (m_lockGate)
            {
                if (m_isLocked)
                {
                    return;
                }

                if (m_states.Count == 0)
                {
                    throw new InvalidOperationException(
                        "A state machine definition needs at least one state before a machine can be made from it"
                    );
                }

                foreach (State state in m_states)
                {
                    state.Lock();
                }

                this.AnyState.Lock();
                m_lockedDefaultValues = m_defaultValues.ToArray();
                m_lockedTriggerSlots = new int[m_triggers.Count];
                for (int index = 0; index < m_triggers.Count; ++index)
                {
                    m_lockedTriggerSlots[index] = m_triggers[index].Slot;
                }

                // Last, so another thread that sees the definition locked also sees everything above
                m_isLocked = true;
            }
        }

        /// <summary>Adds a state's transition, unless the definition is locked</summary>
        internal void AddTransitionWhileUnlocked (List<StateTransition> transitions, StateTransition transition)
        {
            lock (m_lockGate)
            {
                this.ThrowIfLocked();
                transitions.Add(transition);
            }
        }

        private object GetInput (string name)
        {
            lock (m_lockGate)
            {
                if (m_inputsByName.TryGetValue(name, out object? input))
                {
                    return input;
                }
            }

            throw new KeyNotFoundException($"There is no parameter or trigger named '{name}'");
        }

        private void ThrowIfLocked ()
        {
            if (m_isLocked)
            {
                throw new InvalidOperationException("A state machine definition cannot change once a machine has been made from it");
            }
        }

        private void ThrowIfLockedOrNameMissing (string name)
        {
            this.ThrowIfLocked();
            if (String.IsNullOrEmpty(name))
            {
                throw new ArgumentException("A name is required", nameof(name));
            }
        }

        private void ThrowIfNameTaken (string name, bool isTaken, string whatTakesTheName)
        {
            if (isTaken)
            {
                throw new ArgumentException($"The definition already has a {whatTakesTheName} named '{name}'", nameof(name));
            }
        }
    }
}
