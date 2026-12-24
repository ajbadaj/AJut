namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    public sealed class PopupMenuButtonPage : ShowroomPage
    {
        private const string kOpenIcon = "M1,4 L6,4 L8,6 L15,6 L15,13 L1,13 Z";
        private const string kSaveIcon = "M2,2 L12,2 L14,4 L14,14 L2,14 Z M5,2 L5,6 L11,6 L11,2 Z";
        private const string kDeleteIcon = "M3,2 L8,7 L13,2 L14,3 L9,8 L14,13 L13,14 L8,9 L3,14 L2,13 L7,8 L2,3 Z";

        private readonly List<PopupMenuItem> m_followedItems = new List<PopupMenuItem>();
        private readonly PopupMenuButton m_options = PopupMenuButton.New();
        private readonly AJutButton m_openFromCode = AJutButton.New();
        private readonly Gtk.Label m_picked = ShowroomStyle.Understated("Nothing picked yet");
        private readonly Gtk.Label m_menuState = ShowroomStyle.Understated("Closed");

        public PopupMenuButtonPage ()
            : base("PopupMenuButton", "A button that drops a menu of its items when clicked, and shows itself checked while the menu is open. The menu is GTK's own: separators divide it into groups, an item with items of its own opens a submenu, a checkable item flips its check when picked, and an item's icon shows beside its text.")
        {
            m_options.ButtonContent = "Options";
            var recent = new PopupMenuItem("Recent");
            var older = new PopupMenuItem("Older");
            older.Items.Add(this.Follow(new PopupMenuItem("draft.txt")));
            recent.Items.Add(this.Follow(new PopupMenuItem("notes.txt")));
            recent.Items.Add(this.Follow(new PopupMenuItem("plan.md")));
            recent.Items.Add(older);
            m_options.MenuItems.Add(this.Follow(new PopupMenuItem("Open") { Icon = PathMarkup.Parse(kOpenIcon) }));
            m_options.MenuItems.Add(this.Follow(new PopupMenuItem("Save") { Icon = PathMarkup.Parse(kSaveIcon) }));
            m_options.MenuItems.Add(recent);
            m_options.MenuItems.Add(PopupMenuItem.CreateSeparator());
            m_options.MenuItems.Add(this.Follow(new PopupMenuItem("Word wrap") { IsCheckable = true, IsChecked = true }));
            m_options.MenuItems.Add(this.Follow(new PopupMenuItem("Line numbers") { IsCheckable = true }));
            m_options.MenuItems.Add(PopupMenuItem.CreateSeparator());
            m_options.MenuItems.Add(this.Follow(new PopupMenuItem("Delete") { Icon = PathMarkup.Parse(kDeleteIcon), IsEnabled = false }));
            m_options.FlyoutOpened += this.Options_FlyoutOpened;
            m_options.FlyoutClosed += this.Options_FlyoutClosed;
            this.AddLabeledDemo("Menu", m_options);
            this.AddLabeledDemo("Picked", m_picked);
            this.AddLabeledDemo("The menu is", m_menuState);

            m_openFromCode.Title = "Open it from code";
            m_openFromCode.Clicked += this.OpenFromCode_Clicked;
            this.AddLabeledDemo("IsOpen = true", m_openFromCode);

            PopupMenuButton disabled = PopupMenuButton.New();
            disabled.ButtonContent = "Unavailable";
            disabled.MenuItems.Add(new PopupMenuItem("Never shown"));
            disabled.SetSensitive(false);
            this.AddLabeledDemo("Disabled", disabled);

            this.AddCode(
@"PopupMenuButton options = PopupMenuButton.New();
options.ButtonContent = ""Options"";
options.MenuItems.Add(new PopupMenuItem(""Open"", openCommand) { Icon = PathMarkup.Parse(openIcon) });
options.MenuItems.Add(PopupMenuItem.CreateSeparator());
options.MenuItems.Add(new PopupMenuItem(""Word wrap"") { IsCheckable = true });

// The same items, as any other GTK menu
Gtk.PopoverMenu menu = PopupMenuButton.CreateMenu(options.MenuItems);"
            );
        }

        protected override void OnTeardown ()
        {
            m_options.FlyoutOpened -= this.Options_FlyoutOpened;
            m_options.FlyoutClosed -= this.Options_FlyoutClosed;
            m_openFromCode.Clicked -= this.OpenFromCode_Clicked;
            foreach (PopupMenuItem item in m_followedItems)
            {
                item.Click -= this.Item_Click;
            }

            m_followedItems.Clear();
        }

        // ===========[ Events ]================================================
        private void Item_Click (object sender, EventArgs e)
        {
            var item = (PopupMenuItem)sender;
            m_picked.SetText(item.IsCheckable ? $"{item.Text} is {(item.IsChecked ? "on" : "off")}" : $"Picked {item.Text}");
        }

        private void Options_FlyoutOpened (object sender, EventArgs e) => m_menuState.SetText("Open");
        private void Options_FlyoutClosed (object sender, EventArgs e) => m_menuState.SetText("Closed");
        private void OpenFromCode_Clicked (object sender, EventArgs e) => m_options.IsOpen = true;

        // ===========[ Helper Methods ]========================================
        private PopupMenuItem Follow (PopupMenuItem item)
        {
            item.Click += this.Item_Click;
            m_followedItems.Add(item);
            return item;
        }
    }
}
