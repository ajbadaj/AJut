// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    using System;

    /// <summary>
    /// A transition of a <see cref="StateMachineDefinition"/>, from a state (or <see cref="StateMachineDefinition.AnyState"/>)
    /// to another. Made with <see cref="State.AddTransition(State, Func{IStateMachineView, bool})"/> or one of its timed
    /// overloads, and reported by <see cref="StateMachine.StateChanged"/>.
    /// </summary>
    public sealed class StateTransition
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        internal StateTransition (
            State source,
            State target,
            Func<IStateMachineView, bool>? condition,
            bool isTimed,
            long after,
            StateParameter<long>? afterParameter
        )
        {
            this.Source = source;
            this.Target = target;
            this.Condition = condition;
            this.IsTimed = isTimed;
            this.After = after;
            this.AfterParameter = afterParameter;
        }

        // ===========[ Properties ]============================================
        /// <summary>The state the transition leaves, which is <see cref="StateMachineDefinition.AnyState"/> for one that
        /// leaves every state</summary>
        public State Source { get; }

        /// <summary>The state the transition enters</summary>
        public State Target { get; }

        /// <summary>Whether the transition waits on time in state (it was added with an <c>after</c>), as well as on any
        /// condition</summary>
        public bool IsTimed { get; }

        /// <summary>What must hold for the transition to be taken, or null when only time matters</summary>
        internal Func<IStateMachineView, bool>? Condition { get; }

        /// <summary>The fixed time in state the transition waits for, 0 when it waits for none or uses
        /// <see cref="AfterParameter"/></summary>
        internal long After { get; }

        /// <summary>The parameter holding the time in state the transition waits for, or null</summary>
        internal StateParameter<long>? AfterParameter { get; }

        // ===========[ Public Interface Methods ]==============================
        public override string ToString () => $"{this.Source} -> {this.Target}";
    }
}
