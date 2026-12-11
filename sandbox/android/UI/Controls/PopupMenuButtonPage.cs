namespace AJutShowRoomAndroid
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Android.Views;
    using Android.Widget;

    /// <summary>The PopupMenuButton demo: a menu of plain, checkable, disabled and submenu items, some with icons, and a line saying what was picked.</summary>
    public sealed class PopupMenuButtonPage : ShowroomPage
    {
        private const string kOpenIcon = "M1,4 L6,4 L8,6 L15,6 L15,13 L1,13 Z";
        private const string kSaveIcon = "M2,2 L12,2 L14,4 L14,14 L2,14 Z M5,2 L5,6 L11,6 L11,2 Z";
        private const string kDeleteIcon = "M3,2 L8,7 L13,2 L14,3 L9,8 L14,13 L13,14 L8,9 L3,14 L2,13 L7,8 L2,3 Z";

        private readonly List<PopupMenuItem> m_leaves = new List<PopupMenuItem>();
        private TextView? m_value;

        public override string Title => "PopupMenuButton";

        public override int LayoutId => Resource.Layout.demo_popup_menu_button;

        public override int MarkupSourceId => Resource.Raw.demo_popup_menu_button_source;

        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            m_value = root.FindViewById<TextView>(Resource.Id.demo_popup_menu_value)!;
            var button = root.FindViewById<PopupMenuButton>(Resource.Id.demo_popup_menu)!;

            var recent = new PopupMenuItem("Recent");
            recent.Items.Add(_Leaf(new PopupMenuItem("notes.txt")));
            recent.Items.Add(_Leaf(new PopupMenuItem("plan.md")));

            button.MenuItems.Add(_Leaf(new PopupMenuItem("Open") { Icon = PathMarkup.Parse(kOpenIcon) }));
            button.MenuItems.Add(_Leaf(new PopupMenuItem("Save") { Icon = PathMarkup.Parse(kSaveIcon) }));
            button.MenuItems.Add(recent);
            button.MenuItems.Add(PopupMenuItem.CreateSeparator());
            button.MenuItems.Add(_Leaf(new PopupMenuItem("Word wrap") { IsCheckable = true, IsChecked = true }));
            button.MenuItems.Add(_Leaf(new PopupMenuItem("Line numbers") { IsCheckable = true }));
            button.MenuItems.Add(PopupMenuItem.CreateSeparator());
            button.MenuItems.Add(_Leaf(new PopupMenuItem("Delete") { Icon = PathMarkup.Parse(kDeleteIcon), IsEnabled = false }));

            PopupMenuItem _Leaf (PopupMenuItem item)
            {
                item.Click += this.OnItemClick;
                m_leaves.Add(item);
                return item;
            }
        }

        public override void Unbind ()
        {
            foreach (PopupMenuItem item in m_leaves)
            {
                item.Click -= this.OnItemClick;
            }

            m_leaves.Clear();
            m_value = null;
        }

        private void OnItemClick (object? sender, EventArgs e)
        {
            if ((m_value != null) && (sender is PopupMenuItem item))
            {
                m_value.Text = item.IsCheckable ? $"{item.Text} is {(item.IsChecked ? "on" : "off")}." : $"Picked {item.Text}.";
            }
        }
    }
}
