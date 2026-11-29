namespace AJut.UX.Controls
{
    /// <summary>The look state an AJut button (AJutButton, AJutToggleButton, AJutRepeatButton and the rest) draws</summary>
    public enum eManagedButtonState
    {
        /// <summary>Enabled, with no pointer over it and not pressed</summary>
        Normal,

        /// <summary>The pointer is over the button</summary>
        PointerOver,

        /// <summary>Held down</summary>
        Pressed,

        /// <summary>The button is not enabled, which wins over every other state</summary>
        Disabled,
    }
}
