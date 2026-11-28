// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    /// <summary>
    /// What <see cref="StateMachine.StateChanged"/> reports: where the machine was, where it came to rest, and the
    /// transition that brought it there
    /// </summary>
    /// <param name="From">The state last reported, or null when this is the report <see cref="StateMachine.Start"/>
    /// makes</param>
    /// <param name="To">The state the machine came to rest in</param>
    /// <param name="Transition">The transition that entered <paramref name="To"/>, or null when it was entered by
    /// <see cref="StateMachine.Start"/> or <see cref="StateMachine.ForceState"/></param>
    public readonly record struct StateChangedEventArgs (State? From, State To, StateTransition? Transition);
}
