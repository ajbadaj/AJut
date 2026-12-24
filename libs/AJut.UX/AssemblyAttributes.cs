using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("AJut.UX.Tests")]
[assembly: InternalsVisibleTo("AJut.UX.Wpf.Tests")]

// Not a test, but a published package with releases of its own. It may only use AJutPalette.Table.WithColors, which says why.
[assembly: InternalsVisibleTo("AJut.UX.Gtk")]

// The same, for AJutPaletteOverlay alone
[assembly: InternalsVisibleTo("AJut.UX.Android")]
