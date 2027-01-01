namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AJut;
    using AJut.UX.Helpers;

    // ===========[ PopupMenuBuilder ]===========================================
    // Builds GTK's own menu from PopupMenuItems, for PopupMenuButton.CreateMenu.
    //
    // A GTK menu is a widget (Gtk.PopoverMenu) over two models: a Gio.Menu with the texts, and a group
    // of actions the texts name. Picking an entry closes the menu, and then activates its action. An
    // action that has a boolean state is what makes an entry checkable, and one that is disabled
    // disables its entry. What the entries look like, the keys, opening a submenu when it is pointed
    // at, and what a screen reader hears are all GTK's.
    //
    // Icons are not. The model can carry one, but GTK 4 makes it a hidden image wherever the entry has
    // text too (update_visibility in gtkmodelbutton.c), and it could not be path markup. Each entry
    // does have a box ahead of its text, which its check goes in, and GTK keeps that box the same
    // width in every entry of a menu. So the icon goes in there, after the check, and every text stays
    // in line whether its entry has an icon or not.
    // https://gitlab.gnome.org/GNOME/gtk/-/blob/main/gtk/gtkmodelbutton.c
    //
    // GTK holds the actions for as long as the menu, so each only has its item weakly, and a menu that
    // is kept keeps nothing else.
    internal static class PopupMenuBuilder
    {
        private const string kActionGroup = "ajut-menu";
        private const string kEntryCssName = "modelbutton";

        // ===========[ Public Interface Methods ]===================================
        public static Gtk.PopoverMenu Build (IEnumerable<PopupMenuItem> items)
        {
            Gio.SimpleActionGroup actions = Gio.SimpleActionGroup.New();
            List<PopupMenuItem> shown = items.ToList();
            int actionCount = 0;

            Gtk.PopoverMenu menu = Gtk.PopoverMenu.NewFromModelFull(BuildModel(shown, actions, ref actionCount), Gtk.PopoverMenuFlags.Nested);
            menu.InsertActionGroup(kActionGroup, actions);
            menu.SetHasArrow(false);
            FinishMenu(menu, shown);
            return menu;
        }

        // ===========[ Helper Methods ]===================================
        private static Gio.Menu BuildModel (IReadOnlyList<PopupMenuItem> items, Gio.SimpleActionGroup actions, ref int actionCount)
        {
            // A menu has room for checks only while something in it is checked, as on every stack. GTK makes the room for any entry
            //  that could be checked, so with nothing checked none of them say they could.
            bool showsChecks = items.Any(IsChecked);

            Gio.Menu model = Gio.Menu.New();
            foreach (IReadOnlyList<PopupMenuItem> group in PopupMenuItem.GroupBySeparators(items))
            {
                // GTK draws a line between sections, where the other stacks have a separator
                Gio.Menu section = Gio.Menu.New();
                foreach (PopupMenuItem item in group)
                {
                    // GTK takes an underscore for the letter after it to be the entry's access key, and two for one that shows
                    string text = (item.Text ?? String.Empty).Replace("_", "__");
                    if (item.HasSubmenu && item.IsEnabled)
                    {
                        section.AppendSubmenu(text, BuildModel(item.Items, actions, ref actionCount));
                        continue;
                    }

                    // GTK has no disabled submenu, so one is an entry that is disabled and opens nothing
                    string name = $"item-{actionCount}";
                    ++actionCount;
                    Gio.SimpleAction action = (showsChecks && item.IsCheckable && !item.HasSubmenu)
                        ? Gio.SimpleAction.NewStateful(name, null, GLib.Variant.NewBoolean(item.IsChecked))
                        : Gio.SimpleAction.New(name, null);
                    action.SetEnabled(item.CanInvoke && !item.HasSubmenu);
                    action.OnActivate += WeakRelay.For<PopupMenuItem, Gio.SimpleAction, Gio.SimpleAction.ActivateSignalArgs>(item, OnPicked);
                    actions.AddAction(action);
                    section.Append(text, $"{kActionGroup}.{name}");
                }

                model.AppendSection(null, section);
            }

            return model;
        }

        private static bool IsChecked (PopupMenuItem item) => item.IsCheckable && item.IsChecked && !item.HasSubmenu;
        private static void OnPicked (PopupMenuItem item, Gio.SimpleAction action, Gio.SimpleAction.ActivateSignalArgs e) => item.Invoke();

        // What GTK has no way to ask for in the model: the icons, and letting go of the window of a menu or submenu that has closed. The
        //  entries are in the menu in the order of the items, without the separators, and a submenu is inside its own entry.
        private static void FinishMenu (Gtk.Popover menu, IEnumerable<PopupMenuItem> items)
        {
            menu.LetGoOfWindowOnceClosed();
            var entries = new List<Gtk.Widget>();
            FindEntries(menu, entries);
            foreach ((Gtk.Widget entry, PopupMenuItem item) in entries.Zip(items.Where(item => !item.IsSeparator)))
            {
                Gtk.Widget icon = MakeIcon(item);
                if (icon != null && entry.GetFirstChild() is Gtk.Box beforeTheText)
                {
                    const int kSpaceBeforeTheText = 6;

                    icon.SetMarginEnd(kSpaceBeforeTheText);
                    beforeTheText.Append(icon);
                }

                for (Gtk.Widget child = entry.GetFirstChild(); child != null; child = child.GetNextSibling())
                {
                    if (child is Gtk.Popover submenu)
                    {
                        FinishMenu(submenu, item.Items);
                    }
                }
            }
        }

        private static void FindEntries (Gtk.Widget widget, List<Gtk.Widget> entries)
        {
            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (child.GetCssName() == kEntryCssName)
                {
                    entries.Add(child);
                }
                else
                {
                    FindEntries(child, entries);
                }
            }
        }

        private static Gtk.Widget MakeIcon (PopupMenuItem item)
        {
            switch (item.Icon)
            {
                case null:
                    return null;

                case PathMarkupData path when !path.Bounds.IsEmpty:
                    return PopupMenuIcon.New(path);

                case Gdk.Paintable paintable:
                    return _Sized(Gtk.Image.NewFromPaintable(paintable));

                case Gio.Icon icon:
                    return _Sized(Gtk.Image.NewFromGicon(icon));

                default:
                    Logger.LogError($"PopupMenuButton cannot show a {item.Icon.GetType().Name} as the icon of '{item.Text}': an icon is a PathMarkupData, a Gdk.Paintable, or a Gio.Icon");
                    return null;
            }

            Gtk.Image _Sized (Gtk.Image image)
            {
                image.SetPixelSize(PopupMenuIcon.kSize);
                return image;
            }
        }
    }
}
