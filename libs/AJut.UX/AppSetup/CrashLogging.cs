namespace AJut.UX
{
    using System;
    using System.Diagnostics;
    using System.Threading;

    /// <summary>
    /// How every UI stack's unhandled exception hooks log, so that the log can't hold up a process that is going down.
    /// <see cref="Begin"/> first, then log and call the app's handler, then <see cref="End"/> with how it turned out.
    /// </summary>
    /// <remarks>
    /// Each UI library compiles this file into itself, which keeps it out of the public surface. A normal exit needs little of
    /// this, as the logger flushes itself when the process exits. An app framework that says it is done well before that can
    /// call <see cref="Flush"/>.
    /// </remarks>
    internal static class CrashLogging
    {
        // As long as any one line is waited for on the way down. The flush at the end is where the patience goes.
        private static readonly TimeSpan kCrashWriteWaitLimit = TimeSpan.FromMilliseconds(20);

        // Next to nothing, and still plenty for a log that isn't stalled
        private static readonly TimeSpan kLeastFlushLimit = TimeSpan.FromMilliseconds(100);

        // When the first of the flushes that have given up did its waiting, or zero when none has
        private static long g_flushesStartedAt;

        // ------ Only touched with g_hooksLock held
        private static readonly object g_hooksLock = new object();
        private static int g_runningHookCount;
        private static TimeSpan? g_limitToGiveBack;

        // ===========[ Properties ]===========================================

        /// <summary>
        /// The longest a process is held up on its way down for a log file that has stalled, however many hooks it goes through.
        /// Set only by tests, which don't have that long.
        /// </summary>
        internal static TimeSpan FlushLimit { get; set; } = TimeSpan.FromSeconds(10);

        // ===========[ Public Interface Methods ]=============================

        /// <summary>
        /// Call before logging anything about an exception nobody caught. Until <see cref="End"/>, no log call waits long for
        /// its line, whatever <see cref="Logger.WriteWaitLimit"/> the app has set.
        /// </summary>
        public static void Begin ()
        {
            // An app can have every log call wait for as long as it takes. In a stall that would leave the crash waiting to log
            //  what went wrong, and never getting as far as the flush, or as far as ending.
            lock (g_hooksLock)
            {
                ++g_runningHookCount;
                TimeSpan limit = Logger.WriteWaitLimit;
                if ((limit == Timeout.InfiniteTimeSpan) || (limit > kCrashWriteWaitLimit))
                {
                    g_limitToGiveBack = limit;
                    Logger.WriteWaitLimit = kCrashWriteWaitLimit;
                }
            }
        }

        /// <summary>
        /// Call once the app's handler has had its say. Flushes the log unless the app survived, and gives the app back the limit
        /// it had unless there is no app left to give it to.
        /// </summary>
        public static void End (eOutcome outcome)
        {
            if (outcome != eOutcome.Survived)
            {
                Flush();
            }

            lock (g_hooksLock)
            {
                --g_runningHookCount;
                if (outcome == eOutcome.Ends)
                {
                    g_limitToGiveBack = null;
                }

                // Two threads can crash at once, and the limit has to stay down until the last of their hooks is done with it
                if ((g_runningHookCount > 0) || (g_limitToGiveBack == null))
                {
                    return;
                }

                // A limit that isn't the one from above was set since, by the app's handler most likely, so that one stands
                if (Logger.WriteWaitLimit == kCrashWriteWaitLimit)
                {
                    Logger.WriteWaitLimit = g_limitToGiveBack.Value;
                }

                g_limitToGiveBack = null;
            }
        }

        /// <summary>
        /// Flushes the log on the way down, for no longer than <see cref="FlushLimit"/>.
        /// </summary>
        public static void Flush ()
        {
            // One crash can go through several hooks, one after the other. Each waiting its own full limit on the same stalled log
            //  would add up, so they all share the first one's. Long after that it has to be a different crash, in an app that
            //  survived the first.
            const int kLimitsUntilADifferentCrash = 2;
            long startedAt = Volatile.Read(ref g_flushesStartedAt);
            TimeSpan alreadySpent = startedAt == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(startedAt);
            if ((startedAt == 0) || (alreadySpent > FlushLimit * kLimitsUntilADifferentCrash))
            {
                alreadySpent = TimeSpan.Zero;
                Volatile.Write(ref g_flushesStartedAt, Stopwatch.GetTimestamp());
            }

            TimeSpan left = FlushLimit - alreadySpent;
            if (Logger.TryFlush(eLogFlushMode.FlushToOS, left > kLeastFlushLimit ? left : kLeastFlushLimit))
            {
                Volatile.Write(ref g_flushesStartedAt, 0);
            }
        }

        // ===========[ Subclasses/structs ]===================================

        /// <summary>
        /// What becomes of the process after an exception nobody caught
        /// </summary>
        public enum eOutcome
        {
            /// <summary>The exception was handled, and the app carries on</summary>
            Survived,

            /// <summary>The process is probably going down, but nothing says so for certain</summary>
            MightEnd,

            /// <summary>The process is going down</summary>
            Ends,
        }
    }
}
