namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ AJutToggleButton ]===========================================
    // An AJutButton that checks: each click flips IsChecked, before Clicked is raised, so a handler
    // reads the new value. Checked is not a look state of its own: the button looks its colors up by
    // its state and IsChecked, from the twelve checked slots below, which default to the stock
    // checked toggle's. On a toggle, PropagatedAccentColor drives only the checked slots, since a
    // toggle in full accent while unchecked could not be told from a checked one.
    [GObject.Subclass<AJutButton>]
    public partial class AJutToggleButton : AJutButton
    {
        private bool m_isChecked;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a toggle, unchecked</summary>
        public static new AJutToggleButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.ToggleButton;
            this.SayIsChecked(false);
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when <see cref="IsChecked"/> changes, by a click or from code</summary>
        public event EventHandler<EventArgs> IsCheckedChanged;

        // ===========[ Properties ]============================================
        /// <summary>Whether the button is checked. A click flips it.</summary>
        public bool IsChecked
        {
            get => m_isChecked;
            set
            {
                if (m_isChecked == value)
                {
                    return;
                }

                m_isChecked = value;
                this.SayIsChecked(value);
                this.QueueDraw();
                this.OnIsCheckedChanged();
                this.IsCheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // Each checked slot is null until set by hand, like the unchecked ones
        public ColorArgb? CheckedBackground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background, value); }
        public ColorArgb? CheckedForeground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground, value); }
        public ColorArgb? CheckedBorder { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border, value); }
        public ColorArgb? CheckedPointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background, value); }
        public ColorArgb? CheckedPointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground, value); }
        public ColorArgb? CheckedPointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border, value); }
        public ColorArgb? CheckedPressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background, value); }
        public ColorArgb? CheckedPressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground, value); }
        public ColorArgb? CheckedPressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border, value); }
        public ColorArgb? CheckedDisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background, value); }
        public ColorArgb? CheckedDisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground, value); }
        public ColorArgb? CheckedDisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border, value); }

        internal override bool IsToggleForLook => true;
        internal override bool IsCheckedForLook => ManagedButtonRules.IsCheckedSet(m_isChecked);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>A click flips the check before <see cref="ManagedButton.Clicked"/> is raised, so a handler reads the new IsChecked</summary>
        protected override void OnClick ()
        {
            this.IsChecked = !m_isChecked;
            base.OnClick();
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>Runs as <see cref="IsChecked"/> changes, before <see cref="IsCheckedChanged"/> is raised</summary>
        internal virtual void OnIsCheckedChanged ()
        {
        }

        /// <summary>Tells a screen reader what being checked means for this button: pressed in, on a toggle</summary>
        internal virtual void SayIsChecked (bool isChecked) => this.SetAccessiblePressed(isChecked);
    }
}
