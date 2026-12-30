namespace AJut.UX.Docking
{
    /// <summary>
    /// What a <see cref="DockZoneViewModel"/> asks its manager for as it saves: whatever the last layout load could not bring
    /// back, which the save writes back. Every <see cref="DockingManagerBase{TWindow, TZone}"/> is one.
    /// </summary>
    internal interface IDockUnloadedPanelOwner
    {
        /// <summary>What the last layout load could not bring back</summary>
        UnloadedDockPanels UnloadedPanels { get; }
    }
}
