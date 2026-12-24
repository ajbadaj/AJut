namespace AJut.Dev
{
    using System;
    using System.IO;

    /// <summary>
    /// Where ajut.dev writes, and whether there's a person there to ask. A script or an agent never gets a question it
    /// can't answer: when input or output goes anywhere but a terminal, a missing parameter is an error instead.
    /// </summary>
    public sealed class Terminal
    {
        private readonly TextReader m_input;
        private readonly TextWriter m_output;
        private readonly TextWriter m_errors;

        public Terminal (TextReader input, TextWriter output, TextWriter errors, bool canAsk)
        {
            m_input = input;
            m_output = output;
            m_errors = errors;
            this.CanAsk = canAsk;
        }

        public bool CanAsk { get; }

        public static Terminal ForConsole ()
        {
            return new Terminal(Console.In, Console.Out, Console.Error, !Console.IsInputRedirected && !Console.IsOutputRedirected);
        }

        public void Say (string line = "") => m_output.WriteLine(line);

        public void SayError (string line) => m_errors.WriteLine(line);

        /// <summary>Asks, and gives back the trimmed answer: empty for a bare Enter, or for the end of the input</summary>
        public string Ask (string question)
        {
            m_output.Write($"{question} ");
            return m_input.ReadLine()?.Trim() ?? String.Empty;
        }
    }
}
