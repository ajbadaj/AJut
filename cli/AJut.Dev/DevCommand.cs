namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>One of ajut.dev's commands</summary>
    public abstract class DevCommand
    {
        protected DevCommand (Terminal terminal)
        {
            this.Terminal = terminal;
        }

        /// <summary>What is typed to run it</summary>
        public abstract string Name { get; }

        /// <summary>One line, for the list of commands</summary>
        public abstract string Summary { get; }

        /// <summary>The whole help text</summary>
        public abstract string Help { get; }

        protected Terminal Terminal { get; }

        public abstract Task<eExitCode> RunAsync (IReadOnlyList<string> arguments);

        /// <summary>
        /// Asks for the parameters worth asking about when the command was picked from the list instead of typed, which left
        /// no chance to give any
        /// </summary>
        public virtual IReadOnlyList<string> AskForParameters () => [];
    }
}
