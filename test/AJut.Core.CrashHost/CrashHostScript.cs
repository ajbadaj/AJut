namespace AJut.Core.CrashHost
{
    using System;

    /// <summary>
    /// The ways the crash host can die. Each one ends the process without any of the normal shutdown running.
    /// </summary>
    public enum eCrashHostDeath
    {
        /// <summary><see cref="System.Environment.FailFast(string)"/> - no handlers, no finalizers, gone.</summary>
        FailFast,

        /// <summary>Unbounded recursion. The runtime can't recover from a stack overflow, so it takes the process down.</summary>
        StackOverflow,

        /// <summary>An exception nobody catches, thrown on a thread of its own.</summary>
        UnhandledException,

        /// <summary>A native thread jumping to an address that isn't there - a crash with no managed code in the way.</summary>
        AccessViolation,

        /// <summary>No death at all: the program gets to the end and returns.</summary>
        NormalExit,
    }

    /// <summary>
    /// What the crash host logs before it dies, and what it can be told to do instead, shared with the tests so they know what
    /// to count.
    /// </summary>
    public static class CrashHostScript
    {
        /// <summary>The crash host's own file, which a project that references it gets a copy of</summary>
        public static readonly string kHostFileName = "AJut.Core.CrashHost" + (OperatingSystem.IsWindows() ? ".exe" : "");

        public const int kBurstLineCount = 2000;
        public const int kTrailingLineCount = 200;

        /// <summary>
        /// First argument: print <see cref="kProcessIdPrefix"/> and the process id, then wait to be killed
        /// </summary>
        public const string kWaitCommand = "wait";

        /// <summary>
        /// First argument: print <see cref="kProcessIdPrefix"/> and the process id, then as many lines as the second argument
        /// says on standard output and on standard error, both at once, then exit with 0
        /// </summary>
        public const string kPrintCommand = "print";

        /// <summary>How long <see cref="kWaitCommand"/> waits before it exits by itself, so none is ever left behind</summary>
        public const int kLongestWaitInMilliseconds = 180000;

        public const string kProcessIdPrefix = "PID ";
        public const string kOutputLine = "out";
        public const string kErrorLine = "err";

        public const string kBurstTag = "[BURST]";
        public const string kErrorTag = "[ERROR-LINE]";
        public const string kTrailingTag = "[TRAIL]";
        public const string kLastTag = "[LAST-LINE]";

        /// <summary>Passed to have the log file stall after the last line, with this many more logged behind it</summary>
        public const string kStallArg = "stall";
        public const int kStalledLineCount = 100;
        public const string kStalledTag = "[STALLED]";
    }
}
