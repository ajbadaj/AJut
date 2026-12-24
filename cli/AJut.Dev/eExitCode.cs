namespace AJut.Dev
{
    /// <summary>What ajut.dev hands back to the shell. The help text lists the same numbers.</summary>
    public enum eExitCode
    {
        /// <summary>It did what was asked, or everything was already that way</summary>
        Success = 0,

        /// <summary>Something went wrong, and the output says what</summary>
        Failed = 1,

        /// <summary>The command line can't be run as written, or a parameter is missing and there's nobody at a terminal to ask</summary>
        BadUsage = 2,

        /// <summary>There are no AJut package references here, which usually means the wrong folder</summary>
        NothingFound = 3,

        /// <summary>nuget.org couldn't be read, or doesn't have the version asked for. No file was changed.</summary>
        VersionNotAvailable = 4,

        /// <summary>Everything that could be set was, and at least one reference was left for a person to set</summary>
        LeftForAPerson = 5,
    }
}
