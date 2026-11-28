namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;
    using eSlotSource = AJut.UX.Controls.ManagedButtonRules.eSlotSource;

    // ===========[ AJutButtonCore ]=============================================
    // What every AppKit AJut button resolves its colors with: the per state slots, the accent's
    // derived palette, and the theme keys for each slot left to the theme. AJutButton owns one
    // and draws what it answers; the toggle and repeat buttons are AJutButton with more of the
    // same slots in use.
    //
    // Where a slot's color comes from is ManagedButtonRules.PickSlotSource: set by hand, then the
    // accent where it drives that slot, then the theme. Resolution happens only while drawing, so
    // a dynamic color (the theme's keys, the system accent, a light and dark pair) resolves to
    // what the view shows now.
    internal sealed class AJutButtonCore
    {
        private static readonly string[] g_standardKeys = BuildKeys(eAJutButtonLook.Standard);
        private static readonly string[] g_shapeKeys = BuildKeys(eAJutButtonLook.CustomShape);
        private static readonly string[] g_symbolKeys = BuildKeys(eAJutButtonLook.Symbol);

        private readonly NSColor[] m_slots = new NSColor[ManagedButtonRules.kToggleSlotCount];
        private readonly bool[] m_isSlotSet = new bool[ManagedButtonRules.kToggleSlotCount];
        private readonly NSColor m_ghostRestForeground = ThemedColors.Get(ThemedColorKeys.BrushButton_NormalForeground);
        private NSColor m_accent;
        private ColorArgb m_paletteAccent;
        private bool m_hasPalette;
        private InteractiveSurfaceColors m_palette;

        // ===========[ Properties ]============================================
        /// <summary>The accent every slot it drives is derived from, or null for none</summary>
        public NSColor Accent
        {
            get => m_accent;
            set
            {
                m_accent = value;
                m_hasPalette = false;
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>The slot's own color, or null while it is left to the accent and theme (or set to draw nothing)</summary>
        public NSColor GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return m_slots[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
        }

        /// <summary>
        /// Sets one slot by hand. Null hands the slot back to the accent and theme, unless
        /// <paramref name="nullMeansNoPaint"/>, which keeps it set by hand to draw nothing (BrushButton's shipped meaning).
        /// </summary>
        public void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, NSColor value, bool nullMeansNoPaint)
        {
            int index = ManagedButtonRules.SlotIndex(state, isCheckedSet, role);
            m_slots[index] = value;
            m_isSlotSet[index] = (value != null) || nullMeansNoPaint;
        }

        /// <summary>
        /// The fill, text and border a button draws for one state. Only call while drawing, so a dynamic color resolves to
        /// what the view shows now. A null color draws nothing.
        /// </summary>
        public AJutButton.SurfaceColors Resolve (AJutButton owner, eManagedButtonState state, bool isCheckedSet)
        {
            bool isToggle = owner.IsToggleForLook;
            bool hasAccent = this.EnsurePalette();
            bool isGhostRestForeground = !ManagedButtonRules.DrawsSurface(state, isCheckedSet, owner.IsGhost);
            eAJutButtonLook look = AJutButtonKeys.PickLook(owner.IsSymbolColored, owner.HasCustomShape);
            SurfaceStateColors derived = state switch
            {
                eManagedButtonState.PointerOver => m_palette.PointerOver,
                eManagedButtonState.Pressed => m_palette.Pressed,
                eManagedButtonState.Disabled => m_palette.Disabled,
                _ => m_palette.Normal,
            };

            return new AJutButton.SurfaceColors(
                this.ResolveSlot(owner, look, state, isCheckedSet, eButtonSlotRole.Background, isToggle, hasAccent, derived.Background, false),
                this.ResolveSlot(owner, look, state, isCheckedSet, eButtonSlotRole.Foreground, isToggle, hasAccent, derived.Foreground, isGhostRestForeground),
                this.ResolveSlot(owner, look, state, isCheckedSet, eButtonSlotRole.Border, isToggle, hasAccent, derived.Border, false)
            );
        }

        /// <summary>
        /// The AppKit key a slot left to the theme draws with. AppKit keeps its own button keys, each aliased when themed
        /// to the WinUI3 key in AJutButtonKeys for the same slot, since unthemed a Mac button face is not WinUI3's: the
        /// BrushButton keys for a box, AJutToggleButton's checked keys once checked, the GeometryButton keys for a custom
        /// shape (whose unthemed fill is a label color, so a shape reads as a glyph among stock controls), and the shared
        /// symbol keys for a symbol colored button.
        /// </summary>
        public static string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            string[] table = look switch
            {
                eAJutButtonLook.Symbol => g_symbolKeys,
                eAJutButtonLook.CustomShape => g_shapeKeys,
                _ => g_standardKeys,
            };

            return table[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
        }

        private NSColor ResolveSlot (AJutButton owner, eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, bool isToggle, bool hasAccent, ColorArgb derived, bool isGhostRestForeground)
        {
            int index = ManagedButtonRules.SlotIndex(state, isCheckedSet, role);
            eSlotSource source = ManagedButtonRules.PickSlotSource(
                isSetByHand: m_isSlotSet[index],
                hasAccent: hasAccent,
                isToggle: isToggle,
                isCheckedSlot: isCheckedSet,
                isGhostRestForeground: isGhostRestForeground
            );

            switch (source)
            {
                case eSlotSource.HandSet:
                    return m_slots[index];

                case eSlotSource.Accent:
                    return derived.ToNSColor();

                case eSlotSource.OwnForeground:
                    // The themed button text, faded when disabled. A color with no sRGB form can't be faded, so it is drawn as is.
                    return m_ghostRestForeground.TryToColorArgb(out ColorArgb foreground)
                        ? ManagedButtonRules.GhostRestForeground(foreground, state).ToNSColor()
                        : m_ghostRestForeground;

                default:
                    return ThemedColors.Get(owner.ThemeKeyFor(look, state, isCheckedSet, role));
            }
        }

        // Rebuilds the derived palette only when the accent resolves to a different color than last time
        private bool EnsurePalette ()
        {
            // A color with no sRGB form (a pattern, say) falls back to a mid gray, as AutoBrushButton always has
            const byte kOpaque = 0xFF;
            const byte kFallbackGray = 0x80;

            if (m_accent == null)
            {
                return false;
            }

            if (!m_accent.TryToColorArgb(out ColorArgb accent))
            {
                accent = new ColorArgb(kOpaque, kFallbackGray, kFallbackGray, kFallbackGray);
            }

            if (!ManagedButtonRules.HasAccent(accent))
            {
                return false;
            }

            if (!m_hasPalette || accent != m_paletteAccent)
            {
                m_palette = InteractiveSurfaceColors.BuildFromAccent(accent);
                m_paletteAccent = accent;
                m_hasPalette = true;
            }

            return true;
        }

        // Built once: the key names follow ThemedColorKeys' own (AJut_BrushButton_PointerOverBorder, AJut_GeometryButton_
        //  FillCheckedPressed, AJut_ToggleButton_CheckedDisabledForeground), and the symbol keys are AJutButtonKeys' shared ones
        private static string[] BuildKeys (eAJutButtonLook look)
        {
            var table = new string[ManagedButtonRules.kToggleSlotCount];
            foreach (bool isCheckedSet in new[] { false, true })
            {
                foreach (eManagedButtonState state in new[] { eManagedButtonState.Normal, eManagedButtonState.PointerOver, eManagedButtonState.Pressed, eManagedButtonState.Disabled })
                {
                    foreach (eButtonSlotRole role in new[] { eButtonSlotRole.Background, eButtonSlotRole.Foreground, eButtonSlotRole.Border })
                    {
                        table[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)] = BuildKey(look, state, isCheckedSet, role);
                    }
                }
            }

            return table;
        }

        private static string BuildKey (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            string suffix = state == eManagedButtonState.Normal ? string.Empty : state.ToString();
            switch (look)
            {
                case eAJutButtonLook.Symbol:
                    return AJutButtonKeys.For(eAJutButtonLook.Symbol, true, state, isCheckedSet, role);

                case eAJutButtonLook.CustomShape:
                    if (role == eButtonSlotRole.Border)
                    {
                        // The checked trace keeps the unchecked state's, since the fill already says it is checked
                        return "AJut_GeometryButton_Trace" + suffix;
                    }

                    string shapeRole = role == eButtonSlotRole.Background ? "Fill" : "Foreground";
                    return "AJut_GeometryButton_" + shapeRole + (isCheckedSet ? "Checked" : string.Empty) + suffix;

                default:
                    string boxRole = role == eButtonSlotRole.Border ? "Border" : role.ToString();
                    if (isCheckedSet)
                    {
                        return "AJut_ToggleButton_Checked" + suffix + boxRole;
                    }

                    return "AJut_BrushButton_" + state.ToString() + boxRole;
            }
        }
    }
}
