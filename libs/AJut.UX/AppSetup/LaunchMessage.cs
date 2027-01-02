namespace AJut.UX
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.InteropServices;

    /// <summary>
    /// How a launch is written for the trip from a second copy of an app to the running one. Reading trusts nothing: any
    /// process the same user runs can write to the pipe this comes off.
    /// </summary>
    internal static class LaunchMessage
    {
        /// <summary>The marker and the body's size in bytes, which come before the body</summary>
        public const int kHeaderSize = 2 * sizeof(int);

        /// <summary>
        /// The most a body can be. Linux has the longest command lines: 6 MB at most, which it counts as a byte or more for each
        /// character and nine for each argument. Here those are two and four, so none of them comes to more than 12 MB.
        /// </summary>
        public const int kMaxBodySize = 16 * 1024 * 1024;

        // "AJL1". The last character is the format's version, since two builds of an app can have different AJut versions, such as
        //  while it is being updated. A running copy drops what it can't read and goes on, and the copy that sent it gets no
        //  answer, which its AnswerTimeout is for. So neither can harm the other, but a change to what every launch sends still
        //  has to be one that older versions can read.
        private const int kMarker = 0x314C4A41;

        // What the first number in the body says about the rest. Windows never sends a startup token, so what it sends is what
        //  versions from before there were any expect.
        private const int kHasAttachment = 1;
        private const int kHasStartupToken = 2;

        // ===========[ Public Interface Methods ]===================================

        /// <summary>The whole message, header included</summary>
        /// <param name="hasAttachment">Something more goes to the running copy by another way, see <see cref="AJutSingleInstanceAppCore.FindAttachment"/></param>
        /// <param name="startupToken">See <see cref="AJutSingleInstanceAppCore.FindStartupToken"/></param>
        public static byte[] Write (IReadOnlyList<string> arguments, string workingFolder, bool hasAttachment = false, string? startupToken = null)
        {
            int bodySize = (2 * sizeof(int)) + SizeOf(workingFolder) + ((startupToken == null) ? 0 : SizeOf(startupToken));
            foreach (string argument in arguments)
            {
                bodySize += SizeOf(argument);
            }

            byte[] message = new byte[kHeaderSize + bodySize];
            Span<byte> remaining = message;
            WriteInt(ref remaining, kMarker);
            WriteInt(ref remaining, bodySize);
            WriteInt(ref remaining, (hasAttachment ? kHasAttachment : 0) | ((startupToken == null) ? 0 : kHasStartupToken));
            WriteText(ref remaining, workingFolder);
            WriteInt(ref remaining, arguments.Count);
            foreach (string argument in arguments)
            {
                WriteText(ref remaining, argument);
            }

            if (startupToken != null)
            {
                WriteText(ref remaining, startupToken);
            }

            return message;
        }

        /// <summary>The size of the body that follows, or false for a header that isn't one of these or asks for too much</summary>
        public static bool TryReadHeader (ReadOnlySpan<byte> header, out int bodySize)
        {
            bodySize = 0;
            return TryReadInt(ref header, out int marker)
                && (marker == kMarker)
                && TryReadInt(ref header, out bodySize)
                && (bodySize >= 0)
                && (bodySize <= kMaxBodySize);
        }

        /// <summary>The launch a body holds, or false for a body that does not add up</summary>
        public static bool TryReadBody (ReadOnlySpan<byte> body, [NotNullWhen(true)] out AnotherLaunchEventArgs? launch, out bool hasAttachment, out string? startupToken)
        {
            launch = null;
            startupToken = null;
            bool isLongEnough = TryReadInt(ref body, out int whatElse);
            hasAttachment = (whatElse & kHasAttachment) != 0;
            if (!isLongEnough
                || !TryReadText(ref body, out string? workingFolder)
                || !TryReadInt(ref body, out int argumentCount))
            {
                return false;
            }

            // Every argument takes at least its length, so a count the rest can't hold is refused before it sizes anything
            if ((argumentCount < 0) || (argumentCount > body.Length / sizeof(int)))
            {
                return false;
            }

            string[] arguments = new string[argumentCount];
            for (int index = 0; index < argumentCount; ++index)
            {
                if (!TryReadText(ref body, out string? argument))
                {
                    return false;
                }

                arguments[index] = argument;
            }

            if (((whatElse & kHasStartupToken) != 0) && !TryReadText(ref body, out startupToken))
            {
                return false;
            }

            if (!body.IsEmpty)
            {
                return false;
            }

            launch = new AnotherLaunchEventArgs(arguments, workingFolder);
            return true;
        }

        // ===========[ Helper Methods ]===================================

        // Text goes as its own two byte characters and not as UTF-8: a Windows file name can hold half of a surrogate pair,
        //  which every Encoding replaces, and the path would no longer lead to the file.
        private static int SizeOf (string text) => sizeof(int) + (text.Length * sizeof(char));

        private static void WriteInt (ref Span<byte> remaining, int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(remaining, value);
            remaining = remaining.Slice(sizeof(int));
        }

        private static void WriteText (ref Span<byte> remaining, string text)
        {
            WriteInt(ref remaining, text.Length);
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(text.AsSpan());
            bytes.CopyTo(remaining);
            remaining = remaining.Slice(bytes.Length);
        }

        private static bool TryReadInt (ref ReadOnlySpan<byte> remaining, out int value)
        {
            if (!BinaryPrimitives.TryReadInt32LittleEndian(remaining, out value))
            {
                return false;
            }

            remaining = remaining.Slice(sizeof(int));
            return true;
        }

        private static bool TryReadText (ref ReadOnlySpan<byte> remaining, [NotNullWhen(true)] out string? text)
        {
            text = null;
            if (!TryReadInt(ref remaining, out int length) || (length < 0) || (length > remaining.Length / sizeof(char)))
            {
                return false;
            }

            int byteCount = length * sizeof(char);
            text = new string(MemoryMarshal.Cast<byte, char>(remaining.Slice(0, byteCount)));
            remaining = remaining.Slice(byteCount);
            return true;
        }
    }
}
