namespace AJut.UX.Controls
{
    // GTK's list gives each of its rows a padding, a hover and a selection of its own, themed and unthemed, and only CSS takes them
    // away. The tree's rows draw their own (FlatTreeRow). This isn't one of the theme's rules: it holds with no theme loaded too.
    internal static class FlatTreeStyle
    {
        // Over StockWidgetTheme's rules for every list, which are at 600
        private const uint kPriorityOverTheThemeRules = 601;

        private const string kRules =
            """
            .ajut-flat-tree { background: none; }
            .ajut-flat-tree > row {
              padding: 0;
              margin: 0;
              min-height: 0;
              border: none;
              border-radius: 0;
              color: inherit;
              background: none;
              box-shadow: none;
            }
            """;

        private static Gtk.CssProvider g_provider;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Puts the rules in place, the first time a tree is made</summary>
        public static void Ensure ()
        {
            if (g_provider == null)
            {
                g_provider = Gtk.CssProvider.New();
                g_provider.LoadFromString(kRules);
                Gtk.StyleContext.AddProviderForDisplay(Gdk.Display.GetDefault(), g_provider, kPriorityOverTheThemeRules);
            }
        }
    }
}
