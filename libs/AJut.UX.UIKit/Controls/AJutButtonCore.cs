namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using UIKit;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;
    using eSlotSource = AJut.UX.Controls.ManagedButtonRules.eSlotSource;

    /// <summary>
    /// What every UIKit AJut button resolves its colors with: the per state slots, the accent's derived palette, and the
    /// theme keys for each slot left to the theme. AJutButton owns one and paints what it answers; the toggle and repeat
    /// buttons are AJutButton with more of the same slots in use.
    /// </summary>
    /// <remarks>
    /// Where a slot's color comes from is <see cref="ManagedButtonRules.PickSlotSource"/>: set by hand, then the accent where
    /// it drives that slot, then the theme. The accent's palette is byte math on one fixed color, so a dynamic accent is
    /// resolved for light and for dark, derived for each, and the pairs joined back into dynamic colors, as UIKit's
    /// AutoBrushButton always has: an appearance switch then needs nothing re-derived. The derivation is
    /// <see cref="MobileLook.AutoBrushButton.BuildFromAccent"/>'s, which pushes the pressed border further off the fill,
    /// since on touch a press is the only highlight there is.
    /// </remarks>
    internal sealed class AJutButtonCore
    {
        private const int kStateCount = 4;

        private readonly UIColor[] m_slots = new UIColor[ManagedButtonRules.kToggleSlotCount];
        private readonly bool[] m_isSlotSet = new bool[ManagedButtonRules.kToggleSlotCount];
        private readonly AJutButton.SurfaceColors[] m_derived = new AJutButton.SurfaceColors[kStateCount];
        private UIColor m_accent;
        private UIColor m_ghostNormalForeground;
        private UIColor m_ghostDisabledForeground;

        // ===========[ Properties ]===================================
        /// <summary>The accent every slot it drives is derived from, or null for none</summary>
        public UIColor Accent
        {
            get => m_accent;
            set
            {
                m_accent = value;
                this.RebuildPalette();
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>The slot's own color, or null while it is left to the accent and theme (or set to draw nothing)</summary>
        public UIColor GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return m_slots[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
        }

        /// <summary>
        /// Sets one slot by hand. Null hands the slot back to the accent and theme, unless
        /// <paramref name="nullMeansNoPaint"/>, which keeps it set by hand to draw nothing (BrushButton's shipped meaning).
        /// </summary>
        public void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, UIColor value, bool nullMeansNoPaint)
        {
            int index = ManagedButtonRules.SlotIndex(state, isCheckedSet, role);
            m_slots[index] = value;
            m_isSlotSet[index] = (value != null) || nullMeansNoPaint;
        }

        /// <summary>The fill, text and border a button paints for one state. A null color paints nothing.</summary>
        public AJutButton.SurfaceColors Resolve (AJutButton owner, eManagedButtonState state, bool isCheckedSet)
        {
            bool isToggle = owner.IsToggleForLook;
            bool hasAccent = m_accent != null;
            bool isGhostRestForeground = !ManagedButtonRules.DrawsSurface(state, isCheckedSet, owner.IsGhost);
            eAJutButtonLook look = AJutButtonKeys.PickLook(owner.IsSymbolColored, owner.HasCustomShape);
            AJutButton.SurfaceColors derived = m_derived[(int)state];

            return new AJutButton.SurfaceColors(
                this.ResolveSlot(owner, look, state, isCheckedSet, eButtonSlotRole.Background, isToggle, hasAccent, derived.Background, false),
                this.ResolveSlot(owner, look, state, isCheckedSet, eButtonSlotRole.Foreground, isToggle, hasAccent, derived.Foreground, isGhostRestForeground),
                this.ResolveSlot(owner, look, state, isCheckedSet, eButtonSlotRole.Border, isToggle, hasAccent, derived.Border, false)
            );
        }

        /// <summary>
        /// The key a slot left to the theme draws with: AJutButtonKeys' WinUI3 key for it, which UIKit's ThemedColorKeys
        /// gives an unthemed default, except the custom shape's pressed outline, which on touch is the bright highlight
        /// (MobileLook.GeometryButton), since a press is the only highlight there is and the fill alone barely changes.
        /// </summary>
        public static string ThemeKeyFor (eAJutButtonLook look, bool isToggle, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if ((look == eAJutButtonLook.CustomShape) && (role == eButtonSlotRole.Border) && (state == eManagedButtonState.Pressed))
            {
                return MobileLook.GeometryButton.PressedTrace;
            }

            return AJutButtonKeys.For(look, isToggle, state, isCheckedSet, role);
        }

        /// <summary>Re-derives the palette from the accent as it now resolves: after the accent changes, or a tint the accent follows</summary>
        public void RebuildPalette ()
        {
            if (m_accent == null)
            {
                System.Array.Clear(m_derived);
                return;
            }

            InteractiveSurfaceColors light = MobileLook.AutoBrushButton.BuildFromAccent(m_accent.ToColorArgb(UIUserInterfaceStyle.Light));
            InteractiveSurfaceColors dark = MobileLook.AutoBrushButton.BuildFromAccent(m_accent.ToColorArgb(UIUserInterfaceStyle.Dark));
            m_derived[(int)eManagedButtonState.Normal] = _Join(light.Normal, dark.Normal);
            m_derived[(int)eManagedButtonState.PointerOver] = _Join(light.PointerOver, dark.PointerOver);
            m_derived[(int)eManagedButtonState.Pressed] = _Join(light.Pressed, dark.Pressed);
            m_derived[(int)eManagedButtonState.Disabled] = _Join(light.Disabled, dark.Disabled);

            // An accented ghost at rest takes the theme's button text, resolved for each appearance the same way, faded when
            //  disabled, since the derived text was picked to read on an accent that is not behind it
            UIColor ghostForeground = ThemedColors.Get(ThemedColorKeys.ButtonForeground) ?? UIColor.Label;
            m_ghostNormalForeground = _GhostRest(ghostForeground, eManagedButtonState.Normal);
            m_ghostDisabledForeground = _GhostRest(ghostForeground, eManagedButtonState.Disabled);

            static AJutButton.SurfaceColors _Join (SurfaceStateColors lightState, SurfaceStateColors darkState)
            {
                return new AJutButton.SurfaceColors(
                    UIColorXT.FromLightDark(lightState.Background.ToUIColor(), darkState.Background.ToUIColor()),
                    UIColorXT.FromLightDark(lightState.Foreground.ToUIColor(), darkState.Foreground.ToUIColor()),
                    UIColorXT.FromLightDark(lightState.Border.ToUIColor(), darkState.Border.ToUIColor())
                );
            }

            static UIColor _GhostRest (UIColor foreground, eManagedButtonState state)
            {
                return UIColorXT.FromLightDark(
                    ManagedButtonRules.GhostRestForeground(foreground.ToColorArgb(UIUserInterfaceStyle.Light), state).ToUIColor(),
                    ManagedButtonRules.GhostRestForeground(foreground.ToColorArgb(UIUserInterfaceStyle.Dark), state).ToUIColor()
                );
            }
        }

        private UIColor ResolveSlot (AJutButton owner, eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, bool isToggle, bool hasAccent, UIColor derived, bool isGhostRestForeground)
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
                    return derived;

                case eSlotSource.OwnForeground:
                    return state == eManagedButtonState.Disabled ? m_ghostDisabledForeground : m_ghostNormalForeground;

                default:
                    return ThemedColors.Get(owner.ThemeKeyFor(look, state, isCheckedSet, role)) ?? owner.UnthemedFallback(isCheckedSet, role);
            }
        }
    }
}
