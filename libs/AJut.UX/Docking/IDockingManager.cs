namespace AJut.UX.Docking
{
    using AJut.Tree;
    using System;
    using System.Diagnostics.CodeAnalysis;

    /// <summary>
    /// Minimal contract that <see cref="DockZoneViewModel"/> needs from a docking manager.
    /// Implemented by the platform-specific DockingManager in each UI framework assembly.
    /// </summary>
    public interface IDockingManager
    {
        /// <summary>
        /// Allows you to create a new panel you can dock (used mostly internally). This will use
        /// factory methods, and go through the system as expected with the caveat that it just
        /// creates, and does not add. For a convenient create + add, use <see cref="DockingManagerXT.DockNewPanel"/>.
        /// </summary>
        /// <param name="elementType">The panel type</param>
        /// <returns>The factory created display element</returns>
        IDockableDisplayElement BuildNewDisplayElement ([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type elementType);
        IEnumerable<DockZoneViewModel> GetAllRoots();

        /// <summary>
        /// Minimum pixel dimension (width or height) that a dock zone panel may occupy
        /// when sizes are recalculated after add/remove. Default: 50.
        /// </summary>
        double MinPanelDimension { get; set; }

        /// <summary>
        /// Replaces the layout with the one in a layout file. A panel that throws as it loads, or whose type this app doesn't
        /// have, is left out (and logged) and the rest load, and saves go on writing its entry back where it was. One that only
        /// throws from <see cref="IDockableDisplayElement.ApplyState"/> opens as a new one would. False (and logged), with the
        /// layout showing left as it is, when the file can't be read or has no root zone to load.
        /// </summary>
        [RequiresUnreferencedCode("Builds each panel a layout file names from its saved type id, and trimming can remove a panel type, or its constructor, that nothing else uses. Register each panel type with RegisterDisplayFactory<T> to keep it.")]
        bool LoadDockLayoutFromFile(string filePath);

        /// <summary>
        /// Writes the layout to a layout file, keeping the one it replaces beside it with .bak added to its name. False (and
        /// logged), with the file left as it was, when there's no root zone to write (none is registered for the root window),
        /// or the file can't be written.
        /// </summary>
        bool SaveDockLayoutToFile(string filePath = null);

        /// <summary>Writes the layout to the persistent storage file, the way <see cref="SaveDockLayoutToFile"/> writes one</summary>
        bool SaveDockLayoutToPersistentStorage();

        /// <summary>Loads the persistent storage file's layout, the way <see cref="LoadDockLayoutFromFile"/> loads one</summary>
        [RequiresUnreferencedCode("Builds each panel a layout file names from its saved type id, and trimming can remove a panel type, or its constructor, that nothing else uses. Register each panel type with RegisterDisplayFactory<T> to keep it.")]
        bool ReloadDockLayoutFromPersistentStorage();

        /// <summary>Observable state broker for panel add/remove/show/hide UI.</summary>
        DockPanelAddRemoveUISync UISyncVM { get; }

        /// <summary>
        /// Create and dock a new panel of the given type. Uses <see cref="DockPanelRegistrationRules.DefaultGroupId"/>
        /// to find a preferred zone, falling back to the first available leaf zone.
        /// </summary>
        void AddPanel (Type panelType);

        /// <summary>
        /// For single-instance types: show if hidden, hide if visible.
        /// For multi-instance types: equivalent to <see cref="AddPanel"/>.
        /// </summary>
        void TogglePanel (Type panelType);

        /// <summary>
        /// Close or hide the given panel based on its <see cref="DockingContentAdapterModel.HideDontClose"/> setting.
        /// </summary>
        void RemoveOrHidePanel (DockingContentAdapterModel adapter);

        // ===========[ Platform Hooks for Shared Logic ]===================================

        /// <summary>
        /// Returns the registration rules for a panel type, or null if not registered.
        /// </summary>
        DockPanelRegistrationRules? GetPanelRules (Type panelType);

        /// <summary>
        /// Find the best available dock zone for the given group ID. Falls back to the first
        /// available leaf zone if no group match. Returns null if no zones exist.
        /// </summary>
        DockZoneViewModel? FindTargetZoneForGroup (string? groupId);

        /// <summary>
        /// Called when a panel is being hidden. Returns platform-specific state (e.g. tearoff
        /// window reference, position, size) that can be used to restore the panel later.
        /// Returns null if no platform-specific state needs to be captured (e.g. panel is in main window).
        /// </summary>
        HiddenPanelPlatformState? CaptureHideState (DockingContentAdapterModel adapter);

        /// <summary>
        /// Attempts to restore a hidden panel to the tearoff window it was in, opening that window again if it
        /// closed, using the platform-specific state captured by <see cref="CaptureHideState"/>. Returns true if
        /// successful.
        /// </summary>
        bool TryRestoreFromHideState (object hideState, DockingContentAdapterModel adapter);

        /// <summary>
        /// Called after a panel has been hidden and removed from its zone. Performs platform-specific
        /// cleanup such as closing an empty tearoff window.
        /// </summary>
        void AfterPanelHidden (object hideState);

        /// <summary>
        /// Creates a new tearoff window and docks the given adapter into it. Used as a last resort
        /// when showing a hidden panel that no zone can take.
        /// </summary>
        bool CreateTearoffForPanel (DockingContentAdapterModel adapter, double x, double y, double width, double height);

        /// <summary>
        /// Returns true if <paramref name="zone"/> is the root zone of a tearoff window that
        /// would become orphaned (empty) if its content were removed. Callers should close the
        /// tearoff window after performing the operation (e.g. after a single-element tear-off).
        /// </summary>
        bool IsTearoffRootThatWouldOrphan (DockZoneViewModel zone);

        /// <summary>
        /// Close the tearoff window that hosts the given root zone, if any.
        /// </summary>
        void CloseTearoffForRootZone (DockZoneViewModel rootZone);
    }

    public static class DockingManagerXT
    {
        /// <summary>
        /// Enumerate all the adapters docked in this docking manager (1 adapter for every 1 display)
        /// </summary>
        public static IEnumerable<DockingContentAdapterModel> EnumerateAdapters(this IDockingManager dockingManager)
        {
            return dockingManager.GetAllRoots()
                                 .SelectMany(dzvm => TreeTraversal<DockZoneViewModel>.All(dzvm))
                                 .SelectMany(dzvm => dzvm.DockedContent);
        }

        /// <summary>
        /// Enumerate all displays that are docked in this docking manager
        /// </summary>
        public static IEnumerable<IDockableDisplayElement> EnumerateDisplays(this IDockingManager dockingManager)
        {
            foreach (DockingContentAdapterModel adapter in dockingManager.EnumerateAdapters())
            {
                yield return adapter.Display;
            }
        }

        /// <summary>
        /// Build a new panel, dock it into the given zone, and notify <see cref="IDockingManager.UISyncVM"/>
        /// so toolbar and menu state stays correct. Use this instead of <see cref="IDockingManager.BuildNewDisplayElement"/>
        /// + <c>zone.AddDockedContent</c> to avoid bypassing instance tracking.
        /// </summary>
        public static T DockNewPanel<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T> (this IDockingManager dockingManager, DockZoneViewModel zone) where T : IDockableDisplayElement
            => (T)dockingManager.DockNewPanel(typeof(T), zone);

        /// <summary>
        /// Build a new panel, dock it into the given zone, and notify <see cref="IDockingManager.UISyncVM"/>
        /// so toolbar and menu state stays correct. Use this instead of <see cref="IDockingManager.BuildNewDisplayElement"/>
        /// + <c>zone.AddDockedContent</c> to avoid bypassing instance tracking.
        /// </summary>
        public static IDockableDisplayElement DockNewPanel (this IDockingManager dockingManager, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type panelType, DockZoneViewModel zone)
        {
            IDockableDisplayElement display = dockingManager.BuildNewDisplayElement(panelType);
            if (display != null && zone != null)
            {
                zone.AddDockedContent(display.DockingAdapter);
                dockingManager.UISyncVM.NotifyInstanceAdded(panelType, display.DockingAdapter);
            }

            return display;
        }
    }
}
