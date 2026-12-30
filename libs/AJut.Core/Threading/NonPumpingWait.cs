namespace AJut.Threading
{
    using System;
    using System.Runtime.InteropServices;
    using System.Threading;

    /// <summary>
    /// Makes a thread's waits block outright, where a wait on a UI thread would otherwise let window messages and COM calls
    /// run in the middle of it. Wrap the waiting code in <see cref="OnThisThread"/>. Every other kind of thread is left alone.
    /// </summary>
    internal sealed class NonPumpingWait : SynchronizationContext
    {
        private static readonly NonPumpingWait g_instance = new NonPumpingWait();

        // ===========[ Setup/Construction/Teardown ]==========================

        private NonPumpingWait ()
        {
            this.SetWaitNotificationRequired();
        }

        // ===========[ Public Interface Methods ]=============================

        /// <summary>
        /// Makes every wait on this thread block outright until the result is disposed, taking a contended lock included.
        /// </summary>
        public static Scope OnThisThread ()
        {
            // ------ Why a wait on a UI thread needs this
            //
            // A UI thread on Windows is a single threaded apartment (STA), and .NET never blocks one of those outright. Any
            //  managed wait (a lock somebody else holds, Monitor.Wait, an event) goes through CoWaitForMultipleHandles there,
            //  which keeps taking COM calls and messages sent from other threads for as long as it waits. Those run right
            //  where the thread is waiting: a keyboard hook, a window procedure, a COM event. Code that only meant to wait a
            //  moment finds other code of its own running in the middle, with everything it was partway through half done.
            //
            // The way out is that .NET asks the thread's SynchronizationContext to do the waiting when that context has called
            //  SetWaitNotificationRequired. Wait below goes straight to the OS, which lets nothing in. WPF's Dispatcher does
            //  exactly this inside Dispatcher.DisableProcessing:
            //  https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/WindowsBase/System/Windows/Threading/DispatcherSynchronizationContext.cs
            //  Handing off to SynchronizationContext.WaitHelper instead would not do, as that is the wait that lets them in.
            //
            // When not to use it: on a wait that needs the UI thread to do something before it can finish. The messages held
            //  out here are how it would be asked to, so the two would wait on each other. Only for waits that are short, and on
            //  something which never comes back to the thread that is waiting.
            if (!OperatingSystem.IsWindows() || Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                return default;
            }

            SynchronizationContext replaced = Current;
            SetSynchronizationContext(g_instance);
            return new Scope(replaced);
        }

        public override int Wait (IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
            => WaitDllImports.WaitForMultipleObjectsEx(waitHandles.Length, waitHandles, waitAll, millisecondsTimeout, alertable: false);

        // ===========[ Subclasses/structs ]===================================

        /// <summary>
        /// Puts back the thread's own <see cref="SynchronizationContext"/> when disposed.
        /// </summary>
        public readonly ref struct Scope
        {
            private readonly SynchronizationContext m_replaced;
            private readonly bool m_didReplace;

            public Scope (SynchronizationContext replaced)
            {
                m_replaced = replaced;
                m_didReplace = true;
            }

            public void Dispose ()
            {
                if (m_didReplace)
                {
                    SetSynchronizationContext(m_replaced);
                }
            }
        }

        private static class WaitDllImports
        {
            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern int WaitForMultipleObjectsEx (
                int handleCount,
                IntPtr[] handles,
                [MarshalAs(UnmanagedType.Bool)] bool waitAll,
                int milliseconds,
                [MarshalAs(UnmanagedType.Bool)] bool alertable
            );
        }
    }
}
