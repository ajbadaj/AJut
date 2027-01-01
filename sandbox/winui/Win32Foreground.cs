namespace AJutShowRoomWinUI
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// Puts a window in front of another program's, which Windows only allows a process that has been given the right to
    /// </summary>
    internal static class Win32Foreground
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow (nint window);
    }
}
