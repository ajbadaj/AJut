namespace AJutShowRoomUIKit.UI.Controls
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using UIKit;

    public sealed class PopupMenuButtonPage : ShowroomPageController
    {
        private const string kOpenIcon = "M1,4 L6,4 L8,6 L15,6 L15,13 L1,13 Z";
        private const string kSaveIcon = "M2,2 L12,2 L14,4 L14,14 L2,14 Z M5,2 L5,6 L11,6 L11,2 Z";
        private const string kDeleteIcon = "M3,2 L8,7 L13,2 L14,3 L9,8 L14,13 L13,14 L8,9 L3,14 L2,13 L7,8 L2,3 Z";

        private readonly UILabel m_picked = new UILabel { Text = "Nothing picked yet.", Lines = 0 };

        public PopupMenuButtonPage () : base("PopupMenuButton")
        {
        }

        protected override void BuildPage ()
        {
            this.AddHeading("PopupMenuButton");
            this.AddText("A button that opens a menu of its items when tapped, and shows itself checked while the menu is open. Separators divide the menu into groups, an item with items of its own opens a submenu, a checkable item flips its check when picked, and an item's icon shows beside its text.");

            var button = new PopupMenuButton { ButtonContent = "Options" };
            var recent = new PopupMenuItem("Recent");
            recent.Items.Add(this.Leaf(new PopupMenuItem("notes.txt")));
            recent.Items.Add(this.Leaf(new PopupMenuItem("plan.md")));
            button.MenuItems.Add(this.Leaf(new PopupMenuItem("Open") { Icon = PathMarkup.Parse(kOpenIcon) }));
            button.MenuItems.Add(this.Leaf(new PopupMenuItem("Save") { Icon = PathMarkup.Parse(kSaveIcon) }));
            button.MenuItems.Add(recent);
            button.MenuItems.Add(PopupMenuItem.CreateSeparator());
            button.MenuItems.Add(this.Leaf(new PopupMenuItem("Word wrap") { IsCheckable = true, IsChecked = true }));
            button.MenuItems.Add(this.Leaf(new PopupMenuItem("Line numbers") { IsCheckable = true }));
            button.MenuItems.Add(PopupMenuItem.CreateSeparator());
            button.MenuItems.Add(this.Leaf(new PopupMenuItem("Delete") { Icon = PathMarkup.Parse(kDeleteIcon), IsEnabled = false }));
            this.AddDemo(button);
            this.AddWide(m_picked);
            this.AddCode(@"
var button = new PopupMenuButton { ButtonContent = ""Options"" };
button.MenuItems.Add(new PopupMenuItem(""Open"", openCommand) { Icon = PathMarkup.Parse(openIcon) });
button.MenuItems.Add(PopupMenuItem.CreateSeparator());
button.MenuItems.Add(new PopupMenuItem(""Word wrap"") { IsCheckable = true });");

            this.AddText("Disabled, it shows its disabled look and opens nothing.");
            var disabled = new PopupMenuButton { ButtonContent = "Unavailable", Enabled = false };
            disabled.MenuItems.Add(new PopupMenuItem("Never shown"));
            this.AddDemo(disabled);
        }

        private PopupMenuItem Leaf (PopupMenuItem item)
        {
            // The page and its items go together, so the handler needs no unhooking: nothing native holds either
            item.Click += this.OnItemClick;
            return item;
        }

        private void OnItemClick (object sender, EventArgs e)
        {
            if (sender is PopupMenuItem item)
            {
                m_picked.Text = item.IsCheckable ? $"{item.Text} is {(item.IsChecked ? "on" : "off")}." : $"Picked {item.Text}.";
            }
        }
    }
}
