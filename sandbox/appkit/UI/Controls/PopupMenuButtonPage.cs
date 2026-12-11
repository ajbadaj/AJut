namespace AJutShowRoomAppKit.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AppKit;

    public sealed class PopupMenuButtonPage : ShowroomPage
    {
        private const string kOpenIcon = "M1,4 L6,4 L8,6 L15,6 L15,13 L1,13 Z";
        private const string kSaveIcon = "M2,2 L12,2 L14,4 L14,14 L2,14 Z M5,2 L5,6 L11,6 L11,2 Z";
        private const string kDeleteIcon = "M3,2 L8,7 L13,2 L14,3 L9,8 L14,13 L13,14 L8,9 L3,14 L2,13 L7,8 L2,3 Z";

        private readonly List<PopupMenuItem> m_followedItems = new List<PopupMenuItem>();
        private readonly PopupMenuButton m_options;
        private readonly AJutButton m_openFromCode;
        private readonly NSTextField m_picked;
        private readonly NSTextField m_menuState;

        public PopupMenuButtonPage ()
            : base("PopupMenuButton", "A button that drops a menu of its items when pressed, and shows itself checked while the menu is open. The menu is the Mac's own: separators divide it into groups, an item with items of its own opens a submenu, a checkable item flips its check when picked, and an item's icon shows beside its text. Only the button takes the AJut look.")
        {
            m_options = new PopupMenuButton { ButtonContent = "Options" };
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
            m_options.FlyoutOpened += this.OnOptionsFlyoutOpened;
            m_options.FlyoutClosed += this.OnOptionsFlyoutClosed;
            this.AddLabeledDemo("Menu", m_options);

            m_picked = ShowroomStyle.Understated("Nothing picked yet");
            this.AddLabeledDemo("Picked", m_picked);
            m_menuState = ShowroomStyle.Understated("Closed");
            this.AddLabeledDemo("The menu is", m_menuState);

            m_openFromCode = new AJutButton { Title = "Open it from code" };
            m_openFromCode.Activated += this.OnOpenFromCodeActivated;
            this.AddLabeledDemo("IsOpen = true", m_openFromCode);

            var disabled = new PopupMenuButton { ButtonContent = "Unavailable", Enabled = false };
            disabled.MenuItems.Add(new PopupMenuItem("Never shown"));
            this.AddLabeledDemo("Disabled", disabled);

            this.AddCode(
@"var options = new PopupMenuButton { ButtonContent = ""Options"" };
options.MenuItems.Add(new PopupMenuItem(""Open"", openCommand) { Icon = PathMarkup.Parse(openIcon) });
options.MenuItems.Add(PopupMenuItem.CreateSeparator());
options.MenuItems.Add(new PopupMenuItem(""Word wrap"") { IsCheckable = true });

// The same items, as any other AppKit menu
NSMenu menu = PopupMenuButton.CreateMenu(options.MenuItems);"
            );
        }

        protected override void OnTeardown ()
        {
            m_options.FlyoutOpened -= this.OnOptionsFlyoutOpened;
            m_options.FlyoutClosed -= this.OnOptionsFlyoutClosed;
            m_openFromCode.Activated -= this.OnOpenFromCodeActivated;
            foreach (PopupMenuItem item in m_followedItems)
            {
                item.Click -= this.OnItemClick;
            }

            m_followedItems.Clear();
        }

        // ===========[ Events ]================================================
        private void OnItemClick (object sender, EventArgs e)
        {
            if (sender is PopupMenuItem item)
            {
                m_picked.StringValue = item.IsCheckable ? $"{item.Text} is {(item.IsChecked ? "on" : "off")}" : $"Picked {item.Text}";
            }
        }

        private void OnOptionsFlyoutOpened (object sender, EventArgs e) => m_menuState.StringValue = "Open";
        private void OnOptionsFlyoutClosed (object sender, EventArgs e) => m_menuState.StringValue = "Closed";
        private void OnOpenFromCodeActivated (object sender, EventArgs e) => m_options.IsOpen = true;

        // ===========[ Helper Methods ]========================================
        private PopupMenuItem Follow (PopupMenuItem item)
        {
            item.Click += this.OnItemClick;
            m_followedItems.Add(item);
            return item;
        }
    }
}
