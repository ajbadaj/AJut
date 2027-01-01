namespace AJut.UX.WinUI3.Tests
{
    using System;

    /// <summary>
    /// Every PropertyGrid the tests make, made once on one XAML thread. A control's dependency properties belong to the thread
    /// that first made one, and their change callbacks do nothing for a grid made on a later test's thread.
    /// </summary>
    internal static class PropertyGridTestGrids
    {
        private static readonly Lazy<Outcomes> g_outcomes = new Lazy<Outcomes>(() => XamlTestThread.Run(
            () => new Outcomes(PropertyGridSourceTests.MakeGrids(), PropertyGridRowMenuTests.OpenMenusOnAGrid())
        ));

        public static PropertyGridSourceTests.Outcomes Sources => g_outcomes.Value.Sources;
        public static PropertyGridRowMenuTests.GridOutcome RowMenus => g_outcomes.Value.RowMenus;

        private sealed record Outcomes (PropertyGridSourceTests.Outcomes Sources, PropertyGridRowMenuTests.GridOutcome RowMenus);
    }
}
