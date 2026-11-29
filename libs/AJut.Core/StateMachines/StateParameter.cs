// AJut.Core leaves nullable reference types off, and this code is written with them on
#nullable enable

namespace AJut.StateMachines
{
    /// <summary>
    /// A typed parameter of a <see cref="StateMachineDefinition"/>: a fact the host writes with
    /// <see cref="StateMachine.Set"/>, and conditions read with <see cref="IStateMachineView.Get"/>. Made with
    /// <see cref="StateMachineDefinition.AddParameter"/>, and holds bool, int, long, float or an enum.
    /// </summary>
    /// <typeparam name="T">The type of value the parameter holds</typeparam>
    public sealed class StateParameter<T> where T : struct
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        internal StateParameter (StateMachineDefinition definition, string name, int slot, T defaultValue)
        {
            this.Definition = definition;
            this.Name = name;
            this.Slot = slot;
            this.DefaultValue = defaultValue;
        }

        // ===========[ Properties ]============================================
        /// <summary>The definition the parameter belongs to</summary>
        public StateMachineDefinition Definition { get; }

        /// <summary>The parameter's name, unique among its definition's parameters and triggers</summary>
        public string Name { get; }

        /// <summary>The value every machine made from the definition starts with</summary>
        public T DefaultValue { get; }

        /// <summary>Where a machine keeps this parameter's value</summary>
        internal int Slot { get; }

        // ===========[ Public Interface Methods ]==============================
        public override string ToString () => this.Name;
    }
}
