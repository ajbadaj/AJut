namespace AJutShowRoomWinUI.UI.Diagnostics
{
    using AJut.UX.Controls;
    using DPUtils = AJut.UX.DPUtils<PinnedAJutButton>;

    /// <summary>
    /// An <see cref="AJutButton"/> held in one look state, so the Theme Tester can show pointer over and pressed beside
    /// the others. The AJut buttons paint their look from their own facts rather than from VisualStateManager, so
    /// PinnedVisualState cannot hold them; this answers the held state through CoerceLookState instead. It takes neither
    /// the pointer nor focus, so nothing moves it.
    /// </summary>
    public class PinnedAJutButton : AJutButton
    {
        public PinnedAJutButton ()
        {
            this.IsHitTestVisible = false;
            this.IsTabStop = false;
        }

        public static readonly Microsoft.UI.Xaml.DependencyProperty PinnedStateProperty = DPUtils.Register(_ => _.PinnedState, (d, e) => d.RefreshLook());
        /// <summary>The look state the button is held in</summary>
        public eManagedButtonState PinnedState
        {
            get => (eManagedButtonState)this.GetValue(PinnedStateProperty);
            set => this.SetValue(PinnedStateProperty, value);
        }

        protected override eManagedButtonState CoerceLookState (eManagedButtonState settled) => this.PinnedState;
    }
}
