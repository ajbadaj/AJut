namespace AJut.UX.Controls
{
    using System;

    // ===========[ AJutRepeatButton ]===========================================
    // An AJutButton that clicks as soon as it is pressed, again after a delay, then steadily at an
    // interval until it is let go. Sliding off it while held pauses the repeats, coming back resumes
    // them at the interval, and letting go off it clicks nothing. Holding Space repeats the same
    // way; Return clicks once. The timing is AJut.UX's RepeatClickSchedule, the one every stack's
    // AJutRepeatButton keeps.
    [GObject.Subclass<AJutButton>]
    public partial class AJutRepeatButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a repeat button</summary>
        public static new AJutRepeatButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.IsRepeating = true;
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// How long a held button waits after its first click before it repeats. Null, the default, follows
        /// <see cref="RepeatClickSchedule.DefaultDelay"/>, looked up on each press. GTK has no setting for a repeat's timing, so
        /// that is AJut's own 350 milliseconds unless the app set another with <see cref="RepeatClickSchedule.SetDefaults"/>.
        /// </summary>
        public TimeSpan? Delay
        {
            get => this.OwnRepeatDelay;
            set => this.OwnRepeatDelay = value;
        }

        /// <summary>How often a held button clicks once it is repeating. Null, the default, follows <see cref="RepeatClickSchedule.DefaultInterval"/>.</summary>
        public TimeSpan? Interval
        {
            get => this.OwnRepeatInterval;
            set => this.OwnRepeatInterval = value;
        }
    }
}
