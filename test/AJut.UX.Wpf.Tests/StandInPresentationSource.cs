namespace AJut.UX.Tests
{
    using System.Windows;
    using System.Windows.Media;

    /// <summary>A KeyEventArgs needs a presentation source to say where the key came from, though nothing in these tests reads it</summary>
    internal sealed class StandInPresentationSource : PresentationSource
    {
        public override Visual RootVisual { get; set; }

        public override bool IsDisposed => false;

        protected override CompositionTarget GetCompositionTargetCore () => null;
    }
}
