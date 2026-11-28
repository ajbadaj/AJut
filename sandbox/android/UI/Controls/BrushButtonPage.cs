namespace AJutShowRoomAndroid
{
    using System;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The buttons demo: the AJut button family (AJutButton, AJutToggleButton and AJutRepeatButton, with the accent, ghost,
    /// symbol colors and custom shapes), the obsolete buttons kept for compatibility, and AutoBrushBorder. The page keeps
    /// the BrushButton name it has always had. The repeat button counts its clicks, so holding it shows the repeats.
    /// </summary>
    public sealed class BrushButtonPage : ShowroomPage
    {
        private AJutRepeatButton? m_repeatButton;
        private TextView? m_repeatCount;
        private int m_clicks;

        public override string Title => "BrushButton";

        public override int LayoutId => Resource.Layout.demo_brush_button;

        public override int MarkupSourceId => Resource.Raw.demo_brush_button_source;

        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            m_repeatCount = root.FindViewById<TextView>(Resource.Id.demo_repeat_count)!;
            m_repeatButton = root.FindViewById<AJutRepeatButton>(Resource.Id.demo_repeat_button)!;
            m_repeatButton.Click += this.OnRepeatButtonClick;
        }

        public override void Unbind ()
        {
            if (m_repeatButton != null)
            {
                m_repeatButton.Click -= this.OnRepeatButtonClick;
                m_repeatButton = null;
            }

            m_repeatCount = null;
        }

        private void OnRepeatButtonClick (object? sender, EventArgs e)
        {
            ++m_clicks;
            if (m_repeatCount != null)
            {
                m_repeatCount.Text = $"Clicks: {m_clicks}";
            }
        }
    }
}
