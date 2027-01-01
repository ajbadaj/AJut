namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using AJut.UX.Controls;

    // The UIElementRepeater demo: tiles in an ObservableCollection, shown in an AutoGrid through a repeater, the way WPF's docking
    // shows a split's zones, with buttons that add, take away, move, and clear them.
    public sealed class UIElementRepeaterPage : ShowroomPage
    {
        private readonly ObservableCollection<Gtk.Widget> m_tiles = new ObservableCollection<Gtk.Widget>();
        private readonly Gtk.Label m_count = ShowroomStyle.Understated(String.Empty);
        private readonly AJutButton m_add = AJutButton.New();
        private readonly AJutButton m_remove = AJutButton.New();
        private readonly AJutButton m_move = AJutButton.New();
        private readonly AJutButton m_clear = AJutButton.New();
        private int m_tilesMade;

        // ===========[ Setup/Construction/Teardown ]===========================
        public UIElementRepeaterPage ()
            : base("UIElementRepeater", "Shows a collection of widgets in a container and keeps them in step with it. Here the container is an AutoGrid three columns wide, and the collection is an ObservableCollection the buttons change.")
        {
            const int kButtonSpacing = 8;
            const int kRepeaterHeight = 220;
            const int kStartingTileCount = 5;

            m_add.Title = "Add";
            m_add.Clicked += this.OnAdd;
            m_remove.Title = "Take one";
            m_remove.Clicked += this.OnRemove;
            m_move.Title = "First to last";
            m_move.Clicked += this.OnMove;
            m_clear.Title = "Clear";
            m_clear.Clicked += this.OnClear;

            Gtk.Box buttons = Gtk.Box.New(Gtk.Orientation.Horizontal, kButtonSpacing);
            buttons.Append(m_add);
            buttons.Append(m_remove);
            buttons.Append(m_move);
            buttons.Append(m_clear);
            this.AddDemo(buttons);
            this.AddDemo(m_count);

            m_tiles.CollectionChanged += this.OnTilesChanged;
            for (int index = 0; index < kStartingTileCount; ++index)
            {
                this.AddTile();
            }

            AutoGrid grid = AutoGrid.New();
            grid.FixedColumnCount = 3;
            UIElementRepeater repeater = UIElementRepeater.New();
            repeater.Container = grid;
            repeater.DisplayChildren = m_tiles;
            repeater.SetSizeRequest(-1, kRepeaterHeight);
            this.AddDemo(repeater, Gtk.Align.Fill);

            this.AddCode(
@"var tiles = new ObservableCollection<Gtk.Widget>();
AutoGrid grid = AutoGrid.New();
grid.FixedColumnCount = 3;

UIElementRepeater repeater = UIElementRepeater.New();
repeater.Container = grid;
repeater.DisplayChildren = tiles;

// The grid follows the collection while the repeater is in a window
tiles.Add(tile);"
            );
        }

        protected override void OnTeardown ()
        {
            m_tiles.CollectionChanged -= this.OnTilesChanged;
            m_add.Clicked -= this.OnAdd;
            m_remove.Clicked -= this.OnRemove;
            m_move.Clicked -= this.OnMove;
            m_clear.Clicked -= this.OnClear;
        }

        // ===========[ Events ]================================================
        private void OnTilesChanged (object sender, NotifyCollectionChangedEventArgs e) => m_count.SetText($"{m_tiles.Count} in the collection");
        private void OnAdd (object sender, EventArgs e) => this.AddTile();
        private void OnClear (object sender, EventArgs e) => m_tiles.Clear();

        private void OnRemove (object sender, EventArgs e)
        {
            if (m_tiles.Count > 0)
            {
                m_tiles.RemoveAt(m_tiles.Count - 1);
            }
        }

        private void OnMove (object sender, EventArgs e)
        {
            if (m_tiles.Count > 1)
            {
                m_tiles.Move(0, m_tiles.Count - 1);
            }
        }

        // ===========[ Helper Methods ]========================================
        private void AddTile () => m_tiles.Add(AutoGridPage.MakeTile(m_tilesMade++));
    }
}
