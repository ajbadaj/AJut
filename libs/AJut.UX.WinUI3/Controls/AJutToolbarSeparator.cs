namespace AJut.UX.Controls
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// A line between groups of items on an <see cref="AJutToolbar"/>, across the bar. It shows only between two items on
    /// the bar, never leading, trailing or beside another, and divides groups in the overflow menu the same way.
    /// </summary>
    public class AJutToolbarSeparator : Control, IAJutToolbarItem
    {
        private const string kAcrossHorizontalBarState = "AcrossHorizontalBar";
        private const string kAcrossVerticalBarState = "AcrossVerticalBar";

        private readonly AJutToolbarItemCore m_toolbarCore;
        private Orientation m_barOrientation = Orientation.Horizontal;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarSeparator ()
        {
            this.DefaultStyleKey = typeof(AJutToolbarSeparator);
            m_toolbarCore = new AJutToolbarItemCore(this);

            // Its own property, so the callback lives exactly as long as the separator and needs no unregister
            this.RegisterPropertyChangedCallback(VisibilityProperty, this.OnVisibilityChanged);
        }

        private void OnVisibilityChanged (DependencyObject sender, DependencyProperty property) => m_toolbarCore.NotifyLayoutChanged();

        // ===========[ Properties ]===================================
        AJutToolbarItemCore IAJutToolbarItem.ToolbarItemCore => m_toolbarCore;
        int IAJutToolbarItem.Priority => 0;
        bool IAJutToolbarItem.IsSeparator => true;
        bool IAJutToolbarItem.HasIcon => false;

        // A separator has no small look
        bool IAJutToolbarItem.IsSmall
        {
            get => false;
            set { }
        }

        // ===========[ Public Interface Methods ]===================================
        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();
            this.ShowCurrentLook();
        }

        void IAJutToolbarItem.ShowLook (bool isSmall, bool isForMeasure) { }

        void IAJutToolbarItem.MeasureShrunkLabel () { }

        /// <summary>Runs the line across a bar of this orientation</summary>
        internal void SetBarOrientation (Orientation barOrientation)
        {
            m_barOrientation = barOrientation;
            this.ShowCurrentLook();
        }

        // ===========[ Helper Methods ]===================================
        private void ShowCurrentLook ()
        {
            string state = m_barOrientation == Orientation.Horizontal ? kAcrossHorizontalBarState : kAcrossVerticalBarState;
            VisualStateManager.GoToState(this, state, false);
        }
    }
}
