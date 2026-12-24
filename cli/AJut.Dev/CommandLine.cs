namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>Works out which command was typed and runs it</summary>
    public sealed class CommandLine
    {
        private static readonly string[] kHelpFlags = { "--help", "-h", "-?" };
        private const string kHelpCommand = "help";

        private readonly Terminal m_terminal;
        private readonly IReadOnlyList<DevCommand> m_commands;

        public CommandLine (Terminal terminal, string folder, NuGetIndex nuget)
        {
            m_terminal = terminal;
            m_commands =
            [
                new ApplyAJutVersionCommand(terminal, folder, AJutPackageVersions.ReadBuiltIn(), nuget),
                new PublishToNuGetCommand(terminal, folder, nuget),
                new TagCommand(terminal, folder, nuget),
                new ThemeCommand(terminal, folder),
            ];
        }

        public async Task<eExitCode> RunAsync (IReadOnlyList<string> arguments)
        {
            try
            {
                return await this.RunCommandAsync(arguments);
            }
            catch (AJutDevException exc)
            {
                m_terminal.SayError(exc.Message);
                return exc.ExitCode;
            }
        }

        private async Task<eExitCode> RunCommandAsync (IReadOnlyList<string> arguments)
        {
            // 1. Help: ajut.dev --help, ajut.dev help tag, ajut.dev tag --help
            bool isHelp = arguments.Any(kHelpFlags.Contains) || arguments.FirstOrDefault() == kHelpCommand;
            string name = arguments.FirstOrDefault(a => a != kHelpCommand && !kHelpFlags.Contains(a));
            if (isHelp && name == null)
            {
                this.SayCommands();
                return eExitCode.Success;
            }

            // 2. No command: a person gets to pick one, and anything else gets the list and an error
            if (name == null)
            {
                this.SayCommands();
                DevCommand picked = m_terminal.CanAsk ? this.AskForCommand() : null;
                return picked == null ? eExitCode.BadUsage : await picked.RunAsync(picked.AskForParameters());
            }

            // 3. A command
            DevCommand command = m_commands.FirstOrDefault(c => c.Name == name)
                ?? throw new AJutDevException(eExitCode.BadUsage, $"There's no command '{name}'. The commands are: {String.Join(", ", m_commands.Select(c => c.Name))}.");
            if (isHelp)
            {
                m_terminal.Say(command.Help);
                return eExitCode.Success;
            }

            return await command.RunAsync(arguments.Skip(1).ToList());
        }

        private void SayCommands ()
        {
            m_terminal.Say("ajut.dev <command>");
            m_terminal.Say();
            for (int index = 0; index < m_commands.Count; ++index)
            {
                m_terminal.Say($"  {index + 1}. {m_commands[index].Name}");
                m_terminal.Say($"     {m_commands[index].Summary}");
            }

            m_terminal.Say();
            m_terminal.Say("ajut.dev <command> --help says more about one.");
        }

        private DevCommand AskForCommand ()
        {
            m_terminal.Say();
            while (true)
            {
                string answer = m_terminal.Ask("Which one? (its number or name, Enter to stop)");
                if (answer.Length == 0)
                {
                    return null;
                }

                DevCommand picked = Int32.TryParse(answer, out int number)
                    ? m_commands.ElementAtOrDefault(number - 1)
                    : m_commands.FirstOrDefault(c => c.Name.Equals(answer, StringComparison.OrdinalIgnoreCase));
                if (picked != null)
                {
                    return picked;
                }

                m_terminal.Say($"{answer} isn't one of them.");
            }
        }
    }
}
