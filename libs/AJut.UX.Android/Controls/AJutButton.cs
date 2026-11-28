namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidColor = Android.Graphics.Color;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// AJut's button. Every state's background, text and border color is a plain property, null by default; it can rest
    /// see-through (<see cref="IsGhost"/>), take its colors from one accent (<see cref="PropagatedAccentColor"/>), draw in
    /// the symbol button colors (<see cref="IsSymbolColored"/>), and draw as a shape rather than a box
    /// (<see cref="CustomShape"/>). An untouched AJutButton looks like a standard button, with full pressed, hover and
    /// disabled feedback. Every property has a layout attribute, the AJutButton styleable (ajutNormalBackground,
    /// ajutCustomShape and the rest).
    /// </summary>
    /// <remarks>
    /// Where a state's color comes from: a slot set by hand always wins; with an accent set, every slot not set by hand
    /// comes from the palette derived from it; anything else is the theme (see <see cref="ManagedButtonRules.PickSlotSource"/>).
    /// A ghost at rest draws no background or border, and with an accent its text is the standard button text, since the
    /// derived text was picked to read on an accent it no longer has behind it.
    ///
    /// A custom shape is path markup's <see cref="PathMarkupData"/> (<see cref="PathMarkup.Parse"/>), fitted into the view by
    /// <see cref="CustomShapeStretch"/>, filled with the background, outlined with the border, with the text over it.
    /// Geometry coordinates are dp, as they are device independent units on WinUI3: an unstretched shape draws at that size,
    /// and a view sized wrap_content grows to the shape's size plus its outline, or its text's if that is bigger. A touch
    /// lands inside the shape only when the shape can hold a 48 x 48 dp square, Android's smallest touch target; a thinner
    /// shape lets the whole view take the touch, so a finger can still find it.
    /// </remarks>
    [Register("ajut.ux.controls.AJutButton")]
    public class AJutButton : Button
    {
        private AJutButtonCore? m_core;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutButton (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AJutButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AJutButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        /// <summary>Used by the Android runtime to wrap a Java instance that already exists: the core is made, with nothing read or painted.</summary>
        protected AJutButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
            m_core = new AJutButtonCore(this, isToggle: false, this.GetOwnThemeDefault);
        }

        // ===========[ Properties ]===================================
        // Null only while Android's own constructor runs, which calls back into the overrides below before this class has
        //  made its core; every property is read after construction
        private AJutButtonCore Core => m_core!;

        /// <summary>The interaction state the button is currently painted for</summary>
        public eManagedButtonState ActiveState => this.Core.ActiveState;

        /// <summary>The surface's corner radius, in pixels. Defaults to 4dp; ajutCornerRadius sets it from a layout.</summary>
        public float CornerRadius
        {
            get => this.Core.CornerRadius;
            set => this.Core.CornerRadius = value;
        }

        /// <summary>
        /// The border's thickness, in pixels, and a custom shape's outline when <see cref="CustomShapeOutlineThickness"/> is
        /// unset. Defaults to 1dp; ajutBorderThickness sets it from a layout.
        /// </summary>
        public int BorderThickness
        {
            get => this.Core.BorderThickness;
            set => this.Core.BorderThickness = value;
        }

        /// <summary>
        /// When true, the button draws no background and no border while it rests (normal or disabled), and draws as usual
        /// once it is pointed at or pressed: a button that reads as part of whatever is behind it. Off by default.
        /// </summary>
        public bool IsGhost
        {
            get => this.Core.IsGhost;
            set => this.Core.IsGhost = value;
        }

        /// <summary>
        /// When true, every slot left unset takes the symbol button colors instead of the standard button's: only the
        /// content shows at rest, and the highlight fills it pointed at and pressed. Off by default, and never switched on
        /// by anything but this.
        /// </summary>
        public bool IsSymbolColored
        {
            get => this.Core.IsSymbolColored;
            set => this.Core.IsSymbolColored = value;
        }

        /// <summary>
        /// An optional accent. Null, the default, means none: every slot not set by hand draws the theme. Set, every slot
        /// not set by hand comes from the palette derived from it.
        /// </summary>
        public AndroidColor? PropagatedAccentColor
        {
            get => this.Core.PropagatedAccentColor;
            set => this.Core.PropagatedAccentColor = value;
        }

        /// <summary>The button's shape, from <see cref="PathMarkup.Parse"/>. Null, the default, draws the standard box.</summary>
        public PathMarkupData? CustomShape
        {
            get => this.Core.CustomShape;
            set => this.Core.CustomShape = value;
        }

        /// <summary>How the custom shape is fitted into the button. Defaults to UniformToFill.</summary>
        public ePathStretch CustomShapeStretch
        {
            get => this.Core.CustomShapeStretch;
            set => this.Core.CustomShapeStretch = value;
        }

        /// <summary>
        /// The thickness of the outline stroked along the custom shape, in pixels. Null, the default, takes
        /// <see cref="BorderThickness"/>; zero draws no outline.
        /// </summary>
        public float? CustomShapeOutlineThickness
        {
            get => this.Core.CustomShapeOutlineThickness;
            set => this.Core.CustomShapeOutlineThickness = value;
        }

        /// <summary>For the obsolete GeometryButton, which draws no box when it has no shape (see <see cref="AJutButtonCore.IsShapeOnly"/>)</summary>
        internal bool IsShapeOnly
        {
            get => this.Core.IsShapeOnly;
            set => this.Core.IsShapeOnly = value;
        }

        /// <summary>For the obsolete GeometryButton, which takes touches across its whole box (see <see cref="AJutButtonCore.TakesWholeBox"/>)</summary>
        internal bool TakesWholeBox
        {
            get => this.Core.TakesWholeBox;
            set => this.Core.TakesWholeBox = value;
        }

        /// <summary>The background at rest. Null takes the accent, or the theme.</summary>
        public AndroidColor? NormalBackground { get => this.GetSlot(eManagedButtonState.Normal, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, eButtonSlotRole.Background, value); }

        /// <summary>The text color at rest. Null takes the accent, or the theme.</summary>
        public AndroidColor? NormalForeground { get => this.GetSlot(eManagedButtonState.Normal, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, eButtonSlotRole.Foreground, value); }

        /// <summary>The border (or custom shape outline) at rest. Null takes the accent, or the theme.</summary>
        public AndroidColor? NormalBorder { get => this.GetSlot(eManagedButtonState.Normal, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, eButtonSlotRole.Border, value); }

        /// <summary>The background while a mouse or stylus hovers. Null takes the accent, or the theme.</summary>
        public AndroidColor? PointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, eButtonSlotRole.Background, value); }

        /// <summary>The text color while a mouse or stylus hovers. Null takes the accent, or the theme.</summary>
        public AndroidColor? PointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, eButtonSlotRole.Foreground, value); }

        /// <summary>The border while a mouse or stylus hovers. Null takes the accent, or the theme.</summary>
        public AndroidColor? PointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, eButtonSlotRole.Border, value); }

        /// <summary>The background while pressed. Null takes the accent, or the theme.</summary>
        public AndroidColor? PressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, eButtonSlotRole.Background, value); }

        /// <summary>The text color while pressed. Null takes the accent, or the theme.</summary>
        public AndroidColor? PressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, eButtonSlotRole.Foreground, value); }

        /// <summary>The border while pressed. Null takes the accent, or the theme.</summary>
        public AndroidColor? PressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, eButtonSlotRole.Border, value); }

        /// <summary>The background while disabled. Null takes the accent, or the theme.</summary>
        public AndroidColor? DisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, eButtonSlotRole.Background, value); }

        /// <summary>The text color while disabled. Null takes the accent, or the theme.</summary>
        public AndroidColor? DisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, eButtonSlotRole.Foreground, value); }

        /// <summary>The border while disabled. Null takes the accent, or the theme.</summary>
        public AndroidColor? DisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, eButtonSlotRole.Border, value); }

        // ===========[ Public Interface Methods ]===================================
        // A touch that comes down outside the hit area is not this button's, so it falls through to whatever is behind it
        public override bool DispatchTouchEvent (MotionEvent? e)
        {
            if ((e != null) && (e.ActionMasked == MotionEventActions.Down) && (m_core != null) && !m_core.IsInHitArea(e.GetX(), e.GetY()))
            {
                return false;
            }

            bool handled = base.DispatchTouchEvent(e);
            m_core?.RefreshLook();
            return handled;
        }

        public override bool OnHoverEvent (MotionEvent? e)
        {
            m_core?.TrackHover(e);
            bool handled = base.OnHoverEvent(e);
            m_core?.RefreshLook();
            return handled;
        }

        public override void OnWindowFocusChanged (bool hasWindowFocus)
        {
            base.OnWindowFocusChanged(hasWindowFocus);
            m_core?.RefreshLook();
        }

        /// <summary>Re-resolves and repaints the colors for the current state. Call when a color source changes.</summary>
        protected void RefreshActiveStateColors () => m_core?.Repaint();

        /// <summary>
        /// The theme color for a slot left unset with no accent driving it, for a subclass with a look of its own, or null
        /// (the default) for the AJut button's.
        /// </summary>
        protected virtual ThemedColor? GetOwnThemeDefault (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => null;

        /// <summary>Called when the context's theme may have changed, before the repaint, for subclasses that keep themed colors.</summary>
        protected virtual void OnThemeMayHaveChanged ()
        {
        }

        protected override void DrawableStateChanged ()
        {
            base.DrawableStateChanged();

            // Android calls this from inside the Button constructor, before the core exists
            m_core?.RefreshLook();
        }

        protected override void OnFocusChanged (bool gainFocus, FocusSearchDirection direction, Rect? previouslyFocusedRect)
        {
            base.OnFocusChanged(gainFocus, direction, previouslyFocusedRect);
            m_core?.RefreshLook();
        }

        protected override void OnAttachedToWindow ()
        {
            base.OnAttachedToWindow();
            m_core?.RefreshLook();
        }

        // A night mode switch the activity handles itself (configChanges="uiMode") reaches the view here instead of
        // recreating it, and the literal defaults depend on night mode, so repaint.
        protected override void OnConfigurationChanged (Configuration? newConfig)
        {
            base.OnConfigurationChanged(newConfig);
            this.OnThemeMayHaveChanged();
            m_core?.OnThemeMayHaveChanged();
        }

        protected override void OnMeasure (int widthMeasureSpec, int heightMeasureSpec)
        {
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
            if ((m_core != null) && m_core.TryGrowMeasure(this.MeasuredWidth, this.MeasuredHeight, widthMeasureSpec, heightMeasureSpec, out int width, out int height))
            {
                // Measured again at the grown size rather than only setting it, since the text lays itself out during
                // measure, and would otherwise stay centered in the smaller size
                base.OnMeasure(
                    MeasureSpec.MakeMeasureSpec(width, MeasureSpecMode.Exactly),
                    MeasureSpec.MakeMeasureSpec(height, MeasureSpecMode.Exactly)
                );
            }
        }

        protected override void OnSizeChanged (int w, int h, int oldw, int oldh)
        {
            base.OnSizeChanged(w, h, oldw, oldh);
            m_core?.OnSizeChanged();
        }

        protected override void OnDraw (Canvas canvas)
        {
            // The custom shape draws first, so the text draws over it
            m_core?.DrawShape(canvas);
            base.OnDraw(canvas);
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            m_core = new AJutButtonCore(this, isToggle: false, this.GetOwnThemeDefault);
            m_core.Initialize(context, attrs);
        }

        private AndroidColor? GetSlot (eManagedButtonState state, eButtonSlotRole role) => this.Core.GetSlot(ManagedButtonRules.SlotIndex(state, false, role));

        private void SetSlot (eManagedButtonState state, eButtonSlotRole role, AndroidColor? value) => this.Core.SetSlot(ManagedButtonRules.SlotIndex(state, false, role), value);
    }
}
