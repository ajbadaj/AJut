namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidColor = Android.Graphics.Color;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// AJut's toggle button: an Android ToggleButton, so it is found where a toggle is looked for and checks the way one
    /// does (Checked, CheckedChange, android:checked), drawn the way <see cref="AJutButton"/> is, with a second set of
    /// state colors (the Checked slots) for while it is checked. With an accent, the accent drives only the checked set,
    /// since a toggle in full accent while unchecked could not be told from a checked one. Every property has a layout
    /// attribute, the AJutButton styleable.
    /// </summary>
    /// <remarks>
    /// A stock ToggleButton swaps its text for its textOn or textOff ("ON" and "OFF" by default) every time it checks. This
    /// one turns that off: its text is its own, set by android:text or Text, and stays as it is when it checks.
    /// </remarks>
    [Register("ajut.ux.controls.AJutToggleButton")]
    public class AJutToggleButton : ToggleButton
    {
        private AJutButtonCore? m_core;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToggleButton (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AJutToggleButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AJutToggleButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        /// <summary>Used by the Android runtime to wrap a Java instance that already exists: the core is made, with nothing read or painted.</summary>
        protected AJutToggleButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
            m_core = new AJutButtonCore(this, isToggle: true, this.GetOwnThemeDefault);
        }

        // ===========[ Properties ]===================================
        // Null only while Android's own constructor runs, which calls back into the overrides below before this class has
        //  made its core; every property is read after construction
        private AJutButtonCore Core => m_core!;

        /// <summary>The interaction state the button is currently painted for (checked or not, see Checked)</summary>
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
        /// When true, the button draws no background and no border while it rests (normal or disabled) and is unchecked,
        /// and draws as usual once it is pointed at, pressed or checked. Off by default.
        /// </summary>
        public bool IsGhost
        {
            get => this.Core.IsGhost;
            set => this.Core.IsGhost = value;
        }

        /// <summary>
        /// When true, every slot left unset takes the symbol button colors instead of the standard toggle's: only the content
        /// shows at rest, the highlight fills it pointed at and pressed, and the dark highlight while checked. Off by default.
        /// </summary>
        public bool IsSymbolColored
        {
            get => this.Core.IsSymbolColored;
            set => this.Core.IsSymbolColored = value;
        }

        /// <summary>
        /// An optional accent. Null, the default, means none. Set, every checked slot not set by hand comes from the palette
        /// derived from it; the unchecked slots keep the theme.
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

        /// <summary>The background at rest, unchecked. Null takes the theme.</summary>
        public AndroidColor? NormalBackground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background, value); }
        public AndroidColor? NormalForeground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground, value); }
        public AndroidColor? NormalBorder { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border, value); }
        public AndroidColor? PointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background, value); }
        public AndroidColor? PointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground, value); }
        public AndroidColor? PointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border, value); }
        public AndroidColor? PressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background, value); }
        public AndroidColor? PressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground, value); }
        public AndroidColor? PressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border, value); }
        public AndroidColor? DisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background, value); }
        public AndroidColor? DisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground, value); }
        public AndroidColor? DisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border, value); }

        /// <summary>The background at rest while checked. Null takes the accent, or the theme's checked toggle.</summary>
        public AndroidColor? CheckedBackground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Background, value); }
        public AndroidColor? CheckedForeground { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Foreground, value); }
        public AndroidColor? CheckedBorder { get => this.GetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, true, eButtonSlotRole.Border, value); }
        public AndroidColor? CheckedPointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Background, value); }
        public AndroidColor? CheckedPointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Foreground, value); }
        public AndroidColor? CheckedPointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, true, eButtonSlotRole.Border, value); }
        public AndroidColor? CheckedPressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Background, value); }
        public AndroidColor? CheckedPressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Foreground, value); }
        public AndroidColor? CheckedPressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, true, eButtonSlotRole.Border, value); }
        public AndroidColor? CheckedDisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Background, value); }
        public AndroidColor? CheckedDisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Foreground, value); }
        public AndroidColor? CheckedDisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, true, eButtonSlotRole.Border, value); }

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
        /// (the default) for the AJut toggle's.
        /// </summary>
        protected virtual ThemedColor? GetOwnThemeDefault (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => null;

        /// <summary>Called when the context's theme may have changed, before the repaint, for subclasses that keep themed colors.</summary>
        protected virtual void OnThemeMayHaveChanged ()
        {
        }

        // Checking refreshes the drawable state too, so this is where the checked set is picked up as well
        protected override void DrawableStateChanged ()
        {
            base.DrawableStateChanged();

            // Android calls this from inside the ToggleButton constructor, before the core exists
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
            // ToggleButton's constructor has already put its textOff ("OFF") over the layout's android:text, so the text is
            // read again here. With no textOn and textOff, checking leaves the text alone from now on.
            string? text = null;
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutButton);
                text = values.GetString(Resource.Styleable.AJutButton_android_text);
                values.Recycle();
            }

            this.TextOn = null;
            this.TextOff = null;
            this.Text = text ?? string.Empty;

            // The stock toggle's indicator is its background, which the core replaces; no check mark drawable either
            this.SetButtonDrawable((Drawable?)null);

            m_core = new AJutButtonCore(this, isToggle: true, this.GetOwnThemeDefault);
            m_core.Initialize(context, attrs);
        }

        private AndroidColor? GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => this.Core.GetSlot(ManagedButtonRules.SlotIndex(state, isCheckedSet, role));

        private void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, AndroidColor? value) => this.Core.SetSlot(ManagedButtonRules.SlotIndex(state, isCheckedSet, role), value);
    }
}
