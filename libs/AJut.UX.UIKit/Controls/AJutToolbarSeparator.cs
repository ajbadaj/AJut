namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Theming;
    using CoreGraphics;
    using ObjCRuntime;
    using UIKit;

    /// <summary>
    /// A line between groups of items on an <see cref="AJutToolbar"/>, across the bar: upright in a horizontal bar, flat in
    /// a vertical one. It shows only between two items on the bar, never leading, trailing or beside another, and divides
    /// groups in the overflow menu the same way. The line is MobileLook.AJutToolbar's separator key: the common border with
    /// the AJut theme loaded, and UIKit's separator color without it.
    /// </summary>
    public class AJutToolbarSeparator : UIView, IAJutToolbarItem
    {
        private WeakReference<AJutToolbar> m_toolbar;
        private UILayoutConstraintAxis m_barOrientation = UILayoutConstraintAxis.Horizontal;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AJutToolbarSeparator () : base(CGRect.Empty)
        {
            this.Setup();
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native view.</summary>
        protected AJutToolbarSeparator (NativeHandle handle) : base(handle)
        {
            this.Setup();
        }

        private void Setup ()
        {
            this.BackgroundColor = UIColor.Clear;
            this.Opaque = false;
            this.UserInteractionEnabled = false;

            // The bar sizes the separator by frame, and the line is drawn to fit it
            this.ContentMode = UIViewContentMode.Redraw;
        }

        // ===========[ Properties ]===================================
        public override CGSize IntrinsicContentSize
        {
            get
            {
                double along = MobileLook.AJutToolbar.SeparatorThickness + (2.0 * MobileLook.AJutToolbar.SeparatorAlongMargin);
                double across = MobileLook.AJutToolbar.SeparatorThickness + (2.0 * MobileLook.AJutToolbar.SeparatorAcrossMargin);
                return m_barOrientation == UILayoutConstraintAxis.Horizontal
                    ? new CGSize((nfloat)along, (nfloat)across)
                    : new CGSize((nfloat)across, (nfloat)along);
            }
        }

        /// <summary>The bar leaves an item the app hides off both the bar and its menu, and an item it has hidden is not its subview, so hiding is passed on to it here</summary>
        public override bool Hidden
        {
            get => base.Hidden;
            set
            {
                base.Hidden = value;
                AJutToolbar toolbar = ((IAJutToolbarItem)this).Toolbar;
                if (toolbar != null)
                {
                    toolbar.InvalidateIntrinsicContentSize();
                    toolbar.SetNeedsLayout();
                }
            }
        }

        // Held weakly: the separator is the bar's subview, so a strong reference back would be a cycle the GC never breaks
        AJutToolbar IAJutToolbarItem.Toolbar
        {
            get => (m_toolbar != null) && m_toolbar.TryGetTarget(out AJutToolbar toolbar) ? toolbar : null;
            set => m_toolbar = (value != null) ? new WeakReference<AJutToolbar>(value) : null;
        }

        int IAJutToolbarItem.Priority => 0;

        bool IAJutToolbarItem.IsSeparator => true;

        // A separator has no small look
        bool IAJutToolbarItem.IsSmall
        {
            get => false;
            set { }
        }

        // A separator has no icon, and nothing beside a line to line up
        bool IAJutToolbarItem.HasIcon => false;

        bool IAJutToolbarItem.ReservesIconSlot
        {
            set { }
        }

        // A separator's size is its own line and margins, and it has no label to shrink
        double IAJutToolbarItem.MinItemSize
        {
            set { }
        }

        eToolbarLabelOnlyShrinkEffect IAJutToolbarItem.LabelOnlyShrinkEffect
        {
            set { }
        }

        // ===========[ Public Interface Methods ]===================================
        AJutToolbarItemSizes IAJutToolbarItem.MeasureSizes ()
        {
            CGSize size = this.IntrinsicContentSize;
            return new AJutToolbarItemSizes((double)size.Width, (double)size.Width, (double)size.Height);
        }

        /// <summary>Runs the line across a bar of this orientation</summary>
        internal void SetBarOrientation (UILayoutConstraintAxis barOrientation)
        {
            if (m_barOrientation != barOrientation)
            {
                m_barOrientation = barOrientation;
                this.InvalidateIntrinsicContentSize();
                this.SetNeedsDisplay();
            }
        }

        // The line runs across the middle, inset from the bar's edges by the across margin. The color is dynamic, and UIKit
        //  draws a view that draws itself again when the appearance changes.
        public override void Draw (CGRect rect)
        {
            double thickness = MobileLook.AJutToolbar.SeparatorThickness;
            double acrossMargin = MobileLook.AJutToolbar.SeparatorAcrossMargin;
            CGRect bounds = this.Bounds;
            CGRect line = m_barOrientation == UILayoutConstraintAxis.Horizontal
                ? new CGRect(((double)bounds.Width - thickness) / 2.0, acrossMargin, thickness, Math.Max(0.0, (double)bounds.Height - (2.0 * acrossMargin)))
                : new CGRect(acrossMargin, ((double)bounds.Height - thickness) / 2.0, Math.Max(0.0, (double)bounds.Width - (2.0 * acrossMargin)), thickness);

            (ThemedColors.Get(MobileLook.AJutToolbar.Separator) ?? UIColor.Separator).SetFill();
            UIGraphics.RectFill(line);
        }
    }
}
