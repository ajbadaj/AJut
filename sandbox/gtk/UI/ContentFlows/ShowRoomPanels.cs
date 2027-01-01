namespace AJutShowRoomGtk.UI.ContentFlows
{
    using System;
    using System.Globalization;
    using AJut;
    using AJut.TypeManagement;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.Theming;

    // ===========[ ShowRoomPanelState ]=========================================
    /// <summary>
    /// What a <see cref="ShowRoomPanel"/> keeps in a saved layout. The type ids match the other showrooms', so a layout saved by one
    /// loads in another.
    /// </summary>
    [TypeId("ShowRoomPanelState")]
    public class ShowRoomPanelState
    {
        public string Label { get; set; }
        public double Value { get; set; }
    }

    // ===========[ ShowRoomPanel ]==============================================
    /// <summary>
    /// The docking demo's panel: a label, a value saved with the layout, and a "Block close" box that vetoes closing it, so the close
    /// veto can be tried by hand
    /// </summary>
    [TypeId("ShowRoomPanel")]
    [GObject.Subclass<ThemedView>]
    public partial class ShowRoomPanel : ThemedView, IDockableDisplayElement
    {
        private readonly PanelModel m_model = new PanelModel();
        private readonly BindingSet m_bindings = new BindingSet();

        // ===========[ Setup/Construction/Teardown ]===========================
        public static new ShowRoomPanel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            const int kSpaceBetween = 6;
            const int kValueCharacters = 14;

            // No background of its own: the zone's panel background shows through, the same color as the selected tab
            Gtk.Label label = ShowroomStyle.Heading(String.Empty);
            label.SetHalign(Gtk.Align.Center);
            m_bindings.BindLabel(label, m_model, nameof(PanelModel.Label), this.ReadLabel);

            Gtk.Entry value = Gtk.Entry.New();
            value.SetPlaceholderText("Value (double)");
            value.SetMaxWidthChars(kValueCharacters);
            m_bindings.BindText(value, m_model, nameof(PanelModel.ValueText), this.ReadValueText, this.WriteValueText, commitOnly: true);

            Gtk.CheckButton blockClose = Gtk.CheckButton.NewWithLabel("Block close");
            m_bindings.BindChecked(blockClose, m_model, nameof(PanelModel.IsBlockingClose), this.ReadIsBlockingClose, this.WriteIsBlockingClose);

            Gtk.Box stack = Gtk.Box.New(Gtk.Orientation.Vertical, kSpaceBetween);
            stack.SetHalign(Gtk.Align.Center);
            stack.SetValign(Gtk.Align.Center);
            stack.Append(label);
            stack.Append(value);
            stack.Append(blockClose);
            this.Child = stack;
        }

        // ===========[ Properties ]============================================
        /// <summary>The panel's name, shown on it and used as its title</summary>
        public string Label
        {
            get => m_model.Label;
            set
            {
                m_model.Label = value;
                if (this.DockingAdapter != null)
                {
                    this.DockingAdapter.TitleContent = value;
                }
            }
        }

        /// <summary>A value saved and loaded with the layout, which "Set All Values" changes on every panel</summary>
        public double Value
        {
            get => m_model.Value;
            set => m_model.Value = value;
        }

        /// <summary>Whether the panel refuses to close, as its box says</summary>
        public bool IsBlockingClose
        {
            get => m_model.IsBlockingClose;
            set => m_model.IsBlockingClose = value;
        }

        public DockingContentAdapterModel DockingAdapter { get; private set; }

        // ===========[ IDockableDisplayElement Implementations ]===============
        // The adapter is built for this panel and dropped with it, so its subscriptions live exactly as long as the panel does
        public virtual void Setup (DockingContentAdapterModel adapter)
        {
            this.DockingAdapter = adapter;
            adapter.CanClose -= this.OnCanClose;
            adapter.CanClose += this.OnCanClose;
            adapter.Closed -= this.OnClosed;
            adapter.Closed += this.OnClosed;
            adapter.TitleContent = m_model.Label;
        }

        public object GenerateState () => new ShowRoomPanelState { Label = m_model.Label, Value = m_model.Value };

        public void ApplyState (object state)
        {
            if (state is ShowRoomPanelState typed)
            {
                this.Label = typed.Label;
                this.Value = typed.Value;
            }
        }

        private void OnCanClose (object sender, IsReadyToCloseEventArgs e)
        {
            if (m_model.IsBlockingClose)
            {
                e.IsReadyToClose = false;
            }
        }

        // Closed for good. The bindings hold the panel through its own entry and box until they are let go of.
        private void OnClosed (object sender, ClosedEventArgs e)
        {
            this.DockingAdapter.CanClose -= this.OnCanClose;
            this.DockingAdapter.Closed -= this.OnClosed;
            m_bindings.Dispose();
        }

        // ===========[ Helper Methods ]========================================
        private string ReadLabel () => m_model.Label;
        private string ReadValueText () => m_model.ValueText;
        private void WriteValueText (string text) => m_model.ValueText = text;
        private bool ReadIsBlockingClose () => m_model.IsBlockingClose;
        private void WriteIsBlockingClose (bool isBlocking) => m_model.IsBlockingClose = isBlocking;

        // ===========[ Subclasses/structs ]====================================
        // What the panel shows, for its bindings. Text that doesn't parse as a number puts the last good value back.
        private sealed class PanelModel : NotifyPropertyChanged
        {
            private string m_label = "Panel";
            private double m_value;
            private bool m_isBlockingClose;

            public string Label
            {
                get => m_label;
                set => this.SetAndRaiseIfChanged(ref m_label, value);
            }

            public double Value
            {
                get => m_value;
                set => this.SetAndRaiseIfChanged(ref m_value, value, nameof(this.Value), nameof(this.ValueText));
            }

            public string ValueText
            {
                get => m_value.ToString("G", CultureInfo.InvariantCulture);
                set
                {
                    if (Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                    {
                        this.Value = parsed;
                    }
                    else
                    {
                        this.RaisePropertyChanged(nameof(this.ValueText));
                    }
                }
            }

            public bool IsBlockingClose
            {
                get => m_isBlockingClose;
                set => this.SetAndRaiseIfChanged(ref m_isBlockingClose, value);
            }
        }
    }

    /// <summary>The single instance panel: closing it only hides it</summary>
    [TypeId("ShowRoomPanel-single-inst")]
    [GObject.Subclass<ShowRoomPanel>]
    public partial class SingleInstanceShowRoomPanel : ShowRoomPanel
    {
        public static new SingleInstanceShowRoomPanel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        public override void Setup (DockingContentAdapterModel adapter)
        {
            base.Setup(adapter);
            adapter.HideDontClose = true;
        }
    }

    /// <summary>A single instance panel always in the layout and kept out of the toolbar and menu, the way an app's infrastructure panel would be</summary>
    [TypeId("ShowRoomPanel-hidden-infra")]
    [GObject.Subclass<ShowRoomPanel>]
    public partial class HiddenInfraShowRoomPanel : ShowRoomPanel
    {
        public static new HiddenInfraShowRoomPanel New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        public override void Setup (DockingContentAdapterModel adapter)
        {
            base.Setup(adapter);
            this.Label = "Hidden Infra";
        }
    }
}
