namespace AJut.UX.Controls
{
    using System;
    using ObjCRuntime;
    using UIKit;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// An AJutButton that checks: each tap flips <see cref="IsChecked"/>, which is UIKit's own Selected, through
    /// ChangesSelectionAsPrimaryAction, so the primary action a handler hears already reads the new value. Checked is not a
    /// look state of its own: the button looks its colors up by its state and IsChecked, from the twelve checked slots
    /// below, which default to the stock checked toggle keys. On a toggle, PropagatedAccentColor drives only the checked
    /// slots, since a toggle in full accent while unchecked could not be told from a checked one.
    /// </summary>
    /// <remarks>
    /// UIKit has no toggle button class to subclass, so it sits under AJutButton, as on AppKit: on these two stacks an
    /// AJutToggleButton is an AJutButton.
    /// </remarks>
    public class AJutToggleButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToggleButton ()
        {
            this.ChangesSelectionAsPrimaryAction = true;
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected AJutToggleButton (NativeHandle handle) : base(handle)
        {
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when <see cref="IsChecked"/> changes, by a tap or from code</summary>
        public event EventHandler<EventArgs> IsCheckedChanged;

        // ===========[ Properties ]===================================
        /// <summary>Whether the button is checked, which is UIKit's Selected. A tap flips it.</summary>
        public bool IsChecked
        {
            get => this.Selected;
            set => this.Selected = value;
        }

        /// <summary>UIKit's selection is the check, so every change to it, a tap's or code's, repaints and is announced</summary>
        public override bool Selected
        {
            get => base.Selected;
            set
            {
                bool wasSelected = base.Selected;
                base.Selected = value;
                if (wasSelected != value)
                {
                    this.RefreshPaint();
                    this.OnIsCheckedChanged();
                    this.IsCheckedChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        // Each checked slot is null until set by hand, like the unchecked ones
        public UIColor CheckedBackground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background, value); }
        public UIColor CheckedForeground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground, value); }
        public UIColor CheckedBorderBrush { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border, value); }
        public UIColor CheckedPointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background, value); }
        public UIColor CheckedPointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground, value); }
        public UIColor CheckedPointerOverBorderBrush { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border, value); }
        public UIColor CheckedPressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background, value); }
        public UIColor CheckedPressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground, value); }
        public UIColor CheckedPressedBorderBrush { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border, value); }
        public UIColor CheckedDisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background, value); }
        public UIColor CheckedDisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground, value); }
        public UIColor CheckedDisabledBorderBrush { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border, value); }

        internal override bool IsToggleForLook => true;
        internal override bool IsCheckedForLook => ManagedButtonRules.IsCheckedSet(this.Selected);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Runs as the check changes, before IsCheckedChanged is raised, for a subclass in the library that follows it</summary>
        internal virtual void OnIsCheckedChanged ()
        {
        }
    }
}
