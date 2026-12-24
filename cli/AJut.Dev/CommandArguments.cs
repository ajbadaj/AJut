namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>What was typed after a command's name, sorted into flags, options with a value, and plain values</summary>
    public sealed class CommandArguments
    {
        private readonly HashSet<string> m_flags = new HashSet<string>();
        private readonly Dictionary<string, string> m_options = new Dictionary<string, string>();
        private readonly List<string> m_values = new List<string>();

        private CommandArguments ()
        {
        }

        /// <summary>
        /// Sorts the arguments, and refuses any the command doesn't take: one left out silently, such as a misspelled
        /// --show-only, could change files that were only meant to be looked at.
        /// </summary>
        /// <param name="flags">The flags the command takes, such as --show-only</param>
        /// <param name="options">The options it takes that have a value, as --repo folder or --repo=folder</param>
        /// <param name="maxValues">How many plain values it takes</param>
        public static CommandArguments Parse (IReadOnlyList<string> arguments, string[] flags, string[] options, int maxValues)
        {
            CommandArguments parsed = new CommandArguments();
            for (int index = 0; index < arguments.Count; ++index)
            {
                string argument = arguments[index];
                if (!argument.StartsWith('-'))
                {
                    if (parsed.m_values.Count == maxValues)
                    {
                        throw BadUsage($"'{argument}' is one value too many.");
                    }

                    parsed.m_values.Add(argument);
                    continue;
                }

                if (flags.Contains(argument))
                {
                    parsed.m_flags.Add(argument);
                    continue;
                }

                string[] nameAndValue = argument.Split('=', 2);
                if (!options.Contains(nameAndValue[0]))
                {
                    throw BadUsage($"There's no '{argument}' here.");
                }

                string value = nameAndValue.Length == 2 ? nameAndValue[1] : arguments.ElementAtOrDefault(++index);
                if (String.IsNullOrWhiteSpace(value) || (nameAndValue.Length == 1 && value.StartsWith('-')))
                {
                    throw BadUsage($"{nameAndValue[0]} needs a value after it.");
                }

                parsed.m_options[nameAndValue[0]] = value;
            }

            return parsed;
        }

        public bool Has (string flag) => m_flags.Contains(flag);

        public string OptionOrNull (string option) => m_options.GetValueOrDefault(option);

        public string ValueOrNull (int index) => m_values.ElementAtOrDefault(index);

        private static AJutDevException BadUsage (string message) => new AJutDevException(eExitCode.BadUsage, message);
    }
}
