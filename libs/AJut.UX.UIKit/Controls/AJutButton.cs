namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using CoreAnimation;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;
    using UIKit;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    /// <summary>
    /// AJut's UIKit button, the same button as WinUI3's AJutButton: a box, or a custom shape, painted in per state colors
    /// that are each a plain property, behind the button's own title and image.
    /// </summary>
    /// <remarks>
    /// Colors: every slot (a background, foreground and border brush for normal, pointer over, pressed and disabled) is null
    /// until set by hand. A slot set by hand always wins; with <see cref="PropagatedAccentColor"/> set, the slots it drives
    /// come from the palette derived from it; anything else draws its theme key (the stock button keys, through
    /// ThemedColors: a UIKit system color with no theme loaded, the AJut palette with one). <see cref="IsSymbolColored"/>
    /// switches the theme keys to the symbol button look, and <see cref="IsGhost"/> leaves the surface unpainted while the
    /// button rests.
    ///
    /// The state it paints lives on AJut.UX's <see cref="ManagedButtonLookState"/>, the state machine every AJut button
    /// shares. UIKit owns the facts (Enabled, Highlighted, and Hovered under an iPad pointer) and calls UpdateConfiguration
    /// whenever one changes; the button writes all three to the machine there, after each touch it tracks, as it comes into
    /// a window, and when its window stops being key or the app goes inactive, so a missed change cannot leave a look behind.
    ///
    /// <see cref="CustomShape"/> replaces the box with a shape, fitted by <see cref="CustomShapeStretch"/> and clipped to
    /// the button: the background fills it and the border is stroked along it. A finger needs a target of at least 44 x 44
    /// points, so hits land inside the shape only when that square, centered on the shape, fits inside it; otherwise the
    /// whole button box takes them (<see cref="ManagedButtonRules.PickTouchHitArea"/>). Unsized, the button is the shape's
    /// own size plus its outline, and at least its content's.
    /// </remarks>
    public class AJutButton : UIButton
    {
        // Android's managed buttons' defaults, in dp there and points here
        private const float kDefaultCornerRadius = 4f;
        private const float kDefaultBorderThickness = 1f;

        private readonly AJutButtonCore m_core = new AJutButtonCore();
        private readonly ManagedButtonLookState m_looks = new ManagedButtonLookState();
        private readonly CAShapeLayer m_shapeLayer = new CAShapeLayer();
        private nfloat m_cornerRadius = kDefaultCornerRadius;
        private nfloat m_borderThickness = kDefaultBorderThickness;
        private bool m_isGhost;
        private bool m_isSymbolColored;
        private PathMarkupData m_customShape;
        private ePathStretch m_customShapeStretch = ePathStretch.UniformToFill;
        private nfloat? m_customShapeOutlineThickness;
        private UIBezierPath m_fittedShape;
        private CGSize m_fittedShapeSize;
        private bool m_shapeTakesHitsAlone;
        private bool m_isClippingForShape;
        private UIButtonConfigurationCornerStyle m_boxCornerStyle;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutButton () : base(CGRect.Empty)
        {
            this.Setup();
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected AJutButton (NativeHandle handle) : base(handle)
        {
            this.Setup();
        }

        private void Setup ()
        {
            UIButtonConfiguration configuration = CreateBaseConfiguration();
            m_boxCornerStyle = configuration.CornerStyle;
            this.Configuration = configuration;
            FocusVisual.TakeOver(this);

            // The shape layer stays empty until a custom shape is set. Index 0 alone does not keep it at the back: a
            //  configuration based button adds its content view (the title and image) later, and inserts it at index 0 too,
            //  which put it under the shape and hid the title. A negative zPosition draws the shape behind every sibling
            //  layer whatever order they arrive in.
            m_shapeLayer.ZPosition = -1;
            this.Layer.InsertSublayer(m_shapeLayer, 0);
        }

        protected override void Dispose (bool disposing)
        {
            if (disposing)
            {
                AppWatch.Remove(this);
            }

            base.Dispose(disposing);
        }

        // ===========[ Events ]===================================
        /// <summary>
        /// Its window stopped being key, or the app is going inactive: UIKit may not say so through the button's own state,
        /// so the facts are read again. A subclass that holds something of its own while focused (a held Space) lets go of it.
        /// </summary>
        internal virtual void OnLostFocus ()
        {
            this.RefreshLookFactsAndRepaint();
        }

        // ===========[ Properties ]===================================
        /// <summary>The box's corner radius, in points. Defaults to 4, as Android's does in dp. A custom shape has no corners of its own.</summary>
        public nfloat CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.SetNeedsUpdateConfiguration();
            }
        }

        /// <summary>The border's thickness, in points. Defaults to 1, as Android's does in dp. A custom shape's outline takes it unless <see cref="CustomShapeOutlineThickness"/> is set.</summary>
        public nfloat BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.OnShapeChanged();
            }
        }

        /// <summary>
        /// When true, the button paints no background and no border while it rests (normal or disabled, and unchecked), and
        /// paints as usual once it is pointed at, pressed or checked: a button that reads as part of whatever is behind it.
        /// Off by default.
        /// </summary>
        public bool IsGhost
        {
            get => m_isGhost;
            set
            {
                m_isGhost = value;
                this.RefreshPaint();
            }
        }

        /// <summary>
        /// When true, every slot left to the theme takes the symbol button look: only the content shows at rest, and pointed
        /// at, pressed or checked it fills with the highlight. Off by default.
        /// </summary>
        public bool IsSymbolColored
        {
            get => m_isSymbolColored;
            set
            {
                m_isSymbolColored = value;
                this.RefreshPaint();
            }
        }

        /// <summary>
        /// An optional accent. Null, the default, means none: every slot not set by hand draws the theme. Set, every slot it
        /// drives and not set by hand comes from the palette derived from it: the unchecked states, or only the checked
        /// states on a toggle. A dynamic color is derived twice, once for light and once for dark.
        /// </summary>
        public UIColor PropagatedAccentColor
        {
            get => m_core.Accent;
            set
            {
                m_core.Accent = value;
                this.RefreshPaint();
            }
        }

        /// <summary>A shape to paint instead of the box, from <see cref="PathMarkup.Parse"/> or built from path commands. Null, the default, paints the box.</summary>
        public PathMarkupData CustomShape
        {
            get => m_customShape;
            set
            {
                m_customShape = value;
                this.OnShapeChanged();
            }
        }

        /// <summary>How the custom shape is fitted to the button, UniformToFill by default, which covers it and cuts off the overflow</summary>
        public ePathStretch CustomShapeStretch
        {
            get => m_customShapeStretch;
            set
            {
                m_customShapeStretch = value;
                this.OnShapeChanged();
            }
        }

        /// <summary>The width of the outline stroked along the custom shape, in points. Null, the default, takes <see cref="BorderThickness"/>.</summary>
        public nfloat? CustomShapeOutlineThickness
        {
            get => m_customShapeOutlineThickness;
            set
            {
                m_customShapeOutlineThickness = value;
                this.OnShapeChanged();
            }
        }

        /// <summary>The interaction state the button is painted for right now</summary>
        public eManagedButtonState ActiveState => m_looks.State;

        // Each slot is null until set by hand; null takes the accent where it drives the slot, and the theme otherwise
        public UIColor NormalBackground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background, value); }
        public UIColor NormalForeground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground, value); }
        public UIColor NormalBorderBrush { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border, value); }
        public UIColor PointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background, value); }
        public UIColor PointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground, value); }
        public UIColor PointerOverBorderBrush { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border, value); }
        public UIColor PressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background, value); }
        public UIColor PressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground, value); }
        public UIColor PressedBorderBrush { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border, value); }
        public UIColor DisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background, value); }
        public UIColor DisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground, value); }
        public UIColor DisabledBorderBrush { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border, value); }

        /// <summary>The content's own size, or with a custom shape, the shape's own size plus its outline and at least the content's</summary>
        public override CGSize IntrinsicContentSize
        {
            get
            {
                CGSize content = base.IntrinsicContentSize;
                if (!this.HasCustomShape || this.IsShapeOnly)
                {
                    return content;
                }

                PathSize natural = PathFit.NaturalSize(m_customShape.Bounds, m_customShapeStretch);
                double outline = this.EffectiveOutlineThickness;
                return new CGSize(
                    (nfloat)Math.Max(natural.Width + outline, (double)content.Width),
                    (nfloat)Math.Max(natural.Height + outline, (double)content.Height)
                );
            }
        }

        /// <summary>Whether a usable custom shape is set: one with something in it to draw</summary>
        internal bool HasCustomShape => (m_customShape != null) && !m_customShape.Bounds.IsEmpty;

        /// <summary>Whether the button paints a checked slot set as well. A toggle does.</summary>
        internal virtual bool IsToggleForLook => false;

        /// <summary>Whether the button paints its checked set right now</summary>
        internal virtual bool IsCheckedForLook => false;

        /// <summary>Whether a custom shape may take hits only inside itself. The obsolete GeometryButton keeps its shipped whole box hits.</summary>
        internal virtual bool HitsShapeOnly => true;

        /// <summary>Whether setting a slot to null paints nothing for it (BrushButton's shipped meaning) rather than handing it back to the accent and theme</summary>
        internal virtual bool NullSlotMeansNoPaint => false;

        /// <summary>
        /// Whether the button is only ever its shape, as the obsolete GeometryButton shipped: no box while it has no shape,
        /// sized by its content alone, and always clipped to itself
        /// </summary>
        internal virtual bool IsShapeOnly => false;

        private double EffectiveOutlineThickness => Math.Max(0.0, (double)(m_customShapeOutlineThickness ?? m_borderThickness));

        // ===========[ Public Interface Methods ]===================================
        public override void UpdateConfiguration ()
        {
            // How this works, since UIButton offers three ways to color a button and two of them fight:
            //  - The legacy per state setters (SetTitleColor, BackgroundColor, layer border) are ignored or
            //    overridden once a UIButtonConfiguration is set, and a layer border takes a CGColor, which
            //    freezes a dynamic (light/dark) color at the moment it is converted.
            //  - A configurationUpdateHandler works, but it is a block the button holds that captures the
            //    button, which is a cycle between the native button and its managed peer.
            //  - Overriding updateConfiguration (iOS 15) is what Apple intends for subclasses. UIKit calls
            //    it whenever the state that matters to a configuration changes: highlighted, enabled,
            //    selected and hovered.
            //
            // base.UpdateConfiguration is not called on purpose: it applies the system's own state
            // adjustments (dimming on highlight and when disabled), and this button owns those colors.
            // The colors go onto the configuration's background, which takes UIColor rather than CGColor,
            // so dynamic colors keep following light/dark with no trait change handling here.
            this.RefreshLookFacts();
            eManagedButtonState state = this.ActiveState;
            bool isCheckedSet = this.IsCheckedForLook;
            SurfaceColors colors = m_core.Resolve(this, state, isCheckedSet);
            bool drawsSurface = ManagedButtonRules.DrawsSurface(state, isCheckedSet, m_isGhost);

            UIButtonConfiguration configuration = this.Configuration ?? CreateBaseConfiguration();
            UIBackgroundConfiguration background = configuration.Background;
            if (this.HasCustomShape || this.IsShapeOnly)
            {
                // The shape is the button's whole face, so the box paints nothing. With the plain configuration's default
                //  corners, shapes that reach a corner came out cut at it on the iOS 27 simulator; Fixed with no radius asks
                //  for square corners, the way the shape is drawn on every other stack.
                configuration.CornerStyle = UIButtonConfigurationCornerStyle.Fixed;
                background.BackgroundColor = UIColor.Clear;
                background.StrokeColor = UIColor.Clear;
                background.StrokeWidth = 0;
                background.CornerRadius = 0;
            }
            else
            {
                // A clear surface still takes touches: UIKit hit tests a view's bounds, not what it paints
                configuration.CornerStyle = m_boxCornerStyle;
                background.BackgroundColor = (drawsSurface ? colors.Background : null) ?? UIColor.Clear;
                background.StrokeColor = (drawsSurface ? colors.Border : null) ?? UIColor.Clear;
                background.CornerRadius = m_cornerRadius;
                background.StrokeWidth = m_borderThickness;
            }

            configuration.Background = background;
            configuration.BaseForegroundColor = colors.Foreground;
            this.Configuration = configuration;
            this.ShowPressGrowth(state == eManagedButtonState.Pressed);

            // The shape layer's colors are CGColors, which freeze a dynamic color, so they are resolved in LayoutSubviews
            if (this.HasCustomShape)
            {
                this.SetNeedsLayout();
            }
        }

        public override void LayoutSubviews ()
        {
            base.LayoutSubviews();
            FocusVisual.Update(this);
            this.UpdateShapeLayer();
        }

        // Keyboard focus shows as AJut's dotted rectangle (see FocusVisual), fitted again on each layout
        public override void DidUpdateFocus (UIFocusUpdateContext context, UIFocusAnimationCoordinator coordinator)
        {
            base.DidUpdateFocus(context, coordinator);
            FocusVisual.Update(this);
        }

        /// <summary>
        /// A custom shape big enough for a finger takes hits only inside itself, so a tap in a corner it leaves empty goes to
        /// whatever is behind it; a smaller one lets the whole box take them, so it is still something a finger can find
        /// </summary>
        public override bool PointInside (CGPoint point, UIEvent uievent)
        {
            if (this.HasCustomShape && this.HitsShapeOnly)
            {
                // Fitting the shape works out whether it is big enough to take hits by itself, so it comes first
                // The shape is clipped to the button, so what overflows it under UniformToFill is not drawn and takes nothing
                UIBezierPath shape = this.GetFittedShape();
                if (m_shapeTakesHitsAlone)
                {
                    return this.Bounds.Contains(point) && shape.ContainsPoint(point);
                }
            }

            return base.PointInside(point, uievent);
        }

        public override bool BeginTracking (UITouch uitouch, UIEvent uievent)
        {
            bool isTracking = base.BeginTracking(uitouch, uievent);
            this.RefreshLookFactsAndRepaint();
            return isTracking;
        }

        public override bool ContinueTracking (UITouch uitouch, UIEvent uievent)
        {
            bool isTracking = base.ContinueTracking(uitouch, uievent);
            this.RefreshLookFactsAndRepaint();
            return isTracking;
        }

        public override void EndTracking (UITouch uitouch, UIEvent uievent)
        {
            base.EndTracking(uitouch, uievent);
            this.RefreshLookFactsAndRepaint();
        }

        public override void CancelTracking (UIEvent uievent)
        {
            base.CancelTracking(uievent);
            this.RefreshLookFactsAndRepaint();
        }

        public override void MovedToWindow ()
        {
            base.MovedToWindow();
            if (this.Window != null)
            {
                AppWatch.Add(this);
            }
            else
            {
                AppWatch.Remove(this);
            }

            this.RefreshLookFactsAndRepaint();
        }

        /// <summary>The key a slot left to the theme draws with. A button in the library with keys of its own answers for itself.</summary>
        internal virtual string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return AJutButtonCore.ThemeKeyFor(look, this.IsToggleForLook, state, isCheckedSet, role);
        }

        /// <summary>
        /// What a slot left to the theme paints when its key has no color: the view's tint for a checked fill and border, the
        /// way UIKit's own controls take their accent, white text over it, and otherwise nothing behind label colored text
        /// </summary>
        internal UIColor UnthemedFallback (bool isCheckedSet, eButtonSlotRole role)
        {
            if (role == eButtonSlotRole.Foreground)
            {
                return isCheckedSet ? UIColor.White : UIColor.Label;
            }

            return isCheckedSet ? (this.TintColor ?? UIColor.SystemBlue) : UIColor.Clear;
        }

        internal UIColor GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => m_core.GetSlot(state, isCheckedSet, role);

        internal void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, UIColor value)
        {
            m_core.SetSlot(state, isCheckedSet, role, value, this.NullSlotMeansNoPaint);
            this.RefreshPaint();
        }

        /// <summary>Re-derives the accent's palette, for when the accent follows something that changed (a default that follows the tint)</summary>
        internal void RebuildAccentPalette ()
        {
            m_core.RebuildPalette();
            this.RefreshPaint();
        }

        /// <summary>Asks UIKit to repaint the current state. Call when a color source changes.</summary>
        internal void RefreshPaint ()
        {
            this.SetNeedsUpdateConfiguration();
            this.SetNeedsLayout();
        }

        // The padding a bordered system button uses; the corner and border are the button's own properties, which
        //  UpdateConfiguration puts on
        private static UIButtonConfiguration CreateBaseConfiguration ()
        {
            const float kVerticalPadding = 7f;
            const float kHorizontalPadding = 12f;

            UIButtonConfiguration configuration = UIButtonConfiguration.PlainButtonConfiguration;
            configuration.ContentInsets = new NSDirectionalEdgeInsets(kVerticalPadding, kHorizontalPadding, kVerticalPadding, kHorizontalPadding);
            return configuration;
        }

        // Writes all three facts every time, read from UIKit's own truth, whichever event brought it here
        private bool RefreshLookFacts () => m_looks.Refresh(this.Enabled, this.Hovered, this.Highlighted);

        private void RefreshLookFactsAndRepaint ()
        {
            if (this.RefreshLookFacts())
            {
                this.RefreshPaint();
            }
        }

        private void UpdateShapeLayer ()
        {
            // Under UniformToFill the shape covers the button and overflows it, and the overflow is clipped, the same as a
            //  XAML Path in a Grid. The clip is only ever changed as a shape comes and goes, so a box button keeps whatever
            //  clipping its app gave it.
            if (!this.HasCustomShape)
            {
                if (m_isClippingForShape && !this.IsShapeOnly)
                {
                    this.ClipsToBounds = false;
                    m_isClippingForShape = false;
                }

                m_shapeLayer.Path = null;
                return;
            }

            if (!m_isClippingForShape && !this.IsShapeOnly)
            {
                this.ClipsToBounds = true;
                m_isClippingForShape = true;
            }

            // A CAShapeLayer takes CGColors, which freeze a dynamic (light/dark) color, so they are resolved here: UIKit
            //  calls LayoutSubviews again on an appearance change
            eManagedButtonState state = this.ActiveState;
            bool isCheckedSet = this.IsCheckedForLook;
            SurfaceColors colors = m_core.Resolve(this, state, isCheckedSet);
            bool drawsSurface = ManagedButtonRules.DrawsSurface(state, isCheckedSet, m_isGhost);
            UIColor fill = (drawsSurface ? colors.Background : null) ?? UIColor.Clear;
            UIColor stroke = (drawsSurface ? colors.Border : null) ?? UIColor.Clear;
            UIBezierPath shape = this.GetFittedShape();

            CATransaction.Begin();
            CATransaction.DisableActions = true;
            m_shapeLayer.Frame = this.Bounds;
            m_shapeLayer.FillColor = fill.GetResolvedColor(this.TraitCollection).CGColor;
            m_shapeLayer.StrokeColor = stroke.GetResolvedColor(this.TraitCollection).CGColor;
            m_shapeLayer.LineWidth = (nfloat)this.EffectiveOutlineThickness;
            m_shapeLayer.FillRule = m_customShape.FillRule == ePathFillRule.Nonzero ? CAShapeLayer.FillRuleNonZero : CAShapeLayer.FillRuleEvenOdd;
            m_shapeLayer.Path = shape.CGPath;
            CATransaction.Commit();
        }

        // The shape fitted to the button's current size, built once per size and shape, along with whether it is big enough
        //  for a finger to take hits by itself
        private UIBezierPath GetFittedShape ()
        {
            CGSize size = this.Bounds.Size;
            if ((m_fittedShape == null) || (m_fittedShapeSize != size))
            {
                PathFit fit = PathFit.Compute(m_customShape.Bounds, (double)size.Width, (double)size.Height, m_customShapeStretch, this.EffectiveOutlineThickness);
                m_fittedShape = m_customShape.ToBezierPath(fit);
                m_fittedShapeSize = size;

                PathBounds bounds = m_customShape.Bounds;
                PathPoint topLeft = fit.Apply(new PathPoint(bounds.X, bounds.Y));
                PathPoint bottomRight = fit.Apply(new PathPoint(bounds.Right, bounds.Bottom));
                var fitted = new PathBounds(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
                PathBounds square = ManagedButtonRules.CenteredMinimumHitRect(fitted, ManagedButtonRules.kAppleMinimumTouchTargetPoints);
                bool fits = !square.IsEmpty && SquareFitsInShape(square, m_fittedShape);
                m_shapeTakesHitsAlone = ManagedButtonRules.PickTouchHitArea(true, fits) == ManagedButtonRules.eHitArea.ShapeOnly;
            }

            return m_fittedShape;
        }

        /// <summary>
        /// Whether the square lies wholly inside the shape: what is left of the square once the shape is cut out of it is
        /// nothing. From iOS 16 CoreGraphics subtracts one path from another (CGPathCreateCopyBySubtractingPath); before it,
        /// the square's corners, edge middles and center are each checked to be inside the shape, which a notch or hole
        /// between those points can slip past.
        /// </summary>
        private static bool SquareFitsInShape (PathBounds square, UIBezierPath shape)
        {
            var rect = new CGRect(square.X, square.Y, square.Width, square.Height);
            if (OperatingSystem.IsIOSVersionAtLeast(16))
            {
                using (CGPath squarePath = CGPath.FromRect(rect))
                using (CGPath outside = squarePath.CreateBySubtractingPath(shape.CGPath, shape.UsesEvenOddFillRule))
                {
                    return (outside == null) || outside.IsEmpty;
                }
            }

            nfloat left = rect.Left;
            nfloat right = rect.Right;
            nfloat top = rect.Top;
            nfloat bottom = rect.Bottom;
            nfloat middleX = rect.GetMidX();
            nfloat middleY = rect.GetMidY();
            return shape.ContainsPoint(new CGPoint(left, top))
                && shape.ContainsPoint(new CGPoint(right, top))
                && shape.ContainsPoint(new CGPoint(left, bottom))
                && shape.ContainsPoint(new CGPoint(right, bottom))
                && shape.ContainsPoint(new CGPoint(middleX, top))
                && shape.ContainsPoint(new CGPoint(middleX, bottom))
                && shape.ContainsPoint(new CGPoint(left, middleY))
                && shape.ContainsPoint(new CGPoint(right, middleY))
                && shape.ContainsPoint(new CGPoint(middleX, middleY));
        }

        private void OnShapeChanged ()
        {
            m_fittedShape = null;
            this.InvalidateIntrinsicContentSize();
            this.RefreshPaint();
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>The colors to paint for one interaction state. Any may be null (no paint).</summary>
        internal readonly record struct SurfaceColors (UIColor Background, UIColor Foreground, UIColor Border);

        /// <summary>
        /// The window and app notifications every AJut button in a window hears. The notification center holds an observer
        /// for as long as it is registered, and one registered per button would hold that button for as long. So the
        /// process registers one observer per notification, once, on static methods, and they reach the buttons through weak
        /// references: being watched never keeps a button alive, and one dropped without leaving its window is pruned the
        /// next time a notification comes. Buttons join as they move into a window and leave as they move out of one or are
        /// disposed. UIKit posts both on the main thread, where the buttons live.
        /// </summary>
        private static class AppWatch
        {
            private static readonly List<WeakReference<AJutButton>> g_buttons = new List<WeakReference<AJutButton>>();
            private static bool g_isObserving;

            public static void Add (AJutButton button)
            {
                StartObserving();
                foreach (WeakReference<AJutButton> entry in g_buttons)
                {
                    if (entry.TryGetTarget(out AJutButton watched) && (watched == button))
                    {
                        return;
                    }
                }

                g_buttons.Add(new WeakReference<AJutButton>(button));
            }

            public static void Remove (AJutButton button)
            {
                for (int index = g_buttons.Count - 1; index >= 0; --index)
                {
                    if (!g_buttons[index].TryGetTarget(out AJutButton watched) || (watched == button))
                    {
                        g_buttons.RemoveAt(index);
                    }
                }
            }

            // The observers are for the life of the process, so their tokens are never needed to remove them
            private static void StartObserving ()
            {
                if (g_isObserving)
                {
                    return;
                }

                NSNotificationCenter center = NSNotificationCenter.DefaultCenter;
                center.AddObserver(UIWindow.DidResignKeyNotification, OnWindowResignedKey);
                center.AddObserver(UIApplication.WillResignActiveNotification, OnAppResignedActive);
                g_isObserving = true;
            }

            private static void OnWindowResignedKey (NSNotification notification)
            {
                UIWindow window = notification.Object as UIWindow;
                foreach (AJutButton button in TakeLiveButtons())
                {
                    if (button.Window == window)
                    {
                        button.OnLostFocus();
                    }
                }
            }

            private static void OnAppResignedActive (NSNotification notification)
            {
                foreach (AJutButton button in TakeLiveButtons())
                {
                    button.OnLostFocus();
                }
            }

            // The live buttons copied out first, pruning the dropped ones, since a button's response can add or remove one.
            //  A new list each time: these notifications are rare, and a kept list would hold its buttons.
            private static List<AJutButton> TakeLiveButtons ()
            {
                var live = new List<AJutButton>(g_buttons.Count);
                for (int index = g_buttons.Count - 1; index >= 0; --index)
                {
                    if (g_buttons[index].TryGetTarget(out AJutButton button))
                    {
                        live.Add(button);
                    }
                    else
                    {
                        g_buttons.RemoveAt(index);
                    }
                }

                return live;
            }
        }
    }
}
