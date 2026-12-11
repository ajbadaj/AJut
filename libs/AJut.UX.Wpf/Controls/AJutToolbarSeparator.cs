namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;

    /// <summary>
    /// A line between groups of items on an <see cref="AJutToolbar"/>, across the bar. It shows only between two items on
    /// the bar, never leading, trailing or beside another, and divides groups in the overflow menu the same way.
    /// </summary>
    [TemplatePart(Name = kUprightLinePart, Type = typeof(UIElement))]
    [TemplatePart(Name = kFlatLinePart, Type = typeof(UIElement))]
    public class AJutToolbarSeparator : Control, IAJutToolbarItem
    {
        private const string kUprightLinePart = "PART_UprightLine";
        private const string kFlatLinePart = "PART_FlatLine";

        private readonly AJutToolbarItemCore m_toolbarCore;
        private Orientation m_barOrientation = Orientation.Horizontal;

        // ===========[ Setup/Construction/Teardown ]===================================
        static AJutToolbarSeparator ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(AJutToolbarSeparator), new FrameworkPropertyMetadata(typeof(AJutToolbarSeparator)));
            FocusableProperty.OverrideMetadata(typeof(AJutToolbarSeparator), new FrameworkPropertyMetadata(false));
        }

        public AJutToolbarSeparator ()
        {
            m_toolbarCore = new AJutToolbarItemCore(this);
        }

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
        public override void OnApplyTemplate ()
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

        protected override void OnPropertyChanged (DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == VisibilityProperty)
            {
                m_toolbarCore.NotifyLayoutChanged();
            }
        }

        // ===========[ Helper Methods ]===================================
        // The line is picked on the template's parts directly, as the items pick their look (see AJutToolbarItemCore.ShowLook),
        //  so it is in place before the bar next measures
        private void ShowCurrentLook ()
        {
            bool isHorizontalBar = m_barOrientation == Orientation.Horizontal;
            AJutToolbarItemCore.SetPartShown(this, kUprightLinePart, isHorizontalBar);
            AJutToolbarItemCore.SetPartShown(this, kFlatLinePart, !isHorizontalBar);
        }
    }
}
