namespace AJut.UX.Theming
{
    using System.Collections.Generic;
    using System.Text;
    using AJut.UX.Helpers;

    // ===========[ ContentTextColor ]===========================================
    // Gives everything inside a widget one text color, labels and symbolic icons alike.
    //
    // GTK has no call that sets a label's color. It comes from the stylesheets, where color is
    // inherited: a label takes the color of what it is in unless a rule names the label itself. So a
    // widget is given a style class, and one stylesheet for the display has a rule for each color in
    // use, naming the class made from it. GTK can also put a stylesheet on a single widget, but that
    // call is deprecated and gone from GTK 5.
    //
    // GTK's built in theme does name one kind of label itself, a disabled one, which it grays. The gray
    // is meant for the window's background and can be unreadable on another, so each color comes with
    // a second rule that has disabled labels inherit too.
    //
    // Changing the stylesheet restyles every widget in the app, so it only happens for a color nobody
    // has yet, and that is when the ones nobody uses any more are dropped. Every Take is matched by a
    // LetGo.
    internal static class ContentTextColor
    {
        private const string kClassPrefix = "ajut-content-text-";

        private static readonly Dictionary<ColorArgb, int> g_users = new Dictionary<ColorArgb, int>();
        private static Gtk.CssProvider g_provider;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Colors the text and icons in a widget that is in a window, until <see cref="LetGo"/> with the same color</summary>
        public static void Take (Gtk.Widget widget, ColorArgb color)
        {
            if (g_users.TryGetValue(color, out int users))
            {
                g_users[color] = users + 1;
            }
            else
            {
                DropUnused();
                g_users.Add(color, 1);
                UpdateStylesheet(widget.GetDisplay());
            }

            widget.AddCssClass(MakeClassName(color));
        }

        /// <summary>Takes back what <see cref="Take"/> did</summary>
        public static void LetGo (Gtk.Widget widget, ColorArgb color)
        {
            widget.RemoveCssClass(MakeClassName(color));
            --g_users[color];
        }

        // ===========[ Helper Methods ]===================================
        private static string MakeClassName (ColorArgb color) => $"{kClassPrefix}{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}";

        private static void DropUnused ()
        {
            foreach (KeyValuePair<ColorArgb, int> entry in g_users)
            {
                if (entry.Value == 0)
                {
                    g_users.Remove(entry.Key);
                }
            }
        }

        private static void UpdateStylesheet (Gdk.Display display)
        {
            var css = new StringBuilder();
            foreach (ColorArgb color in g_users.Keys)
            {
                string name = MakeClassName(color);
                css.AppendLine($".{name} {{ color: #{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}; }}");
                css.AppendLine($".{name} label:disabled {{ color: inherit; }}");
            }

            if (g_provider == null)
            {
                g_provider = Gtk.CssProvider.New();
                Gtk.StyleContext.AddProviderForDisplay(display, g_provider, StockWidgetTheme.kPriorityOverTheTheme);
            }

            g_provider.LoadFromString(css.ToString());
        }
    }
}
