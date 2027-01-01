namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;
    using eSlotSource = AJut.UX.Controls.ManagedButtonRules.eSlotSource;

    // ===========[ AJutButtonCore ]=============================================
    // What every GTK AJut button resolves its colors with: the per state slots, the accent's derived
    // palette, and the theme keys for each slot left to the theme. AJutButton owns one and draws what
    // it answers; the toggle and repeat buttons are AJutButton with more of the same slots in use.
    //
    // Where a slot's color comes from is ManagedButtonRules.PickSlotSource: set by hand, then the
    // accent where it drives that slot, then the theme. It is worked out on every draw, so a theme
    // change needs nothing here but the redraw.
    internal sealed class AJutButtonCore
    {
        private const string kThemedTextKey = "ButtonForeground";

        private readonly ColorArgb?[] m_slots = new ColorArgb?[ManagedButtonRules.kToggleSlotCount];
        private ColorArgb? m_accent;
        private InteractiveSurfaceColors m_palette;

        // ===========[ Properties ]============================================
        /// <summary>The accent every slot it drives is derived from, or null for none</summary>
        public ColorArgb? Accent
        {
            get => m_accent;
            set
            {
                m_accent = value;
                if (this.HasAccent)
                {
                    m_palette = InteractiveSurfaceColors.BuildFromAccent(value.Value);
                }
            }
        }

        private bool HasAccent => m_accent.HasValue && ManagedButtonRules.HasAccent(m_accent.Value);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>The slot's own color, or null while it is left to the accent and theme</summary>
        public ColorArgb? GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return m_slots[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
        }

        /// <summary>Sets one slot by hand. Null hands the slot back to the accent and theme.</summary>
        public void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, ColorArgb? value)
        {
            m_slots[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)] = value;
        }

        /// <summary>The fill, text and border a button draws for one state, right now</summary>
        public AJutButton.SurfaceColors Resolve (AJutButton owner, eManagedButtonState state, bool isCheckedSet)
        {
            SurfaceStateColors derived = state switch
            {
                eManagedButtonState.PointerOver => m_palette.PointerOver,
                eManagedButtonState.Pressed => m_palette.Pressed,
                eManagedButtonState.Disabled => m_palette.Disabled,
                _ => m_palette.Normal,
            };

            return new AJutButton.SurfaceColors(
                this.ResolveSlot(owner, state, isCheckedSet, eButtonSlotRole.Background, derived.Background),
                this.ResolveSlot(owner, state, isCheckedSet, eButtonSlotRole.Foreground, derived.Foreground),
                this.ResolveSlot(owner, state, isCheckedSet, eButtonSlotRole.Border, derived.Border)
            );
        }

        // ===========[ Helper Methods ]========================================
        private ColorArgb ResolveSlot (AJutButton owner, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, ColorArgb derived)
        {
            ColorArgb? handSet = this.GetSlot(state, isCheckedSet, role);
            eSlotSource source = ManagedButtonRules.PickSlotSource(
                isSetByHand: handSet.HasValue,
                hasAccent: this.HasAccent,
                isToggle: owner.IsToggleForLook,
                isCheckedSlot: isCheckedSet,
                isGhostRestForeground: (role == eButtonSlotRole.Foreground) && !ManagedButtonRules.DrawsSurface(state, isCheckedSet, owner.IsGhost)
            );

            switch (source)
            {
                case eSlotSource.HandSet:
                    return handSet.Value;

                case eSlotSource.Accent:
                    return derived;

                case eSlotSource.OwnForeground:
                    return ManagedButtonRules.GhostRestForeground(ThemedColors.Get(kThemedTextKey), state);

                default:
                    eAJutButtonLook look = AJutButtonKeys.PickLook(owner.IsSymbolColored, owner.HasCustomShape);
                    return ThemedColors.Get(owner.ThemeKeyFor(look, state, isCheckedSet, role));
            }
        }
    }
}
