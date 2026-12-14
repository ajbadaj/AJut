namespace AJut.UndoRedo
{
    /// <summary>
    /// What a subsidiary stack (substack) keeps of the actions recorded into it, before it is committed as one entry
    /// </summary>
    public enum eSubstackRetention
    {
        /// <summary>
        /// Keeps every action; the committed entry replays them all in order, and undoes them all in reverse
        /// </summary>
        KeepAll,

        /// <summary>
        /// Keeps only the first action, for its undo, and the latest action, for its do; each one in between is released as a newer
        /// one replaces it. The committed entry's undo runs the first action's undo, and its redo runs the latest action's do.
        /// Only right when every action in the batch sets the same state outright (a drag setting a position each frame, for
        /// instance): actions that change state relative to where it was (add 5), or that change different things (move one
        /// item, then rename another), lose every step but the first and latest.
        /// </summary>
        KeepLast,
    }
}
