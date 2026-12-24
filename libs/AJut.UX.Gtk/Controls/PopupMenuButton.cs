namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ PopupMenuButton ]============================================
    // A button that drops a menu of MenuItems when clicked, and shows itself checked while the menu is
    // open, as WinUI3's PopupMenuButton does: it is an AJutToggleButton whose IsChecked is whether the
    // menu is open, so it takes every AJut button's slots, IsGhost and accent. The menu is GTK's own,
    // built from the items each time it opens: a separator divides groups, an item with Items of its
    // own opens a submenu (as deep as they go), a checkable item shows its check, and an item's Icon
    // shows beside its text.
    //
    // Picking an item closes the menu, raises FlyoutClosed, and then invokes the item, so a pick that
    // opens a dialog has no menu left open under it. A click on the button while the menu is open, a
    // click anywhere else, or Escape closes it with nothing picked.
    //
    // A screen reader hears a button that has a menu, and whether it is open, rather than a toggle.
    [GObject.Subclass<AJutToggleButton>]
    public partial class PopupMenuButton : AJutToggleButton
    {
        private const double kChevronSpacing = 4.0;

        /// <summary>The room the chevron takes beside the text</summary>
        internal const double kChevronWidth = 8.0;

        private Gtk.PopoverMenu m_menu;
        private bool m_isOpen;
        private bool m_isSyncingCheck;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a button with an empty menu</summary>
        public static new PopupMenuButton New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Button;
            this.SetAccessibleHasPopup();
            this.SetAccessibleExpanded(false);
            this.OnMap += this.OnOwnMap;
            this.OnUnmap += this.OnOwnUnmap;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when the menu opens</summary>
        public event EventHandler<EventArgs> FlyoutOpened;

        /// <summary>Raised when the menu closes, whether an item was picked or not</summary>
        public event EventHandler<EventArgs> FlyoutClosed;

        private static void OnMenuClosed (PopupMenuButton self, Gtk.Popover menu)
        {
            if (menu == self.m_menu)
            {
                self.OnClosed();
            }
        }

        // Going from its window, or being hidden, with the menu open. GTK hides the menu along with the button, and it is left at that:
        //  closed or taken out right now, the window goes on holding the button and it is never let go (seen with GTK 4.22). GTK
        //  would show the menu again with the button, so it is taken out if the button comes back.
        private void OnOwnUnmap (Gtk.Widget sender, EventArgs e) => this.OnClosed();

        private void OnOwnMap (Gtk.Widget sender, EventArgs e) => this.DropMenu();

        // ===========[ Properties ]============================================
        /// <summary>The button's text, as WinUI3's ButtonContent shows it. The same text as the button's Title.</summary>
        public string ButtonContent
        {
            get => this.Title;
            set => this.Title = value;
        }

        /// <summary>The menu's entries, read each time it opens, so a change while it is closed shows the next time</summary>
        public ObservableCollection<PopupMenuItem> MenuItems { get; } = new ObservableCollection<PopupMenuItem>();

        /// <summary>
        /// Whether the menu is open, the same as IsChecked. Set it to open or close the menu. It stays closed when the button is
        /// disabled or not showing.
        /// </summary>
        public bool IsOpen
        {
            get => m_isOpen;
            set
            {
                if (m_isOpen == value)
                {
                    return;
                }

                if (value)
                {
                    this.OpenMenu();
                }
                else
                {
                    // OnMenuClosed does the rest
                    m_menu.Popdown();
                }
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// GTK's menu for <paramref name="items"/>, the way this button's menu shows them: a line between each group and the next,
        /// an item with Items of its own as a submenu, a checkable item with its check, and an item that cannot be picked
        /// disabled. Picking one calls its <see cref="PopupMenuItem.Invoke"/> once the menu has closed. For any other menu, such
        /// as one a right click opens: give it a parent and a place (SetParent, SetPointingTo), and call Popup.
        /// </summary>
        /// <remarks>
        /// An item's Icon is path markup, which is drawn in the entry's text color, or a Gdk.Paintable or Gio.Icon. The menu holds
        /// its items weakly, so keep them for as long as it is up.
        /// </remarks>
        public static Gtk.PopoverMenu CreateMenu (IEnumerable<PopupMenuItem> items) => PopupMenuBuilder.Build(items);

        /// <summary>The title with the chevron after it, and at least as tall as a line of text</summary>
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            base.OnMeasure(orientation, forSize, out minimum, out natural);
            bool hasTitle = this.Title.Length > 0;
            int extra = 0;
            if (orientation == Gtk.Orientation.Horizontal)
            {
                extra = (int)Math.Ceiling(kChevronWidth + (hasTitle ? kChevronSpacing : 0.0));
            }
            else if (!hasTitle)
            {
                using (Pango.Layout line = this.MakeTitle())
                {
                    line.GetPixelSize(out _, out extra);
                }
            }

            minimum += extra;
            natural += extra;
        }

        protected override void OnSizeAllocate (int width, int height, int baseline)
        {
            base.OnSizeAllocate(width, height, baseline);

            // GTK leaves placing a menu to the widget it hangs off, each time that widget is placed
            m_menu?.Present();
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>The title and the chevron after it, centered together</summary>
        internal override void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            using (Pango.Layout title = this.MakeTitle())
            {
                title.GetPixelSize(out int titleWidth, out int titleHeight);
                double chevronOffset = (this.Title.Length > 0) ? titleWidth + kChevronSpacing : 0.0;
                double left = (width - chevronOffset - kChevronWidth) / 2.0;
                snapshot.AppendText(title, left, (height - titleHeight) / 2.0, foreground);
                AppendChevron(snapshot, left + chevronOffset, height, ThemedColors.Get(AJutThemeKeys.PopupMenuButton_ChevronForeground));
            }
        }

        /// <summary>Draws the chevron that says a button opens a menu, <see cref="kChevronWidth"/> wide and halfway down</summary>
        internal static void AppendChevron (Gtk.Snapshot snapshot, double left, int height, ColorArgb color)
        {
            const double kChevronGlyphSize = 12.0;

            using (Graphene.Point place = SnapshotXT.MakePoint(left, 0.0))
            {
                snapshot.Save();
                snapshot.Translate(place);
                BumpChevron.Append(snapshot, kChevronWidth, height, isForward: true, isHorizontal: false, kChevronGlyphSize, color);
                snapshot.Restore();
            }
        }

        /// <summary>Runs as the menu is about to be built from <see cref="MenuItems"/>, for a button that fills them each time</summary>
        internal virtual void OnMenuOpening ()
        {
        }

        /// <summary>IsChecked changed by a click or from code opens or closes the menu, so it and IsOpen stay one value</summary>
        internal override void OnIsCheckedChanged ()
        {
            if (!m_isSyncingCheck)
            {
                this.IsOpen = this.IsChecked;

                // It can't always open
                this.SyncCheck();
            }
        }

        internal override void SayIsChecked (bool isChecked) => this.SetAccessibleExpanded(isChecked);

        private void OpenMenu ()
        {
            const int kMenuGap = 2;

            if (!this.IsSensitive() || !this.GetMapped())
            {
                return;
            }

            // The last one stays until now, since GTK is still using it as it says it closed
            this.DropMenu();

            this.OnMenuOpening();

            // At least as wide as the button, as a drop-down's list is
            m_menu = CreateMenu(this.MenuItems);
            m_menu.SetSizeRequest(this.GetWidth(), -1);
            m_menu.SetPosition(Gtk.PositionType.Bottom);
            m_menu.SetHalign(Gtk.Align.Start);
            m_menu.SetOffset(0, kMenuGap);
            m_menu.OnClosed += WeakRelay.For<PopupMenuButton, Gtk.Popover>(this, OnMenuClosed);
            m_menu.SetParent(this);
            m_menu.Popup();

            m_isOpen = true;
            this.SyncCheck();
            this.FlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        private void DropMenu ()
        {
            Gtk.PopoverMenu menu = m_menu;
            m_menu = null;
            menu?.Unparent();
        }

        private void OnClosed ()
        {
            if (m_isOpen)
            {
                m_isOpen = false;
                this.SyncCheck();
                this.FlyoutClosed?.Invoke(this, EventArgs.Empty);
            }
        }

        // The check follows the menu, without the check's own change asking the menu to open or close again
        private void SyncCheck ()
        {
            m_isSyncingCheck = true;
            try
            {
                this.IsChecked = m_isOpen;
            }
            finally
            {
                m_isSyncingCheck = false;
            }
        }
    }
}
