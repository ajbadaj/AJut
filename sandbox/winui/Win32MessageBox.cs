namespace AJutShowRoomWinUI
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Windows' own message box, for asking something before XAML has started and there is anything to show a dialog in
    /// </summary>
    internal static class Win32MessageBox
    {
        private const uint MB_YESNOCANCEL = 0x3;
        private const uint MB_SETFOREGROUND = 0x10000;

        /// <summary>The button pressed, as Windows numbers them (IDCANCEL, IDYES, and IDNO)</summary>
        public enum eAnswer
        {
            /// <summary>Cancel, Escape, or the box was closed</summary>
            Cancel = 2,

            /// <summary>Yes</summary>
            Yes = 6,

            /// <summary>No</summary>
            No = 7,
        }

        public static eAnswer AskYesNoCancel (string title, string question)
            => (eAnswer)MessageBoxW(IntPtr.Zero, question, title, MB_YESNOCANCEL | MB_SETFOREGROUND);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MessageBoxW (IntPtr owner, string text, string caption, uint type);
    }
}
