namespace AJut.UX.Controls
{
    using System.Windows.Media;

    /// <summary>The resolved brushes an AJut button paints for one interaction state. Any may be null (no paint).</summary>
    internal readonly record struct ManagedSurfaceBrushes (Brush Background, Brush Foreground, Brush Border);
}
