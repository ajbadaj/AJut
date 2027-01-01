namespace AJut.UX.Docking
{
    /// <summary>How a docking drag ends</summary>
    internal enum eDockDragOutcome
    {
        /// <summary>It has not ended yet</summary>
        Undecided,

        /// <summary>It was let go on one of a zone's insertion widgets, and goes there</summary>
        Dock,

        /// <summary>It was let go anywhere else, and goes into a window of its own</summary>
        TearOff,

        /// <summary>It was called off, and stays where it was</summary>
        Return,
    }

    // ===========[ DockDragOutcome ]============================================
    /// <summary>
    /// Works out how a drag ended from what GTK says about it, which differs between X11 and Wayland. Tell it each thing as it
    /// happens. The first answer that is not <see cref="eDockDragOutcome.Undecided"/> stands, whatever comes after.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The app's docking windows take the drop wherever in them it lands, so a drag let go over one of those is heard about directly.
    /// The rest is about drags let go elsewhere, or called off:
    /// </para>
    /// <list type="bullet">
    /// <item>X11 cancels a drag let go over nothing and gives the reason, NoTarget. It ignores Escape (seen on GTK 4.22), so
    /// the app watches for that key itself and says so with <see cref="CallOff"/>.</item>
    /// <item>Wayland cancels one let go over nothing and one called off with Escape in the same way, with no reason to tell them apart. A
    /// drag let go over one of the app's windows would have been dropped there, so a cancel while the pointer is over one was Escape.
    /// Anywhere else it is taken as let go.</item>
    /// <item>A drop that was performed was let go, even when whatever it landed on then turned it down.</item>
    /// </list>
    /// </remarks>
    internal sealed class DockDragOutcome
    {
        private readonly bool m_givesReasons;
        private bool m_wasDropPerformed;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="givesReasons">Whether the display says why it canceled a drag: X11 does, Wayland doesn't</param>
        public DockDragOutcome (bool givesReasons)
        {
            m_givesReasons = givesReasons;
        }

        // ===========[ Properties ]===================================
        /// <summary>The answer so far</summary>
        public eDockDragOutcome Outcome { get; private set; } = eDockDragOutcome.Undecided;

        /// <summary>Whether the pointer is over one of the app's docking windows, as last heard</summary>
        public bool IsOverDockingWindow { get; set; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>The user pressed Escape</summary>
        public void CallOff () => this.Decide(eDockDragOutcome.Return);

        /// <summary>One of the app's docking windows took the drop, on an insertion widget or not</summary>
        public void TakeDrop (bool isOnWidget) => this.Decide(isOnWidget ? eDockDragOutcome.Dock : eDockDragOutcome.TearOff);

        /// <summary>The drag said it was let go over something that takes drops. That can still be another app's.</summary>
        public void DropPerformed () => m_wasDropPerformed = true;

        /// <summary>The drag said that whatever took it is done with it. When that was the app, this comes after <see cref="TakeDrop"/>.</summary>
        public void Finished () => this.Decide(eDockDragOutcome.TearOff);

        /// <summary>The drag said it was canceled</summary>
        public void Canceled (Gdk.DragCancelReason reason)
        {
            bool wasLetGo = m_wasDropPerformed
                || (m_givesReasons ? (reason == Gdk.DragCancelReason.NoTarget) : !this.IsOverDockingWindow);
            this.Decide(wasLetGo ? eDockDragOutcome.TearOff : eDockDragOutcome.Return);
        }

        // ===========[ Helper Methods ]===================================
        private void Decide (eDockDragOutcome outcome)
        {
            if (this.Outcome == eDockDragOutcome.Undecided)
            {
                this.Outcome = outcome;
            }
        }
    }
}
