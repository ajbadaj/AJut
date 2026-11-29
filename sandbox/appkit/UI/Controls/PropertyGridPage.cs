namespace AJutShowRoomAppKit.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using AJut;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.PropertyInteraction;
    using AppKit;

    public enum eSampleQuality
    {
        Draft,
        Good,
        Best,
    }

    /// <summary>A sub-object, shown as an expandable row whose children are its properties</summary>
    /// <remarks>Its members are kept for a trimmed build by the [DynamicDependency] on the page that shows it</remarks>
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
    /// <remarks>Its members are kept for a trimmed build by SetSingleItemSource, which the page shows it through</remarks>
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

        [PGToolTip("Always a date: empty text is refused")]
        public DateTime Started { get; set; } = DateTime.Today;

        [PGToolTip("Empty for no date. Type one (friday, +3d, in two weeks) or pick one")]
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
        private const double kGridHeight = 420.0;

        private readonly PropertyGrid m_grid;
        private readonly ThemedCheckBox m_readOnlyCheck;

        // SetSingleItemSource keeps PropertyGridSample's members; Offset's type is a sub-object the grid expands, which
        // the generic doesn't reach, so it is kept here. Without it a fully trimmed build shows Offset with no X or Y.
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(SampleOffset))]
        public PropertyGridPage ()
            : base("PropertyGrid", "Give it an object and it shows a row per public property, with an editor picked by the property's type or a [PGEditor] key. Sub-objects expand, lists can add, remove and drag to reorder, and the PG* attributes label, group, order, hide and show rows.")
        {
            m_readOnlyCheck = new ThemedCheckBox { Title = "Read-only grid" };
            m_readOnlyCheck.Activated += this.OnReadOnlyActivated;
            this.AddDemo(m_readOnlyCheck, eFillStackCrossAlignment.Start);

            m_grid = new PropertyGrid { LabelColumnWidth = 180.0 };
            m_grid.Editors.RegisterStandardEditors();
            m_grid.SetSingleItemSource(new PropertyGridSample());
            m_grid.TranslatesAutoresizingMaskIntoConstraints = false;
            m_grid.HeightAnchor.ConstraintEqualTo((nfloat)kGridHeight).Active = true;
            this.AddDemo(m_grid);

            this.AddCode(
@"var grid = new PropertyGrid { LabelColumnWidth = 180 };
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
            m_readOnlyCheck.Activated -= this.OnReadOnlyActivated;
            m_grid.SingleItemSource = null;
        }

        private void OnReadOnlyActivated (object sender, EventArgs e)
        {
            m_grid.IsReadOnly = m_readOnlyCheck.State == NSCellStateValue.On;
        }
    }
}
