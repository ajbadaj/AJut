namespace AJutShowRoomWinUI.UI.Diagnostics
{
    using AJut.UX.Controls;
    using DPUtils = AJut.UX.DPUtils<PinnedAJutToggleButton>;

    /// <summary>
    /// An <see cref="AJutToggleButton"/> held in one look state, as <see cref="PinnedAJutButton"/>, so the Theme Tester can
    /// show a checked toggle under the pointer and pressed. It takes neither the pointer nor focus, so nothing moves it.
    /// </summary>
    public class PinnedAJutToggleButton : AJutToggleButton
    {
        public PinnedAJutToggleButton ()
        {
            this.IsHitTestVisible = false;
            this.IsTabStop = false;
        }

        public static readonly Microsoft.UI.Xaml.DependencyProperty PinnedStateProperty = DPUtils.Register(_ => _.PinnedState, (d, e) => d.RefreshLook());
        /// <summary>The look state the toggle is held in</summary>
        public eManagedButtonState PinnedState
        {
            get => (eManagedButtonState)this.GetValue(PinnedStateProperty);
            set => this.SetValue(PinnedStateProperty, value);
        }

        protected override eManagedButtonState CoerceLookState (eManagedButtonState settled) => this.PinnedState;
    }
}
