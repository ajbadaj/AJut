namespace AJut.UX.Controls
{
    using System;
    using AppKit;
    using Foundation;
    using ObjCRuntime;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ AJutToggleButton ]===========================================
    // An AJutButton that checks: each click flips IsChecked, before the action is sent, so a
    // handler reads the new value. Checked is not a look state of its own: the button looks its
    // colors up by its state and IsChecked, from the twelve checked slots below, which default to
    // the stock checked toggle's (AJutButtonCore.ThemeKeyFor). On a toggle, PropagatedAccentColor
    // drives only the checked slots, since a toggle in full accent while unchecked could not be
    // told from a checked one.
    //
    // AppKit has no toggle control to subclass that draws itself (an NSButton's push on push off
    // is a cell), so it sits under AJutButton, as on UIKit: on these two stacks an AJutToggleButton
    // is an AJutButton.
    //
    // To VoiceOver it is a toggle button read with its on or off state, the way AppKit exposes a
    // stock push on push off NSButton: a check box role with the toggle subrole, its value 1 while on.
    public class AJutToggleButton : AJutButton
    {
        private bool m_isChecked;

        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutToggleButton ()
        {
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected AJutToggleButton (NativeHandle handle) : base(handle)
        {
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
                this.NeedsDisplay = true;
                NSAccessibility.PostNotification(this, NSView.ValueChangedNotification);
                this.OnIsCheckedChanged();
                this.IsCheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // Each checked slot is null until set by hand, like the unchecked ones
        public NSColor CheckedBackground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background, value); }
        public NSColor CheckedForeground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground, value); }
        public NSColor CheckedBorder { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border, value); }
        public NSColor CheckedPointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background, value); }
        public NSColor CheckedPointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground, value); }
        public NSColor CheckedPointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border, value); }
        public NSColor CheckedPressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background, value); }
        public NSColor CheckedPressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground, value); }
        public NSColor CheckedPressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border, value); }
        public NSColor CheckedDisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background, value); }
        public NSColor CheckedDisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground, value); }
        public NSColor CheckedDisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border, value); }

        public override string AccessibilityRole => NSAccessibilityRoles.CheckBoxRole;
        public override string AccessibilitySubrole => NSAccessibilitySubroles.ToggleSubrole;
        public override NSObject AccessibilityValue => NSNumber.FromInt32(m_isChecked ? 1 : 0);

        internal override bool IsToggleForLook => true;
        internal override bool IsCheckedForLook => ManagedButtonRules.IsCheckedSet(m_isChecked);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>A click flips the check before the action is sent, so a handler reads the new IsChecked</summary>
        protected override void OnClick ()
        {
            this.IsChecked = !m_isChecked;
            base.OnClick();
        }

        /// <summary>Runs as IsChecked changes, before IsCheckedChanged is raised, for a subclass in the library that follows it</summary>
        internal virtual void OnIsCheckedChanged ()
        {
        }
    }
}
