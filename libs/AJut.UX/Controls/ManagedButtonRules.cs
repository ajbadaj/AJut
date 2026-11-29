namespace AJut.UX.Controls
{
    using AJut.UX.Helpers;

    /// <summary>
    /// What the AJut buttons (AJutButton, AJutToggleButton, AJutRepeatButton and the WinUI3 only shapes) draw and where
    /// they take hits, toolkit free: which interaction state a visual state name means, which state each half of a split
    /// button is in, which states a ghosted button leaves see-through, where each per state color comes from, and where a
    /// custom shape takes hits.
    /// </summary>
    public static class ManagedButtonRules
    {
        /// <summary>How many slots one state set holds: a background, a foreground and a border for each of the four states</summary>
        public const int kSlotsPerSet = 12;

        /// <summary>How many slots a toggle holds: its unchecked set, then its checked set</summary>
        public const int kToggleSlotCount = kSlotsPerSet * 2;

        /// <summary>The smallest touch target Android's accessibility guidance gives, 48 x 48 dp</summary>
        public const double kAndroidMinimumTouchTargetDp = 48.0;

        /// <summary>The smallest hit target Apple's Human Interface Guidelines give, 44 x 44 points</summary>
        public const double kAppleMinimumTouchTargetPoints = 44.0;

        private const int kSlotRoleCount = 3;
        private const string kNormal = "Normal";
        private const string kDisabled = "Disabled";

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Reads a CommonStates visual state name, as a WinUI3 ButtonBase or ToggleButton drives it, into the state a
        /// managed button draws and whether it is checked. Indeterminate draws as unchecked, the way the stock WinUI3
        /// toggle draws it.
        /// </summary>
        /// <returns>False for a name that is not one of the button or toggle states</returns>
        public static bool TryParseVisualState (string? stateName, out eManagedButtonState state, out bool isChecked)
        {
            isChecked = false;
            state = eManagedButtonState.Normal;
            if (string.IsNullOrEmpty(stateName))
            {
                return false;
            }

            if (_TryStripPrefix(stateName, "Checked", out string baseName))
            {
                isChecked = true;
                return _TryParseBaseState(baseName.Length == 0 ? kNormal : baseName, out state);
            }

            if (_TryStripPrefix(stateName, "Indeterminate", out string undecided))
            {
                return _TryParseBaseState(undecided.Length == 0 ? kNormal : undecided, out state);
            }

            return _TryParseBaseState(stateName, out state);
        }

        /// <summary>
        /// Reads a WinUI3 SplitButton's CommonStates visual state name into the state each half draws. The split button
        /// names one state for the whole control; the half it names lights, and the other rests. An open flyout and a touch
        /// press hold both halves down, as the stock split button draws them.
        /// </summary>
        /// <returns>False for a name that is not one of the split button states</returns>
        public static bool TryParseSplitButtonVisualState (string? stateName, out SplitHalves halves)
        {
            halves = new SplitHalves(eManagedButtonState.Normal, eManagedButtonState.Normal, false);
            if (string.IsNullOrEmpty(stateName))
            {
                return false;
            }

            bool isChecked = _TryStripPrefix(stateName, "Checked", out string baseName);
            string name = isChecked ? (baseName.Length == 0 ? kNormal : baseName) : stateName;
            switch (name)
            {
                case kNormal:
                    halves = new SplitHalves(eManagedButtonState.Normal, eManagedButtonState.Normal, isChecked);
                    return true;

                case kDisabled:
                    halves = new SplitHalves(eManagedButtonState.Disabled, eManagedButtonState.Disabled, isChecked);
                    return true;

                case "FlyoutOpen":
                case "TouchPressed":
                    halves = new SplitHalves(eManagedButtonState.Pressed, eManagedButtonState.Pressed, isChecked);
                    return true;

                case "PrimaryPointerOver":
                    halves = new SplitHalves(eManagedButtonState.PointerOver, eManagedButtonState.Normal, isChecked);
                    return true;

                case "PrimaryPressed":
                    halves = new SplitHalves(eManagedButtonState.Pressed, eManagedButtonState.Normal, isChecked);
                    return true;

                case "SecondaryPointerOver":
                    halves = new SplitHalves(eManagedButtonState.Normal, eManagedButtonState.PointerOver, isChecked);
                    return true;

                case "SecondaryPressed":
                    halves = new SplitHalves(eManagedButtonState.Normal, eManagedButtonState.Pressed, isChecked);
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether a managed button in this state draws its background and border. A ghosted button draws neither while
        /// it rests (normal, or disabled) and is not checked, so it reads as part of whatever is behind it until it is
        /// pointed at, pressed or checked. A button that is not ghosted always draws them.
        /// </summary>
        public static bool DrawsSurface (eManagedButtonState state, bool isChecked, bool isGhost)
        {
            if (!isGhost || isChecked)
            {
                return true;
            }

            return state != eManagedButtonState.Normal && state != eManagedButtonState.Disabled;
        }

        /// <summary>
        /// The foreground a ghosted AutoBrush button rests with. Its derived foreground was picked to read on the accent,
        /// and a resting ghost draws no accent, so it takes the foreground it was given (the theme's button text by
        /// default) instead, faded by the same disabled alpha the derived palette uses when it is disabled.
        /// </summary>
        /// <param name="foreground">The button's own foreground color</param>
        /// <param name="state">The state the button rests in, normal or disabled</param>
        public static ColorArgb GhostRestForeground (ColorArgb foreground, eManagedButtonState state)
        {
            if (state != eManagedButtonState.Disabled)
            {
                return foreground;
            }

            return foreground.WithAlpha((byte)((foreground.A * InteractiveSurfaceColors.kDisabledForegroundAlpha) / byte.MaxValue));
        }

        /// <summary>
        /// Where one of an AJut button's per state colors comes from. A slot set by hand always wins. Otherwise, with an
        /// accent set, the slot comes from the palette derived from it, for the slots that accent drives: on a toggle only
        /// the checked set, since a toggle in full accent while unchecked could not be told from a checked one, and on any
        /// other button the unchecked set, which is all it ever draws. Everything else takes the theme default.
        /// </summary>
        /// <param name="isSetByHand">Whether the slot was given a value of its own, rather than left to its default</param>
        /// <param name="hasAccent">Whether an accent is set (see <see cref="HasAccent"/>)</param>
        /// <param name="isToggle">Whether the button is a toggle, which draws a checked set as well</param>
        /// <param name="isCheckedSlot">Whether the slot is one of a toggle's checked set</param>
        /// <param name="isGhostRestForeground">
        /// Whether the slot is the text color of a ghosted button at rest. The derived text was picked to read on the
        /// accent, and a resting ghost draws no accent behind it, so with an accent it takes the button's own foreground,
        /// and without one the theme text, like any other slot.
        /// </param>
        public static eSlotSource PickSlotSource (bool isSetByHand, bool hasAccent, bool isToggle, bool isCheckedSlot, bool isGhostRestForeground)
        {
            if (isSetByHand)
            {
                return eSlotSource.HandSet;
            }

            bool accentDrivesSlot = !isToggle || isCheckedSlot;
            if (!hasAccent || !accentDrivesSlot)
            {
                return eSlotSource.Theme;
            }

            return isGhostRestForeground ? eSlotSource.OwnForeground : eSlotSource.Accent;
        }

        /// <summary>
        /// Whether a toggle in this check state draws its checked slot set. Checked is not a look state of its own: a
        /// toggle looks up its slots by its interaction state and this. Indeterminate (null) draws as unchecked, the way the
        /// stock toggles draw it.
        /// </summary>
        public static bool IsCheckedSet (bool? isChecked) => isChecked == true;

        /// <summary>
        /// Where one slot sits in a flat table of a button's slots: the unchecked set first, a state at a time, then a
        /// toggle's checked set in the same order. A button that never checks uses only the first
        /// <see cref="kSlotsPerSet"/>.
        /// </summary>
        public static int SlotIndex (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return (isCheckedSet ? kSlotsPerSet : 0) + ((int)state * kSlotRoleCount) + (int)role;
        }

        /// <summary>
        /// Where a desktop button with a custom shape takes hits: inside the shape only, so a click in a corner the shape
        /// leaves empty falls through to whatever is behind it. With no shape, the whole box. A ghosted shape still takes
        /// hits inside itself, since only its paint is see-through.
        /// </summary>
        public static eHitArea PickHitArea (bool hasCustomShape) => hasCustomShape ? eHitArea.ShapeOnly : eHitArea.WholeBox;

        /// <summary>
        /// Where a touch button with a custom shape takes hits. A finger needs a target of at least the platform's minimum
        /// size (see <see cref="CenteredMinimumHitRect"/>): when that square, centered on the shape, fits inside it, the
        /// shape is big enough to keep taking hits only inside itself; when it does not (a thin or small shape), the whole
        /// button box takes them, so the button is still something a finger can find.
        /// </summary>
        /// <param name="hasCustomShape">Whether the button draws a custom shape</param>
        /// <param name="minimumRectFitsInShape">Whether the minimum square centered on the fitted shape lies wholly inside it</param>
        public static eHitArea PickTouchHitArea (bool hasCustomShape, bool minimumRectFitsInShape)
        {
            if (!hasCustomShape)
            {
                return eHitArea.WholeBox;
            }

            return minimumRectFitsInShape ? eHitArea.ShapeOnly : eHitArea.WholeBox;
        }

        /// <summary>
        /// The square a touch button's shape must hold to take hits by itself: <paramref name="minimumSide"/> on each side,
        /// centered on the fitted shape's bounds. The platform checks whether it lies inside the shape's path (see
        /// <see cref="PickTouchHitArea"/>). Empty bounds give empty bounds back.
        /// </summary>
        /// <param name="fittedShapeBounds">The shape's bounds as drawn, in the button's own coordinates</param>
        /// <param name="minimumSide">
        /// The platform's minimum touch target side (<see cref="kAndroidMinimumTouchTargetDp"/> or
        /// <see cref="kAppleMinimumTouchTargetPoints"/>), in the same units as the bounds
        /// </param>
        public static PathBounds CenteredMinimumHitRect (PathBounds fittedShapeBounds, double minimumSide)
        {
            if (fittedShapeBounds.IsEmpty)
            {
                return PathBounds.Empty;
            }

            double side = System.Math.Max(0.0, minimumSide);
            double centerX = fittedShapeBounds.X + (fittedShapeBounds.Width / 2.0);
            double centerY = fittedShapeBounds.Y + (fittedShapeBounds.Height / 2.0);
            return new PathBounds(centerX - (side / 2.0), centerY - (side / 2.0), side, side);
        }

        /// <summary>
        /// Whether an accent color means an accent. On the XAML stacks an accent is a plain color, so the one with no alpha
        /// (the default) stands for none: a palette derived from a color that draws nothing would draw nothing either.
        /// </summary>
        public static bool HasAccent (ColorArgb accent) => accent.A != 0;

        private static bool _TryParseBaseState (string name, out eManagedButtonState state)
        {
            switch (name)
            {
                case kNormal:
                    state = eManagedButtonState.Normal;
                    return true;

                case "PointerOver":
                    state = eManagedButtonState.PointerOver;
                    return true;

                case "Pressed":
                    state = eManagedButtonState.Pressed;
                    return true;

                case kDisabled:
                    state = eManagedButtonState.Disabled;
                    return true;
            }

            state = eManagedButtonState.Normal;
            return false;
        }

        private static bool _TryStripPrefix (string name, string prefix, out string rest)
        {
            if (name.StartsWith(prefix, System.StringComparison.Ordinal))
            {
                rest = name.Substring(prefix.Length);
                return true;
            }

            rest = name;
            return false;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>The state each half of a split button draws</summary>
        /// <param name="Primary">The half that runs the split button's own click</param>
        /// <param name="Secondary">The half that opens its flyout</param>
        /// <param name="IsChecked">Whether the split button is checked (a ToggleSplitButton)</param>
        public readonly record struct SplitHalves (eManagedButtonState Primary, eManagedButtonState Secondary, bool IsChecked);

        /// <summary>Where a per state color comes from (see <see cref="PickSlotSource"/>)</summary>
        public enum eSlotSource
        {
            /// <summary>The value the slot was given</summary>
            HandSet,

            /// <summary>The palette derived from the accent</summary>
            Accent,

            /// <summary>
            /// The button's own foreground, faded when disabled (<see cref="GhostRestForeground"/>): the text of an accented
            /// ghost at rest, which has no accent behind it to read on
            /// </summary>
            OwnForeground,

            /// <summary>The theme's color for that state, the one an untouched button draws</summary>
            Theme,
        }

        /// <summary>Which of a state's three colors a slot is</summary>
        public enum eButtonSlotRole
        {
            /// <summary>The fill: the box, or the custom shape</summary>
            Background,

            /// <summary>The content's text and glyph color</summary>
            Foreground,

            /// <summary>The border: around the box, or the outline stroked along the custom shape</summary>
            Border,
        }

        /// <summary>Where a button takes hits (see <see cref="PickHitArea"/> and <see cref="PickTouchHitArea"/>)</summary>
        public enum eHitArea
        {
            /// <summary>Anywhere in the button's box</summary>
            WholeBox,

            /// <summary>Only inside the custom shape</summary>
            ShapeOnly,
        }
    }
}
