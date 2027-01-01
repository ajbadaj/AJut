namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ DockPanelShowHideToggleButton ]==============================
    // A toolbar button that shows or hides the one panel of its type, drawn checked while that panel shows, the same look as
    // WinUI3's. A screen reader finds it as a toggle button, pressed in or not.
    //
    // A click doesn't flip it, as it does an AJutToggleButton. It asks for the panel to show or hide, and the check follows what the
    // panel then does, since a panel can refuse to close.
    [GObject.Subclass<DockPanelToolbarButton>]
    public partial class DockPanelShowHideToggleButton : DockPanelToolbarButton
    {
        private bool m_isChecked;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a show and hide toggle, off</summary>
        public static new DockPanelShowHideToggleButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.ToggleButton;
            this.SetAccessiblePressed(false);
        }

        // ===========[ Properties ]============================================
        /// <summary>Whether the button shows as on: its panel is showing. The toolbar sets it.</summary>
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
                this.SetAccessiblePressed(value);
                this.QueueDraw();
            }
        }

        internal override bool IsToggleForLook => true;
        internal override bool IsCheckedForLook => m_isChecked;

        // ===========[ Helper Methods ]========================================
        // The WinUI3 show and hide toggle's own keys, checked and not
        internal override string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if (look != eAJutButtonLook.Standard)
            {
                return base.ThemeKeyFor(look, state, isCheckedSet, role);
            }

            if (isCheckedSet)
            {
                return (state, role) switch
                {
                    (eManagedButtonState.PointerOver, eButtonSlotRole.Background) => AJutThemeKeys.DockPanelToggleButton_CheckedPointerOverBackground,
                    (eManagedButtonState.PointerOver, eButtonSlotRole.Foreground) => AJutThemeKeys.DockPanelToggleButton_CheckedPointerOverForeground,
                    (eManagedButtonState.PointerOver, _) => AJutThemeKeys.DockPanelToggleButton_CheckedPointerOverBorderBrush,
                    (eManagedButtonState.Pressed, eButtonSlotRole.Background) => AJutThemeKeys.DockPanelToggleButton_CheckedPressedBackground,
                    (eManagedButtonState.Pressed, eButtonSlotRole.Foreground) => AJutThemeKeys.DockPanelToggleButton_CheckedPressedForeground,
                    (eManagedButtonState.Pressed, _) => AJutThemeKeys.DockPanelToggleButton_CheckedPressedBorderBrush,
                    (_, eButtonSlotRole.Background) => AJutThemeKeys.DockPanelToggleButton_CheckedBackground,
                    (_, eButtonSlotRole.Foreground) => AJutThemeKeys.DockPanelToggleButton_CheckedForeground,
                    _ => AJutThemeKeys.DockPanelToggleButton_CheckedBorderBrush,
                };
            }

            switch (role)
            {
                case eButtonSlotRole.Border:
                    return AJutThemeKeys.DockPanelToggleButton_NormalBorderBrush;

                case eButtonSlotRole.Foreground:
                    return state == eManagedButtonState.Pressed ? AJutThemeKeys.DockPanelToggleButton_PressedForeground : AJutThemeKeys.DockPanelToggleButton_NormalForeground;

                default:
                    return state switch
                    {
                        eManagedButtonState.PointerOver => AJutThemeKeys.DockPanelToggleButton_PointerOverBackground,
                        eManagedButtonState.Pressed => AJutThemeKeys.DockPanelToggleButton_PressedBackground,
                        _ => AJutThemeKeys.DockPanelToggleButton_NormalBackground,
                    };
            }
        }
    }
}
