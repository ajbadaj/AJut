namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using AJut;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.PropertyInteraction;

    public enum eSampleQuality
    {
        Draft,
        Good,
        Best,
    }

    /// <summary>A sub-object, shown as an expandable row whose children are its properties</summary>
    /// <remarks>Its members are kept for a trimmed build by the [DynamicDependency] on the method that shows it</remarks>
    public sealed class SampleOffset : NotifyPropertyChanged
    {
        private double m_x;
        private double m_y;

        public double X
        {
            get => m_x;
            set => this.SetAndRaiseIfChanged(ref m_x, value);
        }

        public double Y
        {
            get => m_y;
            set => this.SetAndRaiseIfChanged(ref m_y, value);
        }
    }

    /// <summary>The object the PropertyGrid page edits: one of most kinds of row</summary>
    /// <remarks>Its members are kept for a trimmed build by SetSingleItemSource, which PropertyGridPage shows it through</remarks>
    public sealed class PropertyGridSample : NotifyPropertyChanged
    {
        private string m_name = "Sample";
        private bool m_isVisible = true;
        private int m_count = 3;
        private float? m_scale;
        private eSampleQuality m_quality = eSampleQuality.Good;
        private bool m_showAdvanced;
        private int m_clicks;

        [PGLabel("Name", "What this sample is called")]
        [PGToolTip("Any text at all")]
        public string Name
        {
            get => m_name;
            set => this.SetAndRaiseIfChanged(ref m_name, value);
        }

        public bool IsVisible
        {
            get => m_isVisible;
            set => this.SetAndRaiseIfChanged(ref m_isVisible, value);
        }

        [PGOverrideDefault(3)]
        public int Count
        {
            get => m_count;
            set => this.SetAndRaiseIfChanged(ref m_count, value);
        }

        public float? Scale
        {
            get => m_scale;
            set => this.SetAndRaiseIfChanged(ref m_scale, value);
        }

        public eSampleQuality Quality
        {
            get => m_quality;
            set => this.SetAndRaiseIfChanged(ref m_quality, value);
        }

        public SampleOffset Offset { get; set; } = new SampleOffset();

        public ColorArgb Tint { get; set; } = new ColorArgb(0xFF, 0x21, 0x96, 0xF3);

        public DateTime Started { get; set; } = DateTime.Today;

        public DateTime? Due { get; set; }

        [PGList]
        public List<int> Numbers { get; set; } = new List<int> { 1, 2, 3 };

        [PGGroup("Advanced")]
        public bool ShowAdvanced
        {
            get => m_showAdvanced;
            set => this.SetAndRaiseIfChanged(ref m_showAdvanced, value);
        }

        [PGGroup("Advanced")]
        [PGShowIf(nameof(ShowAdvanced))]
        public string Notes { get; set; } = "Only shown when ShowAdvanced is on";

        [PGShowReadonly]
        public int Clicks => m_clicks;

        [PGButton("Click me")]
        public void Click ()
        {
            ++m_clicks;
            this.RaisePropertiesChanged(nameof(Clicks));
        }
    }

    public sealed class PropertyGridPage : ShowroomPage
    {
        private readonly PropertyGrid m_grid = MakeGrid();
        private readonly Gtk.CheckButton m_readOnlyCheck = Gtk.CheckButton.NewWithLabel("Read-only grid");

        public PropertyGridPage ()
            : base("PropertyGrid", "Give it an object and it shows a row per public property, with an editor picked by the property's type or a [PGEditor] key. Sub-objects expand, lists can add, remove and drag to reorder, and the PG* attributes label, group, order, hide and show rows. A right click on a row whose name is bold offers its default back, and the line between names and editors drags, or fits the names on a double click. AJut has no GTK editor for dates, so those show as text.")
        {
            const int kGridHeight = 460;

            m_readOnlyCheck.OnToggled += this.ReadOnlyCheck_OnToggled;
            this.AddDemo(m_readOnlyCheck);

            m_grid.SetSizeRequest(-1, kGridHeight);
            this.AddDemo(m_grid, Gtk.Align.Fill);

            this.AddCode(
@"PropertyGrid grid = PropertyGrid.New();
grid.LabelColumnWidth = 180;
grid.Editors.RegisterStandardEditors();
grid.Editors.Register(""Percent"", (target, bindings, isReadOnly) => MakePercentSlider(target, bindings, isReadOnly));

// The generic keeps the shown type's members in an app that trims; keep a sub-object's
// type with [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(...))]
grid.SetSingleItemSource(mySettings);

// Nothing in the grid can be edited, added, removed or reordered
grid.IsReadOnly = true;"
            );
        }

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Setting the source to null reflects over nothing.")]
        protected override void OnTeardown ()
        {
            m_readOnlyCheck.OnToggled -= this.ReadOnlyCheck_OnToggled;
            m_grid.SingleItemSource = null;
        }

        // ===========[ Events ]================================================
        private void ReadOnlyCheck_OnToggled (Gtk.CheckButton sender, EventArgs e) => m_grid.IsReadOnly = m_readOnlyCheck.GetActive();

        // ===========[ Helper Methods ]========================================
        /// <summary>A grid with the standard editors, showing a sample of its own</summary>
        // SetSingleItemSource keeps PropertyGridSample's members; Offset's type is a sub-object the grid expands, which
        //  the generic doesn't reach, so it is kept here. Without it a fully trimmed build shows Offset with no X or Y.
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(SampleOffset))]
        internal static PropertyGrid MakeGrid ()
        {
            PropertyGrid grid = PropertyGrid.New();
            grid.LabelColumnWidth = 180.0;
            grid.Editors.RegisterStandardEditors();
            grid.SetSingleItemSource(new PropertyGridSample());
            return grid;
        }
    }
}
