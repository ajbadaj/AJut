namespace AJut.UX.Tests
{
    using AJut.UX.Docking;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// How a docking drag ended, from what GTK said about it. The X11 orders are as seen on GTK 4.22, and the Wayland ones as its source
    /// has them. None of it needs a display.
    /// </summary>
    [TestClass]
    public class DockDragOutcomeTests
    {
        [TestMethod]
        [DataRow(true, true, DisplayName = "X11, on a widget")]
        [DataRow(false, true, DisplayName = "Wayland, on a widget")]
        [DataRow(true, false, DisplayName = "X11, beside the widgets")]
        [DataRow(false, false, DisplayName = "Wayland, beside the widgets")]
        public void LetGoOverADockingWindow_DocksOnAWidgetAndTearsOffBesideOne (bool isX11, bool isOnWidget)
        {
            var outcome = new DockDragOutcome(isX11) { IsOverDockingWindow = true };
            outcome.DropPerformed();
            Assert.AreEqual(eDockDragOutcome.Undecided, outcome.Outcome, "The drop itself comes next");
            outcome.TakeDrop(isOnWidget);
            outcome.Finished();
            Assert.AreEqual(isOnWidget ? eDockDragOutcome.Dock : eDockDragOutcome.TearOff, outcome.Outcome);
        }

        [TestMethod]
        [DataRow(true, false, false, Gdk.DragCancelReason.NoTarget, true, DisplayName = "X11, let go over nothing")]
        [DataRow(true, true, false, Gdk.DragCancelReason.UserCancelled, false, DisplayName = "X11, called off by GTK")]
        [DataRow(true, false, true, Gdk.DragCancelReason.Error, true, DisplayName = "X11, another app turned the drop down")]
        [DataRow(false, false, false, Gdk.DragCancelReason.Error, true, DisplayName = "Wayland, let go over nothing")]
        [DataRow(false, false, true, Gdk.DragCancelReason.Error, true, DisplayName = "Wayland, another app turned the drop down")]
        [DataRow(false, true, false, Gdk.DragCancelReason.Error, false, DisplayName = "Wayland, Escape over a docking window")]
        public void Canceled_TearsOffWhenItWasLetGo (bool isX11, bool isOverDockingWindow, bool wasDropPerformed, Gdk.DragCancelReason reason, bool isTornOff)
        {
            var outcome = new DockDragOutcome(isX11) { IsOverDockingWindow = isOverDockingWindow };
            if (wasDropPerformed)
            {
                outcome.DropPerformed();
            }

            outcome.Canceled(reason);
            Assert.AreEqual(isTornOff ? eDockDragOutcome.TearOff : eDockDragOutcome.Return, outcome.Outcome);
        }

        [TestMethod]
        public void DropTakenByTheDesktop_TearsOff ()
        {
            var outcome = new DockDragOutcome(givesReasons: false);
            outcome.DropPerformed();
            outcome.Finished();
            Assert.AreEqual(eDockDragOutcome.TearOff, outcome.Outcome);
        }

        [TestMethod]
        public void CalledOff_StaysCalledOff_WhateverGtkSaysAfter ()
        {
            var outcome = new DockDragOutcome(givesReasons: true);
            outcome.CallOff();
            outcome.Canceled(Gdk.DragCancelReason.NoTarget);
            outcome.TakeDrop(isOnWidget: true);
            Assert.AreEqual(eDockDragOutcome.Return, outcome.Outcome);
        }
    }
}
