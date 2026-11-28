namespace AJut.UX.Controls
{
    using System;
    using ObjCRuntime;

    // ===========[ AJutRepeatButton ]===========================================
    // An AJutButton that activates as soon as it is pressed, again after a delay, then steadily at
    // an interval until it is let go. Sliding off it while held pauses the repeats, coming back
    // resumes them at the interval, and letting go off it activates nothing. Holding Space repeats
    // the same way; Return goes to the window's default button, as on every Mac, and is left alone.
    // The timing is AJut.UX's RepeatClickSchedule, the one every stack's AJutRepeatButton keeps.
    public class AJutRepeatButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutRepeatButton ()
        {
            this.IsRepeating = true;
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected AJutRepeatButton (NativeHandle handle) : base(handle)
        {
            this.IsRepeating = true;
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// How long a held button waits after its first activation before it repeats. Null, the default, follows
        /// <see cref="RepeatClickSchedule.DefaultDelay"/>, looked up on each press: AppKit's own timing once RunOnetimeSetup
        /// has run, or whatever the app set with <see cref="RepeatClickSchedule.SetDefaults"/>.
        /// </summary>
        public TimeSpan? Delay
        {
            get => this.OwnRepeatDelay;
            set => this.OwnRepeatDelay = value;
        }

        /// <summary>How often a held button activates once it is repeating. Null, the default, follows <see cref="RepeatClickSchedule.DefaultInterval"/>.</summary>
        public TimeSpan? Interval
        {
            get => this.OwnRepeatInterval;
            set => this.OwnRepeatInterval = value;
        }
    }
}
