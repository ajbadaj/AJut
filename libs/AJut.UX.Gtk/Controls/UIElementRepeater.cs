namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;

    // ===========[ UIElementRepeater ]==========================================
    // Shows DisplayChildren in Container, the GTK twin of WPF's UIElementRepeater: the container's
    // first children are kept the same as the collection's widgets, in its order, following its changes
    // when it raises them (an ObservableCollection, say), and any children the container has of its own
    // come after them and are left alone. The rules are AJut.UX's RepeaterChildSync, shared with every
    // stack's repeater.
    //
    // The container fills the repeater. It can be an AutoGrid, a SimpleWrapPanel, a Gtk.Box, or any
    // other widget that lays out whatever children it is given. Gtk.ListBox and Gtk.FlowBox are not:
    // they put each child in a widget of their own. A widget the collection has that is already in
    // some other widget is moved.
    //
    // It follows the collection's changes only while it is in a window, so a collection that outlives
    // the window doesn't keep the repeater. Back in one, it catches up on whatever changed in between.
    [GObject.Subclass<CustomWidget>]
    public partial class UIElementRepeater : CustomWidget
    {
        private readonly ContainerHost m_host = new ContainerHost();
        private RepeaterChildSync<Gtk.Widget> m_sync;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static UIElementRepeater New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            m_sync = new RepeaterChildSync<Gtk.Widget>(m_host);
            this.SetLayoutManager(Gtk.BinLayout.New());
            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        private void OnOwnRealize (Gtk.Widget sender, EventArgs e) => m_sync.StartFollowing();
        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => m_sync.StopFollowing();

        // ===========[ Properties ]============================================
        /// <summary>The widget the repeated ones go in, filling the repeater. The repeated ones move to a new one.</summary>
        public Gtk.Widget Container
        {
            get => m_host.Target;
            set
            {
                if (value == m_host.Target)
                {
                    return;
                }

                m_sync.RemoveAll();
                if (m_host.Target?.GetParent() == this)
                {
                    m_host.Target.Unparent();
                }

                m_host.Target = value;
                value?.SetParent(this);
                m_sync.Sync();
            }
        }

        /// <summary>The widgets to show in <see cref="Container"/>, in order. Null shows none.</summary>
        public IEnumerable<Gtk.Widget> DisplayChildren
        {
            get => (IEnumerable<Gtk.Widget>)m_sync.Source;
            set => m_sync.SetSource(value);
        }

        // ===========[ Public Interface Methods ]==============================
        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            if (m_host.Target != null)
            {
                this.SnapshotChild(m_host.Target, snapshot);
            }
        }

        // ===========[ Subclasses/structs ]====================================
        // Puts the repeated widgets in whichever widget is the container now. With none, there is nowhere to put them yet.
        private sealed class ContainerHost : IRepeaterChildHost<Gtk.Widget>
        {
            public Gtk.Widget Target { get; set; }

            public void InsertChild (int index, Gtk.Widget child)
            {
                if ((this.Target == null) || (child.GetParent() == this.Target))
                {
                    return;
                }

                if (child.GetParent() != null)
                {
                    child.Unparent();
                }

                // An AutoGrid has a widget of its own after its cells
                if (this.Target is AutoGrid grid)
                {
                    grid.Insert(index, child);
                    return;
                }

                Gtk.Widget next = this.Target.GetFirstChild();
                for (int place = 0; (place < index) && (next != null); ++place)
                {
                    next = next.GetNextSibling();
                }

                child.InsertBefore(this.Target, next);
            }

            public void RemoveChild (Gtk.Widget child)
            {
                if ((this.Target != null) && (child.GetParent() == this.Target))
                {
                    child.Unparent();
                }
            }
        }
    }
}
