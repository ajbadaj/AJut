namespace AJutShowRoomAndroid
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The AJutToolbar demo: a horizontal bar of buttons, toggles, a drop down and separators, narrowed by a slider, and a
    /// vertical bar sized by two, with a line saying what was picked and what each bar has hidden.
    /// </summary>
    public sealed class AJutToolbarPage : ShowroomPage
    {
        private const int kFullProgress = 100;
        private const int kSmallestProgress = 5;

        private readonly List<AJutToolbarButton> m_buttons = new List<AJutToolbarButton>();
        private readonly List<AJutToolbarToggleButton> m_toggles = new List<AJutToolbarToggleButton>();
        private readonly List<PopupMenuItem> m_insertItems = new List<PopupMenuItem>();
        private AJutToolbar? m_toolbar;
        private AJutToolbar? m_verticalToolbar;
        private View? m_verticalHost;
        private SeekBar? m_width;
        private SeekBar? m_verticalWidth;
        private SeekBar? m_verticalHeight;
        private TextView? m_value;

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

            m_width.ProgressChanged += this.OnWidthChanged;
            m_verticalWidth.ProgressChanged += this.OnVerticalSizeChanged;
            m_verticalHeight.ProgressChanged += this.OnVerticalSizeChanged;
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

            foreach (AJutToolbar? toolbar in new[] { m_toolbar, m_verticalToolbar })
            {
                if (toolbar != null)
                {
                    toolbar.HiddenItemsChanged -= this.OnHiddenItemsChanged;
                }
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

            m_insertItems.Clear();
            m_buttons.Clear();
            m_toggles.Clear();
            m_toolbar = null;
            m_verticalToolbar = null;
            m_verticalHost = null;
            m_width = null;
            m_verticalWidth = null;
            m_verticalHeight = null;
            m_value = null;
        }

        private void OnButtonClick (object? sender, EventArgs e)
        {
            this.ShowValue($"Picked {((AJutToolbarButton)sender!).Label}.");
        }

        private void OnToggleCheckedChange (object? sender, CompoundButton.CheckedChangeEventArgs e)
        {
            this.ShowValue($"{((AJutToolbarToggleButton)sender!).Label} is {(e.IsChecked ? "on" : "off")}.");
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

        // Full is the width the layout gives the bar; anything less is that share of it
        private void OnWidthChanged (object? sender, SeekBar.ProgressChangedEventArgs e)
        {
            if ((m_toolbar?.Parent is not View parent) || (m_toolbar.LayoutParameters == null))
            {
                return;
            }

            int available = parent.Width - parent.PaddingLeft - parent.PaddingRight;
            m_toolbar.LayoutParameters.Width = e.Progress >= kFullProgress
                ? ViewGroup.LayoutParams.MatchParent
                : available * Math.Max(kSmallestProgress, e.Progress) / kFullProgress;
            m_toolbar.RequestLayout();
        }

        // Full is the bar's own size; anything less is that share of the area it sits in
        private void OnVerticalSizeChanged (object? sender, SeekBar.ProgressChangedEventArgs e)
        {
            if ((m_verticalToolbar?.LayoutParameters == null) || (m_verticalHost == null) || (m_verticalWidth == null) || (m_verticalHeight == null))
            {
                return;
            }

            m_verticalToolbar.LayoutParameters.Width = _Share(m_verticalWidth.Progress, m_verticalHost.Width);
            m_verticalToolbar.LayoutParameters.Height = _Share(m_verticalHeight.Progress, m_verticalHost.Height);
            m_verticalToolbar.RequestLayout();

            static int _Share (int progress, int full)
            {
                return progress >= kFullProgress
                    ? ViewGroup.LayoutParams.WrapContent
                    : full * Math.Max(kSmallestProgress, progress) / kFullProgress;
            }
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
