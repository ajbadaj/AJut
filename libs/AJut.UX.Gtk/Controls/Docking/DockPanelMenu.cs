namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Docking;

    // ===========[ DockPanelMenu ]==============================================
    /// <summary>
    /// The menu a right click on a panel's header or tab opens: the panel's own options, then Tear Off where the panel allows it, then
    /// Hide or Close where it can be closed. It is GTK's own menu, made when it is opened. Closed, it stays in the zone unseen until
    /// another is opened or the zone changes what it shows.
    /// </summary>
    internal sealed class DockPanelMenu
    {
        private const string kActionGroup = "dock-panel";

        private readonly DockZoneView m_owner;
        private readonly DockingContentAdapterModel m_panel;
        private readonly Gio.Menu m_menu = Gio.Menu.New();
        private readonly Gio.SimpleActionGroup m_actions = Gio.SimpleActionGroup.New();
        private readonly List<Item> m_items = new List<Item>();
        private Gio.Menu m_section = Gio.Menu.New();
        private Gtk.PopoverMenu m_popover;

        // ===========[ Setup/Construction/Teardown ]===================================
        public DockPanelMenu (DockZoneView owner, DockingContentAdapterModel panel)
        {
            m_owner = owner;
            m_panel = panel;

            // 1. The panel's own. GTK's menus are divided into sections rather than by separators.
            foreach (DockPanelMenuOption option in panel.AdditionalContextMenuItems ?? (IReadOnlyList<DockPanelMenuOption>)Array.Empty<DockPanelMenuOption>())
            {
                if (option.IsSeparator)
                {
                    this.EndSection();
                }
                else
                {
                    this.Add(option.Title, option.Action);
                }
            }

            this.EndSection();

            // 2. The dock's
            if (panel.CanTearoff && owner.CanTearOffPanels)
            {
                this.Add("Tear Off Panel", owner.TearOffPanel);
            }

            if (panel.IsClosable)
            {
                this.Add(panel.HideDontClose ? "Hide Panel" : "Close Panel", owner.ClosePanel);
            }

            this.EndSection();
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Opens the menu at a point in the zone. Does nothing when there is nothing in it.</summary>
        public void Open (double x, double y)
        {
            if (m_items.Count == 0)
            {
                return;
            }

            m_popover = Gtk.PopoverMenu.NewFromModel(m_menu);
            m_popover.InsertActionGroup(kActionGroup, m_actions);
            m_popover.SetHasArrow(false);
            m_popover.SetHalign(Gtk.Align.Start);
            m_popover.SetPointingTo(new Gdk.Rectangle { X = (int)x, Y = (int)y, Width = 1, Height = 1 });
            m_popover.LetGoOfWindowOnceClosed();
            m_popover.SetParent(m_owner);
            m_popover.Popup();
        }

        /// <summary>Keeps the menu in place as the zone is laid out, which GTK asks of a widget with a popover in it</summary>
        public void Present () => m_popover?.Present();

        /// <summary>Closes the menu and takes it out of the zone</summary>
        public void Teardown ()
        {
            if (m_popover?.GetParent() != null)
            {
                m_popover.Popdown();
                m_popover.Unparent();
            }

            m_popover = null;
            m_items.Clear();
        }

        // ===========[ Helper Methods ]===================================
        private void Add (string title, Action<DockingContentAdapterModel> action)
        {
            var item = new Item($"option-{m_items.Count}", m_panel, action);
            m_items.Add(item);
            m_actions.AddAction(item.Action);

            // GTK takes one underscore as marking the letter after it as the item's key, and two as an underscore
            m_section.Append((title ?? String.Empty).Replace("_", "__"), $"{kActionGroup}.{item.Action.GetName()}");
        }

        private void EndSection ()
        {
            if (m_section.GetNItems() > 0)
            {
                m_menu.AppendSection(null, m_section);
                m_section = Gio.Menu.New();
            }
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class Item
        {
            private readonly DockingContentAdapterModel m_panel;
            private readonly Action<DockingContentAdapterModel> m_run;

            public Item (string name, DockingContentAdapterModel panel, Action<DockingContentAdapterModel> run)
            {
                m_panel = panel;
                m_run = run;
                this.Action = Gio.SimpleAction.New(name, null);
                this.Action.OnActivate += WeakRelay.For<Item, Gio.SimpleAction, Gio.SimpleAction.ActivateSignalArgs>(this, OnActivated);
            }

            public Gio.SimpleAction Action { get; }

            private static void OnActivated (Item self, Gio.SimpleAction sender, Gio.SimpleAction.ActivateSignalArgs e) => self.m_run?.Invoke(self.m_panel);
        }
    }
}
