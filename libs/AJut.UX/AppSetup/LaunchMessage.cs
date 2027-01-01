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
        /// The most a body can be. Windows stops a command line at 32,767 characters and a folder's path at about the same,
        /// at two bytes each, and every argument adds the four bytes of its length: all of it fits with room over.
        /// </summary>
        public const int kMaxBodySize = 256 * 1024;

        // "AJL1". The last character is the format's version, since two builds of an app can have different AJut versions.
        private const int kMarker = 0x314C4A41;

        // ===========[ Public Interface Methods ]===================================

        /// <summary>The whole message, header included</summary>
        /// <param name="hasAttachment">Something more goes to the running copy by another way, see <see cref="AJutSingleInstanceAppCore.FindAttachment"/></param>
        public static byte[] Write (IReadOnlyList<string> arguments, string workingFolder, bool hasAttachment = false)
        {
            int bodySize = (2 * sizeof(int)) + SizeOf(workingFolder);
            foreach (string argument in arguments)
            {
                bodySize += SizeOf(argument);
            }

            byte[] message = new byte[kHeaderSize + bodySize];
            Span<byte> remaining = message;
            WriteInt(ref remaining, kMarker);
            WriteInt(ref remaining, bodySize);
            WriteInt(ref remaining, hasAttachment ? 1 : 0);
            WriteText(ref remaining, workingFolder);
            WriteInt(ref remaining, arguments.Count);
            foreach (string argument in arguments)
            {
                WriteText(ref remaining, argument);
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
        public static bool TryReadBody (ReadOnlySpan<byte> body, [NotNullWhen(true)] out AnotherLaunchEventArgs? launch, out bool hasAttachment)
        {
            launch = null;
            bool isLongEnough = TryReadInt(ref body, out int attachmentFlag);
            hasAttachment = attachmentFlag == 1;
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
