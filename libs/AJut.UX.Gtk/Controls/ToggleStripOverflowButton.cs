namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Theming;

    // ===========[ ToggleStripOverflowButton ]==================================
    // The chevron at the end of an OverflowPopup ToggleStrip, and the menu behind it with the items that don't fit: a popover of
    // GTK's own check boxes, one per item, checked while it is selected. Picking one closes the menu and tells the strip.
    //
    // It is filled while the pointer is over it or it is pressed. Across a vertical strip it takes the plain button fill at rest
    // as well, since the strip's surface shades top to bottom and a slice of it across the foot reads as part of neither.
    [GObject.Subclass<ManagedButton>]
    internal partial class ToggleStripOverflowButton : ManagedButton
    {
        private readonly List<Gtk.CheckButton> m_choices = new List<Gtk.CheckButton>();
        private WeakReference<ToggleStrip> m_owner;
        private Gtk.Popover m_menu;
        private bool m_isVertical;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static ToggleStripOverflowButton New (ToggleStrip owner)
        {
            ToggleStripOverflowButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_owner = new WeakReference<ToggleStrip>(owner);
            return button;
        }

        partial void Initialize ()
        {
            this.SetTooltipText("More");
        }

        // ===========[ Events ]================================================
        private static void OnChoiceToggled (ToggleStripOverflowButton self, Gtk.CheckButton choice)
        {
            int index = self.m_choices.IndexOf(choice);
            self.m_menu.Popdown();
            if (self.m_owner.TryGetTarget(out ToggleStrip owner))
            {
                owner.OnOverflowChoicePicked(index);
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>Whether it sits across a vertical strip's foot, where it takes the plain button fill at rest</summary>
        public bool IsVertical
        {
            get => m_isVertical;
            set
            {
                if (m_isVertical != value)
                {
                    m_isVertical = value;
                    this.QueueDraw();
                }
            }
        }

        /// <summary>The menu's check boxes, in the order they show, for as long as it was last open</summary>
        internal IReadOnlyList<Gtk.CheckButton> Choices => m_choices;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Opens the menu with a check box for each item, checked when it is selected</summary>
        public void ShowMenu (IEnumerable<ToggleStripItem> items)
        {
            const int kTallestBeforeScrolling = 400;

            // 1. The check boxes, made fresh each time the menu opens. They are set before they are listened to, since GTK says
            //    toggled for that as well.
            m_choices.Clear();
            Gtk.Box list = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
            foreach (ToggleStripItem item in items)
            {
                Gtk.CheckButton choice = Gtk.CheckButton.NewWithLabel(item.Name ?? String.Empty);
                choice.SetActive(item.IsSelected);
                choice.OnToggled += WeakRelay.For<ToggleStripOverflowButton, Gtk.CheckButton>(this, OnChoiceToggled);
                m_choices.Add(choice);
                list.Append(choice);
            }

            // 2. As tall as they need, up to a point
            Gtk.ScrolledWindow scroll = Gtk.ScrolledWindow.New();
            scroll.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            scroll.SetPropagateNaturalHeight(true);
            scroll.SetPropagateNaturalWidth(true);
            scroll.SetMaxContentHeight(kTallestBeforeScrolling);
            scroll.SetChild(list);

            // 3. The popover itself is kept between openings
            if (m_menu == null)
            {
                m_menu = Gtk.Popover.New();
                m_menu.SetPosition(Gtk.PositionType.Bottom);
                m_menu.LetGoOfWindowOnceClosed();
                m_menu.SetParent(this);
            }

            m_menu.SetChild(scroll);
            m_menu.Popup();
        }

        // GTK leaves placing a popover to the widget it hangs off, each time that widget is placed
        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            m_menu?.Present();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kGlyphSize = 12.0;

            double width = this.GetWidth();
            double height = this.GetHeight();
            eManagedButtonState state = this.CurrentState;
            bool isEnabled = state != eManagedButtonState.Disabled;
            bool isPressed = state == eManagedButtonState.Pressed;
            bool isPointerOver = state == eManagedButtonState.PointerOver;

            string fillKey = MobileLook.ToggleStrip.OverflowFill(isEnabled, m_isVertical, isPressed, isPointerOver);
            if (fillKey != null)
            {
                snapshot.AppendThemedBox(fillKey, 0.0, 0.0, width, height);
            }

            string glyphKey = MobileLook.ToggleStrip.OverflowTextFor(isEnabled, isPressed, isPointerOver);
            BumpChevron.Append(snapshot, width, height, isForward: true, isHorizontal: false, kGlyphSize, ThemedColors.Get(glyphKey));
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
                owner.ShowOverflowMenu();
            }

            base.OnClick();
        }
    }
}
