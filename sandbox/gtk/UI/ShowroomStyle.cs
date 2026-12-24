namespace AJutShowRoomGtk.UI
{
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // The showroom's own surfaces and text styles. The surface keys go through ThemedColors like any AJut control's, so the
    // showroom's own chrome shows the themed and unthemed modes too. Text takes its color from the window, as GTK's labels do.
    public static class ShowroomStyle
    {
        public const string PageBackground = "Showroom_PageBackground";
        public const string ShellBackground = "Showroom_ShellBackground";
        public const string SidebarBackground = "Showroom_SidebarBackground";
        public const string CodeBackground = "Showroom_CodeBackground";
        public const string Divider = "Showroom_Divider";

        // About what a line of a page fits. Text wraps sooner in a narrower window.
        private const int kLongestLineInCharacters = 110;

        // ===========[ Setup/Construction/Teardown ]===========================
        static ShowroomStyle ()
        {
            // The surfaces step one level at a time from the title bar, as the WinUI3 showroom's do: the shell (the theme bar, and
            //  the area list under it) on the drawer color, an area's own page list and the panes a page sets back from itself on
            //  the navigation level, and the pages on the panel color, where the controls sit. Unthemed they are GTK's own window,
            //  header bar and list colors.
            _Register(PageBackground, 0xFFF6F5F4, 0xFF353535, "AJut_Brush_PanelBackground");
            _Register(ShellBackground, 0xFFE1DEDB, 0xFF2B2B2B, "AJut_Brush_DrawerBackground");
            _Register(SidebarBackground, 0xFFEDEBE9, 0xFF303030, "AJut_Brush_NavigationPanelBackground");
            _Register(CodeBackground, 0xFFFFFFFF, 0xFF2D2D2D, "AJut_Brush_InnerPanelBackground");
            _Register(Divider, 0xFFCDC7C2, 0xFF1B1B1B, "AJut_Brush_BorderCommon");

            void _Register (string key, uint light, uint dark, string paletteKey)
            {
                ThemedColors.SetUnthemedDefault(key, _Unpack(light), _Unpack(dark));
                ThemedColors.SetThemedAlias(key, paletteKey);
            }

            ColorArgb _Unpack (uint argb) => new ColorArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>A panel in one of the surface colors above, with <paramref name="child"/> filling it</summary>
        public static ThemedView Surface (string backgroundKey, Gtk.Widget child)
        {
            ThemedView surface = ThemedView.New();
            surface.BackgroundColorKey = backgroundKey;
            surface.Child = child;
            return surface;
        }

        /// <summary>A panel set apart from the page it is on by a border and rounded corners</summary>
        public static ThemedView Card (string backgroundKey, Gtk.Widget child)
        {
            const double kCornerRadius = 6.0;

            ThemedView card = Surface(backgroundKey, child);
            card.BorderColorKey = Divider;
            card.BorderThickness = 1.0;
            card.CornerRadius = kCornerRadius;
            return card;
        }

        /// <summary>
        /// Holds a widget to a size smaller than it asks for, the way a narrow window does, to show what it does then. Pass -1 for a
        /// side to leave to the widget.
        /// </summary>
        public static Gtk.Widget TightRoom (Gtk.Widget child, int width, int height)
        {
            Gtk.ScrolledWindow room = Gtk.ScrolledWindow.New();
            room.SetPolicy(width == -1 ? Gtk.PolicyType.Never : Gtk.PolicyType.External, height == -1 ? Gtk.PolicyType.Never : Gtk.PolicyType.External);
            room.SetSizeRequest(width, height);
            room.SetChild(child);
            return room;
        }

        /// <summary>The same margin on all four sides. GTK's margins are room around a widget, outside its own size.</summary>
        public static T WithMargin<T> (this T widget, int margin)
            where T : Gtk.Widget
        {
            widget.SetMarginTop(margin);
            widget.SetMarginBottom(margin);
            widget.SetMarginStart(margin);
            widget.SetMarginEnd(margin);
            return widget;
        }

        public static Gtk.Label Title (string text) => MakeMarkupLabel(text, "weight='bold' size='x-large'");
        public static Gtk.Label Heading (string text) => MakeMarkupLabel(text, "weight='bold' size='large'");
        public static Gtk.Label Body (string text) => MakeLabel(text);

        public static Gtk.Label Understated (string text)
        {
            // GTK's own class for text that matters less, which every theme fades
            Gtk.Label label = MakeLabel(text);
            label.AddCssClass("dim-label");
            return label;
        }

        // ===========[ Helper Methods ]========================================
        private static Gtk.Label MakeMarkupLabel (string text, string attributes)
        {
            Gtk.Label label = MakeLabel(null);
            label.SetMarkup($"<span {attributes}>{GLib.Functions.MarkupEscapeText(text, -1)}</span>");
            return label;
        }

        private static Gtk.Label MakeLabel (string text)
        {
            Gtk.Label label = Gtk.Label.New(text);
            label.SetXalign(0f);
            label.SetWrap(true);
            label.SetMaxWidthChars(kLongestLineInCharacters);
            return label;
        }
    }
}
