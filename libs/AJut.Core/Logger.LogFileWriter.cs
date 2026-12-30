namespace AJut
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Runtime.ExceptionServices;
    using System.Text;
    using System.Threading;
    using AJut.Threading;

    public partial class Logger
    {
        /// <summary>
        /// Gets lines into the log file, from a thread of its own that is the only one to ever touch the file.
        /// </summary>
        /// <remarks>
        /// The OS usually takes a line in a microsecond or two, but now and then a drive stops taking anything for whole
        /// seconds. Whichever thread is inside that write is stuck in it, and nothing can pull it back out. So the thread that
        /// gets stuck is this one, and the threads that log only ever wait on it, which they can stop doing.
        /// <para/>
        /// A line is stamped and queued under a short lock that no file work ever happens in. The thread that logged it then
        /// waits for it to be written, so in the ordinary case a line is out of the process before the log call returns, and
        /// a crash can't lose it. If the wait hits its limit the write has stalled: every waiting thread is let go, and
        /// nobody else waits until this has caught up. Only the lines logged during a stall are at risk if the process dies.
        /// </remarks>
        private sealed class LogFileWriter
        {
            private const string kThreadName = "AJut Logger";
            private const string kSlowWriteReportFormat = "[WARNING] [Logger] Slow log write: {0:F1}ms, with {1} lines queued behind it";
            private const string kDroppedLinesFormat = "[WARNING] [Logger] Dropped {0} info lines that were logged with {1} already queued behind a slow write";
            private const string kLostLinesFormat = "[WARNING] [Logger] File errors lost {0} lines, or kept them off the disk. The last error was: {1}";
            private const string kSplitFailedFormat = "[WARNING] [Logger] Carrying on in this file, the next one could not be opened: {0}";

            private const int kBufferSize = 4096;

            // How much is written before looking up to let go of whoever is waiting. Enough for one flush to cover a burst, and few
            //  enough that a healthy drive never takes long over it, however much is queued.
            private const int kMostInOneBatch = 500;

            // How long the process is held up on its way out for lines still queued
            private static readonly TimeSpan kExitFlushLimit = TimeSpan.FromSeconds(10);
            private static readonly TimeSpan kLeastExitFlushLimit = TimeSpan.FromMilliseconds(100);

            // How long each side of a handover looks out for the other before going to sleep over it. The first is enough to cover
            //  waking the writer thread on an idle core, the second the gap between lines logged one after another.
            private static readonly TimeSpan kLineSpinLimit = TimeSpan.FromMicroseconds(50);
            private static readonly TimeSpan kNextLineSpinLimit = TimeSpan.FromMicroseconds(20);

            // Swaps in a replacement for anything that isn't valid text, where the default for a file is to throw
            private static readonly Encoding kFileEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

            private readonly Logger m_owner;

            // ------ Shared, only touched with m_queueLock held
            private readonly object m_queueLock = new object();
            private readonly AutoResetEvent m_workQueued = new AutoResetEvent(false);
            private List<QueuedWork> m_queue = new List<QueuedWork>();
            private Thread m_thread;
            private int m_queuedLineCount;
            private long m_lastQueued;
            private long m_lastFinished;
            private long m_droppedLineCount;
            private int m_queuedNoticeWriters;
            private bool m_isTakingLines;
            private bool m_isThreadIdle;
            private bool m_isStalled;
            private long m_lastBehindStall;
            private TimeSpan m_flushWaitGivenUp;
            private long m_lastFlushGaveUpAt;
            private TimeSpan m_waitLimit = kDefaultWriteWaitLimit;

            // ------ Shared, written by one side and read by the other
            private volatile string m_logFilePath;
            private volatile int m_writeErrorCount;

            // ------ Only touched on the writer thread
            private List<QueuedWork> m_backlog = new List<QueuedWork>();
            private int m_backlogTakenCount;
            private FileStream m_file;
            private string m_basePath;
            private string m_extension;
            private int m_splitIndex;
            private long m_nextSplitAttemptSize;
            private byte[] m_buffer = new byte[kBufferSize];
            private int m_bufferedByteCount;
            private long m_bufferedLineCount;
            private long m_unflushedLineCount;
            private eLogFlushMode m_flushOwed;
            private long m_lostLineCount;
            private string m_splitFailure;
            private Exception m_writeFailure;
            private Exception m_diskFlushFailure;
            private Exception m_lastFileError;
            private string m_slowWriteReport;
            private long m_slowWriteStartedAt;
            private bool m_isSlowWriteOfLines;
            private int m_lineCountBehindSlowWrite;

            // ===========[ Setup/Construction/Teardown ]==========================

            public LogFileWriter (Logger owner)
            {
                m_owner = owner;
            }

            // ===========[ Properties ]===========================================

            /// <summary>The file being written to, following splits. Null when there is none.</summary>
            public string LogFilePath => m_logFilePath;

            /// <summary>See <see cref="Logger.WriteWaitLimit"/></summary>
            public TimeSpan WaitLimit
            {
                get
                {
                    bool wasInterrupted = this.EnterQueueLock();
                    try
                    {
                        return m_waitLimit;
                    }
                    finally
                    {
                        this.ExitQueueLock(wasInterrupted);
                    }
                }
                set
                {
                    bool wasInterrupted = this.EnterQueueLock();
                    try
                    {
                        m_waitLimit = SanitizeLimit(value);

                        // Wakes whoever is waiting under the old limit, so they carry on under the new one
                        Monitor.PulseAll(m_queueLock);
                    }
                    finally
                    {
                        this.ExitQueueLock(wasInterrupted);
                    }
                }
            }

            /// <summary>See <see cref="Logger.ExitFlushLimit"/></summary>
            public TimeSpan ExitFlushLimit
            {
                get
                {
                    bool wasInterrupted = this.EnterQueueLock();
                    try
                    {
                        // An app on its way down has often been held up by a flush of its own already, and waiting the whole time
                        //  over again on the same stuck write would only double that
                        TimeSpan left = kExitFlushLimit - m_flushWaitGivenUp;
                        return left > kLeastExitFlushLimit ? left : kLeastExitFlushLimit;
                    }
                    finally
                    {
                        this.ExitQueueLock(wasInterrupted);
                    }
                }
            }

            // ===========[ Public Interface Methods ]=============================

            /// <summary>
            /// Stamps a line and gets it into the file, waiting for that as <see cref="FlushMode"/> and
            /// <see cref="WaitLimit"/> say to.
            /// </summary>
            /// <returns>The line as it reads in the file, for the other outputs</returns>
            public string WriteLine (LogType logType, string message)
            {
                using (NonPumpingWait.OnThisThread())
                {
                    string line = this.QueueLine(logType, message, out long ticket);
                    if ((ticket > 0) && !SpinUntil(ref m_lastFinished, ticket, kLineSpinLimit))
                    {
                        this.WaitForLine(ticket);
                    }

                    return line;
                }
            }

            /// <summary>
            /// Closes the current file, once everything queued for it is in it, and opens the one at the given path. Waits for
            /// as long as that takes, and throws whatever went wrong with opening the new file.
            /// </summary>
            /// <param name="logFilePath">The new file, or null to leave no file open</param>
            public void SwitchToFile (string logFilePath)
            {
                var fileChange = new FileRequest(_ => this.CloseAndOpen(logFilePath), writesNotices: true);
                using (NonPumpingWait.OnThisThread())
                {
                    bool wasInterrupted = this.EnterQueueLock();
                    try
                    {
                        if (m_thread == null)
                        {
                            if (logFilePath == null)
                            {
                                return;
                            }

                            this.StartThread();
                        }

                        // In the same lock as queueing the switch, so that every line is either ahead of it and in the old file,
                        //  or behind it and in the new one
                        m_isTakingLines = logFilePath != null;
                        this.RunOnWriterThread(fileChange, Timeout.InfiniteTimeSpan);
                    }
                    finally
                    {
                        this.ExitQueueLock(wasInterrupted);
                    }
                }

                fileChange.ThrowIfFailed();
            }

            /// <summary>
            /// Gets everything logged so far out of the process, and to the disk if asked to.
            /// </summary>
            /// <returns>Null when the limit ran out first, otherwise the finished flush, which may still have failed</returns>
            public FileRequest Flush (eLogFlushMode pushTo, TimeSpan waitLimit)
            {
                var flush = new FileRequest(request => this.FlushForRequest(request, pushTo), writesNotices: false);
                return this.RunOnWriterThread(flush, SanitizeLimit(waitLimit)) ? flush : null;
            }

            /// <summary>
            /// Gets everything logged so far to where a reader will see it, waiting for as long as that takes.
            /// </summary>
            /// <returns>The file it is in. By the time this returns the logger may have moved on to another one.</returns>
            public string FlushForReading ()
            {
                string logFilePath = null;
                var flush = new FileRequest(FlushAndNoteThePath, writesNotices: false);
                if (!this.RunOnWriterThread(flush, Timeout.InfiniteTimeSpan))
                {
                    // Only the writer thread itself gets this answer, as it can't wait for its own turn
                    return m_logFilePath;
                }

                flush.ThrowIfFailed();
                return logFilePath;

                Exception FlushAndNoteThePath (FileRequest request)
                {
                    this.WriteOutBuffer();
                    logFilePath = m_logFilePath;
                    return m_writeErrorCount == request.WriteErrorCountBefore ? null : m_lastFileError;
                }
            }

            /// <summary>
            /// Gets everything logged so far out of a process that is about to be gone, waiting for up to
            /// <see cref="ExitFlushLimit"/>.
            /// </summary>
            /// <param name="noticeWaitLimit">How much longer to wait for what the logger has to say for itself about it</param>
            public void FlushForExit (TimeSpan noticeWaitLimit)
            {
                if (this.Flush(eLogFlushMode.FlushToOS, this.ExitFlushLimit) == null)
                {
                    return;
                }

                // The logger only knows what to say for itself once it is all the way through those lines, and one of them can still
                //  have a trip to the disk to make. Notices it queued after that would go in behind whatever is waiting here, so
                //  what waits here is what writes them.
                this.RunOnWriterThread(new FileRequest(WriteNoticesAndFlush, writesNotices: true), noticeWaitLimit);

                Exception WriteNoticesAndFlush (FileRequest request)
                {
                    this.WriteNotices();
                    return this.FlushForRequest(request, eLogFlushMode.FlushToOS);
                }
            }

            /// <summary>
            /// Puts back the state of a fresh process, for tests. Expects the file to be closed already.
            /// </summary>
            public void ResetToDefaults ()
            {
                this.WaitLimit = kDefaultWriteWaitLimit;
                this.RunOnWriterThread(new FileRequest(_ => this.ForgetLostLines(), writesNotices: false), Timeout.InfiniteTimeSpan);
            }

            // ===========[ Helper Methods ]=======================================

            // ------ On the threads that log

            private bool IsWriterThread () => Thread.CurrentThread == m_thread;

            private static TimeSpan SanitizeLimit (TimeSpan limit)
                => limit < TimeSpan.Zero && limit != Timeout.InfiniteTimeSpan ? TimeSpan.Zero : limit;

            /// <summary>
            /// Takes <see cref="m_queueLock"/>, even while something is trying to interrupt this thread.
            /// </summary>
            /// <returns>Whether something was, to be handed to <see cref="ExitQueueLock"/></returns>
            /// <remarks>
            /// Whoever interrupts a thread wants it out of a wait of its own, not one inside the logger that it had no idea
            /// about. Left alone the interrupt would come out of a log call as an exception, or stop the last flush of an app
            /// that is going down. So it is held for as long as the logger has the thread, and handed on to its next wait.
            /// </remarks>
            private bool EnterQueueLock ()
            {
                bool wasInterrupted = false;
                while (true)
                {
                    try
                    {
                        Monitor.Enter(m_queueLock);
                        return wasInterrupted;
                    }
                    catch (ThreadInterruptedException)
                    {
                        wasInterrupted = true;
                    }
                }
            }

            private void ExitQueueLock (bool wasInterrupted)
            {
                Monitor.Exit(m_queueLock);
                if (wasInterrupted)
                {
                    Thread.CurrentThread.Interrupt();
                }
            }

            /// <summary>
            /// Stamps a line and puts it in the queue.
            /// </summary>
            /// <param name="logType">What kind of line it is</param>
            /// <param name="message">The message to log</param>
            /// <param name="ticket">What <see cref="m_lastFinished"/> gets to once it is written, or zero when it is not to be
            /// waited for</param>
            /// <returns>The line as it reads in the file</returns>
            private string QueueLine (LogType logType, string message, out long ticket)
            {
                ticket = 0;
                bool wasInterrupted = this.EnterQueueLock();
                try
                {
                    if (!m_isTakingLines)
                    {
                        return logType.GenerateOutputText(message);
                    }

                    // The only thing the writer thread runs from outside the logger is whatever its own file errors set off, such
                    //  as an app that logs every exception the moment it is thrown. A line from in there has nowhere to go. The
                    //  file is what is failing, so queueing it would set off the next error, and with it the next line, for as
                    //  long as the disk stays full. Waiting for it would be this thread waiting on itself.
                    if (this.IsWriterThread())
                    {
                        ++m_lostLineCount;
                        return logType.GenerateOutputText(message);
                    }

                    if (!logType.IsError && !this.WaitForRoom(ref wasInterrupted))
                    {
                        ++m_droppedLineCount;
                        return logType.GenerateOutputText(message);
                    }

                    // Stamped with the lock held, so the order lines are queued in is the order of their timestamps
                    string line = logType.GenerateOutputText(message);
                    eLogFlushMode flushMode = m_owner.m_flushMode;
                    long queuedAs = this.Queue(new QueuedWork(line, flushMode));

                    // A buffered line was never promised to be in the file, so there is nothing to wait for
                    bool canBeLetGo = m_waitLimit != Timeout.InfiniteTimeSpan;
                    if ((flushMode != eLogFlushMode.Buffered)
                        && (m_waitLimit != TimeSpan.Zero)
                        && !(m_isStalled && canBeLetGo))
                    {
                        ticket = queuedAs;
                    }

                    return line;
                }
                finally
                {
                    this.ExitQueueLock(wasInterrupted);
                }
            }

            /// <summary>
            /// Starts the writer thread, for good. Only call with <see cref="m_queueLock"/> held.
            /// </summary>
            private void StartThread ()
            {
                // Unsafe start, or the thread would run inside whatever async locals and culture the first thread to open a log
                //  file had, and keep them alive for the life of the process. Background, so it never holds the process open.
                var thread = new Thread(this.RunWriterThread) { IsBackground = true, Name = kThreadName };
                thread.UnsafeStart();

                // Not before it is running. Starting one can fail, and everyone would be left waiting on a thread that never was.
                m_thread = thread;

                // The thread lasts as long as the process, and so does this subscription. There is nothing to unhook it at.
                AppDomain.CurrentDomain.ProcessExit += this.OnProcessExit;
            }

            /// <summary>
            /// Puts work at the end of the queue and wakes the writer thread for it. Only call with <see cref="m_queueLock"/> held.
            /// </summary>
            /// <returns>What <see cref="m_lastFinished"/> gets to once this has been dealt with</returns>
            private long Queue (QueuedWork work)
            {
                m_queue.Add(work);
                if (work.IsLine)
                {
                    ++m_queuedLineCount;
                }

                if (m_isThreadIdle)
                {
                    m_isThreadIdle = false;
                    m_workQueued.Set();
                }

                Volatile.Write(ref m_lastQueued, m_lastQueued + 1);
                return m_lastQueued;
            }

            /// <summary>
            /// Watches a counter for a moment, on the chance that it gets where it is going without needing a real wait.
            /// </summary>
            /// <returns>True if it got there in time</returns>
            private static bool SpinUntil (ref long counter, long target, TimeSpan limit)
            {
                // Sleeping and being woken again costs a thread far more than a healthy write takes: 50 microseconds or so once a
                //  core has gone idle, against two or three for the write. So both sides of the handover look out for each other
                //  briefly first. With a single processor there is nobody to look out for, as the other side can't be running.
                const int kSpinsBetweenLooks = 10;
                if (Environment.ProcessorCount == 1)
                {
                    return false;
                }

                long startedAt = Stopwatch.GetTimestamp();
                while (Volatile.Read(ref counter) < target)
                {
                    if (Stopwatch.GetElapsedTime(startedAt) >= limit)
                    {
                        return false;
                    }

                    Thread.SpinWait(kSpinsBetweenLooks);
                }

                return true;
            }

            /// <summary>
            /// Waits for a line to be written, or for the write to count as stalled.
            /// </summary>
            private void WaitForLine (long ticket)
            {
                bool wasInterrupted = this.EnterQueueLock();
                try
                {
                    long startedAt = Stopwatch.GetTimestamp();
                    while ((m_lastFinished < ticket) && this.WaitUnlessStalled(startedAt, ref wasInterrupted))
                    {
                    }
                }
                finally
                {
                    this.ExitQueueLock(wasInterrupted);
                }
            }

            /// <summary>
            /// Waits for the queue to have room for another line. Threads that log flat out in a mode that doesn't wait for each
            /// line can fill it with nothing wrong, and holding them back until the writer has caught up loses nothing. It only
            /// stays full when the write has stalled. Only call with <see cref="m_queueLock"/> held.
            /// </summary>
            /// <returns>False if there still is none</returns>
            private bool WaitForRoom (ref bool wasInterrupted)
            {
                if (m_queuedLineCount < kQueuedLineLimit)
                {
                    return true;
                }

                // Every thread that logs is after the same room, and one of them can keep missing out on it with nothing wrong. So
                //  the limit only counts from the last time anything was written.
                long lastFinishedSeen = m_lastFinished;
                long startedAt = Stopwatch.GetTimestamp();
                while ((m_queuedLineCount >= kQueuedLineLimit) && this.WaitUnlessStalled(startedAt, ref wasInterrupted))
                {
                    if (m_lastFinished != lastFinishedSeen)
                    {
                        lastFinishedSeen = m_lastFinished;
                        startedAt = Stopwatch.GetTimestamp();
                    }
                }

                return m_queuedLineCount < kQueuedLineLimit;
            }

            /// <summary>
            /// Waits for the writer thread to get something done, keeping to <see cref="WaitLimit"/>. Hitting the limit is what
            /// makes a write count as stalled. Only call with <see cref="m_queueLock"/> held.
            /// </summary>
            /// <returns>False when the thread that is logging has waited all it is going to</returns>
            private bool WaitUnlessStalled (long startedAt, ref bool wasInterrupted)
            {
                // Read again every time around, since the limit can be changed from under a wait
                TimeSpan limit = m_waitLimit;
                if ((limit == TimeSpan.Zero) || (m_isStalled && (limit != Timeout.InfiniteTimeSpan)))
                {
                    return false;
                }

                try
                {
                    if (this.WaitForWriter(startedAt, limit))
                    {
                        return true;
                    }
                }
                catch (ThreadInterruptedException)
                {
                    // Somebody wants this thread back, so it has waited enough. A line that is already queued gets written anyway.
                    wasInterrupted = true;
                    return false;
                }

                // Everyone else waiting is waiting on this same write, so they can all go
                m_isStalled = true;
                Monitor.PulseAll(m_queueLock);
                return false;
            }

            /// <summary>
            /// Waits for the writer thread to get something done, not for anything in particular. Only call with
            /// <see cref="m_queueLock"/> held.
            /// </summary>
            /// <returns>False once the limit has run out, counted from when the caller started waiting</returns>
            private bool WaitForWriter (long startedAt, TimeSpan limit)
            {
                if (limit == Timeout.InfiniteTimeSpan)
                {
                    Monitor.Wait(m_queueLock);
                    return true;
                }

                double remainingMs = (limit - Stopwatch.GetElapsedTime(startedAt)).TotalMilliseconds;
                if (remainingMs <= 0.0)
                {
                    return false;
                }

                // Rounded up, or the last part of a millisecond would be spent going around in circles
                Monitor.Wait(m_queueLock, (int)Math.Min(Math.Ceiling(remainingMs), Int32.MaxValue));
                return true;
            }

            /// <summary>
            /// Has the writer thread do something once it is through everything queued so far, and waits for that.
            /// </summary>
            /// <returns>False when the limit ran out first. The request is still done in its turn.</returns>
            private bool RunOnWriterThread (FileRequest request, TimeSpan waitLimit)
            {
                using (NonPumpingWait.OnThisThread())
                {
                    bool wasInterrupted = this.EnterQueueLock();
                    try
                    {
                        if (m_thread == null)
                        {
                            // No file has ever been opened, so there is nothing written, queued, or lost
                            return true;
                        }

                        request.WriteErrorCountBefore = m_writeErrorCount;
                        if (request.WritesNotices)
                        {
                            ++m_queuedNoticeWriters;
                        }

                        this.Queue(new QueuedWork(request));
                        if (this.IsWriterThread())
                        {
                            return false;
                        }

                        long startedAt = Stopwatch.GetTimestamp();
                        while (!request.IsDone)
                        {
                            try
                            {
                                if (!this.WaitForWriter(startedAt, waitLimit))
                                {
                                    this.NoteFlushGaveUp(startedAt);
                                    return false;
                                }
                            }
                            catch (ThreadInterruptedException)
                            {
                                // Unlike a log call this was asked to wait, so it sees that through first
                                wasInterrupted = true;
                            }
                        }

                        return true;
                    }
                    finally
                    {
                        this.ExitQueueLock(wasInterrupted);
                    }
                }
            }

            /// <summary>
            /// Adds to how long flushes have been waiting on the current stall. Only call with <see cref="m_queueLock"/> held.
            /// </summary>
            private void NoteFlushGaveUp (long startedAt)
            {
                // Flushes on several threads can be waiting at once, and time they spent waiting together is still only spent once.
                //  So each adds the time since the last one gave up, or its whole wait when that alone comes to more.
                long now = Stopwatch.GetTimestamp();
                TimeSpan wholeWait = Stopwatch.GetElapsedTime(startedAt, now);
                TimeSpan total = m_flushWaitGivenUp + Stopwatch.GetElapsedTime(Math.Max(startedAt, m_lastFlushGaveUpAt), now);
                m_flushWaitGivenUp = total > wholeWait ? total : wholeWait;
                m_lastFlushGaveUpAt = now;
            }

            private void OnProcessExit (object sender, EventArgs e)
            {
                // Background threads are still running at this point, so the writer thread can be waited on like any other time
                this.FlushForExit(kLeastExitFlushLimit);
            }

            // ------ On the writer thread

            private void RunWriterThread ()
            {
                while (true)
                {
                    if (!this.TakeBatch(out Batch batch))
                    {
                        m_workQueued.WaitOne();
                        continue;
                    }

                    try
                    {
                        this.WriteBatch(batch);
                    }
                    catch (Exception exc)
                    {
                        // File errors are dealt with where they happen, so this is for whatever nobody thought of. Letting it end
                        //  the thread would end the process, and over a log line.
                        this.NoteLostLines(0, exc);
                        lock (m_queueLock)
                        {
                            this.EndStall();
                            this.Finish(batch);
                        }
                    }

                    if (m_backlogTakenCount == m_backlog.Count)
                    {
                        this.ClearBacklog();
                    }

                    // Threads tend to log a few lines in a row, so there is often another one right behind
                    SpinUntil(ref m_lastQueued, batch.LastTicket + 1, kNextLineSpinLimit);
                }
            }

            /// <summary>
            /// Takes the next part of the backlog to write, starting on a new backlog when the last one is done.
            /// </summary>
            /// <returns>False when there is nothing to do, and this thread is to wait until there is</returns>
            private bool TakeBatch (out Batch batch)
            {
                lock (m_queueLock)
                {
                    if (m_backlog.Count == 0)
                    {
                        // Swapped, so neither is ever reallocated in the ordinary case
                        (m_backlog, m_queue) = (m_queue, m_backlog);
                    }

                    int start = m_backlogTakenCount;
                    int end = Math.Min(m_backlog.Count, start + kMostInOneBatch);
                    int lineCount = 0;
                    for (int index = start; index < end; ++index)
                    {
                        lineCount += m_backlog[index].IsLine ? 1 : 0;
                    }

                    if (m_queuedLineCount >= kQueuedLineLimit)
                    {
                        // There is about to be room again, for anyone waiting on that
                        Monitor.PulseAll(m_queueLock);
                    }

                    m_queuedLineCount -= lineCount;
                    m_backlogTakenCount = end;
                    m_isThreadIdle = start == end;
                    batch = new Batch(start, end, m_lastQueued - m_queue.Count - (m_backlog.Count - end));
                    return !m_isThreadIdle;
                }
            }

            private void ClearBacklog ()
            {
                const int kMostCapacityToKeep = 1024;
                m_backlog.Clear();
                m_backlogTakenCount = 0;
                if (m_backlog.Capacity > kMostCapacityToKeep)
                {
                    try
                    {
                        // One long stall shouldn't leave the memory for all of its lines held for good
                        m_backlog.Capacity = kMostCapacityToKeep;
                    }
                    catch (OutOfMemoryException)
                    {
                        // Giving memory back takes a little first. Holding on to it for longer is no reason to end the process.
                    }
                }
            }

            private void WriteBatch (Batch batch)
            {
                // 1. Everything in the batch, then one flush that covers all of it
                long startedAt = Stopwatch.GetTimestamp();
                bool hasLines = false;
                for (int index = batch.Start; index < batch.End; ++index)
                {
                    QueuedWork work = m_backlog[index];
                    if (work.Request != null)
                    {
                        this.RunRequest(work.Request);
                    }
                    else
                    {
                        hasLines |= work.IsLine;
                        this.AppendLine(work);
                    }
                }

                this.FlushWhatIsOwed();
                long finishedAt = Stopwatch.GetTimestamp();

                // 2. Anything there is to say about how that went
                QueuedWork notices;
                lock (m_queueLock)
                {
                    this.TrackSlowWrite(batch, startedAt, finishedAt, hasLines);

                    // A notice goes in behind everything queued so far. With the log about to be closed or moved to another file,
                    //  or the process about to exit, that would be too late, so whatever does that sees to the notices instead.
                    notices = m_queuedNoticeWriters == 0 ? this.BuildNotices(isLastChance: false) : default;
                    if ((notices.Line == null) || (m_lastQueued > batch.LastTicket))
                    {
                        if (notices.Line != null)
                        {
                            // Lines stamped before this are queued already, so it goes in behind them
                            this.Queue(notices);
                        }

                        this.Finish(batch);
                        this.MirrorNotices(notices);
                        return;
                    }
                }

                // 3. With nothing queued ahead of them the notices go straight in, before the threads whose lines they are about
                //     get to carry on. Anything queued since is stamped later, and is written later too.
                this.AppendLine(notices);
                this.FlushWhatIsOwed();
                lock (m_queueLock)
                {
                    // The threads still waiting can hit their limit on the notices as easily as on a line
                    this.EndStall();
                    this.Finish(batch);
                }

                this.MirrorNotices(notices);
            }

            /// <summary>
            /// Lets go of everyone waiting on a line up to and including the last in the batch. Only call with
            /// <see cref="m_queueLock"/> held.
            /// </summary>
            private void Finish (Batch batch)
            {
                Volatile.Write(ref m_lastFinished, batch.LastTicket);
                m_flushWaitGivenUp = TimeSpan.Zero;
                Monitor.PulseAll(m_queueLock);
            }

            /// <summary>
            /// Has log calls go back to waiting for their lines. Only call with <see cref="m_queueLock"/> held.
            /// </summary>
            private void EndStall ()
            {
                m_isStalled = false;
                m_lastBehindStall = 0;
            }

            /// <summary>
            /// Works out whether a stall is over, and whether this batch finished off a write slow enough to report. Only call
            /// with <see cref="m_queueLock"/> held.
            /// </summary>
            private void TrackSlowWrite (Batch batch, long startedAt, long finishedAt, bool hasLines)
            {
                if (m_slowWriteStartedAt == 0)
                {
                    m_slowWriteStartedAt = startedAt;
                    m_lineCountBehindSlowWrite = m_queuedLineCount;
                    m_isSlowWriteOfLines = false;
                }

                // The logger's own notices don't count, or on a slow enough drive each report would set off the next
                m_isSlowWriteOfLines |= hasLines;

                if (m_isStalled)
                {
                    // The batch that was stuck leaves behind everything logged while it was, and once that is written too the stall
                    //  is over, whatever has been queued since. Waiting for an empty queue instead would let threads that log
                    //  nonstop keep a stall going long after the drive had come back.
                    if (m_lastBehindStall == 0)
                    {
                        m_lastBehindStall = m_lastQueued;
                    }

                    if (batch.LastTicket < m_lastBehindStall)
                    {
                        return;
                    }
                }

                TimeSpan took = Stopwatch.GetElapsedTime(m_slowWriteStartedAt, finishedAt);
                this.EndStall();
                m_slowWriteStartedAt = 0;

                TimeSpan reportThreshold = SlowWriteThreshold;
                if ((reportThreshold > TimeSpan.Zero) && (took >= reportThreshold) && m_isSlowWriteOfLines)
                {
                    m_slowWriteReport = String.Format(CultureInfo.InvariantCulture, kSlowWriteReportFormat, took.TotalMilliseconds, m_lineCountBehindSlowWrite);
                }
            }

            /// <summary>
            /// Stamps whatever the logger has to say for itself, and takes it off the books. Only call with
            /// <see cref="m_queueLock"/> held.
            /// </summary>
            /// <param name="isLastChance">True when the file is about to be closed or the process to exit, so whatever isn't said now
            /// never is</param>
            private QueuedWork BuildNotices (bool isLastChance)
            {
                if (m_file == null)
                {
                    return default;
                }

                string text = null;
                long lineCount = 0;
                if (m_slowWriteReport != null)
                {
                    text += kInfoType.GenerateOutputText(m_slowWriteReport);
                    m_slowWriteReport = null;
                }

                // Not until it is over, so that however long it goes on it is one line that says so
                const int kNoLongerFull = kQueuedLineLimit / 2;
                bool isDoneDropping = !m_isStalled && (m_queuedLineCount <= kNoLongerFull);
                if ((m_droppedLineCount > 0) && (isDoneDropping || isLastChance))
                {
                    text += kInfoType.GenerateOutputText(String.Format(CultureInfo.InvariantCulture, kDroppedLinesFormat, m_droppedLineCount, kQueuedLineLimit));
                    lineCount += m_droppedLineCount;
                    m_droppedLineCount = 0;
                }

                // No use trying to say so in a file that still isn't taking anything
                if ((m_lostLineCount > 0) && (m_writeFailure == null) && (m_diskFlushFailure == null))
                {
                    text += kInfoType.GenerateOutputText(String.Format(CultureInfo.InvariantCulture, kLostLinesFormat, m_lostLineCount, m_lastFileError?.Message));
                    lineCount += m_lostLineCount;
                    m_lostLineCount = 0;
                }

                if (m_splitFailure != null)
                {
                    text += kInfoType.GenerateOutputText(m_splitFailure);
                    m_splitFailure = null;
                }

                return text == null ? default : new QueuedWork(text, m_owner.m_flushMode, lineCount);
            }

            /// <summary>
            /// Adds whatever the logger has to say for itself to what is on its way to the file, as the last chance to.
            /// </summary>
            private void WriteNotices ()
            {
                QueuedWork notices;
                lock (m_queueLock)
                {
                    notices = this.BuildNotices(isLastChance: true);
                }

                if (notices.Line != null)
                {
                    this.AppendLine(notices);
                    this.MirrorNotices(notices);
                }
            }

            /// <summary>
            /// Sends notices to the other outputs, from the thread pool. Those run code from outside the logger, and a trace
            /// listener or a paused console holding up this thread would be a stall of its own.
            /// </summary>
            private void MirrorNotices (QueuedWork notices)
            {
                if (notices.Line != null)
                {
                    ThreadPool.UnsafeQueueUserWorkItem(m_owner.MirrorNotice, notices.Line, preferLocal: false);
                }
            }

            private void RunRequest (FileRequest request)
            {
                try
                {
                    request.Failure = request.Work(request);
                }
                catch (Exception exc)
                {
                    request.Failure = exc;
                }

                // Let go of right away rather than along with the batch. A line ahead of it can still have a trip to the disk owed,
                //  which can take as long as the disk likes, and only the line was promised that.
                lock (m_queueLock)
                {
                    if (request.WritesNotices && (--m_queuedNoticeWriters == 0))
                    {
                        // Only a change of file changes this, and with none left in the queue the file open now is the one to go by
                        m_isTakingLines = m_file != null;
                    }

                    request.IsDone = true;
                    m_flushWaitGivenUp = TimeSpan.Zero;
                    Monitor.PulseAll(m_queueLock);
                }
            }

            /// <returns>What went wrong with getting everything logged before the request as far as it asked for, or null</returns>
            private Exception FlushForRequest (FileRequest request, eLogFlushMode pushTo)
            {
                this.FlushFile(pushTo);

                // A line can have been lost before the flush was asked for, leaving nothing for it to fail at. It still didn't get
                //  everything out, at least not until the file has taken another line and the log can own up to the lost one.
                if (m_writeFailure != null)
                {
                    return m_writeFailure;
                }

                if (m_writeErrorCount != request.WriteErrorCountBefore)
                {
                    return m_lastFileError;
                }

                return pushTo == eLogFlushMode.FlushToDisk ? m_diskFlushFailure : null;
            }

            /// <summary>
            /// Adds a line to what is on its way to the file, splitting to the next file if that fills this one.
            /// </summary>
            private void AppendLine (QueuedWork line)
            {
                if (m_file == null)
                {
                    return;
                }

                try
                {
                    // 1. Make room. Only whole lines are ever handed over, so nothing reading the file along the way sees half
                    //     of one.
                    int byteCount = kFileEncoding.GetByteCount(line.Line);
                    if (m_bufferedByteCount + byteCount > m_buffer.Length)
                    {
                        this.WriteOutBuffer();
                        if (byteCount > m_buffer.Length)
                        {
                            m_buffer = new byte[byteCount];
                        }
                    }

                    // 2. Add the line
                    kFileEncoding.GetBytes(line.Line, 0, line.Line.Length, m_buffer, m_bufferedByteCount);
                    m_bufferedByteCount += byteCount;
                    m_bufferedLineCount += line.LineCount;
                    m_unflushedLineCount += line.LineCount;
                    if (line.FlushMode > m_flushOwed)
                    {
                        m_flushOwed = line.FlushMode;
                    }

                    // 3. Split, going by what the file will hold once the buffer is in it, since the file alone is behind by
                    //     however much of the batch hasn't been handed over yet
                    long splitSize = LogFileSplitSizeBytes;
                    long fileSize = m_file.Position + m_bufferedByteCount;
                    if (splitSize > 0 && fileSize >= Math.Max(splitSize, m_nextSplitAttemptSize))
                    {
                        this.SplitToNextFile(fileSize + splitSize);
                    }
                }
                catch (Exception exc)
                {
                    this.NoteFailedWrite(line.LineCount, exc);
                }
            }

            private void FlushWhatIsOwed ()
            {
                if (m_file != null && m_flushOwed != eLogFlushMode.Buffered)
                {
                    this.FlushFile(m_flushOwed);
                }
            }

            /// <summary>
            /// Gets everything buffered to the OS, and on to the disk only if that is asked for. When a line is still owed more than
            /// this it stays owed.
            /// </summary>
            private void FlushFile (eLogFlushMode pushTo)
            {
                this.WriteOutBuffer();
                if ((m_file != null) && (pushTo == eLogFlushMode.FlushToDisk))
                {
                    try
                    {
                        m_file.Flush(flushToDisk: true);
                        m_diskFlushFailure = null;
                    }
                    catch (Exception exc)
                    {
                        m_diskFlushFailure = exc;
                        this.NoteLostLines(m_unflushedLineCount, exc);
                    }
                }

                if (pushTo >= m_flushOwed)
                {
                    m_flushOwed = eLogFlushMode.Buffered;
                    m_unflushedLineCount = 0;
                }
            }

            /// <summary>
            /// Gets everything into the file as far as it was promised to go, for when the file is about to be closed.
            /// </summary>
            private void FlushForClosing ()
                => this.FlushFile(m_flushOwed == eLogFlushMode.FlushToDisk ? eLogFlushMode.FlushToDisk : eLogFlushMode.FlushToOS);

            /// <summary>
            /// Hands everything buffered to the OS. Lines it won't take are gone, and get counted.
            /// </summary>
            private void WriteOutBuffer ()
            {
                if (m_bufferedByteCount == 0)
                {
                    return;
                }

                try
                {
                    // The file is opened with no buffer of its own, so this is the write itself and there is nothing to flush
                    m_file.Write(m_buffer, 0, m_bufferedByteCount);
                    m_writeFailure = null;
                    m_diskFlushFailure = null;
                }
                catch (Exception exc)
                {
                    this.NoteFailedWrite(m_bufferedLineCount, exc);
                    m_unflushedLineCount -= m_bufferedLineCount;
                }

                m_bufferedByteCount = 0;
                m_bufferedLineCount = 0;
                if (m_buffer.Length > kBufferSize)
                {
                    m_buffer = new byte[kBufferSize];
                }
            }

            private void NoteFailedWrite (long lineCount, Exception exc)
            {
                m_writeFailure = exc;
                ++m_writeErrorCount;
                this.NoteLostLines(lineCount, exc);
            }

            private void NoteLostLines (long lineCount, Exception exc)
            {
                m_lostLineCount += lineCount;
                m_lastFileError = exc;
            }

            private Exception ForgetLostLines ()
            {
                m_slowWriteReport = null;
                m_lostLineCount = 0;
                return null;
            }

            private void SplitToNextFile (long nextAttemptSize)
            {
                // Split files use base + dash + index (the original file has no index)
                string nextPath = $"{m_basePath}-{m_splitIndex + 1}{m_extension}";
                FileStream nextFile;
                try
                {
                    nextFile = LogFileOpener(nextPath);
                }
                catch (Exception exc)
                {
                    // Better an oversized file than no log at all. Trying again on every line from here on would be slow, so
                    //  leave it until this file has taken on a whole file's worth more.
                    m_nextSplitAttemptSize = nextAttemptSize;
                    m_splitFailure = String.Format(CultureInfo.InvariantCulture, kSplitFailedFormat, exc.Message);
                    return;
                }

                this.FlushForClosing();
                FileStream filled = m_file;
                m_file = nextFile;
                m_logFilePath = nextPath;
                m_nextSplitAttemptSize = 0;
                ++m_splitIndex;
                filled.Dispose();
            }

            private Exception CloseAndOpen (string logFilePath)
            {
                this.CloseFile();
                m_logFilePath = null;
                if (logFilePath == null)
                {
                    return null;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(logFilePath));
                m_file = LogFileOpener(logFilePath);
                m_extension = Path.GetExtension(logFilePath);
                m_basePath = logFilePath.Substring(0, logFilePath.Length - m_extension.Length);
                m_splitIndex = 0;
                m_logFilePath = logFilePath;
                return null;
            }

            private void CloseFile ()
            {
                if (m_file == null)
                {
                    return;
                }

                this.WriteNotices();
                this.FlushForClosing();
                FileStream closing = m_file;
                m_file = null;
                m_nextSplitAttemptSize = 0;

                // Whatever was wrong with this one, the next is a different file. Any lines lost are still counted.
                m_writeFailure = null;
                m_diskFlushFailure = null;
                closing.Dispose();
            }

            // ===========[ Subclasses/structs ]===================================

            /// <summary>
            /// One thing for the writer thread to do, in the order it was queued: a line to write, or a request to run.
            /// </summary>
            private readonly struct QueuedWork
            {
                public QueuedWork (string line, eLogFlushMode flushMode)
                {
                    this.Line = line;
                    this.FlushMode = flushMode;
                    this.LineCount = 1;
                    this.IsLine = true;
                }

                public QueuedWork (string notices, eLogFlushMode flushMode, long lineCount)
                {
                    this.Line = notices;
                    this.FlushMode = flushMode;
                    this.LineCount = lineCount;
                }

                public QueuedWork (FileRequest request)
                {
                    this.Request = request;
                }

                /// <summary>The text to write, or null for a request</summary>
                public string Line { get; }

                /// <summary>How far the line was promised to get, going by the setting when it was logged</summary>
                public eLogFlushMode FlushMode { get; }

                /// <summary>
                /// How many lines are gone if this one can't be written. A notice about lost lines stands for as many as it
                /// reports, so that when the notice is lost too they go back to being unreported.
                /// </summary>
                public long LineCount { get; }

                /// <summary>True for a line somebody logged, false for the logger's own notices</summary>
                public bool IsLine { get; }

                public FileRequest Request { get; }
            }

            /// <summary>
            /// The part of the backlog written in one go.
            /// </summary>
            /// <param name="Start">Index of the first piece of work in it</param>
            /// <param name="End">Index just past the last</param>
            /// <param name="LastTicket">What <see cref="m_lastFinished"/> gets to once it is done</param>
            private readonly record struct Batch (int Start, int End, long LastTicket);

            /// <summary>
            /// Something other than a line that has to happen on the writer thread, in turn with the lines around it.
            /// </summary>
            public sealed class FileRequest
            {
                public FileRequest (Func<FileRequest, Exception> work, bool writesNotices)
                {
                    this.Work = work;
                    this.WritesNotices = writesNotices;
                }

                /// <summary>
                /// What to do, given this request. Returns what went wrong, or null when nothing did.
                /// </summary>
                public Func<FileRequest, Exception> Work { get; }

                /// <summary>
                /// True when <see cref="Work"/> also writes down what the logger has to say for itself. While one of these is
                /// queued, the logger leaves its notices to it.
                /// </summary>
                public bool WritesNotices { get; }

                /// <summary>
                /// The writer's count of failed writes when this was queued, to tell whether there have been any since
                /// </summary>
                public int WriteErrorCountBefore { get; set; }

                /// <summary>
                /// Set with <see cref="m_queueLock"/> held, once <see cref="Failure"/> is final
                /// </summary>
                public bool IsDone { get; set; }

                /// <summary>
                /// What <see cref="Work"/> returned or threw, or null when it all worked
                /// </summary>
                public Exception Failure { get; set; }

                /// <summary>
                /// Throws <see cref="Failure"/> on this thread, still pointing at where it came from
                /// </summary>
                public void ThrowIfFailed ()
                {
                    if (this.Failure != null)
                    {
                        ExceptionDispatchInfo.Throw(this.Failure);
                    }
                }
            }
        }
    }
}
