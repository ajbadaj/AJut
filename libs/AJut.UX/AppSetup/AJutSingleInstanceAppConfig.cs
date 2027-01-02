namespace AJut.UX
{
    using System;

    /// <summary>
    /// What a second copy of an app does when the running one does not answer it
    /// </summary>
    public enum eUnansweredLaunchResponse
    {
        /// <summary>
        /// This copy is done: <c>AJutSingleInstanceApp.TryClaim</c> returns false. What happens when no callback is given.
        /// </summary>
        EndThisCopy,

        /// <summary>
        /// Start over with a fresh <see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>, such as after asking the user to wait,
        /// or after ending the running copy. This copy becomes the first one if the other has gone by then.
        /// </summary>
        TryAgain,

        /// <summary>
        /// Start up beside the running copy: <c>AJutSingleInstanceApp.TryClaim</c> returns true. The other copy is still the one
        /// that later launches go to, so this copy is never told about any.
        /// </summary>
        RunAnyway,
    }

    /// <summary>
    /// Why a second copy of an app could not hand its launch to the running one
    /// </summary>
    public enum eUnansweredLaunchReason
    {
        /// <summary>The running copy's UI thread did not take the launch in time: it is hung, busy, or slow to start or close</summary>
        TimedOut,

        /// <summary>
        /// The running copy can't be talked to at all. In practice one of the two was run as administrator and the other
        /// was not, which Windows treats as two different owners. On Linux, sudo can do the same.
        /// </summary>
        AccessDenied,
    }

    /// <summary>
    /// What is known about a running copy that did not answer
    /// </summary>
    /// <param name="Reason">Why the launch was not taken</param>
    /// <param name="RunningProcessId">The running copy's process id, or null when it never let this copy connect</param>
    public readonly record struct UnansweredLaunch (eUnansweredLaunchReason Reason, int? RunningProcessId);

    /// <summary>
    /// How an app keeps to one running copy, shared by WPF, WinUI3, AppKit, and GTK. See each one's <c>AJutSingleInstanceApp</c>.
    /// </summary>
    /// <remarks>
    /// iOS and Android keep an app to one copy themselves, and tell it what it was opened with, so there is nothing of this for them.
    /// </remarks>
    public class AJutSingleInstanceAppConfig
    {
        private static readonly TimeSpan kDefaultAnswerTimeout = TimeSpan.FromSeconds(3);
        private readonly TimeSpan m_answerTimeout = kDefaultAnswerTimeout;

        // ===========[ Setup/Construction/Teardown ]===================================

        /// <param name="appKey">See <see cref="AppKey"/></param>
        public AJutSingleInstanceAppConfig (string appKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(appKey);
            this.AppKey = appKey;
        }

        // ===========[ Properties ]===================================

        /// <summary>
        /// Which launches count as the same app: every copy given the same key, run by the same user, and on Windows in the same
        /// session. Put a version or an install folder in it to let those run side by side.
        /// </summary>
        public string AppKey { get; }

        /// <summary>
        /// How long a second copy waits for the running one to take its launch, or to finish closing. 3 seconds by default.
        /// </summary>
        public TimeSpan AnswerTimeout
        {
            get => m_answerTimeout;
            init
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
                m_answerTimeout = value;
            }
        }

        /// <summary>
        /// Decides what a second copy does when the running one has not answered within <see cref="AnswerTimeout"/>. Called
        /// in the second copy, on the thread that is starting it up. Null logs it and ends the second copy.
        /// </summary>
        public Func<UnansweredLaunch, eUnansweredLaunchResponse>? OnRunningAppNotAnswering { get; init; }
    }
}
