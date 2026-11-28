namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>When a held repeat button clicks, through <see cref="RepeatClickSchedule"/></summary>
    [TestClass]
    [DoNotParallelize] // The defaults are shared by every schedule, and some of these tests set them
    public class RepeatClickScheduleTests
    {
        private static readonly TimeSpan kDelay = TimeSpan.FromMilliseconds(300);
        private static readonly TimeSpan kInterval = TimeSpan.FromMilliseconds(40);

        [TestMethod]
        public void Press_NewPress_ClicksAtOnceThenWaitsTheDelay ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            Assert.IsTrue(schedule.Press());
            Assert.AreEqual(kDelay, schedule.TimeUntilNextClick);
        }

        [TestMethod]
        public void OnTimerElapsed_HeldPastTheDelay_ClicksAtTheInterval ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();

            Assert.IsTrue(schedule.OnTimerElapsed(), "The delay passing is the first repeat");
            Assert.AreEqual(kInterval, schedule.TimeUntilNextClick);
            Assert.IsTrue(schedule.OnTimerElapsed());
            Assert.AreEqual(kInterval, schedule.TimeUntilNextClick, "Repeats stay at the interval");
        }

        [TestMethod]
        public void Press_WhileHeld_IsNotANewPress ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.OnTimerElapsed();

            Assert.IsFalse(schedule.Press(), "A held key's auto repeat presses again, and must not click on top of the schedule");
            Assert.AreEqual(kInterval, schedule.TimeUntilNextClick, "and must not start the delay over");
        }

        [TestMethod]
        public void Release_StopsTheRepeats ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.OnTimerElapsed();
            schedule.Release();

            Assert.IsFalse(schedule.IsHeld);
            Assert.IsNull(schedule.TimeUntilNextClick);
            Assert.IsFalse(schedule.OnTimerElapsed(), "A tick already on its way when the button was let go clicks nothing");
        }

        [TestMethod]
        public void Press_AfterRelease_IsANewPressFromTheDelay ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.OnTimerElapsed();
            schedule.Release();

            Assert.IsTrue(schedule.Press());
            Assert.AreEqual(kDelay, schedule.TimeUntilNextClick);
        }

        [TestMethod]
        public void Pause_PointerSlidOff_StopsRepeatingButStaysHeld ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.OnTimerElapsed();
            schedule.Pause();

            Assert.IsTrue(schedule.IsHeld);
            Assert.IsFalse(schedule.IsRepeating);
            Assert.IsNull(schedule.TimeUntilNextClick);
            Assert.IsFalse(schedule.OnTimerElapsed());
        }

        [TestMethod]
        public void Resume_PointerCameBack_GoesOnAtTheIntervalWithNoNewDelay ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.OnTimerElapsed();
            schedule.Pause();
            schedule.Resume();

            Assert.IsTrue(schedule.IsRepeating);
            Assert.AreEqual(kInterval, schedule.TimeUntilNextClick, "Coming back repeats at the interval, as a WPF RepeatButton does");
        }

        [TestMethod]
        public void Resume_SlidOffBeforeTheFirstRepeat_StillTakesNoNewDelay ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.Pause();
            schedule.Resume();

            Assert.AreEqual(kInterval, schedule.TimeUntilNextClick, "WPF's timer kept ticking while the pointer was off, so its delay is spent");
        }

        [TestMethod]
        public void Release_WhilePaused_ClicksNothingAfter ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.Pause();
            schedule.Release();

            Assert.IsFalse(schedule.IsHeld);
            Assert.IsFalse(schedule.OnTimerElapsed(), "Letting go off the button clicks nothing");
            Assert.IsNull(schedule.TimeUntilNextClick);
        }

        [TestMethod]
        public void PauseAndResume_NotHeld_DoNothing ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Pause();
            schedule.Resume();

            Assert.IsFalse(schedule.IsHeld);
            Assert.IsNull(schedule.TimeUntilNextClick, "A pointer passing over a button nobody pressed starts nothing");
        }

        [TestMethod]
        public void Interval_ChangedWhileRepeating_TakesTheNextTick ()
        {
            var schedule = new RepeatClickSchedule(kDelay, kInterval);
            schedule.Press();
            schedule.OnTimerElapsed();

            TimeSpan slower = TimeSpan.FromMilliseconds(200);
            schedule.Interval = slower;
            Assert.AreEqual(slower, schedule.TimeUntilNextClick);
        }

        [TestMethod]
        public void DelayAndInterval_OutOfRange_AreClamped ()
        {
            var schedule = new RepeatClickSchedule(TimeSpan.FromMilliseconds(-5), TimeSpan.Zero);
            Assert.AreEqual(TimeSpan.Zero, schedule.Delay, "A negative delay is no delay");
            Assert.AreEqual(TimeSpan.FromMilliseconds(1), schedule.Interval, "A zero interval would flood the UI thread with ticks");
        }

        [TestMethod]
        public void Press_NoTimingOfItsOwn_FollowsTheFallbackUntilDefaultsAreSet ()
        {
            RestoreFallbackDefaults();
            var schedule = new RepeatClickSchedule();
            schedule.Press();
            Assert.AreEqual(TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackDelayMilliseconds), schedule.TimeUntilNextClick);

            schedule.OnTimerElapsed();
            Assert.AreEqual(TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackIntervalMilliseconds), schedule.TimeUntilNextClick);
        }

        [TestMethod]
        public void SetDefaults_AfterTheScheduleWasMade_TakesItsNextPress ()
        {
            var schedule = new RepeatClickSchedule();
            try
            {
                RepeatClickSchedule.SetDefaults(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(33));
                schedule.Press();
                Assert.AreEqual(TimeSpan.FromMilliseconds(500), schedule.TimeUntilNextClick, "An unset delay is looked up on the press, not when the button was made");

                schedule.OnTimerElapsed();
                Assert.AreEqual(TimeSpan.FromMilliseconds(33), schedule.TimeUntilNextClick);
            }
            finally
            {
                RestoreFallbackDefaults();
            }
        }

        [TestMethod]
        public void SetDefaults_WhileHeld_LeavesThatHoldAlone ()
        {
            var schedule = new RepeatClickSchedule();
            try
            {
                RestoreFallbackDefaults();
                schedule.Press();
                RepeatClickSchedule.SetDefaults(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(33));
                Assert.AreEqual(TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackDelayMilliseconds), schedule.TimeUntilNextClick, "A hold keeps the defaults it was pressed with");
            }
            finally
            {
                RestoreFallbackDefaults();
            }
        }

        [TestMethod]
        public void Press_OwnTiming_WinsOverTheDefaults ()
        {
            var schedule = new RepeatClickSchedule(kDelay, null);
            try
            {
                RepeatClickSchedule.SetDefaults(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(33));
                schedule.Press();
                Assert.AreEqual(kDelay, schedule.TimeUntilNextClick, "The button's own delay wins");

                schedule.OnTimerElapsed();
                Assert.AreEqual(TimeSpan.FromMilliseconds(33), schedule.TimeUntilNextClick, "and its unset interval follows the defaults");
            }
            finally
            {
                RestoreFallbackDefaults();
            }
        }

        private static void RestoreFallbackDefaults ()
        {
            RepeatClickSchedule.SetDefaults(
                TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackDelayMilliseconds),
                TimeSpan.FromMilliseconds(RepeatClickSchedule.kFallbackIntervalMilliseconds)
            );
        }
    }
}
