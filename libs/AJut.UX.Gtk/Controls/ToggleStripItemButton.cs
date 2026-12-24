namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;

    // ===========[ ToggleStripItemButton ]======================================
    // One item in a ToggleStrip: its fill for its state and selection, the separators its edges call for, and its name. The
    // strip tells it what to show and hears its clicks.
    //
    // It holds the strip weakly, and never the item it shows. GTK keeps this button, and with it anything it holds, for as long
    // as the strip has it, and an item reaches its strip through Host: a strong hold on either would keep the strip for good.
    [GObject.Subclass<ManagedButton>]
    internal partial class ToggleStripItemButton : ManagedButton
    {
        private WeakReference<ToggleStrip> m_owner;
        private string m_text = String.Empty;
        private bool m_isSelected;
        private ToggleStripItemEdges m_edges;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static ToggleStripItemButton New (ToggleStrip owner)
        {
            ToggleStripItemButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_owner = new WeakReference<ToggleStrip>(owner);
            return button;
        }

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.ToggleButton;
            this.SetAccessiblePressed(false);
            this.OnStateFlagsChanged += this.OnOwnFocusShown;
        }

        // ===========[ Events ]================================================
        // Tab and the arrow keys can reach an item a Scroll strip has out of view. A click can't, and must not move the item from
        //  under the pointer, so this waits for the focus to be one GTK shows.
        private void OnOwnFocusShown (Gtk.Widget sender, Gtk.Widget.StateFlagsChangedSignalArgs e)
        {
            // By the flags alone: GTK sets them before HasVisibleFocus says the same
            bool wasShown = (e.Flags & Gtk.StateFlags.FocusVisible) != 0;
            bool isShown = (this.GetStateFlags() & Gtk.StateFlags.FocusVisible) != 0;
            if (!wasShown && isShown && m_owner.TryGetTarget(out ToggleStrip owner))
            {
                owner.ScrollIntoView(this);
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>The item's name</summary>
        public string Text
        {
            get => m_text;
            set
            {
                string text = value ?? String.Empty;
                if (m_text != text)
                {
                    m_text = text;
                    this.SetAccessibleName(text);
                    this.QueueResize();
                }
            }
        }

        public bool IsSelected
        {
            get => m_isSelected;
            set
            {
                if (m_isSelected != value)
                {
                    m_isSelected = value;
                    this.SetAccessiblePressed(value);
                    this.QueueDraw();
                }
            }
        }

        /// <summary>Which edges draw a separator. The strip rounds its own ends, so the corners in here go unused.</summary>
        public ToggleStripItemEdges Edges
        {
            get => m_edges;
            set
            {
                if (m_edges != value)
                {
                    m_edges = value;
                    this.QueueDraw();
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Lets the press go without a click, once it has turned into a drag that scrolls the strip</summary>
        public void DropPress () => this.CancelPress();

        /// <summary>The name and the strip's item padding, with no separator in it</summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            if (m_owner.TryGetTarget(out ToggleStrip owner))
            {
                using (Pango.Layout name = this.MakeName(owner))
                {
                    name.GetPixelSize(out int width, out int height);
                    AJutButton.ButtonPadding padding = owner.ItemPadding;
                    minimum = (orientation == Gtk.Orientation.Horizontal)
                        ? width + (int)Math.Ceiling(padding.Left + padding.Right)
                        : height + (int)Math.Ceiling(padding.Top + padding.Bottom);
                }
            }

            natural = minimum;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            if (!m_owner.TryGetTarget(out ToggleStrip owner))
            {
                return;
            }

            double width = this.GetWidth();
            double height = this.GetHeight();
            double thickness = owner.SeparatorThickness;
            double left = m_edges.SeparatorLeft ? thickness : 0.0;
            double top = m_edges.SeparatorTop ? thickness : 0.0;
            double right = width - (m_edges.SeparatorRight ? thickness : 0.0);
            double bottom = height - (m_edges.SeparatorBottom ? thickness : 0.0);

            eManagedButtonState state = this.CurrentState;
            bool isEnabled = state != eManagedButtonState.Disabled;
            bool isPressed = state == eManagedButtonState.Pressed;
            bool isPointerOver = state == eManagedButtonState.PointerOver;

            // 1. Its fill, when this state has one
            string fillKey = MobileLook.ToggleStrip.ItemFill(isEnabled, m_isSelected, isPressed, isPointerOver);
            if (fillKey != null)
            {
                snapshot.AppendThemedBox(fillKey, left, top, right - left, bottom - top);
            }

            // 2. The separators
            string separatorKey = MobileLook.ToggleStrip.StripBorderFor(isEnabled);
            if (m_edges.SeparatorLeft)
            {
                snapshot.AppendThemedBox(separatorKey, 0.0, 0.0, thickness, height);
            }

            if (m_edges.SeparatorTop)
            {
                snapshot.AppendThemedBox(separatorKey, 0.0, 0.0, width, thickness);
            }

            if (m_edges.SeparatorRight)
            {
                snapshot.AppendThemedBox(separatorKey, right, 0.0, thickness, height);
            }

            if (m_edges.SeparatorBottom)
            {
                snapshot.AppendThemedBox(separatorKey, 0.0, bottom, width, thickness);
            }

            // 3. The name
            using (Pango.Layout name = this.MakeName(owner))
            {
                name.GetPixelSize(out int nameWidth, out int nameHeight);
                snapshot.AppendText(
                    name,
                    left + ((right - left - nameWidth) / 2.0),
                    top + ((bottom - top - nameHeight) / 2.0),
                    ThemedColors.Get(MobileLook.ToggleStrip.ItemTextFor(isEnabled, isPressed, isPointerOver))
                );
            }

            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(width, height);
            }
        }

        // ===========[ Helper Methods ]========================================
        protected override void OnClick ()
        {
            if (m_owner.TryGetTarget(out ToggleStrip owner))
            {
                owner.OnItemClicked(this);
            }

            base.OnClick();
        }

        private Pango.Layout MakeName (ToggleStrip owner)
        {
            Pango.Layout layout = this.CreatePangoLayout(m_text);
            if (owner.Font != null)
            {
                layout.SetFontDescription(owner.Font);
            }

            return layout;
        }
    }
}
