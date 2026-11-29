// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    /// <summary>
    /// The read-only face of a running <see cref="StateMachine"/>, which is what a transition's condition is given.
    /// A condition reads only these: the machine's parameters, its triggers, and its time in state. Anything else can
    /// change without the machine knowing, and the machine then never settles again on it (see
    /// <see cref="State.AddTransition(State, System.Func{IStateMachineView, bool})"/>).
    /// </summary>
    public interface IStateMachineView
    {
        /// <summary>
        /// The state the machine is in, or null before <see cref="StateMachine.Start"/>
        /// </summary>
        State? CurrentState { get; }

        /// <summary>
        /// How long the machine has been in its current state, in whatever units its <see cref="StateMachine.Tick"/>
        /// calls add
        /// </summary>
        long TimeInState { get; }

        /// <summary>The current value of <paramref name="parameter"/></summary>
        T Get<T> (StateParameter<T> parameter) where T : struct;

        /// <summary>Whether <paramref name="trigger"/> was fired in this settle and has not been used up yet</summary>
        bool Get (StateTrigger trigger);
    }
}
