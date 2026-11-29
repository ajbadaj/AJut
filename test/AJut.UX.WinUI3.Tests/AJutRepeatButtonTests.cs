namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Threading;
    using System.Windows.Input;
    using AJut.UX.Controls;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How an <see cref="AJutRepeatButton"/> clicks each repeat: through its own automation peer's Invoke, which raises
    /// Click and runs Command the way a press does, and which throws on a disabled button, so the button checks first.
    /// </summary>
    /// <remarks>
    /// A WinUI3 control can only be made on a thread with XAML started, so each test runs on a dispatcher queue thread of
    /// its own with XAML started there first, hands its results back, and asserts here, since an assert thrown on that
    /// thread never reaches MSTest (debug fact winui3-tests-can-make-dependency). Waits are on the work finishing, with a
    /// generous limit, so a slow machine only runs slower.
    /// </remarks>
    [TestClass]
    public class AJutRepeatButtonTests
    {
        private static readonly TimeSpan kGenerousWait = TimeSpan.FromSeconds(60);

        [TestMethod]
        public void RaiseRepeatClick_Enabled_RaisesClickAndCommandOnceEach ()
        {
            Outcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var button = new AJutRepeatButton { Command = command };
                var clicks = new ClickRecorder(button);

                int raised = 0;
                int clicksBeforeEachReturn = 0;
                for (int repeat = 1; repeat <= 3; ++repeat)
                {
                    if (button.RaiseRepeatClick())
                    {
                        ++raised;
                    }

                    if (clicks.Count == repeat)
                    {
                        ++clicksBeforeEachReturn;
                    }
                }

                return new Outcome(raised, clicks.Count, command.Executed, clicksBeforeEachReturn, clicks.AllFromButton);
            });

            Assert.AreEqual(3, outcome.Raised);
            Assert.AreEqual(3, outcome.Clicks);
            Assert.AreEqual(3, outcome.CommandRuns);
            Assert.AreEqual(3, outcome.ClicksUpBeforeReturn, "Each repeat's Click is raised before the call returns");
            Assert.IsTrue(outcome.SenderWasTheButton);
        }

        [TestMethod]
        public void RaiseRepeatClick_Disabled_RaisesNothing ()
        {
            Outcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var button = new AJutRepeatButton { Command = command, IsEnabled = false };
                var clicks = new ClickRecorder(button);

                // The peer's Invoke throws on a disabled button, so this would throw if it were not checked first
                bool raised = button.RaiseRepeatClick();
                return new Outcome(raised ? 1 : 0, clicks.Count, command.Executed, 0, clicks.AllFromButton);
            });

            Assert.AreEqual(0, outcome.Raised);
            Assert.AreEqual(0, outcome.Clicks);
            Assert.AreEqual(0, outcome.CommandRuns);
        }

        [TestMethod]
        public void RaiseRepeatClick_CommandCannotExecute_RaisesNothing ()
        {
            Outcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: false);
                var button = new AJutRepeatButton { Command = command };
                var clicks = new ClickRecorder(button);

                bool raised = button.RaiseRepeatClick();
                return new Outcome(raised ? 1 : 0, clicks.Count, command.Executed, 0, clicks.AllFromButton);
            });

            Assert.AreEqual(0, outcome.Raised, "A Command that cannot execute disables the button, and Invoke throws on one");
            Assert.AreEqual(0, outcome.Clicks);
            Assert.AreEqual(0, outcome.CommandRuns);
        }

        [TestMethod]
        public void RaiseRepeatClick_FromADispatcherTimerTick_ClicksWithinEachTick ()
        {
            const int kTicks = 5;
            const int kTickMilliseconds = 20;
            Outcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var button = new AJutRepeatButton { Command = command };
                var clicks = new ClickRecorder(button);
                var ticker = new RepeatTicker(button, clicks, kTicks, TimeSpan.FromMilliseconds(kTickMilliseconds));

                // The ticks run on this queue, so the queue is pumped until they are done rather than blocked on
                ticker.Start();
                return ticker;
            }, ticker => ticker.IsDone, ticker => new Outcome(ticker.Raised, ticker.Clicks.Count, ticker.Command.Executed, ticker.ClicksUpInsideTheirTick, ticker.Clicks.AllFromButton));

            Assert.AreEqual(kTicks, outcome.Raised);
            Assert.AreEqual(kTicks, outcome.Clicks);
            Assert.AreEqual(kTicks, outcome.CommandRuns);
            Assert.AreEqual(kTicks, outcome.ClicksUpBeforeReturn, "Each tick's Click is raised inside that tick");
        }

        // ===========[ Hosting ]===================================
        private static Outcome RunOnXamlThread (Func<Outcome> work)
        {
            return RunOnXamlThread(work, _ => true, outcome => outcome);
        }

        /// <summary>
        /// Runs work on a dispatcher queue thread with XAML started, then reads its result there once it says it is done.
        /// </summary>
        private static Outcome RunOnXamlThread<TState> (Func<TState> start, Func<TState, bool> isDone, Func<TState, Outcome> read)
        {
            DispatcherQueueController controller = DispatcherQueueController.CreateOnDedicatedThread();
            var finished = new ManualResetEventSlim(false);
            Outcome outcome = null;
            Exception failure = null;
            WindowsXamlManager xaml = null;
            TState state = default;

            bool queued = controller.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    xaml = WindowsXamlManager.InitializeForCurrentThread();
                    state = start();
                    PollUntilDone();
                }
                catch (Exception e)
                {
                    failure = e;
                    finished.Set();
                }
            });

            Assert.IsTrue(queued, "The work was queued");
            bool didFinish = finished.Wait(kGenerousWait);
            controller.ShutdownQueueAsync().AsTask().Wait(kGenerousWait);

            if (failure != null)
            {
                throw new AssertFailedException("The work on the XAML thread threw: " + failure);
            }

            Assert.IsTrue(didFinish, "The work on the XAML thread finished");
            return outcome;

            // Checked again on the queue after each pass, so ticks queued on it get their turn in between
            void PollUntilDone ()
            {
                try
                {
                    if (!isDone(state))
                    {
                        controller.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, PollUntilDone);
                        return;
                    }

                    outcome = read(state);
                    xaml?.Dispose();
                }
                catch (Exception e)
                {
                    failure = e;
                }

                finished.Set();
            }
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record Outcome (int Raised, int Clicks, int CommandRuns, int ClicksUpBeforeReturn, bool SenderWasTheButton);

        private sealed class CountingCommand : ICommand
        {
            private readonly bool m_canExecute;

            public CountingCommand (bool canExecute)
            {
                m_canExecute = canExecute;
            }

            public event EventHandler CanExecuteChanged { add { } remove { } }

            public int Executed { get; private set; }

            public bool CanExecute (object parameter) => m_canExecute;

            public void Execute (object parameter) => ++this.Executed;
        }

        private sealed class ClickRecorder
        {
            private readonly AJutRepeatButton m_button;

            public ClickRecorder (AJutRepeatButton button)
            {
                m_button = button;
                button.Click += this.OnClick;
            }

            public int Count { get; private set; }

            public bool AllFromButton { get; private set; } = true;

            private void OnClick (object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
            {
                ++this.Count;
                this.AllFromButton &= ReferenceEquals(sender, m_button);
            }
        }

        private sealed class RepeatTicker
        {
            private readonly AJutRepeatButton m_button;
            private readonly int m_tickCount;
            private readonly DispatcherQueueTimer m_timer;
            private int m_ticks;

            public RepeatTicker (AJutRepeatButton button, ClickRecorder clicks, int tickCount, TimeSpan interval)
            {
                m_button = button;
                m_tickCount = tickCount;
                this.Clicks = clicks;
                this.Command = (CountingCommand)button.Command;
                m_timer = button.DispatcherQueue.CreateTimer();
                m_timer.Interval = interval;
                m_timer.IsRepeating = true;
                m_timer.Tick += this.OnTick;
            }

            public ClickRecorder Clicks { get; }
            public CountingCommand Command { get; }
            public int Raised { get; private set; }
            public int ClicksUpInsideTheirTick { get; private set; }
            public bool IsDone => m_ticks >= m_tickCount;

            public void Start () => m_timer.Start();

            private void OnTick (DispatcherQueueTimer sender, object args)
            {
                int before = this.Clicks.Count;
                if (m_button.RaiseRepeatClick())
                {
                    ++this.Raised;
                }

                if (this.Clicks.Count == before + 1)
                {
                    ++this.ClicksUpInsideTheirTick;
                }

                if (++m_ticks >= m_tickCount)
                {
                    m_timer.Stop();
                    m_timer.Tick -= this.OnTick;
                }
            }
        }
    }
}
