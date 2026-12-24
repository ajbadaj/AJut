// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Threading;

    // ===========[ StateMachine ]===============================================
    // One running instance of a StateMachineDefinition: its own parameter values, current state and time in state.
    //
    // The host writes facts (Set), fires one-off events (Fire) and adds time (Tick), and after each write the machine
    //  settles: it takes the first transition that passes, then checks again from where that left it, until none
    //  passes. Settling happens on a Set that changes a value, a Fire, a Tick, Start and ForceState, and at no other
    //  moment. There is no timer and no background work, so a machine nobody writes to costs nothing.
    //
    // Never stuck: the state is always what the current facts give, since every transition is a condition over them
    //  and every change re-checks every condition. A host that re-reads its facts from their source of truth at the
    //  moments that matter (for a button: every pointer event, capture loss, enabled changing, load, and the window
    //  losing activation) cannot be left in a stale state by one missed event, since nothing waits on any particular
    //  event. That only holds if conditions read nothing but the machine itself; see State.AddTransition.
    //
    // Threads: one owner thread (the one that built the machine) runs every settle, condition and hook. Writes from
    //  another thread are posted to the SynchronizationContext given at construction and land later, so a reader on
    //  another thread sees the old state until then. With no context, a write from another thread throws. There are no
    //  locks inside: everything that touches the machine's state runs on the owner thread.
    //
    // Allocation: a settle allocates nothing. Values sit in one long[] per instance (no boxing), the event args and the
    //  BeginUpdate handle are structs, and the last few states of the settle's path are kept in an array made once with
    //  the machine. Posting a write from another thread is the only write that allocates.
    /// <summary>
    /// One running instance of a <see cref="StateMachineDefinition"/>. The host writes parameters with
    /// <see cref="Set"/>, fires triggers with <see cref="Fire"/> and adds time with <see cref="Tick"/>, and the machine
    /// settles on every write: it takes the first transition whose condition passes, and repeats until none does.
    /// Call <see cref="Start"/> once its handlers are attached.
    /// </summary>
    public sealed class StateMachine : IStateMachineView
    {
        private const int kNoConditionStamp = 0;

        private readonly long[] m_values;
        private readonly int[] m_triggerSlots;
        private readonly int[] m_triggerReadStamps;
        private readonly int m_maxStepsPerSettle;
        private readonly long m_maxTickDelta;
        private readonly State[] m_settlePath;
        private readonly Queue<StateChangedEventArgs> m_reportsToRaise;
        private readonly SynchronizationContext? m_ownerContext;
        private readonly int m_ownerThreadId;
        private State? m_currentState;
        private State? m_reportedState;
        private StateTransition? m_enteredBy;
        private long m_timeInState;
        private int m_updateDepth;
        private bool m_isSettleRequested;
        private bool m_isSettling;
        private bool m_isReporting;
        private int m_conditionStamp = kNoConditionStamp;
        private CancellationTokenSource? m_stateCancellation;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>
        /// Makes a machine from <paramref name="definition"/>, which locks the definition. The calling thread becomes
        /// the machine's owner thread. The machine is not in any state until <see cref="Start"/>.
        /// </summary>
        /// <param name="definition">The graph to run</param>
        /// <param name="ownerContext">The owner thread's context, which lets other threads write: their writes are
        /// posted to it. Give it the context of the thread building the machine (a UI thread's, usually), or null to make
        /// a write from another thread throw.</param>
        public StateMachine (StateMachineDefinition definition, SynchronizationContext? ownerContext = null)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            definition.Lock();
            this.Definition = definition;
            m_values = (long[])definition.LockedDefaultValues.Clone();
            m_triggerSlots = definition.LockedTriggerSlots;
            m_triggerReadStamps = new int[m_triggerSlots.Length];
            m_maxStepsPerSettle = definition.MaxStepsPerSettle;
            m_maxTickDelta = definition.MaxTickDelta;

            // Only the last few states of a runaway settle go into its exception, since a loop shows itself within a
            //  handful of steps, so a definition with a large MaxStepsPerSettle costs no more per machine than any other
            const int kSettlePathLength = 16;
            m_settlePath = new State[Math.Min(kSettlePathLength, m_maxStepsPerSettle)];

            // Room for more reports than handlers writing back ever have waiting, so a settle has nothing to allocate
            const int kRoomForWaitingReports = 4;
            m_reportsToRaise = new Queue<StateChangedEventArgs>(kRoomForWaitingReports);
            m_ownerContext = ownerContext;
            m_ownerThreadId = Environment.CurrentManagedThreadId;
        }

        // ===========[ Events ]================================================
        /// <summary>
        /// Raised for every state entered, including ones a settle passes straight through, and for the start state
        /// on <see cref="Start"/> and the state given to <see cref="ForceState"/>
        /// </summary>
        public event EventHandler<State>? StateEntered;

        /// <summary>Raised for every state left, including ones a settle passes straight through</summary>
        public event EventHandler<State>? StateExited;

        /// <summary>
        /// Raised once per settle that leaves the machine in a different state than the one last reported, after every
        /// <see cref="StateEntered"/> and <see cref="StateExited"/> of that settle. <see cref="Start"/> always raises it,
        /// with a null <see cref="StateChangedEventArgs.From"/>. A settle that ends where it began raises nothing, even if
        /// it passed through other states on the way. When a handler writes and moves the machine again, the move is made at
        /// once, and is reported after every handler has heard the report being raised, so all of them hear the changes in
        /// the order they happened.
        /// </summary>
        public event EventHandler<StateChangedEventArgs>? StateChanged;

        // ===========[ Properties ]============================================
        /// <summary>The graph this machine runs</summary>
        public StateMachineDefinition Definition { get; }

        /// <summary>Whether <see cref="Start"/> has been called</summary>
        public bool IsStarted => m_currentState != null;

        /// <summary>
        /// The state the machine is in, or null before <see cref="Start"/>. Safe to read from any thread, though a
        /// write still being posted from another thread has not landed yet.
        /// </summary>
        public State? CurrentState => m_currentState;

        /// <summary>
        /// How long the machine has been in its current state, in the units its <see cref="Tick"/> calls add. Read it on
        /// the owner thread.
        /// </summary>
        public long TimeInState => m_timeInState;

        /// <summary>
        /// A token cancelled when the machine leaves its current state, for work that belongs to that state. It is made
        /// only when read, so a machine that never reads it never pays for one. <see cref="CancellationToken.None"/>
        /// before <see cref="Start"/>. Read it on the owner thread.
        /// </summary>
        public CancellationToken StateCancellation
        {
            get
            {
                this.ThrowIfNotOwnerThread(nameof(this.StateCancellation));
                if (m_currentState == null)
                {
                    return CancellationToken.None;
                }

                m_stateCancellation ??= new CancellationTokenSource();
                return m_stateCancellation.Token;
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Enters the start state (raising <see cref="StateEntered"/>), then settles from it, and raises
        /// <see cref="StateChanged"/> for where the machine came to rest. Parameters set before this are already in place
        /// for that first settle. Call it once handlers are attached, on the owner thread.
        /// </summary>
        public void Start ()
        {
            this.ThrowIfNotOwnerThread(nameof(this.Start));
            if (m_currentState != null)
            {
                throw new InvalidOperationException("The state machine has already been started");
            }

            this.MoveTo(this.Definition.StartState!, null, 0L);
            this.RequestSettle();
        }

        /// <summary>
        /// Writes <paramref name="value"/> to <paramref name="parameter"/>, and settles if it changed the value. Writing
        /// an equal value (by default equality) does nothing. Before <see cref="Start"/>, the value is kept for the first
        /// settle. From another thread, the write is posted to the owner context.
        /// </summary>
        public void Set<T> (StateParameter<T> parameter, T value) where T : struct
        {
            this.ThrowIfNotMine(parameter);
            if (!this.IsOwnerThread)
            {
                this.PostOrThrow(PostedSet<T>.kRun, new PostedSet<T>(this, parameter, value));
                return;
            }

            this.SetOnOwnerThread(parameter, value);
        }

        /// <summary>The current value of <paramref name="parameter"/>. Read it on the owner thread.</summary>
        public T Get<T> (StateParameter<T> parameter) where T : struct
        {
            this.ThrowIfNotMine(parameter);
            return ParameterValueCodec.Decode<T>(m_values[parameter.Slot]);
        }

        /// <summary>
        /// Whether <paramref name="trigger"/> was fired in the settle running now and has not been used up. Outside a
        /// settle this is false, except inside a <see cref="BeginUpdate"/> block it was fired in.
        /// </summary>
        public bool Get (StateTrigger trigger)
        {
            this.ThrowIfNotMine(trigger);

            // Noted, so that if the condition reading it is the one taken, the trigger is used up
            m_triggerReadStamps[trigger.TriggerIndex] = m_conditionStamp;
            return m_values[trigger.Slot] != 0L;
        }

        /// <summary>
        /// Fires <paramref name="trigger"/> and settles. The trigger is true to conditions for that settle only: a
        /// transition taken on it uses it up, and the settle drops it when it ends, taken or not. Fire it again and it
        /// settles again. From another thread, the fire is posted to the owner context.
        /// </summary>
        public void Fire (StateTrigger trigger)
        {
            this.ThrowIfNotMine(trigger);
            if (!this.IsOwnerThread)
            {
                this.PostOrThrow(PostedWrite.kRun, PostedWrite.ForFire(this, trigger));
                return;
            }

            this.FireOnOwnerThread(trigger);
        }

        /// <summary>
        /// Adds <paramref name="delta"/> to the time in state and settles. The units are whatever the caller picks (wall
        /// clock milliseconds, engine-active milliseconds), as long as every <c>after</c> in the definition is in the
        /// same units. A definition with no <c>after</c> never needs this. From another thread, the tick is posted to
        /// the owner context.
        /// </summary>
        /// <remarks>
        /// A delta past the definition's <see cref="StateMachineDefinition.MaxTickDelta"/>, when it has one, is cut to it.
        /// Otherwise the machine takes every timed pass the delta is worth, and a delta worth more passes than
        /// <see cref="StateMachineDefinition.MaxStepsPerSettle"/> throws, the same as a definition that never comes to
        /// rest. A host that ticks from a stopwatch, whose delta can be large after a stall or a debugger break, sets
        /// MaxTickDelta.
        /// </remarks>
        /// <param name="delta">How much time passed, 0 or more</param>
        public void Tick (long delta)
        {
            if (delta < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(delta), delta, "Time in state only moves forward");
            }

            if (m_maxTickDelta > 0L && delta > m_maxTickDelta)
            {
                delta = m_maxTickDelta;
            }

            if (!this.IsOwnerThread)
            {
                this.PostOrThrow(PostedWrite.kRun, PostedWrite.ForTick(this, delta));
                return;
            }

            this.TickOnOwnerThread(delta);
        }

        /// <summary>
        /// Moves the machine to <paramref name="state"/> whatever the transitions say (raising <see cref="StateExited"/>
        /// and <see cref="StateEntered"/>), with time in state back at 0, then settles from there. Forcing the state the
        /// machine is already in does nothing. From another thread, the move is posted to the owner context.
        /// </summary>
        public void ForceState (State state)
        {
            this.ThrowIfNotMine(state);
            if (state.IsAnyState)
            {
                throw new ArgumentException("A machine is never in Any State", nameof(state));
            }

            if (!this.IsOwnerThread)
            {
                this.PostOrThrow(PostedWrite.kRun, PostedWrite.ForForceState(this, state));
                return;
            }

            this.ForceStateOnOwnerThread(state);
        }

        /// <summary>
        /// Groups writes into one settle, run when the outermost block ends: <c>using (machine.BeginUpdate()) { ... }</c>.
        /// On the owner thread only.
        /// </summary>
        public UpdateBlock BeginUpdate ()
        {
            this.ThrowIfNotOwnerThread(nameof(this.BeginUpdate));
            ++m_updateDepth;
            return new UpdateBlock(this);
        }

        // ===========[ Helpers ]===============================================
        private bool IsOwnerThread => Environment.CurrentManagedThreadId == m_ownerThreadId;

        private void SetOnOwnerThread<T> (StateParameter<T> parameter, T value) where T : struct
        {
            this.ThrowIfNotOwnerThread(nameof(this.Set));
            T current = ParameterValueCodec.Decode<T>(m_values[parameter.Slot]);
            if (EqualityComparer<T>.Default.Equals(current, value))
            {
                return;
            }

            m_values[parameter.Slot] = ParameterValueCodec.Encode(value);
            this.RequestSettle();
        }

        private void FireOnOwnerThread (StateTrigger trigger)
        {
            this.ThrowIfNotOwnerThread(nameof(this.Fire));
            this.ThrowIfNotStarted(nameof(this.Fire));
            m_values[trigger.Slot] = 1L;
            this.RequestSettle();
        }

        private void TickOnOwnerThread (long delta)
        {
            this.ThrowIfNotOwnerThread(nameof(this.Tick));
            this.ThrowIfNotStarted(nameof(this.Tick));
            m_timeInState += delta;
            this.RequestSettle();
        }

        private void ForceStateOnOwnerThread (State state)
        {
            this.ThrowIfNotOwnerThread(nameof(this.ForceState));
            this.ThrowIfNotStarted(nameof(this.ForceState));
            if (state == m_currentState)
            {
                return;
            }

            this.MoveTo(state, null, 0L);
            this.RequestSettle();
        }

        private void EndUpdate ()
        {
            this.ThrowIfNotOwnerThread(nameof(this.BeginUpdate));
            if (--m_updateDepth > 0 || !m_isSettleRequested)
            {
                return;
            }

            m_isSettleRequested = false;
            if (m_currentState != null && !m_isSettling)
            {
                this.Settle();
            }
        }

        private void RequestSettle ()
        {
            // Before Start there is nothing to settle: written values wait for Start's settle. During a settle (a write
            //  from inside a hook), the running settle checks every transition again after the step it is on, so it
            //  picks the write up itself rather than starting a settle inside its own.
            if (m_currentState == null || m_isSettling)
            {
                return;
            }

            if (m_updateDepth > 0)
            {
                m_isSettleRequested = true;
                return;
            }

            this.Settle();
        }

        private void Settle ()
        {
            // ------ How a settle runs
            //
            // Each step looks for one transition to take, from the state the machine is in now:
            //  1. Any State's transitions, in the order they were added. The first that passes wins, unless it would enter
            //     the state the machine is already in. Then Any State moves nothing this step and is done. That is what lets
            //     a definition end its Any State list with a catch-all (Normal on true): once an earlier Any State
            //     transition has entered Pressed, say, that same transition is still the first to pass, so Any State stops
            //     there and the catch-all is never reached, and the machine rests in Pressed rather than bouncing to Normal.
            //  2. Otherwise the current state's own transitions, in the order they were added, first passing wins. A state's
            //     own transition to itself is taken: it leaves and re-enters.
            // A timed transition passes once time in state has reached its after, and its condition (if any) passes. Taking
            //  it leaves the time past its after as the new state's time in state, so one long Tick carries on through
            //  several timed states and loses nothing. Any other transition starts the new state at 0.
            // The step repeats until nothing passes. A definition whose conditions never all go false at once would loop
            //  forever, so past the definition's MaxStepsPerSettle steps the settle throws, naming the last states it
            //  went through. The limit counts timed steps too, so a timed loop (a self transition on after, or two states
            //  timing out into each other) handed one Tick worth more passes than the limit throws as well, though it
            //  would have come to rest. That is deliberate: a timed step always eats time, so it could be left out of
            //  the count, but then a huge Tick on a small after would run for as long as its time lasted with nothing to
            //  stop it. The host bounds a Tick with MaxTickDelta instead, or raises MaxStepsPerSettle to take every pass,
            //  and the exception says so.
            //
            // Triggers: Unity resets a trigger when a transition uses it, and leaves an unused one set until something does,
            //  which is a known way for a stale trigger to fire a transition much later. Here a trigger lives only for the
            //  settle it was fired in, dropped at the end, taken or not. Within the settle, a trigger read by the condition
            //  of the transition taken is used up, as in Unity, so a trigger-driven self transition, or a pair of states
            //  that toggle on one trigger, moves once per fire rather than cycling until the step cap throws. Which
            //  triggers a condition read is noted by stamping each trigger read with the condition's stamp (see Get), so
            //  conditions stay plain lambdas.
            //
            // A hook that throws: the state is switched before any hook runs, so the state entered stands, the exception
            //  leaves the settle, and the next settle carries on from there. StateChanged always reports from the state it
            //  last reported, so the next settle that moves also reports what the interrupted one did not.
            m_isSettling = true;
            int steps = 0;
            try
            {
                while (this.TryFindTransition(out StateTransition? transition, out long timeInNextState))
                {
                    if (steps == m_maxStepsPerSettle)
                    {
                        throw this.BuildSettleCycleException(steps);
                    }

                    // The path keeps only the latest states, wrapping around its array
                    m_settlePath[steps % m_settlePath.Length] = transition!.Target;
                    ++steps;
                    this.UseUpTriggersReadByLastCondition();
                    this.MoveTo(transition.Target, transition, timeInNextState);
                }
            }
            finally
            {
                this.DropTriggers();
                m_isSettling = false;
                m_isSettleRequested = false;
            }

            this.ReportIfMoved();
        }

        private bool TryFindTransition (out StateTransition? found, out long timeInNextState)
        {
            State current = m_currentState!;
            StateTransition? anyStateWinner = this.FindFirstPassing(this.Definition.AnyState.LockedTransitions, out timeInNextState);
            if (anyStateWinner != null && anyStateWinner.Target != current)
            {
                found = anyStateWinner;
                return true;
            }

            found = this.FindFirstPassing(current.LockedTransitions, out timeInNextState);
            return found != null;
        }

        private StateTransition? FindFirstPassing (StateTransition[] transitions, out long timeInNextState)
        {
            for (int index = 0; index < transitions.Length; ++index)
            {
                StateTransition transition = transitions[index];
                timeInNextState = 0L;
                if (transition.IsTimed)
                {
                    long after = transition.AfterParameter != null
                        ? Math.Max(0L, ParameterValueCodec.Decode<long>(m_values[transition.AfterParameter.Slot]))
                        : transition.After;

                    if (m_timeInState < after)
                    {
                        continue;
                    }

                    timeInNextState = m_timeInState - after;
                }

                // Every check gets a fresh stamp, even one with no condition, so a trigger read by an earlier condition
                //  that failed is never taken as read by this one
                m_conditionStamp = m_conditionStamp == Int32.MaxValue ? kNoConditionStamp + 1 : m_conditionStamp + 1;
                if (transition.Condition == null || transition.Condition(this))
                {
                    return transition;
                }
            }

            timeInNextState = 0L;
            return null;
        }

        private void MoveTo (State target, StateTransition? enteredBy, long timeInState)
        {
            // Everything about the switch is done before any hook runs, so a hook that throws leaves the machine in the
            //  state it entered, with that state's time and its own (not yet made) cancellation
            State? left = m_currentState;
            CancellationTokenSource? leftCancellation = m_stateCancellation;
            m_stateCancellation = null;
            m_currentState = target;
            m_enteredBy = enteredBy;
            m_timeInState = timeInState;

            // The source has no timer or wait handle, so there is nothing to dispose: anyone still holding its token
            //  can keep reading it, and the source goes when the last token does
            leftCancellation?.Cancel();
            if (left != null)
            {
                this.StateExited?.Invoke(this, left);
            }

            this.StateEntered?.Invoke(this, target);
        }

        private void ReportIfMoved ()
        {
            State current = m_currentState!;
            if (current != m_reportedState)
            {
                State? from = m_reportedState;
                m_reportedState = current;
                m_reportsToRaise.Enqueue(new StateChangedEventArgs(from, current, m_enteredBy));
            }

            // A handler that writes settles the machine from inside the report being raised. Raising that settle's report
            //  right here would reach the handlers after the one writing before the report they are still waiting for, so it
            //  waits its turn, and the loop already running raises it.
            if (m_isReporting)
            {
                return;
            }

            // A handler that throws leaves the reports behind it waiting, and the next settle raises them first
            m_isReporting = true;
            try
            {
                while (m_reportsToRaise.TryDequeue(out StateChangedEventArgs report))
                {
                    this.StateChanged?.Invoke(this, report);
                }
            }
            finally
            {
                m_isReporting = false;
            }
        }

        private void UseUpTriggersReadByLastCondition ()
        {
            for (int index = 0; index < m_triggerSlots.Length; ++index)
            {
                if (m_triggerReadStamps[index] == m_conditionStamp)
                {
                    m_values[m_triggerSlots[index]] = 0L;
                }
            }
        }

        private void DropTriggers ()
        {
            for (int index = 0; index < m_triggerSlots.Length; ++index)
            {
                m_values[m_triggerSlots[index]] = 0L;
                m_triggerReadStamps[index] = kNoConditionStamp;
            }
        }

        private InvalidOperationException BuildSettleCycleException (int steps)
        {
            // Every slot of the path is filled by the time the limit is reached, since the path is never longer than the
            //  limit, and the oldest state sits where the next one would have gone
            int pathLength = m_settlePath.Length;
            int oldest = steps % pathLength;
            var path = new StringBuilder();
            if (steps > pathLength)
            {
                path.Append("... -> ");
            }

            path.Append(m_settlePath[oldest].Name);
            for (int offset = 1; offset < pathLength; ++offset)
            {
                path.Append(" -> ").Append(m_settlePath[(oldest + offset) % pathLength].Name);
            }

            return new InvalidOperationException(
                $"The state machine took more than {m_maxStepsPerSettle} transitions in one settle without coming to rest. "
                + "Either its conditions never all go false at once, or a single Tick carried more time than its timed "
                + $"transitions can take in {m_maxStepsPerSettle} steps. For a Tick, set the definition's MaxTickDelta to "
                + $"limit each one, or raise its MaxStepsPerSettle. It went through: {path}"
            );
        }

        private void PostOrThrow (SendOrPostCallback callback, object write)
        {
            if (m_ownerContext == null)
            {
                throw new InvalidOperationException(
                    "The state machine was written to from a thread other than the one that built it. Give the machine its "
                    + "owner thread's SynchronizationContext at construction to post writes from other threads."
                );
            }

            m_ownerContext.Post(callback, write);
        }

        private void ThrowIfNotOwnerThread (string what)
        {
            if (!this.IsOwnerThread)
            {
                throw new InvalidOperationException(
                    $"{what} must be called on the thread that built the state machine. If a posted write landed on another "
                    + "thread, the SynchronizationContext given at construction is not the building thread's."
                );
            }
        }

        private void ThrowIfNotStarted (string what)
        {
            if (m_currentState == null)
            {
                throw new InvalidOperationException($"{what} needs the state machine to be started first");
            }
        }

        private void ThrowIfNotMine<T> (StateParameter<T> parameter) where T : struct
        {
            if (parameter == null)
            {
                throw new ArgumentNullException(nameof(parameter));
            }

            if (parameter.Definition != this.Definition)
            {
                throw new ArgumentException($"Parameter '{parameter.Name}' belongs to a different definition", nameof(parameter));
            }
        }

        private void ThrowIfNotMine (StateTrigger trigger)
        {
            if (trigger == null)
            {
                throw new ArgumentNullException(nameof(trigger));
            }

            if (trigger.Definition != this.Definition)
            {
                throw new ArgumentException($"Trigger '{trigger.Name}' belongs to a different definition", nameof(trigger));
            }
        }

        private void ThrowIfNotMine (State state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.Definition != this.Definition)
            {
                throw new ArgumentException($"State '{state.Name}' belongs to a different definition", nameof(state));
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>
        /// What <see cref="BeginUpdate"/> returns: ending it (with <c>using</c>, or <see cref="Dispose"/>) ends the block,
        /// and the outermost block's end runs the one settle its writes asked for
        /// </summary>
        public struct UpdateBlock : IDisposable
        {
            private StateMachine? m_machine;

            internal UpdateBlock (StateMachine machine)
            {
                m_machine = machine;
            }

            /// <summary>Ends the block. Ending the same block again does nothing.</summary>
            public void Dispose ()
            {
                StateMachine? machine = m_machine;
                m_machine = null;
                machine?.EndUpdate();
            }
        }

        /// <summary>A parameter write from another thread, on its way to the owner thread</summary>
        private sealed class PostedSet<T> where T : struct
        {
            public static readonly SendOrPostCallback kRun = Run;

            private readonly StateMachine m_machine;
            private readonly StateParameter<T> m_parameter;
            private readonly T m_value;

            public PostedSet (StateMachine machine, StateParameter<T> parameter, T value)
            {
                m_machine = machine;
                m_parameter = parameter;
                m_value = value;
            }

            private static void Run (object? state)
            {
                var write = (PostedSet<T>)state!;
                write.m_machine.SetOnOwnerThread(write.m_parameter, write.m_value);
            }
        }

        /// <summary>A fire, tick or forced state from another thread, on its way to the owner thread</summary>
        private sealed class PostedWrite
        {
            public static readonly SendOrPostCallback kRun = Run;

            private readonly StateMachine m_machine;
            private readonly StateTrigger? m_trigger;
            private readonly long m_delta;
            private readonly State? m_forcedState;

            private PostedWrite (StateMachine machine, StateTrigger? trigger, long delta, State? forcedState)
            {
                m_machine = machine;
                m_trigger = trigger;
                m_delta = delta;
                m_forcedState = forcedState;
            }

            public static PostedWrite ForFire (StateMachine machine, StateTrigger trigger) => new PostedWrite(machine, trigger, 0L, null);
            public static PostedWrite ForTick (StateMachine machine, long delta) => new PostedWrite(machine, null, delta, null);
            public static PostedWrite ForForceState (StateMachine machine, State state) => new PostedWrite(machine, null, 0L, state);

            private static void Run (object? state)
            {
                var write = (PostedWrite)state!;
                if (write.m_trigger != null)
                {
                    write.m_machine.FireOnOwnerThread(write.m_trigger);
                }
                else if (write.m_forcedState != null)
                {
                    write.m_machine.ForceStateOnOwnerThread(write.m_forcedState);
                }
                else
                {
                    write.m_machine.TickOnOwnerThread(write.m_delta);
                }
            }
        }
    }
}
