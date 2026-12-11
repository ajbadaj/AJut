namespace AJutShowRoomAndroid
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The AJutToolbar demo: a horizontal bar of buttons, toggles, a drop down and separators, narrowed by a slider, and a
    /// vertical bar sized by two, each with a switch for how its label-only item shrinks, and a line saying what was picked
    /// and what each bar has hidden.
    /// </summary>
    public sealed class AJutToolbarPage : ShowroomPage
    {
        private const int kFullProgress = 100;

        // The zoom the repeat buttons step, in percent: each click is one step, kept between the smallest and largest
        private const int kZoomStep = 10;
        private const int kSmallestZoom = 10;
        private const int kLargestZoom = 800;
        private const int kStartingZoom = 100;

        private readonly List<AJutToolbarButton> m_buttons = new List<AJutToolbarButton>();
        private readonly List<AJutToolbarToggleButton> m_toggles = new List<AJutToolbarToggleButton>();
        private readonly List<PopupMenuItem> m_insertItems = new List<PopupMenuItem>();
        private AJutToolbar? m_toolbar;
        private AJutToolbar? m_verticalToolbar;
        private View? m_toolbarHost;
        private View? m_verticalHost;
        private SeekBar? m_width;
        private SeekBar? m_verticalWidth;
        private SeekBar? m_verticalHeight;
        private EnumToggleStrip? m_labelOnlyShrink;
        private EnumToggleStrip? m_verticalLabelOnlyShrink;
        private TextView? m_value;
        private TextView? m_zoom;
        private AJutToolbarRepeatButton? m_zoomIn;
        private AJutToolbarRepeatButton? m_zoomOut;
        private AJutToolbarButton? m_zoomReset;
        private int m_zoomPercent = kStartingZoom;

        // Each bar's SmallestSize when its slider last sized it
        private int m_appliedSmallestWidth;
        private int m_appliedVerticalSmallestWidth;
        private int m_appliedVerticalSmallestHeight;

        public override string Title => "AJutToolbar";

        public override int LayoutId => Resource.Layout.demo_ajut_toolbar;

        public override int MarkupSourceId => Resource.Raw.demo_ajut_toolbar_source;

        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            m_value = root.FindViewById<TextView>(Resource.Id.demo_toolbar_value)!;
            m_toolbar = root.FindViewById<AJutToolbar>(Resource.Id.demo_toolbar)!;
            m_verticalToolbar = root.FindViewById<AJutToolbar>(Resource.Id.demo_toolbar_vertical)!;
            m_verticalHost = root.FindViewById(Resource.Id.demo_toolbar_vertical_host)!;
            m_width = root.FindViewById<SeekBar>(Resource.Id.demo_toolbar_width)!;
            m_verticalWidth = root.FindViewById<SeekBar>(Resource.Id.demo_toolbar_vertical_width)!;
            m_verticalHeight = root.FindViewById<SeekBar>(Resource.Id.demo_toolbar_vertical_height)!;

            // The drop down's items are added in code, as PopupMenuItems
            var insert = root.FindViewById<AJutToolbarDropDownButton>(Resource.Id.demo_toolbar_insert)!;
            foreach (string text in new[] { "Table", "Image", "Link" })
            {
                var item = new PopupMenuItem(text);
                item.Click += this.OnInsertItemClick;
                m_insertItems.Add(item);
                insert.MenuItems.Add(item);
            }

            foreach (AJutToolbar toolbar in new[] { m_toolbar, m_verticalToolbar })
            {
                toolbar.HiddenItemsChanged += this.OnHiddenItemsChanged;
                m_buttons.AddRange(toolbar.Items.OfType<AJutToolbarButton>());
                m_toggles.AddRange(toolbar.Items.OfType<AJutToolbarToggleButton>());
            }

            foreach (AJutToolbarButton button in m_buttons)
            {
                button.Click += this.OnButtonClick;
            }

            foreach (AJutToolbarToggleButton toggle in m_toggles)
            {
                toggle.CheckedChange += this.OnToggleCheckedChange;
            }

            // Zoom in and Zoom out are repeat buttons, so holding one keeps stepping the zoom
            m_zoom = root.FindViewById<TextView>(Resource.Id.demo_toolbar_zoom)!;
            m_zoomIn = root.FindViewById<AJutToolbarRepeatButton>(Resource.Id.demo_toolbar_zoom_in)!;
            m_zoomOut = root.FindViewById<AJutToolbarRepeatButton>(Resource.Id.demo_toolbar_zoom_out)!;
            m_zoomReset = root.FindViewById<AJutToolbarButton>(Resource.Id.demo_toolbar_zoom_reset)!;
            m_zoomIn.Click += this.OnZoomInClick;
            m_zoomOut.Click += this.OnZoomOutClick;
            m_zoomReset.Click += this.OnZoomResetClick;

            m_width.ProgressChanged += this.OnWidthChanged;
            m_verticalWidth.ProgressChanged += this.OnVerticalSizeChanged;
            m_verticalHeight.ProgressChanged += this.OnVerticalSizeChanged;

            // Each switch starts at its bar's own setting, whose type picks the switch's options
            m_labelOnlyShrink = root.FindViewById<EnumToggleStrip>(Resource.Id.demo_toolbar_label_only_shrink)!;
            m_verticalLabelOnlyShrink = root.FindViewById<EnumToggleStrip>(Resource.Id.demo_toolbar_vertical_label_only_shrink)!;
            m_labelOnlyShrink.SelectedItem = m_toolbar.LabelOnlyShrinkEffect;
            m_verticalLabelOnlyShrink.SelectedItem = m_verticalToolbar.LabelOnlyShrinkEffect;
            m_labelOnlyShrink.SelectedItemChanged += this.OnLabelOnlyShrinkChanged;
            m_verticalLabelOnlyShrink.SelectedItemChanged += this.OnLabelOnlyShrinkChanged;

            // The sliders size the bars as a share of what holds them, which is only known once that has been laid out
            m_toolbarHost = m_toolbar.Parent as View;
            if (m_toolbarHost != null)
            {
                m_toolbarHost.LayoutChange += this.OnToolbarHostLayoutChange;
            }

            m_verticalHost.LayoutChange += this.OnVerticalHostLayoutChange;
            m_toolbar.LayoutChange += this.OnToolbarLayoutChange;
            m_verticalToolbar.LayoutChange += this.OnVerticalToolbarLayoutChange;
        }

        public override void Unbind ()
        {
            foreach (PopupMenuItem item in m_insertItems)
            {
                item.Click -= this.OnInsertItemClick;
            }

            foreach (AJutToolbarButton button in m_buttons)
            {
                button.Click -= this.OnButtonClick;
            }

            foreach (AJutToolbarToggleButton toggle in m_toggles)
            {
                toggle.CheckedChange -= this.OnToggleCheckedChange;
            }

            if (m_zoomIn != null)
            {
                m_zoomIn.Click -= this.OnZoomInClick;
            }

            if (m_zoomOut != null)
            {
                m_zoomOut.Click -= this.OnZoomOutClick;
            }

            if (m_zoomReset != null)
            {
                m_zoomReset.Click -= this.OnZoomResetClick;
            }

            foreach (AJutToolbar? toolbar in new[] { m_toolbar, m_verticalToolbar })
            {
                if (toolbar != null)
                {
                    toolbar.HiddenItemsChanged -= this.OnHiddenItemsChanged;
                }
            }

            if (m_toolbar != null)
            {
                m_toolbar.LayoutChange -= this.OnToolbarLayoutChange;
            }

            if (m_verticalToolbar != null)
            {
                m_verticalToolbar.LayoutChange -= this.OnVerticalToolbarLayoutChange;
            }

            if (m_width != null)
            {
                m_width.ProgressChanged -= this.OnWidthChanged;
            }

            if (m_verticalWidth != null)
            {
                m_verticalWidth.ProgressChanged -= this.OnVerticalSizeChanged;
            }

            if (m_verticalHeight != null)
            {
                m_verticalHeight.ProgressChanged -= this.OnVerticalSizeChanged;
            }

            foreach (EnumToggleStrip? strip in new[] { m_labelOnlyShrink, m_verticalLabelOnlyShrink })
            {
                if (strip != null)
                {
                    strip.SelectedItemChanged -= this.OnLabelOnlyShrinkChanged;
                }
            }

            if (m_toolbarHost != null)
            {
                m_toolbarHost.LayoutChange -= this.OnToolbarHostLayoutChange;
            }

            if (m_verticalHost != null)
            {
                m_verticalHost.LayoutChange -= this.OnVerticalHostLayoutChange;
            }

            m_insertItems.Clear();
            m_buttons.Clear();
            m_toggles.Clear();
            m_toolbar = null;
            m_verticalToolbar = null;
            m_toolbarHost = null;
            m_verticalHost = null;
            m_width = null;
            m_verticalWidth = null;
            m_verticalHeight = null;
            m_labelOnlyShrink = null;
            m_verticalLabelOnlyShrink = null;
            m_value = null;
            m_zoom = null;
            m_zoomIn = null;
            m_zoomOut = null;
            m_zoomReset = null;
        }

        private void OnButtonClick (object? sender, EventArgs e)
        {
            this.ShowValue($"Picked {((AJutToolbarButton)sender!).Label}.");
        }

        private void OnToggleCheckedChange (object? sender, CompoundButton.CheckedChangeEventArgs e)
        {
            this.ShowValue($"{((AJutToolbarToggleButton)sender!).Label} is {(e.IsChecked ? "on" : "off")}.");
        }

        private void OnZoomInClick (object? sender, EventArgs e) => this.ShowZoom(Math.Min(kLargestZoom, m_zoomPercent + kZoomStep));

        private void OnZoomOutClick (object? sender, EventArgs e) => this.ShowZoom(Math.Max(kSmallestZoom, m_zoomPercent - kZoomStep));

        private void OnZoomResetClick (object? sender, EventArgs e) => this.ShowZoom(kStartingZoom);

        private void ShowZoom (int percent)
        {
            m_zoomPercent = percent;
            if (m_zoom != null)
            {
                m_zoom.Text = $"Zoom: {percent}%";
            }
        }

        private void OnInsertItemClick (object? sender, EventArgs e)
        {
            this.ShowValue($"Inserted a {((PopupMenuItem)sender!).Text}.");
        }

        private void OnHiddenItemsChanged (object? sender, EventArgs e)
        {
            var toolbar = (AJutToolbar)sender!;
            string which = ReferenceEquals(toolbar, m_verticalToolbar) ? "The vertical bar" : "The bar";
            this.ShowValue(toolbar.HiddenItems.Count == 0 ? $"{which} hides nothing." : $"{which} hides {toolbar.HiddenItems.Count}.");
        }

        // The first switch sets the horizontal bar, the second the vertical one
        private void OnLabelOnlyShrinkChanged (object? sender, EventArgs<object?> e)
        {
            AJutToolbar? toolbar = ReferenceEquals(sender, m_verticalLabelOnlyShrink) ? m_verticalToolbar : m_toolbar;
            if ((toolbar != null) && (e.Value is eToolbarLabelOnlyShrinkEffect effect))
            {
                toolbar.LabelOnlyShrinkEffect = effect;
            }
        }

        private void OnWidthChanged (object? sender, SeekBar.ProgressChangedEventArgs e) => this.ApplyToolbarWidth();

        private void OnVerticalSizeChanged (object? sender, SeekBar.ProgressChangedEventArgs e) => this.ApplyVerticalSize();

        // A theme switch recreates the activity, and each slider then restores its position before anything is laid out,
        //  when a share of the bar's host is a share of nothing. So a size is applied again once the host has its own.
        private void OnToolbarHostLayoutChange (object? sender, View.LayoutChangeEventArgs e)
        {
            if ((e.Right - e.Left) != (e.OldRight - e.OldLeft))
            {
                this.ApplyToolbarWidth();
            }
        }

        private void OnVerticalHostLayoutChange (object? sender, View.LayoutChangeEventArgs e)
        {
            if (((e.Right - e.Left) != (e.OldRight - e.OldLeft)) || ((e.Bottom - e.Top) != (e.OldBottom - e.OldTop)))
            {
                this.ApplyVerticalSize();
            }
        }

        // A bar's smallest size changes with its settings (the label only shrink switch, for one), and the sliders run from
        //  it, so a bar that comes out of a layout with a new one is sized again
        private void OnToolbarLayoutChange (object? sender, View.LayoutChangeEventArgs e)
        {
            if ((m_toolbar != null) && (m_toolbar.SmallestSize.Width != m_appliedSmallestWidth))
            {
                this.ApplyToolbarWidth();
            }
        }

        private void OnVerticalToolbarLayoutChange (object? sender, View.LayoutChangeEventArgs e)
        {
            if ((m_verticalToolbar != null)
                && ((m_verticalToolbar.SmallestSize.Width != m_appliedVerticalSmallestWidth)
                    || (m_verticalToolbar.SmallestSize.Height != m_appliedVerticalSmallestHeight)))
            {
                this.ApplyVerticalSize();
            }
        }

        // Full is the width the layout gives the bar, and the slider's least is the bar's SmallestSize, so it never asks
        //  for less than the bar can be. Until the host is laid out it has no width to share, and its layout applies this.
        private void ApplyToolbarWidth ()
        {
            if ((m_toolbarHost == null)
                || (m_toolbar?.LayoutParameters == null)
                || (m_width == null)
                || (m_toolbarHost.Width == 0))
            {
                return;
            }

            int available = m_toolbarHost.Width - m_toolbarHost.PaddingLeft - m_toolbarHost.PaddingRight;
            m_appliedSmallestWidth = m_toolbar.SmallestSize.Width;
            m_toolbar.LayoutParameters.Width = m_width.Progress >= kFullProgress
                ? ViewGroup.LayoutParams.MatchParent
                : Between(m_appliedSmallestWidth, available, m_width.Progress);
            m_toolbar.RequestLayout();
        }

        // Full is the bar's own size, and anything less runs from its SmallestSize up to the area it sits in, once that
        //  area is laid out
        private void ApplyVerticalSize ()
        {
            if ((m_verticalToolbar?.LayoutParameters == null)
                || (m_verticalHost == null)
                || (m_verticalWidth == null)
                || (m_verticalHeight == null)
                || (m_verticalHost.Width == 0))
            {
                return;
            }

            m_appliedVerticalSmallestWidth = m_verticalToolbar.SmallestSize.Width;
            m_appliedVerticalSmallestHeight = m_verticalToolbar.SmallestSize.Height;
            m_verticalToolbar.LayoutParameters.Width = _Size(m_verticalWidth.Progress, m_appliedVerticalSmallestWidth, m_verticalHost.Width);
            m_verticalToolbar.LayoutParameters.Height = _Size(m_verticalHeight.Progress, m_appliedVerticalSmallestHeight, m_verticalHost.Height);
            m_verticalToolbar.RequestLayout();

            static int _Size (int progress, int smallest, int full)
            {
                return progress >= kFullProgress
                    ? ViewGroup.LayoutParams.WrapContent
                    : Between(smallest, full, progress);
            }
        }

        // A slider's progress as a size: the bar's smallest at none, and full at all of it
        private static int Between (int smallest, int full, int progress)
        {
            int least = Math.Min(smallest, full);
            return least + ((full - least) * progress / kFullProgress);
        }

        private void ShowValue (string text)
        {
            if (m_value != null)
            {
                m_value.Text = text;
            }
        }
    }
}
