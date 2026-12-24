namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    /// <summary>
    /// Finds the files under a folder that can reference a package or give one a version
    /// </summary>
    public static class ProjectFileFinder
    {
        private static readonly string[] kExtensions = { ".csproj", ".fsproj", ".vbproj", ".props", ".targets" };

        /// <summary>Build output, which holds generated copies of the same references, and git's own files</summary>
        private static readonly string[] kSkippedFolders = { "bin", "obj", ".git" };

        /// <summary>
        /// Every project file in the folder and below it, a folder's own files before the ones further down. A folder that
        /// can't be read is handed to <paramref name="onUnreadable"/>, and the rest are still searched.
        /// </summary>
        public static IEnumerable<string> FindIn (string folder, Action<string, Exception> onUnreadable)
        {
            FileInfo[] files;
            DirectoryInfo[] folders;
            try
            {
                DirectoryInfo directory = new DirectoryInfo(folder);
                files = directory.GetFiles();
                folders = directory.GetDirectories();
            }
            catch (Exception exc) when (exc is IOException or UnauthorizedAccessException)
            {
                onUnreadable(folder, exc);
                yield break;
            }

            foreach (FileInfo file in files.Where(f => kExtensions.Contains(f.Extension, StringComparer.OrdinalIgnoreCase)).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                yield return file.FullName;
            }

            // A linked folder is left out: what it points at is somewhere else, and a link to a folder above goes in circles
            foreach (DirectoryInfo child in folders.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (kSkippedFolders.Contains(child.Name, StringComparer.OrdinalIgnoreCase) || child.LinkTarget != null)
                {
                    continue;
                }

                foreach (string path in FindIn(child.FullName, onUnreadable))
                {
                    yield return path;
                }
            }
        }
    }
}
