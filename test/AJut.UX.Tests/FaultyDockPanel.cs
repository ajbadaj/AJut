namespace AJut.UX.Tests
{
    using System;
    using AJut.TypeManagement;
    using AJut.UX.Docking;

    // AJut.UX.Wpf.Tests compiles this file too, for its tests of WPF's own layout loader

    /// <summary>What a <see cref="FaultyDockPanel"/> does wrong</summary>
    public enum eDockPanelFault
    {
        /// <summary>Nothing, it works</summary>
        None,

        /// <summary>Its constructor throws, called by the manager itself</summary>
        Constructor,

        /// <summary>The factory it is registered with throws</summary>
        Factory,

        /// <summary>Its Setup throws</summary>
        Setup,

        /// <summary>Its ApplyState throws, the way a panel does on a state saved by an older version of its app</summary>
        ApplyState,

        /// <summary>It throws when told it was docked</summary>
        Docked,
    }

    /// <summary>What a <see cref="FaultyDockPanel"/> saves of itself</summary>
    [TypeId("ajut-tests-faulty-dock-panel-state")]
    public class FaultyDockPanelState
    {
        public string Label { get; set; }
    }

    /// <summary>A panel that can be made to throw at each point a layout load calls into it. Reset it around each test.</summary>
    [TypeId("ajut-tests-faulty-dock-panel")]
    public class FaultyDockPanel : IDockableDisplayElement
    {
        /// <summary>The label a panel has before any state is applied to it</summary>
        public const string kNewLabel = "as new";

        // ===========[ Setup/Construction/Teardown ]===========================
        public FaultyDockPanel ()
        {
            ThrowIfFaultIs(eDockPanelFault.Constructor);
        }

        public static void Reset ()
        {
            Fault = eDockPanelFault.None;
            ClosedCount = 0;
        }

        // ===========[ Properties ]============================================
        public static eDockPanelFault Fault { get; set; }
        public static int ClosedCount { get; private set; }

        public DockingContentAdapterModel DockingAdapter { get; private set; }
        public string Label { get; set; } = kNewLabel;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Registers the panel's ids, and the panel through <paramref name="registerDisplayFactory"/>: with a factory of its own
        /// when the factory is what throws, and otherwise with none, so the manager calls the constructor
        /// </summary>
        public static void RegisterWith (Action<Func<FaultyDockPanel>> registerDisplayFactory)
        {
            TypeIdRegistrar.RegisterTypeId<FaultyDockPanel>("ajut-tests-faulty-dock-panel");
            TypeIdRegistrar.RegisterTypeId<FaultyDockPanelState>("ajut-tests-faulty-dock-panel-state");
            registerDisplayFactory(Fault == eDockPanelFault.Factory ? BuildOrThrow : null);
        }

        // ===========[ IDockableDisplayElement Implementations ]===============
        public void Setup (DockingContentAdapterModel adapter)
        {
            this.DockingAdapter = adapter;

            // The adapter lets go of both of these itself as the panel closes
            adapter.Docked += this.OnDocked;
            adapter.Closed += this.OnClosed;
            ThrowIfFaultIs(eDockPanelFault.Setup);
        }

        public object GenerateState () => new FaultyDockPanelState { Label = this.Label };

        public void ApplyState (object state)
        {
            ThrowIfFaultIs(eDockPanelFault.ApplyState);
            this.Label = ((FaultyDockPanelState)state).Label;
        }

        // ===========[ Helper Methods ]========================================
        private static FaultyDockPanel BuildOrThrow ()
        {
            ThrowIfFaultIs(eDockPanelFault.Factory);
            return new FaultyDockPanel();
        }

        private static void ThrowIfFaultIs (eDockPanelFault fault)
        {
            if (Fault == fault)
            {
                throw new InvalidOperationException($"The test asked this panel to fail: {fault}");
            }
        }

        private void OnDocked (object sender, EventArgs e) => ThrowIfFaultIs(eDockPanelFault.Docked);
        private void OnClosed (object sender, ClosedEventArgs e) => ++ClosedCount;
    }
}
