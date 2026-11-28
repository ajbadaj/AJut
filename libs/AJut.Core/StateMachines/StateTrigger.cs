// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    /// <summary>
    /// A one-off event of a <see cref="StateMachineDefinition"/>, fired with <see cref="StateMachine.Fire"/> and read by
    /// conditions with <see cref="IStateMachineView.Get(StateTrigger)"/>. A trigger is true only during the settle it was
    /// fired in: a transition taken on it uses it up, and the settle drops it when it ends, taken or not. Made with
    /// <see cref="StateMachineDefinition.AddTrigger"/>.
    /// </summary>
    public sealed class StateTrigger
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        internal StateTrigger (StateMachineDefinition definition, string name, int slot, int triggerIndex)
        {
            this.Definition = definition;
            this.Name = name;
            this.Slot = slot;
            this.TriggerIndex = triggerIndex;
        }

        // ===========[ Properties ]============================================
        /// <summary>The definition the trigger belongs to</summary>
        public StateMachineDefinition Definition { get; }

        /// <summary>The trigger's name, unique among its definition's parameters and triggers</summary>
        public string Name { get; }

        /// <summary>Where a machine keeps whether this trigger is fired</summary>
        internal int Slot { get; }

        /// <summary>This trigger's place among its definition's triggers, in the order they were added</summary>
        internal int TriggerIndex { get; }

        // ===========[ Public Interface Methods ]==============================
        public override string ToString () => this.Name;
    }
}
