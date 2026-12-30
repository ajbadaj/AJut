namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.Text.AJson;
    using AJut.Tree;

    // ===========[ UnloadedDockPanels ]=========================================
    /// <summary>
    /// What the last layout load could not bring back, so every save writes it back where it was: the panels that could not be
    /// built, and the saved state a panel could not take.
    /// </summary>
    /// <remarks>
    /// A save writes the layout as it shows. On its own, that would take whatever didn't load out of the file for good, and a
    /// panel that fails today can load fine tomorrow, once the app is fixed or whatever the panel needed is back. So its entry
    /// stays in the file, exactly as it was saved, until a load brings it back.
    ///
    /// This is kept in memory only, since the file is what lasts, and it goes when another layout loads. It has no part in what
    /// is showing, so the pane a panel was in can be moved, merged or closed with nothing here being told. Where an entry goes
    /// is worked out as it is saved, from the pane it was in and the panels it was in it with.
    /// </remarks>
    internal sealed class UnloadedDockPanels
    {
        private readonly IDockingManager m_manager;
        private readonly List<UnloadedPanel> m_panels = new List<UnloadedPanel>();
        private readonly List<UntakenState> m_untakenStates = new List<UntakenState>();

        // ===========[ Setup/Construction/Teardown ]===========================
        public UnloadedDockPanels (IDockingManager manager)
        {
            m_manager = manager;
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Lets go of everything, for a load about to replace the layout it came from</summary>
        public void Clear ()
        {
            m_panels.Clear();
            m_untakenStates.Clear();
        }

        /// <summary>
        /// Keeps the entry of a panel that didn't load. Called once the rest of its zone has, since the panels it was saved
        /// among are one way back to where it goes.
        /// </summary>
        /// <param name="entry">What was saved of the panel</param>
        /// <param name="panelType">The panel's type, or null when this app has no such type</param>
        /// <param name="zone">The zone it was saved in</param>
        /// <param name="savedIndex">Its place in that zone's tabs</param>
        public void KeepPanel (DockDisplaySerializationData entry, Type? panelType, DockZoneViewModel zone, int savedIndex)
        {
            m_panels.Add(new UnloadedPanel(entry, panelType, savedIndex, zone));
        }

        /// <summary>
        /// Keeps the saved state <paramref name="panel"/> could not take. Called once the panel is built again without it, and
        /// before anything else can change the panel.
        /// </summary>
        public void KeepState (DockingContentAdapterModel panel, object savedState)
        {
            string? stateAsNew = null;
            try
            {
                stateAsNew = ToText(panel.Display.GenerateState());
            }
            catch (Exception ex)
            {
                Logger.LogError($"Docking: Could not read the state '{panel.Display.GetType().Name}' starts with, so the next save replaces the saved state it could not take", ex);
            }

            m_untakenStates.Add(new UntakenState(panel, savedState, stateAsNew));
        }

        /// <summary>Whether the layout holds a panel of this type that didn't load</summary>
        public bool HasPanelOf (Type panelType) => m_panels.Any(panel => panel.PanelType == panelType);

        /// <summary>The panels a save writes into <paramref name="zone"/> besides the ones docked there, in tab order</summary>
        public IReadOnlyList<UnloadedPanel> FindPanelsToSaveIn (DockZoneViewModel zone)
        {
            if (m_panels.Count == 0)
            {
                return Array.Empty<UnloadedPanel>();
            }

            this.DropPanelsOpenedSince();
            List<DockZoneViewModel> zones = m_manager.GetAllRoots()
                .Where(root => root != null)
                .SelectMany(root => TreeTraversal<DockZoneViewModel>.All(root))
                .ToList();

            return m_panels.Where(panel => FindZoneFor(panel, zones) == zone).OrderBy(panel => panel.SavedIndex).ToList();
        }

        /// <summary>
        /// The state a save writes for <paramref name="panel"/>: the saved one it could not take for as long as the panel is
        /// still as it opened, and otherwise <paramref name="currentState"/>
        /// </summary>
        public object? PickStateToSave (DockingContentAdapterModel panel, object? currentState)
        {
            UntakenState? untaken = m_untakenStates.FirstOrDefault(state => state.IsFor(panel));
            if (untaken == null)
            {
                return currentState;
            }

            if (ToText(currentState) == untaken.StateAsNew)
            {
                return untaken.SavedState;
            }

            Logger.LogInfo($"[WARNING] Docking: '{panel.Display.GetType().Name}' has changed since it opened without the saved state it could not take, so that state is replaced by the panel's own");
            m_untakenStates.Remove(untaken);
            return currentState;
        }

        // ===========[ Helper Methods ]========================================
        // Once a panel that didn't load is open again, the one that is open can be the one to save:
        //  - There is only ever one of a single instance panel.
        //  - A type this app does have, but can't find by the name a layout saves it under (a panel with no type id), never
        //    loads. An app that opens one at each start would otherwise add another entry to its layout every time.
        private void DropPanelsOpenedSince ()
        {
            foreach (UnloadedPanel panel in m_panels.ToList())
            {
                bool isOneEnough = (panel.PanelType == null)
                    || (m_manager.GetPanelRules(panel.PanelType)?.SingleInstanceOnly == true);

                if (isOneEnough && m_manager.EnumerateDisplays().Any(display => DockZoneViewModel.GetSavedTypeId(display) == panel.Entry.TypeId))
                {
                    Logger.LogInfo($"[WARNING] Docking: '{panel.Entry.TypeId}' did not load and has been opened again since, so what was saved of it is replaced by the one that is open");
                    m_panels.Remove(panel);
                }
            }
        }

        // The zone a panel is saved into, out of every zone in the layout now
        private static DockZoneViewModel? FindZoneFor (UnloadedPanel panel, List<DockZoneViewModel> zones)
        {
            // 1. The zone it was in, while it is there and still takes panels
            DockZoneViewModel? ownZone = panel.FindZone();
            bool isOwnZoneThere = ownZone != null && zones.Contains(ownZone);
            if (isOwnZoneThere && TakesPanels(ownZone!))
            {
                return ownZone;
            }

            // 2. Otherwise with the first panel it was beside that is docked somewhere, since a zone's panels move together when
            //    a split closes up around them. Then anywhere in what its zone was split into, and then the first zone there is.
            return panel.FindNeighborZones().FirstOrDefault(zones.Contains)
                ?? (isOwnZoneThere ? TreeTraversal<DockZoneViewModel>.All(ownZone!).FirstOrDefault(TakesPanels) : null)
                ?? zones.FirstOrDefault(TakesPanels);
        }

        private static bool TakesPanels (DockZoneViewModel zone) => zone.Orientation.IsFlagInGroup(eDockOrientation.AnyLeafDisplay);

        // The text a save would write for a state, to tell whether it has changed
        private static string ToText (object? state)
            => JsonHelper.BuildJsonForObject(new DockDisplaySerializationData { State = state! }).ToString();

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A saved panel that didn't load, and where it was</summary>
        internal sealed class UnloadedPanel
        {
            // Weak, since what became of the zone and the panels in it is no business of this
            private readonly WeakReference<DockZoneViewModel> m_zone;
            private readonly List<WeakReference<DockingContentAdapterModel>> m_neighbors;

            public UnloadedPanel (DockDisplaySerializationData entry, Type? panelType, int savedIndex, DockZoneViewModel zone)
            {
                this.Entry = entry;
                this.PanelType = panelType;
                this.SavedIndex = savedIndex;
                m_zone = new WeakReference<DockZoneViewModel>(zone);
                m_neighbors = zone.DockedContent.Select(neighbor => new WeakReference<DockingContentAdapterModel>(neighbor)).ToList();
            }

            /// <summary>What was saved of it, to be written back as it is</summary>
            public DockDisplaySerializationData Entry { get; }

            /// <summary>Its type, or null when this app has no such type</summary>
            public Type? PanelType { get; }

            /// <summary>Its place among the tabs it was saved in</summary>
            public int SavedIndex { get; }

            public DockZoneViewModel? FindZone () => m_zone.TryGetTarget(out DockZoneViewModel? zone) ? zone : null;

            /// <summary>Where each panel it was saved among is docked now, leaving out the ones that are closed or hidden</summary>
            public IEnumerable<DockZoneViewModel> FindNeighborZones ()
            {
                foreach (WeakReference<DockingContentAdapterModel> reference in m_neighbors)
                {
                    if (reference.TryGetTarget(out DockingContentAdapterModel? neighbor) && neighbor.Location != null)
                    {
                        yield return neighbor.Location;
                    }
                }
            }
        }

        /// <summary>A saved state that a panel could not take</summary>
        private sealed class UntakenState
        {
            private readonly WeakReference<DockingContentAdapterModel> m_panel;

            public UntakenState (DockingContentAdapterModel panel, object savedState, string? stateAsNew)
            {
                m_panel = new WeakReference<DockingContentAdapterModel>(panel);
                this.SavedState = savedState;
                this.StateAsNew = stateAsNew;
            }

            public object SavedState { get; }

            /// <summary>The text of the state the panel had as it opened without this one, or null when it could not be read</summary>
            public string? StateAsNew { get; }

            public bool IsFor (DockingContentAdapterModel panel) => m_panel.TryGetTarget(out DockingContentAdapterModel? target) && target == panel;
        }
    }
}
