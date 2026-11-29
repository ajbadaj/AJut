namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ AJutButton ]=================================================
    // AJut's AppKit button: a rounded box, or a custom shape, with a centered title, drawn in
    // per state colors that are each a plain property. The same button as WinUI3's AJutButton,
    // on ManagedButton, AJut's own button engine.
    //
    // Colors: every slot (a background, foreground and border for normal, pointer over, pressed
    // and disabled) is null until set by hand. A slot set by hand always wins; with
    // PropagatedAccentColor set, the slots it drives come from the palette derived from it;
    // anything else draws its theme key (AJutButtonCore.ThemeKeyFor): the AJut theme's button
    // colors when it is loaded, macOS control colors when not. IsSymbolColored switches the theme
    // keys to the symbol button look, where only the title shows at rest. IsGhost leaves the
    // surface undrawn while the button rests, so it reads as part of whatever is behind it.
    //
    // CustomShape replaces the box with a shape, fitted by CustomShapeStretch: the background
    // fills it and the border is stroked along it, CustomShapeOutlineThickness wide (the border
    // thickness unless set). Hits land inside the shape only, so a click in a corner the shape
    // leaves empty falls through to whatever is behind it; a ghosted shape still takes them. With
    // nothing constraining it, the button is the shape's own size plus its outline, and at least
    // big enough for its title.
    //
    // AJutToggleButton and AJutRepeatButton are this button with a check, and with repeats.
    public class AJutButton : ManagedButton
    {
        private const double kDefaultCornerRadius = 4.0;
        private const double kDefaultBorderThickness = 1.0;

        private readonly AJutButtonCore m_core = new AJutButtonCore();
        private string m_title = String.Empty;
        private NSFont m_titleFont = NSFont.SystemFontOfSize(NSFont.SystemFontSize);
        private double m_cornerRadius = kDefaultCornerRadius;
        private double m_borderThickness = kDefaultBorderThickness;
        private NSEdgeInsets m_padding = new NSEdgeInsets(4, 10, 4, 10);
        private bool m_isGhost;
        private bool m_isSymbolColored;
        private PathMarkupData m_customShape;
        private ePathStretch m_customShapeStretch = ePathStretch.UniformToFill;
        private double? m_customShapeOutlineThickness;
        private NSBezierPath m_fittedShape;
        private CGSize m_fittedShapeSize;

        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutButton ()
        {
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected AJutButton (NativeHandle handle) : base(handle)
        {
        }

        // ===========[ Properties ]============================================
        /// <summary>The text shown centered on the button</summary>
        public string Title
        {
            get => m_title;
            set
            {
                m_title = value ?? String.Empty;
                this.InvalidateIntrinsicContentSize();
                this.NeedsDisplay = true;
            }
        }

        /// <summary>The title's font, the system font at its regular size by default</summary>
        public NSFont TitleFont
        {
            get => m_titleFont;
            set
            {
                m_titleFont = value ?? NSFont.SystemFontOfSize(NSFont.SystemFontSize);
                this.InvalidateIntrinsicContentSize();
                this.NeedsDisplay = true;
            }
        }

        /// <summary>Corner radius of the box in points, 4 by default. A custom shape has no corners of its own.</summary>
        public double CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.NeedsDisplay = true;
            }
        }

        /// <summary>Border width in points, drawn inside the bounds, 1 by default. A custom shape's outline takes it unless <see cref="CustomShapeOutlineThickness"/> is set.</summary>
        public double BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.OnShapeChanged();
            }
        }

        /// <summary>Space between the border and the title</summary>
        public NSEdgeInsets Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.InvalidateIntrinsicContentSize();
                this.NeedsDisplay = true;
            }
        }

        /// <summary>
        /// When true, the button draws no background and no border while it rests (normal or disabled, and unchecked), and
        /// draws as usual once it is pointed at, pressed or checked: a button that reads as part of whatever is behind it.
        /// Off by default.
        /// </summary>
        public bool IsGhost
        {
            get => m_isGhost;
            set
            {
                m_isGhost = value;
                this.NeedsDisplay = true;
            }
        }

        /// <summary>
        /// When true, every slot left to the theme takes the symbol button look: only the title shows at rest, and pointed
        /// at, pressed or checked it fills with the highlight. Off by default.
        /// </summary>
        public bool IsSymbolColored
        {
            get => m_isSymbolColored;
            set
            {
                m_isSymbolColored = value;
                this.NeedsDisplay = true;
            }
        }

        /// <summary>
        /// An optional accent. Null, the default, means none: every slot not set by hand takes its theme key. Set, every
        /// slot it drives and not set by hand comes from the palette derived from it: the unchecked states, or only the
        /// checked states on a toggle. A dynamic color is resolved each time the button draws.
        /// </summary>
        public NSColor PropagatedAccentColor
        {
            get => m_core.Accent;
            set
            {
                m_core.Accent = value;
                this.NeedsDisplay = true;
            }
        }

        /// <summary>
        /// A shape to draw instead of the box, from <see cref="PathMarkup.Parse"/> or built from path commands. Null, the
        /// default, draws the box.
        /// </summary>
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
        public double? CustomShapeOutlineThickness
        {
            get => m_customShapeOutlineThickness;
            set
            {
                m_customShapeOutlineThickness = value;
                this.OnShapeChanged();
            }
        }

        // Each slot is null until set by hand; null takes the accent where it drives the slot, and its theme key otherwise
        public NSColor NormalBackground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background, value); }
        public NSColor NormalForeground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground, value); }
        public NSColor NormalBorder { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border, value); }
        public NSColor PointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background, value); }
        public NSColor PointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground, value); }
        public NSColor PointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border, value); }
        public NSColor PressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background, value); }
        public NSColor PressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground, value); }
        public NSColor PressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border, value); }
        public NSColor DisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background, value); }
        public NSColor DisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground, value); }
        public NSColor DisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border, value); }

        protected override string DefaultAccessibilityLabel => m_title;

        /// <summary>
        /// With nothing constraining it: the title plus padding and border, or with a custom shape, the shape's own size
        /// plus its outline and at least the title's size
        /// </summary>
        public override CGSize IntrinsicContentSize
        {
            get
            {
                CGSize titleSize = (m_title.Length > 0) ? this.MakeTitle(NSColor.Black).Size : CGSize.Empty;
                if (this.HasCustomShape)
                {
                    PathSize natural = PathFit.NaturalSize(m_customShape.Bounds, m_customShapeStretch);
                    double outline = this.EffectiveOutlineThickness;
                    return new CGSize(
                        (nfloat)Math.Max(natural.Width + outline, Math.Ceiling((double)titleSize.Width)),
                        (nfloat)Math.Max(natural.Height + outline, Math.Ceiling((double)titleSize.Height))
                    );
                }

                return new CGSize(
                    (nfloat)(Math.Ceiling((double)titleSize.Width) + (double)m_padding.Left + (double)m_padding.Right + (2.0 * m_borderThickness)),
                    (nfloat)(Math.Ceiling((double)titleSize.Height) + (double)m_padding.Top + (double)m_padding.Bottom + (2.0 * m_borderThickness))
                );
            }
        }

        /// <summary>Whether a usable custom shape is set: one with something in it to draw</summary>
        internal bool HasCustomShape => (m_customShape != null) && !m_customShape.Bounds.IsEmpty;

        /// <summary>Whether the button draws a checked slot set as well. A toggle does.</summary>
        internal virtual bool IsToggleForLook => false;

        /// <summary>Whether the button draws its checked set right now</summary>
        internal virtual bool IsCheckedForLook => false;

        /// <summary>
        /// Whether a custom shape takes hits only inside itself, as the family does. The obsolete GeometryButton keeps its
        /// shipped whole box hits.
        /// </summary>
        internal virtual bool HitsShapeOnly => ManagedButtonRules.PickHitArea(this.HasCustomShape) == ManagedButtonRules.eHitArea.ShapeOnly;

        /// <summary>Whether setting a slot to null draws nothing for it (BrushButton's shipped meaning) rather than handing it back to the accent and theme</summary>
        internal virtual bool NullSlotMeansNoPaint => false;

        /// <summary>Whether the button is only ever its shape, drawing no box while it has none: the obsolete GeometryButton, which shipped drawing only its title then.</summary>
        internal virtual bool IsShapeOnly => false;

        private double EffectiveOutlineThickness => Math.Max(0.0, m_customShapeOutlineThickness ?? m_borderThickness);

        // ===========[ Public Interface Methods ]==============================
        public override void DrawRect (CGRect dirtyRect)
        {
            CGRect bounds = this.Bounds;
            eManagedButtonState state = this.CurrentState;
            bool isCheckedSet = this.IsCheckedForLook;
            SurfaceColors colors = m_core.Resolve(this, state, isCheckedSet);
            bool drawsSurface = ManagedButtonRules.DrawsSurface(state, isCheckedSet, m_isGhost);

            if (this.HasCustomShape)
            {
                // UniformToFill overfills on purpose and is cut to the button, as the XAML and UIKit buttons are. From
                //  macOS 14 a view no longer clips its own drawing to its bounds by default, so the clip is set here.
                NSBezierPath.ClipRect(bounds);
                if (drawsSurface)
                {
                    NSBezierPath shape = this.GetFittedShape();
                    if (colors.Background != null)
                    {
                        colors.Background.SetFill();
                        shape.Fill();
                    }

                    double outline = this.EffectiveOutlineThickness;
                    if ((colors.Border != null) && (outline > 0.0))
                    {
                        shape.LineWidth = (nfloat)outline;
                        colors.Border.SetStroke();
                        shape.Stroke();
                    }
                }
            }
            else if (drawsSurface && !this.IsShapeOnly)
            {
                // A ghost at rest skips this and draws only its title. Nothing else is needed to keep it clickable: an NSView
                //  is hit by its frame, not by what it paints. The border is stroked on the rect's edge, half in and half
                //  out, so the rect is inset by half the thickness to keep all of it inside the bounds.
                nfloat halfBorder = (nfloat)(m_borderThickness / 2.0);
                NSBezierPath surface = NSBezierPath.FromRoundedRect(bounds.Inset(halfBorder, halfBorder), (nfloat)m_cornerRadius, (nfloat)m_cornerRadius);
                if (colors.Background != null)
                {
                    colors.Background.SetFill();
                    surface.Fill();
                }

                if ((colors.Border != null) && (m_borderThickness > 0.0))
                {
                    surface.LineWidth = (nfloat)m_borderThickness;
                    colors.Border.SetStroke();
                    surface.Stroke();
                }
            }

            if (colors.Foreground != null)
            {
                this.DrawContent(bounds, colors.Foreground);
            }
        }

        /// <summary>A custom shape takes hits only inside itself (where <see cref="HitsShapeOnly"/>), so clicks beside it fall through</summary>
        public override NSView HitTest (CGPoint aPoint)
        {
            NSView hit = base.HitTest(aPoint);
            if ((hit == this) && this.HasCustomShape && this.HitsShapeOnly)
            {
                CGPoint pointInView = (this.Superview != null) ? this.ConvertPointFromView(aPoint, this.Superview) : aPoint;
                if (!this.GetFittedShape().Contains(pointInView))
                {
                    return null;
                }
            }

            return hit;
        }

        public override void SetFrameSize (CGSize newSize)
        {
            base.SetFrameSize(newSize);
            m_fittedShape = null;
        }

        /// <summary>Draws what sits over the surface, in the state's foreground: the title, centered, by default</summary>
        internal virtual void DrawContent (CGRect bounds, NSColor foreground)
        {
            if (m_title.Length == 0)
            {
                return;
            }

            NSAttributedString title = this.MakeTitle(foreground);
            CGSize size = title.Size;
            title.DrawAtPoint(new CGPoint(
                (bounds.Width - size.Width) / 2,
                (bounds.Height - size.Height) / 2
            ));
        }

        /// <summary>
        /// The theme key a slot left to the theme draws with. A button in the library with keys of its own (PopupMenuButton,
        /// the docking toolbar's) answers for itself.
        /// </summary>
        internal virtual string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return AJutButtonCore.ThemeKeyFor(look, state, isCheckedSet, role);
        }

        protected override bool ContainsHitPoint (CGPoint pointInView)
        {
            if (this.HasCustomShape && this.HitsShapeOnly)
            {
                return this.GetFittedShape().Contains(pointInView);
            }

            return base.ContainsHitPoint(pointInView);
        }

        internal NSColor GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => m_core.GetSlot(state, isCheckedSet, role);

        internal void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, NSColor value)
        {
            m_core.SetSlot(state, isCheckedSet, role, value, this.NullSlotMeansNoPaint);
            this.NeedsDisplay = true;
        }

        private NSAttributedString MakeTitle (NSColor foreground)
        {
            return new NSAttributedString(m_title, new NSStringAttributes { Font = m_titleFont, ForegroundColor = foreground });
        }

        // The shape fitted to the button's current size, built once per size and shape. The view is flipped, so y-down path
        //  data draws the right way up with no transform.
        private NSBezierPath GetFittedShape ()
        {
            CGSize size = this.Bounds.Size;
            if ((m_fittedShape == null) || (m_fittedShapeSize != size))
            {
                PathFit fit = PathFit.Compute(m_customShape.Bounds, (double)size.Width, (double)size.Height, m_customShapeStretch, this.EffectiveOutlineThickness);
                m_fittedShape = m_customShape.ToBezierPath(fit);
                m_fittedShapeSize = size;
            }

            return m_fittedShape;
        }

        private void OnShapeChanged ()
        {
            m_fittedShape = null;
            this.InvalidateIntrinsicContentSize();
            this.NeedsDisplay = true;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>The three colors a button draws one state in; null for any of them draws nothing for that part</summary>
        internal readonly record struct SurfaceColors (NSColor Background, NSColor Foreground, NSColor Border);
    }
}
