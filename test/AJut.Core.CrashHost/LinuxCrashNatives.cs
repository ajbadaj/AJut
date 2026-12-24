namespace AJut.Core.CrashHost
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The crash host's native calls on Linux
    /// </summary>
    internal static class LinuxCrashNatives
    {
        private const int PR_SET_DUMPABLE = 4;
        private const nuint SUID_DUMP_DISABLE = 0;
        private const string kCLibrary = "libc.so.6";

        [DllImport(kCLibrary)]
        private static extern int prctl (int option, nuint arg2, nuint arg3, nuint arg4, nuint arg5);

        [DllImport(kCLibrary)]
        private static extern int pthread_create (out nuint thread, IntPtr attributes, IntPtr startAddress, IntPtr parameter);

        /// <summary>
        /// Keeps the kernel from handing the crash to the system's crash reporter, which would write a dump for each one, and on
        /// some desktops show a dialog about it. It goes for the whole process and no other.
        /// </summary>
        public static void SuppressCrashReports () => prctl(PR_SET_DUMPABLE, SUID_DUMP_DISABLE, 0, 0, 0);

        /// <summary>
        /// Starts a native thread running strlen on an address
        /// </summary>
        public static void StartStrlenThread (IntPtr address)
        {
            IntPtr strlen = NativeLibrary.GetExport(NativeLibrary.Load(kCLibrary), "strlen");
            pthread_create(out _, IntPtr.Zero, strlen, address);
        }
    }
}
