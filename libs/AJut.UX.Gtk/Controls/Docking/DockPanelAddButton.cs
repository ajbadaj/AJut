namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ DockPanelAddButton ]=========================================
    // A toolbar button that adds another panel of its type, marked with a small plus at its bottom right corner, the same look as
    // WinUI3's.
    [GObject.Subclass<DockPanelToolbarButton>]
    public partial class DockPanelAddButton : DockPanelToolbarButton
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes an add button</summary>
        public static new DockPanelAddButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        // ===========[ Helper Methods ]========================================
        internal override void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            const double kPlusFontSize = 9.0;
            const double kPlusInset = 2.0;

            base.DrawContent(snapshot, width, height, foreground);
            using (Pango.Layout plus = this.CreatePangoLayout("+"))
            using (Pango.FontDescription font = Pango.FontDescription.New())
            {
                font.SetWeight(Pango.Weight.Bold);
                font.SetAbsoluteSize(kPlusFontSize * Pango.Constants.SCALE);
                plus.SetFontDescription(font);
                plus.GetPixelSize(out int plusWidth, out int plusHeight);
                snapshot.AppendText(plus, width - plusWidth - kPlusInset, height - plusHeight - kPlusInset, ThemedColors.Get(AJutThemeKeys.DockPanelAddButton_PlusOverlayForeground));
            }
        }

        // The WinUI3 add button's own keys: the fill and text change pointed at and pressed, and the border holds
        internal override string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if (look != eAJutButtonLook.Standard)
            {
                return base.ThemeKeyFor(look, state, isCheckedSet, role);
            }

            switch (role)
            {
                case eButtonSlotRole.Border:
                    return AJutThemeKeys.DockPanelAddButton_NormalBorderBrush;

                case eButtonSlotRole.Foreground:
                    return state == eManagedButtonState.Pressed ? AJutThemeKeys.DockPanelAddButton_PressedForeground : AJutThemeKeys.DockPanelAddButton_NormalForeground;

                default:
                    return state switch
                    {
                        eManagedButtonState.PointerOver => AJutThemeKeys.DockPanelAddButton_PointerOverBackground,
                        eManagedButtonState.Pressed => AJutThemeKeys.DockPanelAddButton_PressedBackground,
                        _ => AJutThemeKeys.DockPanelAddButton_NormalBackground,
                    };
            }
        }
    }
}
