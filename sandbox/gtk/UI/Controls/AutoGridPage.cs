namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    // The AutoGrid demo, as WPF's: colored tiles filling the grid in order, with the fill order, the fixed counts, shrinking and
    // the resizers to change, and tiles to add and take away so the grid grows and shrinks.
    public sealed class AutoGridPage : ShowroomPage
    {
        private const int kGridHeight = 260;

        private readonly AutoGrid m_grid = AutoGrid.New();
        private readonly EnumToggleStrip m_order = EnumToggleStrip.New();
        private readonly NumericEditor m_rows = MakeCountEditor(AutoGridLayout.kUnlimited);
        private readonly NumericEditor m_columns = MakeCountEditor(3);
        private readonly Gtk.CheckButton m_shrink;
        private readonly Gtk.CheckButton m_rowResizers;
        private readonly Gtk.CheckButton m_columnResizers;
        private readonly Gtk.CheckButton m_border;
        private readonly AJutButton m_add = AJutButton.New();
        private readonly AJutButton m_remove = AJutButton.New();

        // ===========[ Setup/Construction/Teardown ]===========================
        public AutoGridPage ()
            : base("AutoGrid", "A grid that adds rows and columns as widgets come in, putting each in the next cell and wrapping at a fixed column or row count (-1 for none). With both counts fixed, a tile past the last cell has no cell and isn't shown. With resizers on, drag one to trade space between the two rows or columns beside it.")
        {
            const int kStartingTileCount = 8;
            const int kButtonSpacing = 8;

            m_order.SelectedItem = eAutoPopulationOrder.ColumnsFirst;
            m_order.SelectedItemChanged += this.OnSettingChanged;
            this.AddLabeledDemo("Fill order", m_order);
            m_rows.ValueChanged += this.OnSettingChanged;
            this.AddLabeledDemo("Fixed rows", m_rows);
            m_columns.ValueChanged += this.OnSettingChanged;
            this.AddLabeledDemo("Fixed columns", m_columns);

            m_shrink = this.AddCheckBox("Shrink to the tiles used");
            m_rowResizers = this.AddCheckBox("Row resizers");
            m_columnResizers = this.AddCheckBox("Column resizers");
            m_border = this.AddCheckBox("Border (2 pixels, the theme's border color)");

            m_add.Title = "Add a tile";
            m_add.Clicked += this.OnAddTile;
            m_remove.Title = "Take one away";
            m_remove.Clicked += this.OnRemoveTile;
            Gtk.Box buttons = Gtk.Box.New(Gtk.Orientation.Horizontal, kButtonSpacing);
            buttons.Append(m_add);
            buttons.Append(m_remove);
            this.AddDemo(buttons);

            for (int index = 0; index < kStartingTileCount; ++index)
            {
                m_grid.Append(MakeTile(index));
            }

            m_grid.SetSizeRequest(-1, kGridHeight);
            this.AddDemo(m_grid, Gtk.Align.Fill);
            this.ApplySettings();

            this.AddCode(
@"AutoGrid grid = AutoGrid.New();
grid.FixedColumnCount = 3;
grid.AddColumnResizers = true;
grid.Append(tile);

// With both counts fixed, a widget past the last cell has none
bool isShown = grid.GetIsInRange(tile);"
            );
        }

        protected override void OnTeardown ()
        {
            m_order.SelectedItemChanged -= this.OnSettingChanged;
            m_rows.ValueChanged -= this.OnSettingChanged;
            m_columns.ValueChanged -= this.OnSettingChanged;
            m_add.Clicked -= this.OnAddTile;
            m_remove.Clicked -= this.OnRemoveTile;
        }

        // ===========[ Events ]================================================
        private void OnSettingChanged (object sender, EventArgs e) => this.ApplySettings();
        private static void OnCheckToggled (AutoGridPage page, Gtk.CheckButton sender) => page.ApplySettings();
        private void OnAddTile (object sender, EventArgs e) => m_grid.Append(MakeTile(m_grid.GridChildren.Length));

        private void OnRemoveTile (object sender, EventArgs e)
        {
            Gtk.Widget[] tiles = m_grid.GridChildren;
            if (tiles.Length > 0)
            {
                m_grid.Remove(tiles[^1]);
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>One of the colored tiles the layout pages lay out, numbered from its index</summary>
        internal static Gtk.Widget MakeTile (int index)
        {
            var colors = new[]
            {
                new ColorArgb(0xFF, 0x1C, 0x71, 0xD8),
                new ColorArgb(0xFF, 0xF6, 0xD3, 0x2D),
                new ColorArgb(0xFF, 0xC0, 0x1C, 0x28),
                new ColorArgb(0xFF, 0x2E, 0xC2, 0x7E),
                new ColorArgb(0xFF, 0xDC, 0x8A, 0xDD),
                new ColorArgb(0xFF, 0x81, 0x3D, 0x9C),
                new ColorArgb(0xFF, 0x77, 0x76, 0x7B),
                new ColorArgb(0xFF, 0x86, 0x5E, 0x3C),
            };
            return AutoBrushPage.MakePill($"Tile {index + 1}", colors[index % colors.Length]);
        }

        private void ApplySettings ()
        {
            m_grid.AutoPopulationOrder = (eAutoPopulationOrder)m_order.SelectedItem;
            m_grid.FixedRowCount = CountOf(m_rows);
            m_grid.FixedColumnCount = CountOf(m_columns);
            m_grid.ShrinkRowColumnsToUtilizedElementCount = m_shrink.GetActive();
            m_grid.AddRowResizers = m_rowResizers.GetActive();
            m_grid.AddColumnResizers = m_columnResizers.GetActive();
            double border = m_border.GetActive() ? 2.0 : 0.0;
            m_grid.BorderThickness = new AJutButton.ButtonPadding(border, border, border, border);
        }

        private Gtk.CheckButton AddCheckBox (string text)
        {
            Gtk.CheckButton check = Gtk.CheckButton.NewWithLabel(text);
            check.OnToggled += WeakRelay.For<AutoGridPage, Gtk.CheckButton>(this, OnCheckToggled);
            this.AddDemo(check);
            return check;
        }

        // From -1 (no fixed count) up
        private static NumericEditor MakeCountEditor (int value)
        {
            const int kMaxCount = 6;

            NumericEditor editor = NumericEditor.New();
            editor.EnforceNumericType = typeof(int);
            editor.Minimum = AutoGridLayout.kUnlimited;
            editor.Maximum = kMaxCount;
            editor.Value = value;
            return editor;
        }

        private static int CountOf (NumericEditor editor) => (editor.Value is int count) ? count : AutoGridLayout.kUnlimited;
    }
}
