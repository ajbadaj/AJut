namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;

    /// <summary>
    /// Shared state broker for panel add/remove/show/hide UI. Contains the shared orchestration
    /// logic for AddPanel/TogglePanel/RemoveOrHidePanel/ShowHiddenPanel so that both WinUI3 and
    /// WPF DockingManagers can delegate to it instead of duplicating the logic. Platform-specific
    /// operations (tearoff capture/restore, zone lookup) are handled via <see cref="IDockingManager"/>
    /// hook methods.
    /// </summary>
    public class DockPanelAddRemoveUISync : NotifyPropertyChanged
    {
        private const string kRegisteredPanelJustification = "Only builds a panel type registered with RegisterDisplayFactory<T> (AddPanel refuses any other), and registering keeps its parameterless constructor.";

        // ===========[ Instance Fields ]===================================
        private readonly ObservableCollection<DockPanelTypeEntry> m_entries = new();
        private readonly List<HiddenPanelRecord> m_hiddenPanels = new();
        private IDockingManager m_manager;

        // ===========[ Construction ]===================================
        public DockPanelAddRemoveUISync ()
        {
            this.PanelTypeEntries = new ReadOnlyObservableCollection<DockPanelTypeEntry>(m_entries);
        }

        // ===========[ Events ]===================================

        /// <summary>
        /// Raised whenever a panel's visible/hidden state changes. UI elements (toolbar
        /// buttons, menu items) subscribe to this to keep their checked/toggle state current.
        /// </summary>
        public event EventHandler<PanelStateChangedEventArgs> PanelStateChanged;

        // ===========[ Properties ]===================================

        /// <summary>All registered panel type entries (observable).</summary>
        public ReadOnlyObservableCollection<DockPanelTypeEntry> PanelTypeEntries { get; }

        // ===========[ Panel Orchestration - Shared Logic ]===================================

        /// <summary>
        /// Create and dock a new panel. For single-instance types: re-shows if hidden, blocks if
        /// already active. For multi-instance types: always creates a new instance.
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = kRegisteredPanelJustification)]
        public void AddPanel (Type panelType)
        {
            if (m_manager == null)
            {
                return;
            }

            DockPanelRegistrationRules? maybeRules = m_manager.GetPanelRules(panelType);
            if (maybeRules == null)
            {
                Logger.LogError($"DockPanelAddRemoveUISync.AddPanel: no factory registered for {panelType.Name}");
                return;
            }

            DockPanelRegistrationRules rules = maybeRules.Value;

            // 1. For single-instance types, check if there's a hidden instance to re-show
            if (rules.SingleInstanceOnly)
            {
                if (m_hiddenPanels.FirstOrDefault(h => h.PanelType == panelType) is HiddenPanelRecord hidden)
                {
                    this.ShowHiddenPanel(hidden);
                    return;
                }

                // Check if an active instance already exists
                bool alreadyExists = m_manager.EnumerateAdapters().Any(a => a.Display?.GetType() == panelType);
                if (alreadyExists)
                {
                    return;
                }
            }

            // 2. Build and dock the new panel
            IDockableDisplayElement display = m_manager.BuildNewDisplayElement(panelType);
            if (display == null)
            {
                return;
            }

            DockZoneViewModel targetZone = m_manager.FindTargetZoneForGroup(rules.DefaultGroupId);
            if (targetZone != null)
            {
                targetZone.AddDockedContent(display.DockingAdapter);
                this.NotifyInstanceAdded(panelType, display.DockingAdapter);
            }
        }

        /// <summary>
        /// Show a panel. For single-instance types: re-shows if hidden, creates new if none exists.
        /// For multi-instance types: always creates a new instance.
        /// </summary>
        public void ShowPanel (Type panelType)
        {
            this.AddPanel(panelType);
        }

        /// <summary>
        /// Close or hide a panel. When <see cref="DockingContentAdapterModel.HideDontClose"/> is true,
        /// the panel is hidden (preserving its display for later re-show) and where it was is captured.
        /// Otherwise the panel is closed normally.
        /// </summary>
        public void CloseOrHidePanel (DockingContentAdapterModel adapter)
        {
            if (adapter == null || m_manager == null)
            {
                return;
            }

            Type panelType = adapter.Display?.GetType();
            if (adapter.HideDontClose)
            {
                // 1. Capture where it is, and its tearoff window if it's in one, before removing
                HiddenPanelArrangement arrangement = HiddenPanelArrangement.Remember(adapter, m_hiddenPanels);
                HiddenPanelPlatformState hideState = m_manager.CaptureHideState(adapter);
                DockZoneViewModel location = adapter.Location;

                // 2. Remove from zone (may destroy the zone and collapse the split)
                if (location != null)
                {
                    location.RemoveDockedContent(adapter);
                }

                m_hiddenPanels.Add(new HiddenPanelRecord
                {
                    PanelType = panelType,
                    Display = adapter.Display,
                    Adapter = adapter,
                    PlatformHideState = hideState,
                    Arrangement = arrangement,
                });

                if (panelType != null)
                {
                    this.NotifyInstanceRemoved(panelType, adapter);
                }

                // 3. Platform cleanup (close empty tearoff, etc.)
                m_manager.AfterPanelHidden(hideState);
            }
            else
            {
                // Close normally. The panel is gone for good, so its adapter lets go of its subscribers.
                if (adapter.Close())
                {
                    adapter.Location?.RemoveDockedContent(adapter);
                    if (panelType != null)
                    {
                        this.NotifyInstanceRemoved(panelType, adapter);
                    }

                    adapter.Dispose();
                }
            }
        }

        /// <summary>
        /// After a layout load, ensure all panel types with <see cref="DockPanelRegistrationRules.GuaranteedOnStart"/>
        /// have at least one active instance.
        /// </summary>
        public void EnforceGuaranteedOnStart ()
        {
            if (m_manager == null)
            {
                return;
            }

            foreach (DockPanelTypeEntry entry in m_entries)
            {
                if (!entry.Rules.GuaranteedOnStart)
                {
                    continue;
                }

                // One the layout holds that failed to load counts too: it was only just tried, and still has its place there
                Type panelType = entry.PanelType;
                bool exists = m_manager.EnumerateAdapters().Any(a => a.Display?.GetType() == panelType)
                              || m_hiddenPanels.Any(h => h.PanelType == panelType)
                              || ((m_manager as IDockUnloadedPanelOwner)?.UnloadedPanels.HasPanelOf(panelType) == true);
                if (!exists)
                {
                    this.AddPanel(panelType);
                }
            }
        }

        // ===========[ Show Hidden Panel ]===================================

        private void ShowHiddenPanel (HiddenPanelRecord hidden)
        {
            DockingContentAdapterModel adapter = hidden.Adapter;

            // 1. Back where it was docked, while the window it was in is still open
            // 2. Its tearoff closed, so another where that one was
            // 3. Neither is possible, so anywhere a new panel of its type could go
            bool wasShown = (hidden.Arrangement?.TryRestore(adapter, m_manager) == true)
                || this.TryShowInItsTearoff(hidden)
                || this.TryDockAsNew(hidden)
                || (adapter.CanTearoff && this.TryShowInNewTearoff(hidden));

            if (!wasShown)
            {
                Logger.LogError($"DockPanelAddRemoveUISync: nowhere to show hidden panel {hidden.PanelType?.Name}, so it stays hidden");
                return;
            }

            m_hiddenPanels.Remove(hidden);
            this.NotifyInstanceAdded(hidden.PanelType, adapter);
        }

        // Shows a panel in the tearoff window it was hidden from, making that window again if it closed. Other panels hidden
        //  from the same tearoff go back to this one from here on, rather than each to a window of its own.
        private bool TryShowInItsTearoff (HiddenPanelRecord hidden)
        {
            if ((hidden.PlatformHideState == null)
                || !m_manager.TryRestoreFromHideState(hidden.PlatformHideState, hidden.Adapter))
            {
                return false;
            }

            if (hidden.Arrangement != null && hidden.Adapter.Location != null)
            {
                hidden.Arrangement.Root = hidden.Adapter.Location.FindRoot();
            }

            return true;
        }

        private bool TryDockAsNew (HiddenPanelRecord hidden)
        {
            DockPanelRegistrationRules? rules = m_manager.GetPanelRules(hidden.PanelType);
            return m_manager.FindTargetZoneForGroup(rules?.DefaultGroupId)?.AddDockedContent(hidden.Adapter) == true;
        }

        private bool TryShowInNewTearoff (HiddenPanelRecord hidden)
        {
            // A negative position is the root window's
            const double kAtRootWindow = -1;
            const double kMinSpawnSize = 100;

            DockPanelRegistrationRules rules = m_manager.GetPanelRules(hidden.PanelType) ?? default;
            return m_manager.CreateTearoffForPanel(
                hidden.Adapter,
                kAtRootWindow,
                kAtRootWindow,
                Math.Max(kMinSpawnSize, rules.SpawnWidth),
                Math.Max(kMinSpawnSize, rules.SpawnHeight)
            );
        }

        // ===========[ Public Interface - UI Requests ]===================================

        /// <summary>
        /// Called by toolbar toggle buttons, menu items and <see cref="IDockingManager.TogglePanel"/>. Closes or hides the
        /// panel if it shows (<see cref="CloseOrHidePanel"/>), and otherwise shows it (<see cref="ShowPanel"/>).
        /// </summary>
        /// <returns>
        /// The final toggle state: true when the panel shows, including when it refused to close
        /// </returns>
        public bool RequestSetToggleState (Type panelType)
        {
            if (m_manager.EnumerateAdapters().FirstOrDefault(adapter => adapter.Display?.GetType() == panelType) is DockingContentAdapterModel adapterToClose)
            {
                this.CloseOrHidePanel(adapterToClose);
                return adapterToClose.Location != null;
            }

            this.ShowPanel(panelType);
            return true;
        }

        /// <summary>
        /// Called by toolbar add buttons. Delegates to <see cref="AddPanel"/>.
        /// </summary>
        public void RequestAdd (Type panelType)
        {
            this.AddPanel(panelType);
        }

        /// <summary>
        /// Called when a panel should be closed or hidden. Delegates to <see cref="CloseOrHidePanel"/>.
        /// </summary>
        public void RequestRemoveOrHide (DockingContentAdapterModel adapter)
        {
            this.CloseOrHidePanel(adapter);
        }

        /// <summary>
        /// Returns descriptors for building a "View" menu or similar. Each entry that is
        /// not hidden from UI gets a descriptor with its current toggle state. Single-instance
        /// types appear as toggle items (checked = visible); multi-instance types appear as
        /// simple add actions with "Add " prefix.
        /// </summary>
        public IReadOnlyList<PanelMenuDescriptor> GenerateMenuDescriptors ()
        {
            var result = new List<PanelMenuDescriptor>();
            foreach (DockPanelTypeEntry entry in m_entries)
            {
                if (entry.IsHiddenFromMenu)
                {
                    continue;
                }

                result.Add(new PanelMenuDescriptor
                {
                    PanelType = entry.PanelType,
                    DisplayName = entry.DisplayName ?? StringXT.ConvertToFriendlyEn(entry.PanelType.Name),
                    IconPath = entry.IconPath,
                    IsToggle = entry.IsSingleInstance,
                    IsChecked = entry.HasActiveInstance,
                });
            }

            return result;
        }

        // ===========[ Configuration ]===================================

        /// <summary>
        /// Set a custom display name and/or icon path for a panel type. Call after
        /// <c>RegisterDisplayFactory</c> but before the toolbar or menu is created.
        /// </summary>
        public void RegisterPanelDisplayOverride<T> (string displayName, string iconPath = null)
            where T : IDockableDisplayElement
        {
            DockPanelTypeEntry entry = this.FindEntry(typeof(T));
            if (entry == null)
            {
                return;
            }

            if (displayName != null)
            {
                entry.DisplayName = displayName;
            }

            entry.IconPath = iconPath;
        }

        /// <summary>
        /// Exclude a panel type from toolbar buttons and menu items entirely.
        /// </summary>
        public void HidePanelDisplayActions<T> () where T : IDockableDisplayElement
        {
            DockPanelTypeEntry entry = this.FindEntry(typeof(T));
            if (entry != null)
            {
                entry.IsHiddenFromUI = true;
                this.PanelStateChanged?.Invoke(this, new PanelStateChangedEventArgs(typeof(T), entry, isStructuralChange: true));
            }
        }

        /// <summary>Find the entry for a given panel type. Returns null if not registered.</summary>
        public DockPanelTypeEntry FindEntry (Type panelType)
        {
            return m_entries.FirstOrDefault(e => e.PanelType == panelType);
        }

        // ===========[ Manager Integration ]===================================

        /// <summary>
        /// Called by DockingManager during construction to establish the two-way link.
        /// </summary>
        public void SetManager (IDockingManager manager)
        {
            m_manager = manager;
        }

        /// <summary>Register a new panel type entry.</summary>
        public void AddEntry (Type panelType, DockPanelRegistrationRules rules)
        {
            if (m_entries.Any(e => e.PanelType == panelType))
            {
                return;
            }

            m_entries.Add(new DockPanelTypeEntry(panelType, rules));
        }

        /// <summary>Called when a panel instance is docked (externally or by shared logic).</summary>
        public void NotifyInstanceAdded (Type panelType, DockingContentAdapterModel adapter)
        {
            DockPanelTypeEntry entry = this.FindEntry(panelType);
            if (entry != null)
            {
                ++entry.ActiveInstanceCount;
            }

            this.PanelStateChanged?.Invoke(this, new PanelStateChangedEventArgs(panelType, entry));
        }

        /// <summary>Called when a panel instance is removed or hidden.</summary>
        public void NotifyInstanceRemoved (Type panelType, DockingContentAdapterModel adapter)
        {
            DockPanelTypeEntry entry = this.FindEntry(panelType);
            if (entry != null)
            {
                entry.ActiveInstanceCount = Math.Max(0, entry.ActiveInstanceCount - 1);
            }

            this.PanelStateChanged?.Invoke(this, new PanelStateChangedEventArgs(panelType, entry));
        }

        /// <summary>
        /// Sets every panel type's active instance count from the panels docked right now, raising
        /// <see cref="PanelStateChanged"/> for each count that changed. Paths that close or replace many panels at once
        /// (a tearoff closing, a layout load) recount rather than tracking each panel.
        /// </summary>
        internal void RecountActiveInstances ()
        {
            if (m_manager == null)
            {
                return;
            }

            var countsByType = m_manager.EnumerateAdapters()
                .Where(a => a.Display != null)
                .GroupBy(a => a.Display.GetType())
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (DockPanelTypeEntry entry in m_entries)
            {
                int count = countsByType.TryGetValue(entry.PanelType, out int found) ? found : 0;
                if (entry.ActiveInstanceCount != count)
                {
                    entry.ActiveInstanceCount = count;
                    this.PanelStateChanged?.Invoke(this, new PanelStateChangedEventArgs(entry.PanelType, entry));
                }
            }
        }

        /// <summary>
        /// Closes for good every hidden panel, which sits in no zone but is still waiting to be shown again, so each
        /// adapter lets go of its subscribers. The manager calls this from its Dispose.
        /// </summary>
        internal void ReleaseHiddenPanels ()
        {
            foreach (HiddenPanelRecord hidden in m_hiddenPanels)
            {
                hidden.Adapter.InternalClose(true);
                hidden.Adapter.Dispose();
            }

            m_hiddenPanels.Clear();
        }

        /// <summary>
        /// Closes for good every hidden panel there is only ever one of whose type is docked too. A layout load does that: it
        /// builds the panels its file holds, whatever is hidden, and the hidden one would otherwise come back beside the loaded
        /// one, or in its place. Any other hidden panel stays hidden, to be shown again as usual.
        /// </summary>
        internal void ReleaseHiddenPanelsReplacedByDocked ()
        {
            foreach (HiddenPanelRecord hidden in m_hiddenPanels.ToList())
            {
                if ((hidden.PanelType != null)
                    && (m_manager.GetPanelRules(hidden.PanelType)?.SingleInstanceOnly == true)
                    && m_manager.EnumerateAdapters().Any(docked => docked.Display?.GetType() == hidden.PanelType))
                {
                    m_hiddenPanels.Remove(hidden);
                    hidden.Adapter.CloseDuringLoad();
                }
            }
        }

        /// <summary>Reset all counts and clear hidden panel records (e.g. before a layout reload).</summary>
        public void ResetAllCounts ()
        {
            foreach (DockPanelTypeEntry entry in m_entries)
            {
                entry.ActiveInstanceCount = 0;
            }

            m_hiddenPanels.Clear();
        }

        // ===========[ Sub-classes ]===================================

        public class PanelStateChangedEventArgs : EventArgs
        {
            public PanelStateChangedEventArgs (Type panelType, DockPanelTypeEntry entry, bool isStructuralChange = false)
            {
                this.PanelType = panelType;
                this.Entry = entry;
                this.IsStructuralChange = isStructuralChange;
            }

            public Type PanelType { get; }
            public DockPanelTypeEntry Entry { get; }
            public bool IsStructuralChange { get; }
        }

        /// <summary>
        /// Descriptor for building a platform-specific menu item. Returned by
        /// <see cref="GenerateMenuDescriptors"/>.
        /// </summary>
        public class PanelMenuDescriptor
        {
            public Type PanelType { get; init; }
            public string DisplayName { get; init; }
            public string IconPath { get; init; }
            public bool IsToggle { get; init; }
            public bool IsChecked { get; init; }
        }

        /// <summary>
        /// Record for a hidden panel. Stores the display, adapter, where it was docked, and the
        /// platform-specific state of the tearoff window it was in, needed to restore the panel later.
        /// </summary>
        public class HiddenPanelRecord
        {
            public Type PanelType { get; init; }
            public IDockableDisplayElement Display { get; init; }
            public DockingContentAdapterModel Adapter { get; init; }
            public object PlatformHideState { get; init; }
            internal HiddenPanelArrangement Arrangement { get; init; }
        }
    }

    /// <summary>
    /// Platform-agnostic base for hide-state captured by <see cref="IDockingManager.CaptureHideState"/>.
    /// Platform DockingManagers create instances of this to store tearoff info.
    /// </summary>
    public class HiddenPanelPlatformState
    {
        public bool WasInTearoff { get; init; }
        public double NextDisplayLocationX { get; init; }
        public double NextDisplayLocationY { get; init; }
        public double NextDisplayWidth { get; init; }
        public double NextDisplayHeight { get; init; }

        /// <summary>Platform-specific tearoff window reference.</summary>
        public object TearoffWindowRef { get; init; }
    }
}
