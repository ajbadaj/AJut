namespace AJut.Core.CrashHost
{
    using System;
    using System.IO;
    using System.Threading;

    /// <summary>
    /// A log file whose writes can be held up and let go again, or made to fail, standing in for a drive that has stopped
    /// taking them. Opened and shared the way the logger opens its own.
    /// </summary>
    public sealed class StallableFileStream : FileStream
    {
        // Unbuffered, so a write that gets as far as this stream is one the OS would be taking
        private const int kUnbuffered = 0;

        private readonly object m_writeGate = new object();
        private bool m_isStalled;
        private bool m_hasStuckWrite;
        private bool m_areDiskFlushesStalled;
        private bool m_hasStuckDiskFlush;
        private int m_writesToLetThrough;
        private volatile Exception m_writeFailure;

        public StallableFileStream (string path)
            : base(path, FileMode.Append, FileAccess.Write, FileShare.Read, kUnbuffered)
        {
        }

        /// <summary>
        /// What every write throws for as long as this is set, or null for them to work.
        /// </summary>
        public Exception WriteFailure
        {
            get => m_writeFailure;
            set => m_writeFailure = value;
        }

        /// <summary>
        /// Every write from here on is stuck until <see cref="Release"/>.
        /// </summary>
        public void Stall ()
        {
            lock (m_writeGate)
            {
                m_isStalled = true;
            }
        }

        /// <summary>
        /// Every flush to the disk from here on is stuck until <see cref="ReleaseDiskFlushes"/> or <see cref="Release"/>.
        /// Writes are not.
        /// </summary>
        public void StallDiskFlushes ()
        {
            lock (m_writeGate)
            {
                m_areDiskFlushesStalled = true;
            }
        }

        /// <summary>
        /// Lets flushes to the disk finish, leaving writes as they are.
        /// </summary>
        public void ReleaseDiskFlushes ()
        {
            lock (m_writeGate)
            {
                m_areDiskFlushesStalled = false;
                Monitor.PulseAll(m_writeGate);
            }
        }

        /// <summary>
        /// Lets everything stuck finish, and everything after it straight through.
        /// </summary>
        public void Release ()
        {
            lock (m_writeGate)
            {
                m_isStalled = false;
                m_areDiskFlushesStalled = false;
                Monitor.PulseAll(m_writeGate);
            }
        }

        /// <summary>
        /// Lets one more write finish, leaving the file stalled for the ones after it.
        /// </summary>
        public void LetOneWriteThrough ()
        {
            lock (m_writeGate)
            {
                ++m_writesToLetThrough;

                // Whatever is stuck now is on its way out, so the next one to wait for is the one behind it
                m_hasStuckWrite = false;
                Monitor.PulseAll(m_writeGate);
            }
        }

        /// <summary>
        /// Waits until a write is stuck in here, which is the only way to know a stall has started.
        /// </summary>
        /// <returns>False if none was by the end of the limit</returns>
        public bool WaitForStuckWrite (TimeSpan limit)
        {
            lock (m_writeGate)
            {
                while (!m_hasStuckWrite)
                {
                    if (!Monitor.Wait(m_writeGate, limit))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// Waits until a flush to the disk is stuck in here.
        /// </summary>
        /// <returns>False if none was by the end of the limit</returns>
        public bool WaitForStuckDiskFlush (TimeSpan limit)
        {
            lock (m_writeGate)
            {
                while (!m_hasStuckDiskFlush)
                {
                    if (!Monitor.Wait(m_writeGate, limit))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public override void Write (byte[] buffer, int offset, int count)
        {
            lock (m_writeGate)
            {
                while (m_isStalled && m_writesToLetThrough == 0)
                {
                    m_hasStuckWrite = true;
                    Monitor.PulseAll(m_writeGate);
                    Monitor.Wait(m_writeGate);
                }

                m_hasStuckWrite = false;
                m_writesToLetThrough = Math.Max(0, m_writesToLetThrough - 1);
            }

            Exception failure = m_writeFailure;
            if (failure != null)
            {
                throw failure;
            }

            base.Write(buffer, offset, count);
        }

        public override void Flush (bool flushToDisk)
        {
            lock (m_writeGate)
            {
                while (flushToDisk && m_areDiskFlushesStalled)
                {
                    m_hasStuckDiskFlush = true;
                    Monitor.PulseAll(m_writeGate);
                    Monitor.Wait(m_writeGate);
                }

                m_hasStuckDiskFlush = false;
            }

            base.Flush(flushToDisk);
        }

        // Through the other one, so that there is a single place a write can get stuck
        public override void Write (ReadOnlySpan<byte> buffer) => this.Write(buffer.ToArray(), 0, buffer.Length);
    }
}
