namespace AJut.UX.Tests
{
    using System;
    using System.Windows;
    using System.Windows.Input;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What a held WPF AJutRepeatButton does: it clicks (Click and Command) on every repeat until it is let go or disabled,
    /// and its unset Delay follows the shared defaults. The press comes in the way ButtonBase gives it, through IsPressed,
    /// and each test fires the repeat timer itself rather than waiting on a clock. Sliding off and the held Space key are
    /// ButtonBase's own handling of the mouse and keyboard, so the showroom carries those. WPF objects need an STA thread,
    /// so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    [DoNotParallelize] // The schedule's defaults are shared by every repeat button, and one of these tests sets them
    public class WpfAJutRepeatButtonTests
    {
        [TestMethod]
        public void WpfAJutRepeatButton_Held_ClicksAndRunsItsCommandOnEveryRepeatUntilLetGo ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand();
                var button = new PressableRepeatButton { Command = command };
                int clicks = 0;
                button.Click += _OnClick;

                button.Hold();
                button.OnRepeatTimerElapsed();
                button.OnRepeatTimerElapsed();
                button.OnRepeatTimerElapsed();
                Assert.AreEqual(3, clicks, "Each repeat clicks");
                Assert.AreEqual(3, command.Executed, "and runs the command");

                button.LetGo();
                button.OnRepeatTimerElapsed();
                button.Click -= _OnClick;
                Assert.AreEqual(3, clicks, "A tick already on its way when the button was let go clicks nothing");
                Assert.IsNull(button.TimeUntilNextRepeat, "and nothing more is due");

                void _OnClick (object sender, RoutedEventArgs e) => ++clicks;
            });
        }

        [TestMethod]
        public void WpfAJutRepeatButton_DisabledWhileHeld_StopsRepeating ()
        {
            StaTestThread.Run(() =>
            {
                var button = new PressableRepeatButton();
                int clicks = 0;
                button.Click += _OnClick;

                button.Hold();
                button.OnRepeatTimerElapsed();
                button.IsEnabled = false;
                button.OnRepeatTimerElapsed();
                button.Click -= _OnClick;
                button.LetGo();

                Assert.AreEqual(1, clicks, "A disabled button stops clicking, even while it is still held");

                void _OnClick (object sender, RoutedEventArgs e) => ++clicks;
            });
        }

        [TestMethod]
        public void WpfAJutRepeatButton_UnsetDelay_FollowsTheDefaultsAndItsOwnDelayWins ()
        {
            StaTestThread.Run(() =>
            {
                try
                {
                    RepeatClickSchedule.SetDefaults(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(33));

                    var following = new PressableRepeatButton();
                    following.Hold();
                    Assert.AreEqual(TimeSpan.FromMilliseconds(500), following.TimeUntilNextRepeat, "Left at -1, the delay is the shared default, not a delay of its own");
                    following.LetGo();

                    var own = new PressableRepeatButton { Delay = 120 };
                    own.Hold();
                    Assert.AreEqual(TimeSpan.FromMilliseconds(120), own.TimeUntilNextRepeat, "A delay of its own wins");
                    own.LetGo();
                }
                finally
                {
                    RepeatClickSchedule.SetDefaults(
                        TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackDelayMilliseconds),
                        TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackIntervalMilliseconds)
                    );
                }
            });
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>Presses and lets go the way ButtonBase does for a held mouse button or Space, through IsPressed</summary>
        private sealed class PressableRepeatButton : AJutRepeatButton
        {
            public void Hold () => this.IsPressed = true;
            public void LetGo () => this.IsPressed = false;
        }

        private sealed class CountingCommand : ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }

            public int Executed { get; private set; }

            public bool CanExecute (object parameter) => true;

            public void Execute (object parameter) => ++this.Executed;
        }
    }
}
