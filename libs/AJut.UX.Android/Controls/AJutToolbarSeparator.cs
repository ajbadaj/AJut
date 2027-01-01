namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Graphics;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// A line between groups of items on an <see cref="AJutToolbar"/>, across the bar: upright in a horizontal bar, flat in
    /// a vertical one. It shows only between two items on the bar, never leading, trailing or beside another, and divides
    /// groups in the overflow menu the same way.
    /// </summary>
    [Register("ajut.ux.controls.AJutToolbarSeparator")]
    public class AJutToolbarSeparator : View, IAJutToolbarItem
    {
        // Unthemed, WPF's unthemed separator gray, and the AJut button's dark border in a dark UI
        private static readonly ThemedColor kLine = ThemedColor.FromArgb(MobileLook.AJutToolbar.Separator, 0xFFC8C8C8, 0xFF3F3F3F);

        private readonly Paint m_paint = new Paint();
        private Orientation m_barOrientation = Orientation.Horizontal;
        private AJutToolbar? m_toolbar;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarSeparator (Context context) : base(context)
        {
            this.Initialize();
        }

        public AJutToolbarSeparator (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize();
        }

        public AJutToolbarSeparator (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize();
        }

        /// <summary>Used by the Android runtime to wrap a Java instance that already exists</summary>
        protected AJutToolbarSeparator (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        // ===========[ Properties ]===================================
        // The bar leaves an item the app makes Gone off both the bar and its menu, so it lays out again for a change. An item
        //  it has hidden is not its child and is in no window, and Android calls OnVisibilityChanged only on a view that is
        //  in one, so the change is passed on from here.
        public override ViewStates Visibility
        {
            get => base.Visibility;
            set
            {
                bool isChange = base.Visibility != value;
                base.Visibility = value;
                if (isChange)
                {
                    m_toolbar?.RequestLayout();
                }
            }
        }

        AJutToolbar? IAJutToolbarItem.Toolbar
        {
            get => m_toolbar;
            set => m_toolbar = value;
        }

        int IAJutToolbarItem.Priority => 0;

        bool IAJutToolbarItem.IsSeparator => true;
        bool IAJutToolbarItem.HasIcon => false;

        bool IAJutToolbarItem.KeepsIconSlot
        {
            get => false;
            set { }
        }

        // A separator's size is its own line and margins, and it has no label to shrink
        int IAJutToolbarItem.MinItemSize
        {
            set { }
        }

        eToolbarLabelOnlyShrinkEffect IAJutToolbarItem.LabelOnlyShrinkEffect
        {
            set { }
        }

        // A separator has no small look
        bool IAJutToolbarItem.IsSmall
        {
            get => false;
            set { }
        }

        bool IAJutToolbarItem.IsLabelShrunk => false;

        private float Density => this.Resources?.DisplayMetrics?.Density ?? 1f;

        // ===========[ Public Interface Methods ]===================================
        AJutToolbarItemSizes IAJutToolbarItem.MeasureSizes ()
        {
            int unlimited = MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified);
            this.Measure(unlimited, unlimited);
            return new AJutToolbarItemSizes(this.MeasuredWidth, this.MeasuredWidth, this.MeasuredHeight);
        }

        /// <summary>Runs the line across a bar of this orientation</summary>
        internal void SetBarOrientation (Orientation barOrientation)
        {
            if (m_barOrientation != barOrientation)
            {
                m_barOrientation = barOrientation;
                this.RequestLayout();
                this.Invalidate();
            }
        }

        // Along the bar, the line and the space either side of it; across, the space either side of a line that stretches
        //  to whatever the bar gives it
        protected override void OnMeasure (int widthMeasureSpec, int heightMeasureSpec)
        {
            float density = this.Density;
            int along = (int)Math.Round((MobileLook.AJutToolbar.SeparatorThickness + (2f * MobileLook.AJutToolbar.SeparatorAlongMargin)) * density);
            int across = (int)Math.Round((MobileLook.AJutToolbar.SeparatorThickness + (2f * MobileLook.AJutToolbar.SeparatorAcrossMargin)) * density);
            bool isHorizontalBar = m_barOrientation == Orientation.Horizontal;
            this.SetMeasuredDimension(
                ResolveSize(isHorizontalBar ? along : across, widthMeasureSpec),
                ResolveSize(isHorizontalBar ? across : along, heightMeasureSpec)
            );
        }

        protected override void OnDraw (Canvas canvas)
        {
            base.OnDraw(canvas);
            float density = this.Density;
            float thickness = Math.Max(1f, MobileLook.AJutToolbar.SeparatorThickness * density);
            float acrossMargin = MobileLook.AJutToolbar.SeparatorAcrossMargin * density;
            m_paint.Color = ThemeColors.Resolve(this.Context!, kLine).ToAndroidColor();
            if (m_barOrientation == Orientation.Horizontal)
            {
                float left = (this.Width - thickness) / 2f;
                canvas.DrawRect(left, acrossMargin, left + thickness, this.Height - acrossMargin, m_paint);
            }
            else
            {
                float top = (this.Height - thickness) / 2f;
                canvas.DrawRect(acrossMargin, top, this.Width - acrossMargin, top + thickness, m_paint);
            }
        }

        // A night mode switch the activity handles itself reaches the view here instead of recreating it, and the line's
        //  color depends on night mode, so draw again
        protected override void OnConfigurationChanged (Android.Content.Res.Configuration? newConfig)
        {
            base.OnConfigurationChanged(newConfig);
            this.Invalidate();
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize ()
        {
            this.Focusable = false;
        }
    }
}
