namespace AJut.Dev
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Works out what every file that repeats the AJut theme should say. Nothing is saved here, so a theme that can't be read, or
    /// a file that isn't laid out as expected, leaves all of them as they were.
    /// </summary>
    public static class ThemeWriter
    {
        public static IReadOnlyList<ThemeTextFile> Write (string checkoutFolder)
        {
            AJutTheme theme = WinUI3ThemeReader.Read(checkoutFolder);
            return AJutUXThemeWriter.Write(theme, checkoutFolder)
                .Concat(WpfThemeWriter.Write(theme, checkoutFolder))
                .Concat(AndroidThemeWriter.Write(theme, checkoutFolder))
                .ToList();
        }
    }
}
