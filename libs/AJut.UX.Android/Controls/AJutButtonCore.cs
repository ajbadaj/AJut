namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidColor = Android.Graphics.Color;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// What every AJut button on Android resolves and paints, shared by AJutButton and AJutToggleButton, which sit on
    /// different Android bases (Button, and ToggleButton for the toggle) and so cannot share a base class of their own.
    /// The shells forward their properties here and call in from their overrides; this owns the look state, the per state
    /// slots, the accent, the surface drawable, the custom shape and its hit area.
    /// </summary>
    /// <remarks>
    /// The look state is AJut.UX's <see cref="ManagedButtonLookState"/>: after every drawable state change, touch, hover,
    /// focus, attach and window focus change the shell asks for <see cref="RefreshLook"/>, which writes enabled, pointer
    /// over and pressed from the view's own truth, and repaints only when the state moved or the toggle's checked set did.
    /// A stock Button paints its states from a theme state list drawable; here the view's background is one
    /// GradientDrawable this paints for the state it lands in, which is what lets every state's color be a property.
    /// </remarks>
    internal sealed class AJutButtonCore
    {
        /// <summary>The corner radius an AJut button starts with, in dp; AutoBrushBorder starts with it too</summary>
        internal const float kDefaultCornerRadiusDp = 4f;

        /// <summary>The border thickness an AJut button starts with, in dp; AutoBrushBorder starts with it too</summary>
        internal const float kDefaultBorderThicknessDp = 1f;

        private const uint kFallbackAccent = 0xFF0D83D8;
        private const string kThemedAccentKey = "SystemAccentColor";

        /// <summary>The standard button text: a ghost's resting text with an accent, and AutoBrushBorder's text with no surface color</summary>
        internal static readonly ThemedColor kButtonForeground = ThemedColor.FromArgb("ButtonForeground", 0xFF1A1A1A, 0xFFFFFFFF);

        private static readonly Dictionary<string, ThemedColor> g_themeDefaults = BuildThemeDefaults();

        // The layout attribute for each slot, in ManagedButtonRules.SlotIndex order: the unchecked set a state at a time
        //  (background, foreground, border), then the checked set
        private static readonly int[] kSlotAttributes =
        [
            Resource.Styleable.AJutButton_ajutNormalBackground, Resource.Styleable.AJutButton_ajutNormalForeground, Resource.Styleable.AJutButton_ajutNormalBorder,
            Resource.Styleable.AJutButton_ajutPointerOverBackground, Resource.Styleable.AJutButton_ajutPointerOverForeground, Resource.Styleable.AJutButton_ajutPointerOverBorder,
            Resource.Styleable.AJutButton_ajutPressedBackground, Resource.Styleable.AJutButton_ajutPressedForeground, Resource.Styleable.AJutButton_ajutPressedBorder,
            Resource.Styleable.AJutButton_ajutDisabledBackground, Resource.Styleable.AJutButton_ajutDisabledForeground, Resource.Styleable.AJutButton_ajutDisabledBorder,
            Resource.Styleable.AJutButton_ajutCheckedBackground, Resource.Styleable.AJutButton_ajutCheckedForeground, Resource.Styleable.AJutButton_ajutCheckedBorder,
            Resource.Styleable.AJutButton_ajutCheckedPointerOverBackground, Resource.Styleable.AJutButton_ajutCheckedPointerOverForeground, Resource.Styleable.AJutButton_ajutCheckedPointerOverBorder,
            Resource.Styleable.AJutButton_ajutCheckedPressedBackground, Resource.Styleable.AJutButton_ajutCheckedPressedForeground, Resource.Styleable.AJutButton_ajutCheckedPressedBorder,
            Resource.Styleable.AJutButton_ajutCheckedDisabledBackground, Resource.Styleable.AJutButton_ajutCheckedDisabledForeground, Resource.Styleable.AJutButton_ajutCheckedDisabledBorder,
        ];

        private readonly Button m_owner;
        private readonly bool m_isToggle;
        private readonly Func<eManagedButtonState, bool, eButtonSlotRole, ThemedColor?>? m_themeOverride;
        private readonly GradientDrawable m_surface = new GradientDrawable();
        private readonly ManagedButtonLookState m_looks = new ManagedButtonLookState();
        private readonly AndroidColor?[] m_slots = new AndroidColor?[ManagedButtonRules.kToggleSlotCount];
        private readonly Paint m_fillPaint = new Paint(PaintFlags.AntiAlias);
        private readonly Paint m_outlinePaint = new Paint(PaintFlags.AntiAlias);
        private readonly Path m_fittedPath = new Path();
        private readonly Path m_minimumSquare = new Path();
        private readonly Region m_shapeRegion = new Region();
        private readonly RectF m_fittedBounds = new RectF();
        private AndroidColor? m_propagatedAccentColor;
        private InteractiveSurfaceColors m_palette;
        private PathMarkupData? m_customShape;
        private ePathStretch m_customShapeStretch = ePathStretch.UniformToFill;
        private float? m_customShapeOutlineThickness;
        private int m_borderThickness;
        private bool m_isGhost;
        private bool m_isSymbolColored;
        private bool m_isShapeOnly;
        private bool m_takesWholeBox;
        private bool m_isShapeFitted;
        private bool m_isMinimumSquareInShape;
        private bool m_isHoverInHitArea = true;
        private bool m_paintedCheckedSet;
        private SurfaceStateColors m_paintedColors;
        private bool m_paintedDrawsSurface = true;
        private bool m_isInitialized;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="owner">The view this paints: an AJutButton, or an AJutToggleButton (a ToggleButton is a Button)</param>
        /// <param name="isToggle">Whether the owner is a toggle, which draws its checked set while checked</param>
        /// <param name="themeOverride">
        /// A control with a look of its own (PopupMenuButton) answers the theme color for a state, checked set and role
        /// here, or null to take the AJut button default. Null for none.
        /// </param>
        public AJutButtonCore (Button owner, bool isToggle, Func<eManagedButtonState, bool, eButtonSlotRole, ThemedColor?>? themeOverride = null)
        {
            m_owner = owner;
            m_isToggle = isToggle;
            m_themeOverride = themeOverride;
            m_fillPaint.SetStyle(Paint.Style.Fill!);
            m_outlinePaint.SetStyle(Paint.Style.Stroke!);
            m_outlinePaint.StrokeJoin = Paint.Join.Miter;
        }

        // ===========[ Properties ]===================================
        /// <summary>The interaction state the button is painted for</summary>
        public eManagedButtonState ActiveState => m_looks.State;

        /// <summary>The surface's corner radius, in pixels</summary>
        public float CornerRadius
        {
            get => m_surface.CornerRadius;
            set => m_surface.SetCornerRadius(value);
        }

        /// <summary>The border's thickness, in pixels, and the custom shape's outline when it has none of its own</summary>
        public int BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = Math.Max(0, value);
                this.RebuildFittedShape();
                this.Repaint();
            }
        }

        public bool IsGhost
        {
            get => m_isGhost;
            set
            {
                m_isGhost = value;
                this.Repaint();
            }
        }

        public bool IsSymbolColored
        {
            get => m_isSymbolColored;
            set
            {
                m_isSymbolColored = value;
                this.Repaint();
            }
        }

        public AndroidColor? PropagatedAccentColor
        {
            get => m_propagatedAccentColor;
            set
            {
                m_propagatedAccentColor = value;
                this.RebuildPalette();
                this.Repaint();
            }
        }

        public PathMarkupData? CustomShape
        {
            get => m_customShape;
            set
            {
                m_customShape = value;
                this.OnShapeChanged();
            }
        }

        public ePathStretch CustomShapeStretch
        {
            get => m_customShapeStretch;
            set
            {
                m_customShapeStretch = value;
                this.OnShapeChanged();
            }
        }

        public float? CustomShapeOutlineThickness
        {
            get => m_customShapeOutlineThickness;
            set
            {
                m_customShapeOutlineThickness = value.HasValue ? Math.Max(0f, value.Value) : null;
                this.OnShapeChanged();
            }
        }

        /// <summary>
        /// Whether the button is its shape and nothing else: with no shape (none set, or markup that did not parse) it draws
        /// no box, only its text. The obsolete GeometryButton always drew that way.
        /// </summary>
        public bool IsShapeOnly
        {
            get => m_isShapeOnly;
            set
            {
                m_isShapeOnly = value;
                this.Repaint();
            }
        }

        /// <summary>
        /// Whether the whole box takes touches even with a custom shape that could hold a finger by itself. The obsolete
        /// GeometryButton always took touches across its whole box, so it keeps doing so.
        /// </summary>
        public bool TakesWholeBox
        {
            get => m_takesWholeBox;
            set => m_takesWholeBox = value;
        }

        /// <summary>Whether a custom shape is set, and so is the button's face</summary>
        private bool HasCustomShape => (m_customShape != null) && !m_customShape.Bounds.IsEmpty;

        // The outline stroked along the shape: its own thickness, or the border's when it has none
        private float OutlineThickness => m_customShapeOutlineThickness ?? m_borderThickness;

        private bool IsCheckedSetNow => m_isToggle && ManagedButtonRules.IsCheckedSet(((CompoundButton)m_owner).Checked);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Puts the surface in as the view's background and reads the layout attributes. The shell calls this from its
        /// constructor; until then a state change has nothing to paint with.
        /// </summary>
        public void Initialize (Context context, IAttributeSet? attrs)
        {
            DisplayMetrics? metrics = context.Resources?.DisplayMetrics;
            float cornerRadius = TypedValue.ApplyDimension(ComplexUnitType.Dip, kDefaultCornerRadiusDp, metrics);
            float borderThickness = TypedValue.ApplyDimension(ComplexUnitType.Dip, kDefaultBorderThicknessDp, metrics);
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutButton);
                cornerRadius = values.GetDimension(Resource.Styleable.AJutButton_ajutCornerRadius, cornerRadius);
                borderThickness = values.GetDimension(Resource.Styleable.AJutButton_ajutBorderThickness, borderThickness);
                m_isGhost = values.GetBoolean(Resource.Styleable.AJutButton_ajutIsGhost, false);
                m_isSymbolColored = values.GetBoolean(Resource.Styleable.AJutButton_ajutIsSymbolColored, false);
                m_propagatedAccentColor = ReadColor(values, Resource.Styleable.AJutButton_ajutPropagatedAccentColor);
                m_customShape = ParseShape(values.GetString(Resource.Styleable.AJutButton_ajutCustomShape), nameof(AJutButton));
                m_customShapeStretch = (ePathStretch)values.GetInt(Resource.Styleable.AJutButton_ajutCustomShapeStretch, (int)ePathStretch.UniformToFill);
                if (values.HasValue(Resource.Styleable.AJutButton_ajutCustomShapeOutlineThickness))
                {
                    m_customShapeOutlineThickness = Math.Max(0f, values.GetDimension(Resource.Styleable.AJutButton_ajutCustomShapeOutlineThickness, 0f));
                }

                for (int slot = 0; slot < m_slots.Length; ++slot)
                {
                    m_slots[slot] = ReadColor(values, kSlotAttributes[slot]);
                }

                values.Recycle();
            }

            m_surface.SetCornerRadius(cornerRadius);
            m_borderThickness = (int)Math.Round(borderThickness);
            this.RebuildPalette();

            // The stock button raises itself on press through a state list animator. AJut buttons show press with color,
            // the way the other AJut stacks do, so the elevation change goes.
            m_owner.StateListAnimator = null;

            // The stock background carries the button's padding, and swapping it out drops that padding (text runs to the
            // edges). What the view has now is the theme's padding plus anything the layout set, so keep it.
            int left = m_owner.PaddingLeft;
            int top = m_owner.PaddingTop;
            int right = m_owner.PaddingRight;
            int bottom = m_owner.PaddingBottom;
            m_owner.Background = m_surface;
            m_owner.SetPadding(left, top, right, bottom);

            // The stock background carried the platform's focus look too, so the AJut one takes its place
            FocusVisual.Apply(m_owner);

            m_isInitialized = true;
            m_looks.Refresh(m_owner.Enabled, this.ReadIsPointerOver(), m_owner.Pressed);
            this.Repaint();
        }

        /// <summary>The slot at a <see cref="ManagedButtonRules.SlotIndex"/> place, or null when it is left to the accent or theme</summary>
        public AndroidColor? GetSlot (int index) => m_slots[index];

        /// <summary>Sets one slot, or clears it with null</summary>
        public void SetSlot (int index, AndroidColor? value)
        {
            m_slots[index] = value;
            this.Repaint();
        }

        /// <summary>
        /// Re-reads enabled, pointer over and pressed from the view, and repaints when the look state moved, or a toggle's
        /// checked set changed. Call after every drawable state change and every touch, hover, focus, attach and window
        /// focus event.
        /// </summary>
        public void RefreshLook ()
        {
            if (!m_isInitialized)
            {
                return;
            }

            bool didMove = m_looks.Refresh(m_owner.Enabled, this.ReadIsPointerOver(), m_owner.Pressed);
            if (didMove || (this.IsCheckedSetNow != m_paintedCheckedSet))
            {
                this.Repaint();
            }
        }

        /// <summary>Re-resolves and repaints the colors for the current state. Call when a color source changes.</summary>
        public void Repaint ()
        {
            if (!m_isInitialized)
            {
                return;
            }

            eManagedButtonState state = m_looks.State;
            bool isCheckedSet = this.IsCheckedSetNow;
            SurfaceStateColors colors = this.ResolveColors(state, isCheckedSet);
            bool drawsSurface = ManagedButtonRules.DrawsSurface(state, isCheckedSet, m_isGhost);
            if (this.HasCustomShape || m_isShapeOnly || !drawsSurface)
            {
                // Transparent rather than no drawable: the surface stays the background, so the padding and the touch area
                // stay as they are, and only the paint goes. A custom shape is drawn by the view itself, over this.
                m_surface.SetColor(AndroidColor.Transparent);
                m_surface.SetStroke(m_borderThickness, AndroidColor.Transparent);
            }
            else
            {
                m_surface.SetColor(colors.Background.ToAndroidColor());
                m_surface.SetStroke(m_borderThickness, colors.Border.ToAndroidColor());
            }

            m_paintedColors = colors;
            m_paintedDrawsSurface = drawsSurface;
            m_paintedCheckedSet = isCheckedSet;
            m_owner.SetTextColor(colors.Foreground.ToAndroidColor());
            m_owner.Invalidate();
        }

        /// <summary>Draws the custom shape, if there is one, in the painted state's colors. The shell calls it before its text draws.</summary>
        public void DrawShape (Canvas canvas)
        {
            if (!m_isShapeFitted || !m_paintedDrawsSurface)
            {
                return;
            }

            m_fillPaint.Color = m_paintedColors.Background.ToAndroidColor();
            canvas.DrawPath(m_fittedPath, m_fillPaint);
            float outline = this.OutlineThickness;
            if (outline > 0f)
            {
                m_outlinePaint.StrokeWidth = outline;
                m_outlinePaint.Color = m_paintedColors.Border.ToAndroidColor();
                canvas.DrawPath(m_fittedPath, m_outlinePaint);
            }
        }

        /// <summary>
        /// With a custom shape, a side that is not an exact size grows to the shape's natural size plus its outline, within
        /// whatever bound the parent set, or stays at the measured content if that is bigger.
        /// </summary>
        /// <returns>Whether the size grew, so the shell measures again at the new size</returns>
        public bool TryGrowMeasure (int measuredWidth, int measuredHeight, int widthMeasureSpec, int heightMeasureSpec, out int width, out int height)
        {
            width = measuredWidth;
            height = measuredHeight;
            if (!this.HasCustomShape)
            {
                return false;
            }

            // Geometry units are dp, as they are device independent units on WinUI3, so the natural size scales by the
            // screen's density; the outline is already pixels, and straddles the edge either way
            float density = m_owner.Resources!.DisplayMetrics!.Density;
            PathSize natural = PathFit.NaturalSize(m_customShape!.Bounds, m_customShapeStretch);
            double outline = this.OutlineThickness;
            width = GrowToNatural(measuredWidth, widthMeasureSpec, (natural.Width * density) + outline);
            height = GrowToNatural(measuredHeight, heightMeasureSpec, (natural.Height * density) + outline);
            return (width != measuredWidth) || (height != measuredHeight);
        }

        /// <summary>The view's size changed: fit the shape to it again</summary>
        public void OnSizeChanged ()
        {
            this.RebuildFittedShape();
        }

        /// <summary>
        /// Whether a touch at this point, in the view's coordinates, lands on the button. With no custom shape it is the
        /// whole box. With one, it is inside the shape when the shape holds a finger sized square, and otherwise the whole
        /// box (<see cref="ManagedButtonRules.PickTouchHitArea"/>).
        /// </summary>
        public bool IsInHitArea (float x, float y)
        {
            if (m_takesWholeBox || !m_isShapeFitted)
            {
                return true;
            }

            if (ManagedButtonRules.PickTouchHitArea(true, m_isMinimumSquareInShape) == ManagedButtonRules.eHitArea.WholeBox)
            {
                return true;
            }

            return m_shapeRegion.Contains((int)Math.Floor(x), (int)Math.Floor(y));
        }

        /// <summary>
        /// Notes where a hover is, so the button shows pointer over only while the pointer is on its hit area. The shell
        /// calls it from OnHoverEvent, before the base.
        /// </summary>
        public void TrackHover (MotionEvent? e)
        {
            if (e == null)
            {
                return;
            }

            m_isHoverInHitArea = e.ActionMasked == MotionEventActions.HoverExit || this.IsInHitArea(e.GetX(), e.GetY());
        }

        /// <summary>The context's theme may have changed (a night mode switch): repaint and take the focus look again</summary>
        public void OnThemeMayHaveChanged ()
        {
            this.Repaint();
            FocusVisual.Apply(m_owner);
        }

        /// <summary>
        /// The accent AutoBrushButton and AutoBrushBorder use when none is set: the AJut accent with the AJut theme loaded,
        /// then the system accent, then the Android theme's colorAccent.
        /// </summary>
        internal static AndroidColor FindDefaultAccent (Context context)
        {
            if (ThemeColors.IsThemeLoaded
                && AJutPalette.For(ThemeColors.IsDark(context), ThemeColors.UsesTouchVariant).TryGetColor(kThemedAccentKey, out ColorArgb themed))
            {
                return themed.ToAndroidColor();
            }

            // Android 12 added the system palette generated from the wallpaper. Its accent1 500 tone is the closest thing
            // Android has to the Windows system accent color.
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                return new AndroidColor(context.Resources!.GetColor(Android.Resource.Color.SystemAccent1500, context.Theme));
            }

            var resolved = new TypedValue();
            if ((context.Theme?.ResolveAttribute(Android.Resource.Attribute.ColorAccent, resolved, true) ?? false)
                && (resolved.Type >= DataType.FirstColorInt)
                && (resolved.Type <= DataType.LastColorInt))
            {
                return new AndroidColor(resolved.Data);
            }

            return new AndroidColor(unchecked((int)kFallbackAccent));
        }

        /// <summary>Parses path markup for a layout attribute or a string property; markup that does not parse is no shape, and is logged</summary>
        internal static PathMarkupData? ParseShape (string? markup, string owner)
        {
            if (string.IsNullOrWhiteSpace(markup))
            {
                return null;
            }

            if (PathMarkup.TryParse(markup, out PathMarkupData? data, out string? error))
            {
                return data;
            }

            Logger.LogError($"{owner} could not read its shape '{markup}': {error}");
            return null;
        }

        internal static AndroidColor? ReadColor (TypedArray values, int index)
        {
            return values.HasValue(index) ? new AndroidColor(values.GetColor(index, 0)) : null;
        }

        // ===========[ Helper Methods ]===================================
        private bool ReadIsPointerOver () => m_owner.Hovered && m_isHoverInHitArea;

        private void RebuildPalette ()
        {
            m_palette = m_propagatedAccentColor.HasValue
                ? MobileLook.AutoBrushButton.BuildFromAccent(m_propagatedAccentColor.Value.ToColorArgb())
                : default;
        }

        private void OnShapeChanged ()
        {
            this.RebuildFittedShape();
            m_owner.RequestLayout();
            this.Repaint();
        }

        // The fill, text and border (or outline) for a state, each from the slot set by hand, the accent, the button's own
        //  text for an accented ghost at rest, or the theme
        private SurfaceStateColors ResolveColors (eManagedButtonState state, bool isCheckedSet)
        {
            bool isGhostRest = !ManagedButtonRules.DrawsSurface(state, isCheckedSet, m_isGhost);
            eAJutButtonLook look = AJutButtonKeys.PickLook(m_isSymbolColored, this.HasCustomShape);
            SurfaceStateColors derived = state switch
            {
                eManagedButtonState.PointerOver => m_palette.PointerOver,
                eManagedButtonState.Pressed => m_palette.Pressed,
                eManagedButtonState.Disabled => m_palette.Disabled,
                _ => m_palette.Normal,
            };

            return new SurfaceStateColors(
                this.ResolveSlot(look, state, isCheckedSet, eButtonSlotRole.Background, derived.Background, false),
                this.ResolveSlot(look, state, isCheckedSet, eButtonSlotRole.Foreground, derived.Foreground, isGhostRest),
                this.ResolveSlot(look, state, isCheckedSet, eButtonSlotRole.Border, derived.Border, false)
            );
        }

        private ColorArgb ResolveSlot (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, ColorArgb derived, bool isGhostRestForeground)
        {
            AndroidColor? handSet = m_slots[ManagedButtonRules.SlotIndex(state, isCheckedSet, role)];
            ManagedButtonRules.eSlotSource source = ManagedButtonRules.PickSlotSource(
                isSetByHand: handSet.HasValue,
                hasAccent: m_propagatedAccentColor.HasValue,
                isToggle: m_isToggle,
                isCheckedSlot: isCheckedSet,
                isGhostRestForeground: isGhostRestForeground
            );

            Context context = m_owner.Context!;
            return source switch
            {
                ManagedButtonRules.eSlotSource.HandSet => handSet!.Value.ToColorArgb(),
                ManagedButtonRules.eSlotSource.Accent => derived,
                ManagedButtonRules.eSlotSource.OwnForeground => ManagedButtonRules.GhostRestForeground(ThemeColors.Resolve(context, kButtonForeground), state),
                _ => ThemeColors.Resolve(context, this.ThemeDefault(look, state, isCheckedSet, role)),
            };
        }

        // The theme default for a slot: the owner's own look when it has one, else AJut.UX's key for the slot, with the
        //  touch look's one change: a pressed custom shape outline takes the bright highlight, since on touch a press is
        //  the only highlight there is and the fill alone barely changes (MobileLook.GeometryButton.PressedTrace)
        private ThemedColor ThemeDefault (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            ThemedColor? own = m_themeOverride?.Invoke(state, isCheckedSet, role);
            if (own.HasValue)
            {
                return own.Value;
            }

            string key = ((look == eAJutButtonLook.CustomShape) && (role == eButtonSlotRole.Border) && (state == eManagedButtonState.Pressed))
                ? MobileLook.GeometryButton.PressedTrace
                : AJutButtonKeys.For(look, m_isToggle, state, isCheckedSet, role);

            return g_themeDefaults.TryGetValue(key, out ThemedColor found) ? found : ThemedColor.FromArgb(key, 0x00000000, 0x00000000);
        }

        // Fits the shape into the view once, here, so drawing only draws, and works out its hit area. Runs on a size,
        //  shape, stretch or outline change.
        private void RebuildFittedShape ()
        {
            m_fittedPath.Reset();
            m_isShapeFitted = false;
            int width = m_owner.Width;
            int height = m_owner.Height;
            if (!this.HasCustomShape || (width <= 0) || (height <= 0))
            {
                m_owner.Invalidate();
                return;
            }

            // Unstretched, geometry units are dp, so the path only scales by the screen's density
            PathMarkupData shape = m_customShape!;
            float density = m_owner.Resources!.DisplayMetrics!.Density;
            PathFit fit = m_customShapeStretch == ePathStretch.None
                ? new PathFit(density, density, 0.0, 0.0)
                : PathFit.Compute(shape.Bounds, width, height, m_customShapeStretch, this.OutlineThickness);
            m_fittedPath.SetFillType(shape.FillRule == ePathFillRule.Nonzero ? Path.FillType.Winding! : Path.FillType.EvenOdd!);
            foreach (PathCommand command in shape.Commands)
            {
                switch (command.Kind)
                {
                    case ePathCommand.MoveTo:
                        PathPoint moveTo = fit.Apply(command.End);
                        m_fittedPath.MoveTo((float)moveTo.X, (float)moveTo.Y);
                        break;

                    case ePathCommand.LineTo:
                        PathPoint lineTo = fit.Apply(command.End);
                        m_fittedPath.LineTo((float)lineTo.X, (float)lineTo.Y);
                        break;

                    case ePathCommand.CubicTo:
                        PathPoint control1 = fit.Apply(command.Control1);
                        PathPoint control2 = fit.Apply(command.Control2);
                        PathPoint end = fit.Apply(command.End);
                        m_fittedPath.CubicTo((float)control1.X, (float)control1.Y, (float)control2.X, (float)control2.Y, (float)end.X, (float)end.Y);
                        break;

                    case ePathCommand.Close:
                        m_fittedPath.Close();
                        break;
                }
            }

            this.RebuildHitArea(width, height, density);
            m_isShapeFitted = true;
            m_owner.Invalidate();
        }

        // Where the fitted shape takes touches. Android's accessibility guidance gives 48 x 48 dp as the smallest touch
        //  target, so a square that size is centered on the shape and the shape keeps its hits to itself only when the
        //  square fits inside it. Inside is tested with Path.op: the square minus the shape (Path.Op.Difference, through
        //  Path.InvokeOp, which leaves the result in the square's path) is empty exactly when the square lies wholly
        //  inside the shape, under the shape's own fill rule. Path.op needs API 19, below AJut's minimum. The shape's own
        //  hit test is a Region made from the fitted path, clipped to the view, which Contains answers per pixel; a
        //  Region is the platform's way to test a point against a path's fill (Path itself has no contains). Both are
        //  rebuilt only when the fit is, never per touch.
        private void RebuildHitArea (int width, int height, float density)
        {
            using (var clip = new Region(0, 0, width, height))
            {
                m_shapeRegion.SetPath(m_fittedPath, clip);
            }

            m_fittedPath.ComputeBounds(m_fittedBounds, true);
            PathBounds fitted = new PathBounds(m_fittedBounds.Left, m_fittedBounds.Top, m_fittedBounds.Width(), m_fittedBounds.Height());
            PathBounds square = ManagedButtonRules.CenteredMinimumHitRect(fitted, ManagedButtonRules.kAndroidMinimumTouchTargetDp * density);
            if (square.IsEmpty)
            {
                m_isMinimumSquareInShape = false;
                return;
            }

            m_minimumSquare.Reset();
            m_minimumSquare.AddRect((float)square.X, (float)square.Y, (float)square.Right, (float)square.Bottom, Path.Direction.Cw!);
            m_isMinimumSquareInShape = m_minimumSquare.InvokeOp(m_fittedPath, Path.Op.Difference!) && m_minimumSquare.IsEmpty;
        }

        private static int GrowToNatural (int measured, int measureSpec, double natural)
        {
            MeasureSpecMode mode = View.MeasureSpec.GetMode(measureSpec);
            if (mode == MeasureSpecMode.Exactly)
            {
                return measured;
            }

            int grown = Math.Max(measured, (int)Math.Ceiling(natural));
            return (mode == MeasureSpecMode.AtMost) ? Math.Min(grown, View.MeasureSpec.GetSize(measureSpec)) : grown;
        }

        // The unthemed look of every key an AJut button's slots fall back to, light and dark. The stock button keys take
        //  the plain light and dark button colors BrushButton always drew; the toggle's unchecked keys the same; checked,
        //  a blue fill, as the GeometryButton toggle drew it; the shape outline keys GeometryButton's trace colors, with
        //  the blue pressed outline; the symbol keys only the content at rest, the accent blue pointed at, pressed and
        //  checked, with white text over the fill. With the AJut theme loaded ThemeColors resolves each key through the
        //  palette instead.
        private static Dictionary<string, ThemedColor> BuildThemeDefaults ()
        {
            var defaults = new Dictionary<string, ThemedColor>();
            void Add (string key, uint light, uint dark) => defaults[key] = ThemedColor.FromArgb(key, light, dark);

            foreach (string family in new[] { "Button", "ToggleButton" })
            {
                Add(family + "Background", 0xFFF3F3F3, 0xFF2D2D2D);
                Add(family + "Foreground", 0xFF1A1A1A, 0xFFFFFFFF);
                Add(family + "BorderBrush", 0xFFC8C8C8, 0xFF3F3F3F);
                Add(family + "BackgroundPointerOver", 0xFFE8E8E8, 0xFF363636);
                Add(family + "ForegroundPointerOver", 0xFF1A1A1A, 0xFFFFFFFF);
                Add(family + "BorderBrushPointerOver", 0xFFB4B4B4, 0xFF4A4A4A);
                Add(family + "BackgroundPressed", 0xFFDADADA, 0xFF242424);
                Add(family + "ForegroundPressed", 0xFF5C5C5C, 0xFFCFCFCF);
                Add(family + "BorderBrushPressed", 0xFFC8C8C8, 0xFF3F3F3F);
                Add(family + "BackgroundDisabled", 0xFFF3F3F3, 0xFF2A2A2A);
                Add(family + "ForegroundDisabled", 0xFFA0A0A0, 0xFF6E6E6E);
                Add(family + "BorderBrushDisabled", 0xFFE0E0E0, 0xFF333333);
            }

            Add("ToggleButtonBackgroundChecked", 0xFF0078D4, 0xFF4CA3E8);
            Add("ToggleButtonForegroundChecked", 0xFFFFFFFF, 0xFF000000);
            Add("ToggleButtonBorderBrushChecked", 0xFF0078D4, 0xFF4CA3E8);
            Add("ToggleButtonBackgroundCheckedPointerOver", 0xFF1A86D9, 0xFF479CE0);
            Add("ToggleButtonForegroundCheckedPointerOver", 0xFFFFFFFF, 0xFF000000);
            Add("ToggleButtonBorderBrushCheckedPointerOver", 0xFF1A86D9, 0xFF479CE0);
            Add("ToggleButtonBackgroundCheckedPressed", 0xFF006CBE, 0xFF4296DA);
            Add("ToggleButtonForegroundCheckedPressed", 0xFFE0E0E0, 0xFF1A1A1A);
            Add("ToggleButtonBorderBrushCheckedPressed", 0xFF006CBE, 0xFF4296DA);
            Add("ToggleButtonBackgroundCheckedDisabled", 0xFFBFBFBF, 0xFF434343);
            Add("ToggleButtonForegroundCheckedDisabled", 0xFFFFFFFF, 0xFFA7A7A7);
            Add("ToggleButtonBorderBrushCheckedDisabled", 0xFFBFBFBF, 0xFF434343);

            Add(AJutThemeKeys.GeometryButton_Trace, 0xFFC8C8C8, 0xFF3F3F3F);
            Add(AJutThemeKeys.GeometryButton_TracePointerOver, 0xFFB4B4B4, 0xFF4A4A4A);
            Add(AJutThemeKeys.GeometryButton_TracePressed, 0xFFC8C8C8, 0xFF3F3F3F);
            Add(AJutThemeKeys.GeometryButton_TraceDisabled, 0xFFE0E0E0, 0xFF333333);
            Add(MobileLook.GeometryButton.PressedTrace, 0xFF0078D4, 0xFF4CA3E8);

            Add(AJutThemeKeys.SymbolButton_Background, 0x00000000, 0x00000000);
            Add(AJutThemeKeys.SymbolButton_BackgroundPointerOver, 0xFF0078D4, 0xFF0067C0);
            Add(AJutThemeKeys.SymbolButton_BackgroundPressed, 0xD90078D4, 0xD90067C0);
            Add(AJutThemeKeys.SymbolButton_BackgroundDisabled, 0x00000000, 0x00000000);
            Add(AJutThemeKeys.SymbolButton_Foreground, 0xE4000000, 0xFFFFFFFF);
            Add(AJutThemeKeys.SymbolButton_ForegroundPointerOver, 0xFFFFFFFF, 0xFFFFFFFF);
            Add(AJutThemeKeys.SymbolButton_ForegroundPressed, 0xFFFFFFFF, 0xFFFFFFFF);
            Add(AJutThemeKeys.SymbolButton_ForegroundDisabled, 0x5C000000, 0x5DFFFFFF);
            Add(AJutThemeKeys.SymbolButton_BorderBrush, 0x00000000, 0x00000000);
            Add(AJutThemeKeys.SymbolButton_BackgroundChecked, 0xB30078D4, 0xB30067C0);
            Add(AJutThemeKeys.SymbolButton_BackgroundCheckedPointerOver, 0xB30078D4, 0xB30067C0);
            Add(AJutThemeKeys.SymbolButton_BackgroundCheckedPressed, 0xB30078D4, 0xB30067C0);
            Add(AJutThemeKeys.SymbolButton_BackgroundCheckedDisabled, 0x400078D4, 0x400067C0);
            Add(AJutThemeKeys.SymbolButton_ForegroundChecked, 0xFFFFFFFF, 0xFFFFFFFF);
            Add(AJutThemeKeys.SymbolButton_ForegroundCheckedPointerOver, 0xFFFFFFFF, 0xFFFFFFFF);
            Add(AJutThemeKeys.SymbolButton_ForegroundCheckedPressed, 0xFFFFFFFF, 0xFFFFFFFF);
            Add(AJutThemeKeys.SymbolButton_ForegroundCheckedDisabled, 0x5CFFFFFF, 0x5DFFFFFF);
            return defaults;
        }
    }
}
