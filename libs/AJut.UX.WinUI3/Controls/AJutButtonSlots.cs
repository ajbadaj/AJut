namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// The dependency properties one AJut button shape keeps its look in, so <see cref="AJutButtonCore"/> can read any
    /// shape's slots without knowing its type. Each shape declares its own properties (WinUI3 has no AddOwner, and a
    /// property declared on a static owner and only wrapped on the shape cannot be relied on for a Style setter), and
    /// hands them over here in <see cref="ManagedButtonRules.SlotIndex"/> order.
    /// </summary>
    internal sealed class AJutButtonSlots
    {
        private readonly DependencyProperty[] m_slots;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="slots">The slot properties in SlotIndex order: 12 for a button, 24 for a toggle</param>
        /// <param name="propagatedAccentColor">The accent property</param>
        /// <param name="isGhost">The ghost property</param>
        /// <param name="isSymbolColored">The symbol look property</param>
        /// <param name="customShape">The custom shape property, or null for a shape that has none</param>
        /// <param name="customShapeStretch">The custom shape stretch property, or null for a shape that has no custom shape</param>
        /// <param name="customShapeOutlineThickness">The outline thickness property, or null for a shape that has no custom shape</param>
        public AJutButtonSlots (DependencyProperty[] slots, DependencyProperty propagatedAccentColor, DependencyProperty isGhost, DependencyProperty isSymbolColored, DependencyProperty customShape, DependencyProperty customShapeStretch, DependencyProperty customShapeOutlineThickness)
        {
            m_slots = slots;
            this.IsToggle = slots.Length == ManagedButtonRules.kToggleSlotCount;
            this.PropagatedAccentColor = propagatedAccentColor;
            this.IsGhost = isGhost;
            this.IsSymbolColored = isSymbolColored;
            this.CustomShape = customShape;
            this.CustomShapeStretch = customShapeStretch;
            this.CustomShapeOutlineThickness = customShapeOutlineThickness;
        }

        // ===========[ Properties ]===================================
        /// <summary>Whether the shape draws a checked set as well</summary>
        public bool IsToggle { get; }

        public DependencyProperty PropagatedAccentColor { get; }
        public DependencyProperty IsGhost { get; }
        public DependencyProperty IsSymbolColored { get; }
        public DependencyProperty CustomShape { get; }
        public DependencyProperty CustomShapeStretch { get; }
        public DependencyProperty CustomShapeOutlineThickness { get; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>The property for one slot</summary>
        public DependencyProperty Get (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return m_slots[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
        }
    }
}
