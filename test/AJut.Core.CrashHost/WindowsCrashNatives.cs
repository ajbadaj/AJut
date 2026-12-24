namespace AJut.Core.CrashHost
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The crash host's native calls on Windows
    /// </summary>
    internal static class WindowsCrashNatives
    {
        private const uint SEM_FAILCRITICALERRORS = 0x0001;
        private const uint SEM_NOGPFAULTERRORBOX = 0x0002;
        private const uint SEM_NOOPENFILEERRORBOX = 0x8000;

        [DllImport("kernel32.dll")]
        private static extern uint SetErrorMode (uint mode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateThread (IntPtr threadAttributes, UIntPtr stackSize, IntPtr startAddress, IntPtr parameter, uint creationFlags, out uint threadId);

        /// <summary>
        /// Keeps Windows from popping up a dialog about the crash
        /// </summary>
        public static void SuppressCrashDialogs ()
        {
            SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX | SEM_NOOPENFILEERRORBOX);
        }

        /// <summary>
        /// Starts a native thread running strlen on an address
        /// </summary>
        public static void StartStrlenThread (IntPtr address)
        {
            IntPtr strlen = NativeLibrary.GetExport(NativeLibrary.Load("msvcrt.dll"), "strlen");
            CreateThread(IntPtr.Zero, UIntPtr.Zero, strlen, address, 0, out _);
        }
    }
}
