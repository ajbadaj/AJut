namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml.Media;

    /// <summary>The resolved brushes an AJut button paints for one look state. Any may be null (no paint).</summary>
    internal readonly record struct ManagedSurfaceBrushes (Brush Background, Brush Foreground, Brush Border);
}
