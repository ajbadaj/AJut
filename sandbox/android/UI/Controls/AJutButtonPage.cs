namespace AJutShowRoomAndroid
{
    using System;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The AJutButton page: the AJut button family (AJutButton, AJutToggleButton, AJutRepeatButton and PopupMenuButton,
    /// with ghost, symbol colors, custom shapes and the accent), and last the deprecated buttons kept for existing
    /// layouts. The repeat button counts its clicks, so holding it shows the repeats.
    /// </summary>
    public sealed class AJutButtonPage : ShowroomPage
    {
        private AJutRepeatButton? m_repeatButton;
        private TextView? m_repeatCount;
        private int m_clicks;

        public override string Title => "AJutButton";

        public override int LayoutId => Resource.Layout.demo_ajut_button;

        public override int MarkupSourceId => Resource.Raw.demo_ajut_button_source;

        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            m_repeatCount = root.FindViewById<TextView>(Resource.Id.demo_repeat_count)!;
            m_repeatButton = root.FindViewById<AJutRepeatButton>(Resource.Id.demo_repeat_button)!;
            m_repeatButton.Click += this.OnRepeatButtonClick;

            // A layout cannot declare a menu's items, so the two menu buttons get theirs here
            foreach (int menuId in new[] { Resource.Id.demo_menu_button, Resource.Id.demo_ghost_menu_button })
            {
                var menu = root.FindViewById<PopupMenuButton>(menuId)!;
                menu.MenuItems.Add(new PopupMenuItem("First"));
                menu.MenuItems.Add(new PopupMenuItem("Second"));
            }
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
