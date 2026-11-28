namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Input;
    using System.Windows.Media;
    using System.Windows.Shapes;
    using AJut.UX.Helpers;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;
    using eSlotSource = AJut.UX.Controls.ManagedButtonRules.eSlotSource;

    /// <summary>
    /// What every WPF AJut button shell (AJutButton, AJutRepeatButton, AJutToggleButton and the controls built on them)
    /// shares: it keeps the button's look state on a <see cref="ManagedButtonLookState"/>, resolves each slot (set by hand,
    /// then the accent where it drives the slot, then the slot's style value, the theme default), and publishes the result
    /// on the shell's read only Effective* properties, which its template binds. The visual assignment stays in XAML; the
    /// code only works the brushes out.
    /// </summary>
    /// <remarks>
    /// "Set by hand" is a value given to that one button: a local value (markup, code or a binding), or one set on it by the
    /// template or data template it was made in, which WPF keeps at template precedence rather than local. A Style's setters
    /// and triggers count as defaults, so an accent wins over them: WPF's default and themed styles are where the theme
    /// defaults live, and the default style's triggers switch them for a custom shape's outline and for the symbol look.
    /// </remarks>
    internal sealed class AJutButtonCore
    {
        // The twelve unchecked slots every shell shares (AJutToggleButton takes them from AJutButton through AddOwner), in
        //  ManagedButtonRules.SlotIndex order
        private static readonly DependencyProperty[] g_uncheckedSlots =
        [
            AJutButton.NormalBackgroundProperty, AJutButton.NormalForegroundProperty, AJutButton.NormalBorderBrushProperty,
            AJutButton.PointerOverBackgroundProperty, AJutButton.PointerOverForegroundProperty, AJutButton.PointerOverBorderBrushProperty,
            AJutButton.PressedBackgroundProperty, AJutButton.PressedForegroundProperty, AJutButton.PressedBorderBrushProperty,
            AJutButton.DisabledBackgroundProperty, AJutButton.DisabledForegroundProperty, AJutButton.DisabledBorderBrushProperty,
        ];

        // Every property whose change can change what the button paints. Looked up on each property change the shell sees,
        //  so a set lookup, built once.
        private static readonly HashSet<DependencyProperty> g_paintInputs = BuildPaintInputs();

        private readonly ButtonBase m_owner;
        private readonly bool m_isToggle;
        private readonly DependencyProperty[] m_checkedSlots;
        private readonly Outputs m_outputs;
        private readonly ManagedButtonLookState m_looks = new ManagedButtonLookState();
        private readonly AutoBrushPalette m_palette = new AutoBrushPalette();
        private bool m_hasAccent;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="owner">The button shell</param>
        /// <param name="checkedSlots">
        /// A toggle's twelve checked slots in <see cref="ManagedButtonRules.SlotIndex"/> order (one table per type, never
        /// changed), or null for a button that never checks
        /// </param>
        /// <param name="outputs">The shell's read only properties the core publishes to</param>
        public AJutButtonCore (ButtonBase owner, DependencyProperty[] checkedSlots, Outputs outputs)
        {
            m_owner = owner;
            m_isToggle = checkedSlots != null;
            m_outputs = outputs;
            m_checkedSlots = checkedSlots;
            this.OnAccentChanged();
        }

        // ===========[ Properties ]===================================
        /// <summary>The state the button's facts give, before any CurrentState override the shell answers with</summary>
        public eManagedButtonState LookState => m_looks.State;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Whether a change to this property can change what an AJut button paints or how it lays out</summary>
        public static bool IsPaintInput (DependencyProperty property) => g_paintInputs.Contains(property);

        /// <summary>Whether a change to this property changes how a button with a custom shape measures</summary>
        public static bool IsMeasureInput (DependencyProperty property)
        {
            return property == AJutButton.CustomShapeProperty
                || property == AJutButton.CustomShapeStretchProperty
                || property == AJutButton.CustomShapeOutlineThicknessProperty
                || property == Control.BorderThicknessProperty;
        }

        /// <summary>
        /// Re-reads the button's three facts from WPF's own flags. The shells call it on every change of one of them and on
        /// load, so the state is always what the facts are now, whatever events came before.
        /// </summary>
        /// <returns>Whether the look state moved</returns>
        public bool RefreshLookFacts () => m_looks.Refresh(m_owner.IsEnabled, m_owner.IsMouseOver, m_owner.IsPressed);

        /// <summary>Re-derives the accent palette. Call when PropagatedAccentColor changes.</summary>
        public void OnAccentChanged ()
        {
            var accent = (Color)m_owner.GetValue(AJutButton.PropagatedAccentColorProperty);
            m_hasAccent = ManagedButtonRules.HasAccent(accent.ToColorArgb());
            if (m_hasAccent)
            {
                m_palette.Rebuild(accent);
            }
        }

        /// <summary>Works out every published value for a state and publishes it</summary>
        /// <param name="state">The state to paint, the shell's CurrentState</param>
        /// <param name="isChecked">The shell's IsChecked, or false for a button that never checks</param>
        public void Paint (eManagedButtonState state, bool? isChecked)
        {
            bool isCheckedSet = m_isToggle && ManagedButtonRules.IsCheckedSet(isChecked);
            bool isGhost = (bool)m_owner.GetValue(AJutButton.IsGhostProperty);
            bool drawsSurface = ManagedButtonRules.DrawsSurface(state, isCheckedSet, isGhost);
            ManagedSurfaceBrushes derived = m_hasAccent ? m_palette.GetBrushes(state) : default;

            Brush background = this.Resolve(state, isCheckedSet, eButtonSlotRole.Background, derived.Background, false);
            Brush foreground = this.Resolve(state, isCheckedSet, eButtonSlotRole.Foreground, derived.Foreground, !drawsSurface);
            Brush border = this.Resolve(state, isCheckedSet, eButtonSlotRole.Border, derived.Border, false);
            if (!drawsSurface)
            {
                // Transparent, never null: a null fill stops the button taking the mouse over it, and a ghosted shape
                //  still takes hits inside itself
                background = Brushes.Transparent;
                border = Brushes.Transparent;
            }

            m_owner.SetValue(m_outputs.Background, background);
            m_owner.SetValue(m_outputs.Foreground, foreground);
            m_owner.SetValue(m_outputs.Border, border);

            var customShape = (Geometry)m_owner.GetValue(AJutButton.CustomShapeProperty);
            m_owner.SetValue(m_outputs.HasCustomShape, customShape != null);
            m_owner.SetValue(m_outputs.OutlineThickness, this.GetOutlineThickness());
        }

        /// <summary>
        /// The size a button asks for. With no custom shape it is what its template measured. With one, a stretched WPF
        /// Path asks for everything its parent offers, so an unsized button would take a whole row; instead it asks for the
        /// shape's natural size plus its outline, and at least what its content needs, within what it was offered.
        /// </summary>
        /// <param name="constraint">What the button was offered</param>
        /// <param name="templateDesired">What its template measured to</param>
        /// <param name="contentPresenter">The template's content presenter, whose desired size includes the padding</param>
        public Size MeasureCustomShape (Size constraint, Size templateDesired, ContentPresenter contentPresenter)
        {
            var customShape = (Geometry)m_owner.GetValue(AJutButton.CustomShapeProperty);
            if (customShape == null)
            {
                return templateDesired;
            }

            Rect geometryBounds = customShape.Bounds;
            PathBounds bounds = geometryBounds.IsEmpty
                ? PathBounds.Empty
                : new PathBounds(geometryBounds.X, geometryBounds.Y, geometryBounds.Width, geometryBounds.Height);

            // ePathStretch shares Stretch's values, so one casts to the other
            var stretch = (ePathStretch)(int)(Stretch)m_owner.GetValue(AJutButton.CustomShapeStretchProperty);
            PathSize natural = PathFit.NaturalSize(bounds, stretch);
            double outline = bounds.IsEmpty ? 0.0 : this.GetOutlineThickness();
            Size content = contentPresenter?.DesiredSize ?? new Size();

            double width = Math.Max(natural.Width + outline, content.Width);
            double height = Math.Max(natural.Height + outline, content.Height);
            return new Size(Math.Min(width, constraint.Width), Math.Min(height, constraint.Height));
        }

        /// <summary>
        /// Whether a held press has slid off the custom shape while staying in the button's box. ButtonBase judges a held
        /// press by the box (its RenderSize), so with a custom shape it would keep the press, and click on release, over a
        /// corner the shape leaves empty. The shell calls this after ButtonBase's own mouse move and drops IsPressed when it
        /// says so, which is what ButtonBase does itself once the mouse leaves the box.
        /// </summary>
        /// <param name="e">The mouse move</param>
        /// <param name="shape">The template's shape, which draws the custom shape</param>
        public bool IsHeldOutsideCustomShape (MouseEventArgs e, Shape shape)
        {
            if ((shape == null)
                || !m_owner.IsMouseCaptured
                || !m_owner.IsPressed
                || (e.LeftButton != MouseButtonState.Pressed)
                || (m_owner.GetValue(AJutButton.CustomShapeProperty) == null))
            {
                return false;
            }

            return !shape.RenderedGeometry.FillContains(e.GetPosition(shape));
        }

        // A slot given a value for this one button counts as set by hand: a local value (markup, code or a binding), or one
        //  the template or data template the button was made in set on it, which WPF keeps at template precedence rather
        //  than local. A Style's setter or trigger, the default style's included, is a default.
        private bool IsSetByHand (DependencyProperty slot)
        {
            BaseValueSource source = DependencyPropertyHelper.GetValueSource(m_owner, slot).BaseValueSource;
            return (source == BaseValueSource.Local)
                || (source == BaseValueSource.ParentTemplate)
                || (source == BaseValueSource.ParentTemplateTrigger);
        }

        private Brush Resolve (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, Brush derived, bool isGhostRestForeground)
        {
            int index = ManagedButtonRules.SlotIndex(state, isCheckedSet, role);
            DependencyProperty slot = isCheckedSet ? m_checkedSlots[index - ManagedButtonRules.kSlotsPerSet] : g_uncheckedSlots[index];
            eSlotSource source = ManagedButtonRules.PickSlotSource(
                isSetByHand: this.IsSetByHand(slot),
                hasAccent: m_hasAccent,
                isToggle: m_isToggle,
                isCheckedSlot: isCheckedSet,
                isGhostRestForeground: isGhostRestForeground
            );

            switch (source)
            {
                case eSlotSource.Accent:
                    return derived;

                case eSlotSource.OwnForeground:
                    Brush ownForeground = m_owner.Foreground;
                    return ownForeground is SolidColorBrush solid
                        ? ManagedButtonRules.GhostRestForeground(solid.Color.ToColorArgb(), state).ToBrush()
                        : ownForeground;

                default:
                    // Set by hand, or the theme default: either way the slot's own value, which a Style gives when nothing
                    //  else did
                    return (Brush)m_owner.GetValue(slot);
            }
        }

        // Left unset (NaN), the outline is the button's border width, the largest side of it
        private double GetOutlineThickness ()
        {
            double thickness = (double)m_owner.GetValue(AJutButton.CustomShapeOutlineThicknessProperty);
            if (!double.IsNaN(thickness))
            {
                return Math.Max(0.0, thickness);
            }

            Thickness border = m_owner.BorderThickness;
            return Math.Max(Math.Max(border.Left, border.Right), Math.Max(border.Top, border.Bottom));
        }

        private static HashSet<DependencyProperty> BuildPaintInputs ()
        {
            var inputs = new HashSet<DependencyProperty>(g_uncheckedSlots)
            {
                AJutButton.IsGhostProperty,
                AJutButton.IsSymbolColoredProperty,
                AJutButton.PropagatedAccentColorProperty,
                AJutButton.CustomShapeProperty,
                AJutButton.CustomShapeStretchProperty,
                AJutButton.CustomShapeOutlineThicknessProperty,
                AJutToggleButton.CheckedBackgroundProperty,
                AJutToggleButton.CheckedForegroundProperty,
                AJutToggleButton.CheckedBorderBrushProperty,
                AJutToggleButton.CheckedPointerOverBackgroundProperty,
                AJutToggleButton.CheckedPointerOverForegroundProperty,
                AJutToggleButton.CheckedPointerOverBorderBrushProperty,
                AJutToggleButton.CheckedPressedBackgroundProperty,
                AJutToggleButton.CheckedPressedForegroundProperty,
                AJutToggleButton.CheckedPressedBorderBrushProperty,
                AJutToggleButton.CheckedDisabledBackgroundProperty,
                AJutToggleButton.CheckedDisabledForegroundProperty,
                AJutToggleButton.CheckedDisabledBorderBrushProperty,
                ToggleButton.IsCheckedProperty,
                Control.ForegroundProperty,
                Control.BorderThicknessProperty,
            };

            return inputs;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>The read only properties of one shell type the core publishes to</summary>
        public sealed record Outputs (
            DependencyPropertyKey Background,
            DependencyPropertyKey Foreground,
            DependencyPropertyKey Border,
            DependencyPropertyKey HasCustomShape,
            DependencyPropertyKey OutlineThickness
        );
    }
}
