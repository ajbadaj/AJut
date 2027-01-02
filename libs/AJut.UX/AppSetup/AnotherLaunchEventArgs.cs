namespace AJut.UX
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What a second copy of the app was started with, as told to the copy that was already running
    /// </summary>
    public class AnotherLaunchEventArgs : EventArgs
    {
        public AnotherLaunchEventArgs (IReadOnlyList<string> arguments, string workingFolder)
        {
            this.Arguments = arguments;
            this.WorkingFolder = workingFolder;
        }

        /// <summary>
        /// The command line arguments, split the way Main gets them, without the program's own path. They come from outside
        /// the app, so check them as you would any other launch's.
        /// </summary>
        public IReadOnlyList<string> Arguments { get; }

        /// <summary>
        /// The folder the second copy was started in, which is what a relative path in <see cref="Arguments"/> is relative to
        /// </summary>
        /// <remarks>
        /// On the Mac it is the folder a terminal was in. A program that starts the app in a folder of its choosing has to say so
        /// in PWD as well, since .NET has already moved the app elsewhere by the time it can look.
        /// </remarks>
        public string WorkingFolder { get; }
    }
}
