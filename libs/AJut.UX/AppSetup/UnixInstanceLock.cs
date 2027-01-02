namespace AJut.UX
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Runtime.Versioning;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// What decides which copy of an app is the first on the Mac and Linux: a lock on a file, held for as long as the app runs.
    /// The pipe is made beside it, by whoever holds the lock.
    /// </summary>
    internal sealed class UnixInstanceLock : IDisposable
    {
        private const string kLockExtension = ".lock";

        // ------ Why a lock, when the pipe's name is enough on Windows
        //
        // .NET's named pipe is a socket file here, and making one starts by deleting whatever file has its name, so that one left
        //  by a crash isn't in the way. A second copy that makes the pipe takes it from the first, which goes on running and
        //  never hears of another launch.
        //  https://github.com/dotnet/runtime/blob/main/src/libraries/System.IO.Pipes/src/System/IO/Pipes/NamedPipeServerStream.Unix.cs (SharedServer)
        //
        // A lock has neither problem: the system gives it to one process, and takes it back however that process ends. FileShare.None
        //  is flock here, which goes with the open file and isn't handed down to programs the app starts.
        //  https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/Microsoft/Win32/SafeHandles/SafeFileHandle.Unix.cs
        //
        // The lock file is never deleted. A copy could have it open and be about to lock it, and would then hold a lock on a file
        //  that nobody else can find, beside another copy with a lock on a new one.
        private readonly FileStream m_lockFile;

        // ===========[ Setup/Construction/Teardown ]===================================

        private UnixInstanceLock (FileStream lockFile)
        {
            m_lockFile = lockFile;
        }

        public void Dispose () => m_lockFile.Dispose();

        // ===========[ Public Interface Methods ]===================================

        /// <summary>
        /// Takes the lock that goes with <paramref name="pipePath"/>, or returns null when another copy has it
        /// </summary>
        /// <exception cref="UnauthorizedAccessException">The lock file is another user's, and can't be read</exception>
        /// <exception cref="IOException">There can be no lock file there at all</exception>
        [UnsupportedOSPlatform("windows")]
        public static UnixInstanceLock? TryTake (string pipePath)
        {
            // Reading is all a lock takes. On Linux a copy run with sudo can leave its file in the user's own folder, and since that
            //  file can be read, it doesn't keep the user's copies out once the other has ended. On the Mac root has a folder of its
            //  own, and anybody can look in the user's, where being able to read the file would let them hold the lock.
            UnixFileMode readableTo = OperatingSystem.IsMacOS()
                ? UnixFileMode.UserRead
                : (UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

            try
            {
                return new UnixInstanceLock(new FileStream(pipePath + kLockExtension, new FileStreamOptions
                {
                    Mode = FileMode.OpenOrCreate,
                    Access = FileAccess.Read,
                    Share = FileShare.None,
                    UnixCreateMode = readableTo | UnixFileMode.UserWrite,
                }));
            }
            catch (IOException exc) when (IsLockedByAnother(exc))
            {
                return null;
            }
        }

        /// <summary>Whether anybody ever took the lock that goes with <paramref name="pipePath"/>. False when the folder can't be looked in.</summary>
        public static bool HasLockFile (string pipePath) => File.Exists(pipePath + kLockExtension);

        /// <summary>Where the pipe goes for an app's key. Given to .NET as a pipe's name, a full path is used as it is.</summary>
        [UnsupportedOSPlatform("windows")]
        public static string BuildPipePath (string appKey)
        {
            // Short, since the whole path has to fit in a socket's address: 104 bytes on the Mac, and 108 on Linux
            const int kHashBytesUsed = 12;
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(appKey));
            return Path.Combine(DetermineFolder(), $"ajut-{Convert.ToHexString(hash, 0, kHashBytesUsed)}");
        }

        // ===========[ Helper Methods ]===================================

        // .NET gives the system's own error number as the HResult of an IOException it has no type for. This one is EWOULDBLOCK.
        private static bool IsLockedByAnother (IOException exc)
        {
            const int kWouldBlockOnMac = 35;
            const int kWouldBlockOnLinux = 11;
            return exc.HResult == (OperatingSystem.IsMacOS() ? kWouldBlockOnMac : kWouldBlockOnLinux);
        }

        // Each of these belongs to one user, which is what keeps two people on one computer apart
        [UnsupportedOSPlatform("windows")]
        private static string DetermineFolder () => OperatingSystem.IsMacOS() ? DetermineMacFolder() : DetermineLinuxFolder();

        private static string DetermineMacFolder ()
        {
            // Not the temp folder, which macOS clears of files older than three days (com.apple.bsd.dirhelper) whether or not the
            //  app that made them still runs. A sandboxed app can't make a socket anywhere but in its own container, which the
            //  temp folder is in for one.
            bool isSandboxed = Environment.GetEnvironmentVariable("APP_SANDBOX_CONTAINER_ID") != null;
            return (isSandboxed ? null : MacFolderDllImports.GetUserFolder()) ?? Path.GetTempPath();
        }

        [UnsupportedOSPlatform("windows")]
        private static string DetermineLinuxFolder ()
        {
            // The folder a login makes for its user's sockets and locks, which is emptied when they sign out
            //  https://specifications.freedesktop.org/basedir-spec/latest/
            string? runtimeFolder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (Path.IsPathRooted(runtimeFolder) && Directory.Exists(runtimeFolder))
            {
                // Each copy of a Flatpak app gets a runtime folder to itself, apart from this one folder in it
                //  https://docs.flatpak.org/en/latest/sandbox-permissions.html
                string? flatpakId = Environment.GetEnvironmentVariable("FLATPAK_ID");
                string sharedByFlatpak = Path.Combine(runtimeFolder, "app", flatpakId ?? String.Empty);
                return (flatpakId != null) && Directory.Exists(sharedByFlatpak) ? sharedByFlatpak : runtimeFolder;
            }

            // No login session, such as in a container. Anybody can write to the temp folder, so this makes one in it that only this
            //  user can. Should somebody else have made it first, both ends of the pipe still check whose the other is.
            string folder = Path.Combine(Path.GetTempPath(), $"ajut-{UserDllImports.geteuid()}");
            try
            {
                Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            catch (Exception exc) when (exc is IOException or UnauthorizedAccessException)
            {
                // Taking the lock fails on it next, and says so
            }

            return folder;
        }

        // ===========[ Subclasses/structs ]===================================

        private static class UserDllImports
        {
            [DllImport("libc")]
            public static extern uint geteuid ();
        }

        private static class MacFolderDllImports
        {
            // _CS_DARWIN_USER_DIR in unistd.h, which "getconf DARWIN_USER_DIR" prints
            private const int kUserFolderName = 65536;

            public static string? GetUserFolder ()
            {
                const int kMaxPathLength = 1024;
                byte[] path = new byte[kMaxPathLength];
                nuint lengthWithEnd = confstr(kUserFolderName, path, (nuint)path.Length);
                return (lengthWithEnd > 1) && (lengthWithEnd <= (nuint)path.Length)
                    ? Encoding.UTF8.GetString(path, 0, (int)lengthWithEnd - 1)
                    : null;
            }

            [DllImport("libc")]
            private static extern nuint confstr (int name, byte[] buffer, nuint length);
        }
    }
}
