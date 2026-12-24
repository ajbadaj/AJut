namespace AJut.Dev
{
    using System;

    /// <summary>
    /// A failure ajut.dev knows how to explain. The message is written for whoever ran the command, who sees it alone, with
    /// no stack trace.
    /// </summary>
    public class AJutDevException : Exception
    {
        public AJutDevException (eExitCode exitCode, string message, Exception inner = null) : base(message, inner)
        {
            this.ExitCode = exitCode;
        }

        public eExitCode ExitCode { get; }
    }
}
