namespace AJut.Core.CrashHost
{
    using System;

    /// <summary>
    /// The native calls the crash host needs, whichever system it is on: keeping a crash from putting up dialogs, and crashing with
    /// no managed code on the stack.
    /// </summary>
    public static class CrashHostNatives
    {
        // Nothing is mapped at the very bottom of the address space, so reading from here faults
        private static readonly IntPtr kUnmappedAddress = new IntPtr(0x10);

        /// <summary>
        /// Keeps a crash from sitting on an error dialog nobody is there to close.
        /// </summary>
        public static void SuppressCrashDialogs ()
        {
            if (OperatingSystem.IsWindows())
            {
                WindowsCrashNatives.SuppressCrashDialogs();
            }
            else if (OperatingSystem.IsLinux())
            {
                LinuxCrashNatives.SuppressCrashReports();
            }
        }

        /// <summary>
        /// Starts a native thread running strlen on an unmapped address, which access violates with no managed code on its
        /// stack. Starting a thread AT an unmapped address instead gets the process killed by Control Flow Guard on Windows, which
        /// is a fail fast rather than an access violation.
        /// </summary>
        public static void StartThreadThatAccessViolates ()
        {
            if (OperatingSystem.IsWindows())
            {
                WindowsCrashNatives.StartStrlenThread(kUnmappedAddress);
            }
            else if (OperatingSystem.IsLinux())
            {
                LinuxCrashNatives.StartStrlenThread(kUnmappedAddress);
            }
            else
            {
                throw new PlatformNotSupportedException();
            }
        }
    }
}
