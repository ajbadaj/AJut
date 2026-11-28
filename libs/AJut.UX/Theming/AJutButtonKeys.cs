namespace AJut.UX.Theming
{
    using AJut.UX.Controls;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>Which table of theme defaults an AJut button draws from (see <see cref="AJutButtonKeys.PickLook"/>)</summary>
    public enum eAJutButtonLook
    {
        /// <summary>The stock button keys, or the stock toggle keys on a toggle</summary>
        Standard,

        /// <summary>A custom shape: the stock fill and text keys, with the outline on the GeometryButton trace keys</summary>
        CustomShape,

        /// <summary>IsSymbolColored: the symbol button keys, with only the content showing at rest</summary>
        Symbol,
    }

    /// <summary>
    /// The theme key each AJut button slot falls back to when it is not set by hand and no accent drives it, named the
    /// WinUI3 way, so a key means the same on every stack. The stock keys are WinUI3's own (ButtonBackground and kin, and
    /// ToggleButtonBackground and kin on a toggle); the custom shape takes the GeometryButton trace keys for its outline,
    /// which take the common borders, since the touch palettes take button borders off and a shape drawn as an outline
    /// would vanish with them; the symbol look takes the AJut_SymbolButton keys, the WPF symbol buttons' colors.
    /// </summary>
    /// <remarks>
    /// Checked, a toggle takes the stock checked toggle fill and text, and its outline keeps the unchecked trace, since the
    /// fill already says it is checked. A stack whose look differs in a cell (the touch stacks' pressed outline) changes
    /// that cell in its own table and keeps the rest.
    /// </remarks>
    public static class AJutButtonKeys
    {
        private static readonly string[] g_standardButton = Build(eAJutButtonLook.Standard, false);
        private static readonly string[] g_standardToggle = Build(eAJutButtonLook.Standard, true);
        private static readonly string[] g_shapeButton = Build(eAJutButtonLook.CustomShape, false);
        private static readonly string[] g_shapeToggle = Build(eAJutButtonLook.CustomShape, true);
        private static readonly string[] g_symbol = Build(eAJutButtonLook.Symbol, true);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Which table a button draws from. A symbol colored button takes the symbol keys whether or not it has a custom
        /// shape, so a symbol colored shape shows only its content at rest; otherwise a custom shape takes the shape keys.
        /// </summary>
        public static eAJutButtonLook PickLook (bool isSymbolColored, bool hasCustomShape)
        {
            if (isSymbolColored)
            {
                return eAJutButtonLook.Symbol;
            }

            return hasCustomShape ? eAJutButtonLook.CustomShape : eAJutButtonLook.Standard;
        }

        /// <summary>The theme key one slot falls back to. A button that never checks only asks for the unchecked set.</summary>
        /// <param name="look">The table the button draws from</param>
        /// <param name="isToggle">Whether the button is a toggle, whose unchecked set takes the stock toggle keys</param>
        /// <param name="state">The interaction state</param>
        /// <param name="isCheckedSet">Whether the slot is in a toggle's checked set</param>
        /// <param name="role">Which of the state's colors</param>
        public static string For (eAJutButtonLook look, bool isToggle, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            string[] table = look switch
            {
                eAJutButtonLook.Symbol => g_symbol,
                eAJutButtonLook.CustomShape => isToggle ? g_shapeToggle : g_shapeButton,
                _ => isToggle ? g_standardToggle : g_standardButton,
            };

            return table[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
        }

        // ===========[ Table building ]===================================
        private static string[] Build (eAJutButtonLook look, bool isToggle)
        {
            var table = new string[ManagedButtonRules.kToggleSlotCount];
            foreach (bool isCheckedSet in new[] { false, true })
            {
                foreach (eManagedButtonState state in new[] { eManagedButtonState.Normal, eManagedButtonState.PointerOver, eManagedButtonState.Pressed, eManagedButtonState.Disabled })
                {
                    foreach (eButtonSlotRole role in new[] { eButtonSlotRole.Background, eButtonSlotRole.Foreground, eButtonSlotRole.Border })
                    {
                        table[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)] = BuildKey(look, isToggle, state, isCheckedSet, role);
                    }
                }
            }

            return table;
        }

        private static string BuildKey (eAJutButtonLook look, bool isToggle, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            string suffix = StateSuffix(state);
            if (look == eAJutButtonLook.Symbol)
            {
                if (role == eButtonSlotRole.Border)
                {
                    return AJutThemeKeys.SymbolButton_BorderBrush;
                }

                string symbolRole = role == eButtonSlotRole.Background ? "Background" : "Foreground";
                return "AJut_SymbolButton_" + symbolRole + (isCheckedSet ? "Checked" : string.Empty) + suffix;
            }

            if ((look == eAJutButtonLook.CustomShape) && (role == eButtonSlotRole.Border))
            {
                return "AJut_GeometryButton_Trace" + suffix;
            }

            string stockRole = role switch
            {
                eButtonSlotRole.Background => "Background",
                eButtonSlotRole.Foreground => "Foreground",
                _ => "BorderBrush",
            };

            if (isCheckedSet)
            {
                return "ToggleButton" + stockRole + "Checked" + suffix;
            }

            return (isToggle ? "ToggleButton" : "Button") + stockRole + suffix;
        }

        private static string StateSuffix (eManagedButtonState state)
        {
            return state switch
            {
                eManagedButtonState.PointerOver => "PointerOver",
                eManagedButtonState.Pressed => "Pressed",
                eManagedButtonState.Disabled => "Disabled",
                _ => string.Empty,
            };
        }
    }
}
