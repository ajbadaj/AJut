// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A state of a <see cref="StateMachineDefinition"/>, made with <see cref="StateMachineDefinition.AddState"/>, or
    /// the definition's <see cref="StateMachineDefinition.AnyState"/>. Its transitions are checked in the order they
    /// were added, and the first one that passes is taken.
    /// </summary>
    public sealed class State
    {
        private readonly List<StateTransition> m_transitions = new List<StateTransition>();
        private StateTransition[] m_lockedTransitions = Array.Empty<StateTransition>();

        // ===========[ Setup/Construction/Teardown ]===========================
        internal State (StateMachineDefinition definition, string name, bool isAnyState)
        {
            this.Definition = definition;
            this.Name = name;
            this.IsAnyState = isAnyState;
        }

        // ===========[ Properties ]============================================
        /// <summary>The definition the state belongs to</summary>
        public StateMachineDefinition Definition { get; }

        /// <summary>The state's name, for lookup and logs</summary>
        public string Name { get; }

        /// <summary>Whether this is the definition's <see cref="StateMachineDefinition.AnyState"/>, whose transitions are
        /// checked from every state, and which is never a state a machine is in</summary>
        public bool IsAnyState { get; }

        /// <summary>The state's transitions, in the order they were added</summary>
        public IReadOnlyList<StateTransition> Transitions => m_transitions;

        /// <summary>The transitions as an array, once the definition is locked, so a settle walks them without allocating</summary>
        internal StateTransition[] LockedTransitions => m_lockedTransitions;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Adds a transition to <paramref name="target"/>, taken when <paramref name="condition"/> passes
        /// </summary>
        /// <param name="target">The state to enter. A state's transition to itself leaves and re-enters it; one from
        /// <see cref="StateMachineDefinition.AnyState"/> to the state the machine is already in is never taken.</param>
        /// <param name="condition">What must hold, read from the machine it is given and nothing else (see remarks)</param>
        /// <remarks>
        /// <para>
        /// A condition reads only the machine's parameters, triggers and time in state. The machine settles when one of
        /// those changes, and at no other moment, so a condition that reads anything else goes stale: whatever it read
        /// changes, nothing tells the machine, and the machine stays where it is until some unrelated write happens to
        /// settle it. For example, a condition reading a button's IsPointerOver property directly works until a pointer
        /// exit is missed, and then the button shows hover forever. The fix is for the host to copy the fact into a
        /// parameter (<c>m.Set(IsPointerOver, this.IsPointerOver)</c>) whenever the source could have changed, and for
        /// the condition to read the parameter.
        /// </para>
        /// <para>
        /// The mistakes, besides reading an outside property: reading a UI or dependency property (stale, and it throws
        /// off the UI thread), reading the clock (DateTime.Now, a stopwatch; use <see cref="IStateMachineView.TimeInState"/>
        /// and <see cref="StateMachine.Tick"/>), taking locks, doing I/O or awaiting, allocating (LINQ, building strings,
        /// boxing), causing side effects (a condition may run several times in one settle), and capturing an owner.
        /// </para>
        /// <para>
        /// A definition is usually built once and shared for the life of the app, so a condition that captures an owner
        /// keeps that owner alive just as long. A <c>static</c> lambda, with its parameter handles in static fields,
        /// cannot capture anything.
        /// </para>
        /// </remarks>
        public StateTransition AddTransition (State target, Func<IStateMachineView, bool> condition)
        {
            if (condition == null)
            {
                throw new ArgumentNullException(nameof(condition));
            }

            return this.AddTransitionChecked(target, condition, false, 0L, null);
        }

        /// <summary>
        /// Adds a transition to <paramref name="target"/>, taken once the machine has been in its current state for
        /// <paramref name="after"/>, and <paramref name="condition"/> (if any) passes
        /// </summary>
        /// <param name="target">The state to enter, as in <see cref="AddTransition(State, Func{IStateMachineView, bool})"/></param>
        /// <param name="after">The time in state to wait for, in the units the machine's <see cref="StateMachine.Tick"/>
        /// calls use. Taking it leaves the time past <paramref name="after"/> as the new state's time in state, so a
        /// long tick carries on through later timed transitions.</param>
        /// <param name="condition">What must also hold, or null for time alone, under the same rules as
        /// <see cref="AddTransition(State, Func{IStateMachineView, bool})"/></param>
        public StateTransition AddTransition (State target, long after, Func<IStateMachineView, bool>? condition = null)
        {
            if (after < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(after), after, "A transition cannot wait for a negative time in state");
            }

            return this.AddTransitionChecked(target, condition, true, after, null);
        }

        /// <summary>
        /// Adds a transition to <paramref name="target"/>, taken once the machine has been in its current state for the
        /// time the <paramref name="after"/> parameter holds, and <paramref name="condition"/> (if any) passes. A negative
        /// value counts as no wait.
        /// </summary>
        /// <param name="target">The state to enter, as in <see cref="AddTransition(State, Func{IStateMachineView, bool})"/></param>
        /// <param name="after">The parameter holding the time in state to wait for, read each time the transition is checked</param>
        /// <param name="condition">What must also hold, or null for time alone, under the same rules as
        /// <see cref="AddTransition(State, Func{IStateMachineView, bool})"/></param>
        public StateTransition AddTransition (State target, StateParameter<long> after, Func<IStateMachineView, bool>? condition = null)
        {
            if (after == null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            if (after.Definition != this.Definition)
            {
                throw new ArgumentException($"Parameter '{after.Name}' belongs to a different definition", nameof(after));
            }

            return this.AddTransitionChecked(target, condition, true, 0L, after);
        }

        public override string ToString () => this.Name;

        // ===========[ Helpers ]===============================================
        /// <summary>Stops further transitions being added, and keeps them as an array for settles to walk</summary>
        internal void Lock ()
        {
            m_lockedTransitions = m_transitions.ToArray();
        }

        private StateTransition AddTransitionChecked (
            State target,
            Func<IStateMachineView, bool>? condition,
            bool isTimed,
            long after,
            StateParameter<long>? afterParameter
        )
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (target.Definition != this.Definition)
            {
                throw new ArgumentException($"State '{target.Name}' belongs to a different definition", nameof(target));
            }

            if (target.IsAnyState)
            {
                throw new ArgumentException("A transition cannot enter Any State, which is never a state a machine is in", nameof(target));
            }

            var transition = new StateTransition(this, target, condition, isTimed, after, afterParameter);
            this.Definition.AddTransitionWhileUnlocked(m_transitions, transition);
            return transition;
        }
    }
}
