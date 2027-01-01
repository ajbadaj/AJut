namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ AJutButton ]=================================================
    // AJut's GTK button: a rounded box, or a custom shape, with a centered title, drawn in per state
    // colors that are each a plain property. The same button as WinUI3's AJutButton, on
    // ManagedButton, AJut's own button engine.
    //
    // Colors: every slot (a background, foreground and border for normal, pointer over, pressed and
    // disabled) is null until set by hand. A slot set by hand always wins; with PropagatedAccentColor
    // set, the slots it drives come from the palette derived from it; anything else draws its theme
    // key (AJutButtonKeys): the AJut theme's button colors when it is loaded, the colors of a stock
    // GTK button when not. IsSymbolColored switches the theme keys to the symbol button look, where
    // only the title shows at rest. IsGhost leaves the surface undrawn while the button rests, so it
    // reads as part of whatever is behind it.
    //
    // CustomShape replaces the box with a shape, fitted by CustomShapeStretch: the background fills
    // it and the border is stroked along it, CustomShapeOutlineThickness wide (the border thickness
    // unless set). Hits land inside the shape only, so a click in a corner the shape leaves empty
    // falls through to whatever is behind it; a ghosted shape still takes them. With nothing sizing
    // it, the button is the shape's own size plus its outline, and at least big enough for its title.
    //
    // AJutToggleButton and AJutRepeatButton are this button with a check, and with repeats.
    [GObject.Subclass<ManagedButton>]
    public partial class AJutButton : ManagedButton
    {
        private const double kDefaultCornerRadius = 4.0;
        private const double kDefaultBorderThickness = 1.0;

        private readonly AJutButtonCore m_core = new AJutButtonCore();
        private string m_title = String.Empty;
        private Pango.FontDescription m_titleFont;
        private double m_cornerRadius = kDefaultCornerRadius;
        private double m_borderThickness = kDefaultBorderThickness;
        private ButtonPadding m_padding = new ButtonPadding(10, 4, 10, 4);
        private bool m_isGhost;
        private bool m_isSymbolColored;
        private PathMarkupData m_customShape;
        private ePathStretch m_customShapeStretch = ePathStretch.UniformToFill;
        private double? m_customShapeOutlineThickness;
        private Gsk.Path m_fittedShape;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a button</summary>
        public static AJutButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        // ===========[ Properties ]============================================
        /// <summary>The text shown centered on the button, which is also what a screen reader calls it</summary>
        public string Title
        {
            get => m_title;
            set
            {
                m_title = value ?? String.Empty;
                this.SetAccessibleName(m_title);
                this.QueueResize();
            }
        }

        /// <summary>The title's font, or null, the default, for the font of the UI around it. Anything a description leaves out comes from there too.</summary>
        public Pango.FontDescription TitleFont
        {
            get => m_titleFont;
            set
            {
                m_titleFont = value;
                this.QueueResize();
            }
        }

        /// <summary>Corner radius of the box in pixels, 4 by default. A custom shape has no corners of its own.</summary>
        public double CornerRadius
        {
            get => m_cornerRadius;
            set
            {
                m_cornerRadius = value;
                this.QueueDraw();
            }
        }

        /// <summary>Border width in pixels, drawn inside the bounds, 1 by default. A custom shape's outline takes it unless <see cref="CustomShapeOutlineThickness"/> is set.</summary>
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
        public ButtonPadding Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                this.QueueResize();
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
                this.QueueDraw();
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
                this.QueueDraw();
            }
        }

        /// <summary>
        /// An optional accent. Null, the default, means none: every slot not set by hand takes its theme key. Set, every slot
        /// it drives and not set by hand comes from the palette derived from it: the unchecked states, or only the checked
        /// states on a toggle.
        /// </summary>
        public ColorArgb? PropagatedAccentColor
        {
            get => m_core.Accent;
            set
            {
                m_core.Accent = value;
                this.QueueDraw();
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

        /// <summary>The width of the outline stroked along the custom shape, in pixels. Null, the default, takes <see cref="BorderThickness"/>.</summary>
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
        public ColorArgb? NormalBackground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Background, value); }
        public ColorArgb? NormalForeground { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Foreground, value); }
        public ColorArgb? NormalBorder { get => this.GetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Normal, false, eButtonSlotRole.Border, value); }
        public ColorArgb? PointerOverBackground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Background, value); }
        public ColorArgb? PointerOverForeground { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Foreground, value); }
        public ColorArgb? PointerOverBorder { get => this.GetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.PointerOver, false, eButtonSlotRole.Border, value); }
        public ColorArgb? PressedBackground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Background, value); }
        public ColorArgb? PressedForeground { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Foreground, value); }
        public ColorArgb? PressedBorder { get => this.GetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Pressed, false, eButtonSlotRole.Border, value); }
        public ColorArgb? DisabledBackground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Background, value); }
        public ColorArgb? DisabledForeground { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Foreground, value); }
        public ColorArgb? DisabledBorder { get => this.GetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border); set => this.SetSlot(eManagedButtonState.Disabled, false, eButtonSlotRole.Border, value); }

        /// <summary>Whether a usable custom shape is set: one with something in it to draw</summary>
        internal bool HasCustomShape => (m_customShape != null) && !m_customShape.Bounds.IsEmpty;

        /// <summary>Whether the button draws a checked slot set as well. A toggle does.</summary>
        internal virtual bool IsToggleForLook => false;

        /// <summary>Whether the button draws its checked set right now</summary>
        internal virtual bool IsCheckedForLook => false;

        private double EffectiveOutlineThickness => Math.Max(0.0, m_customShapeOutlineThickness ?? m_borderThickness);

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// With nothing sizing it: the title plus padding and border, or with a custom shape, the shape's own size plus its
        /// outline and at least the title's size. It can be given less than the shape wants, and never less than the title.
        /// </summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            bool isWidth = orientation == Gtk.Orientation.Horizontal;
            int title = 0;
            if (m_title.Length > 0)
            {
                using (Pango.Layout layout = this.MakeTitle())
                {
                    layout.GetPixelSize(out int width, out int height);
                    title = isWidth ? width : height;
                }
            }

            if (this.HasCustomShape)
            {
                PathSize shape = PathFit.NaturalSize(m_customShape.Bounds, m_customShapeStretch);
                minimum = title;
                natural = Math.Max(title, (int)Math.Ceiling((isWidth ? shape.Width : shape.Height) + this.EffectiveOutlineThickness));
                return;
            }

            double around = (isWidth ? m_padding.Left + m_padding.Right : m_padding.Top + m_padding.Bottom) + (2.0 * m_borderThickness);
            minimum = title + (int)Math.Ceiling(around);
            natural = minimum;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            this.DropFittedShape();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            int width = this.GetWidth();
            int height = this.GetHeight();
            eManagedButtonState state = this.CurrentState;
            bool isCheckedSet = this.IsCheckedForLook;
            SurfaceColors colors = m_core.Resolve(this, state, isCheckedSet);

            // A ghost at rest skips this and draws only its title. Nothing else is needed to keep it clickable: a widget is hit
            //  by where it is (OnContains), not by what it paints.
            if (ManagedButtonRules.DrawsSurface(state, isCheckedSet, m_isGhost))
            {
                if (this.HasCustomShape)
                {
                    // UniformToFill overfills on purpose and is cut to the button. A widget isn't clipped to its own box.
                    using (Graphene.Rect box = SnapshotXT.MakeRect(0, 0, width, height))
                    {
                        snapshot.PushClip(box);
                        snapshot.AppendSurface(this.GetFittedShape(), m_customShape.ToGskFillRule(), colors.Background, colors.Border, this.EffectiveOutlineThickness);
                        snapshot.Pop();
                    }
                }
                else
                {
                    snapshot.AppendRoundedSurface(width, height, m_cornerRadius, colors.Background, colors.Border, m_borderThickness);
                }
            }

            this.DrawContent(snapshot, width, height, colors.Foreground);
            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(width, height);
            }
        }

        /// <summary>A custom shape takes hits only inside itself, so clicks beside it fall through</summary>
        protected override bool OnContains (double x, double y)
        {
            if (!base.OnContains(x, y))
            {
                return false;
            }

            if (ManagedButtonRules.PickHitArea(this.HasCustomShape) == ManagedButtonRules.eHitArea.WholeBox)
            {
                return true;
            }

            using (Graphene.Point point = SnapshotXT.MakePoint(x, y))
            {
                return this.GetFittedShape().InFill(point, m_customShape.ToGskFillRule());
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>Draws what sits over the surface, in the state's foreground: the title, centered, by default</summary>
        internal virtual void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            if (m_title.Length == 0)
            {
                return;
            }

            using (Pango.Layout layout = this.MakeTitle())
            {
                layout.GetPixelSize(out int titleWidth, out int titleHeight);
                snapshot.AppendText(layout, (width - titleWidth) / 2.0, (height - titleHeight) / 2.0, foreground);
            }
        }

        /// <summary>
        /// The theme key a slot left to the theme draws with. A button in the library with keys of its own (the docking toolbar's)
        /// answers for itself.
        /// </summary>
        internal virtual string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            return AJutButtonKeys.For(look, this.IsToggleForLook, state, isCheckedSet, role);
        }

        internal ColorArgb? GetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role) => m_core.GetSlot(state, isCheckedSet, role);

        internal void SetSlot (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, ColorArgb? value)
        {
            m_core.SetSlot(state, isCheckedSet, role, value);
            this.QueueDraw();
        }

        // Made fresh each time rather than kept, so it always has the font and scale the widget has now
        internal Pango.Layout MakeTitle () => this.MakeText(m_title);

        /// <summary>Any text, laid out in the title's font</summary>
        internal Pango.Layout MakeText (string text)
        {
            Pango.Layout layout = this.CreatePangoLayout(text);
            if (m_titleFont != null)
            {
                layout.SetFontDescription(m_titleFont);
            }

            return layout;
        }

        // The shape fitted to the button's current size, built once per size and shape
        private Gsk.Path GetFittedShape ()
        {
            if (m_fittedShape == null)
            {
                PathFit fit = PathFit.Compute(m_customShape.Bounds, this.GetWidth(), this.GetHeight(), m_customShapeStretch, this.EffectiveOutlineThickness);
                m_fittedShape = m_customShape.ToGskPath(fit);
            }

            return m_fittedShape;
        }

        private void DropFittedShape ()
        {
            m_fittedShape?.Dispose();
            m_fittedShape = null;
        }

        private void OnShapeChanged ()
        {
            this.DropFittedShape();
            this.QueueResize();
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>The space a button keeps on each side of its title, in pixels</summary>
        public readonly record struct ButtonPadding (double Left, double Top, double Right, double Bottom);

        /// <summary>The three colors a button draws one state in</summary>
        internal readonly record struct SurfaceColors (ColorArgb Background, ColorArgb Foreground, ColorArgb Border);
    }
}
