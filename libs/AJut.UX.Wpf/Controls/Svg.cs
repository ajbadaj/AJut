namespace AJut.UX.Controls
{
    using System.Windows;
    using System.Windows.Controls;
    using AJut.Storage;
    using DPUtils = DPUtils<Svg>;

    // ===========[ Svg ]============================================================
    // WinUI3 port: not applicable - WinUI3 shows an SVG through an Image with an SvgImageSource.
    public class Svg : Control
    {

        // ===========================[ Construction ]============================================
        public Svg ()
        {
        }

        static Svg ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(Svg), new FrameworkPropertyMetadata(typeof(Svg)));
        }

        public static readonly DependencyProperty SourceProperty = DPUtils.Register(_ => _.Source, (d, e) => d.OnSourceChanged(e.NewValue));
        public SvgSource Source
        {
            get => (SvgSource)this.GetValue(SourceProperty);
            set => this.SetValue(SourceProperty, value);
        }

        private static readonly DependencyPropertyKey ItemsPropertyKey = DPUtils.RegisterReadOnly(_ => _.Items);
        public static readonly DependencyProperty ItemsProperty = ItemsPropertyKey.DependencyProperty;
        public ObservableFlatTreeStore<SvgTreeElement> Items
        {
            get => (ObservableFlatTreeStore<SvgTreeElement>)this.GetValue(ItemsProperty);
            protected set => this.SetValue(ItemsPropertyKey, value);
        }

        private void OnSourceChanged (SvgSource newSource)
        {
            ObservableFlatTreeStore<SvgTreeElement> oldItems = this.Items;
            this.Items = new WeaklyFollowingItems(newSource?.Root);

            // After the new ones are in place, so what is drawn goes straight from the old to the new
            oldItems?.Clear();
        }

        // ===========================[ Subclasses/structs ]======================================

        // The elements of a source, hearing the source weakly. One source is often shared by many controls (an icon in a list's
        //  rows, or in a menu that builds its entries each time it opens) and outlives them. The store subscribes to every
        //  element it holds, so an ordinary one would be kept by the source for good, once for each control that ever showed it.
        //
        // The store calls OnObserve once it has subscribed to an element, and Disregard is its way of undoing that. What takes
        //  its place is WPF's WeakEventManager, which holds this store weakly and clears up after one that is gone.
        private sealed class WeaklyFollowingItems : ObservableFlatTreeStore<SvgTreeElement>
        {
            public WeaklyFollowingItems (SvgTreeElement root) : base(root)
            {
            }

            protected override void OnObserve (SvgTreeElement node)
            {
                this.Disregard(node);
                WeakEventManager<SvgTreeElement, TreeNodeInsertedEventArgs>.AddHandler(node, nameof(SvgTreeElement.ChildInserted), this.Element_OnChildInserted);
                WeakEventManager<SvgTreeElement, EventArgs<IObservableTreeNode>>.AddHandler(node, nameof(SvgTreeElement.ChildRemoved), this.Element_OnChildRemoved);
            }

            protected override void OnDisregard (SvgTreeElement node)
            {
                WeakEventManager<SvgTreeElement, TreeNodeInsertedEventArgs>.RemoveHandler(node, nameof(SvgTreeElement.ChildInserted), this.Element_OnChildInserted);
                WeakEventManager<SvgTreeElement, EventArgs<IObservableTreeNode>>.RemoveHandler(node, nameof(SvgTreeElement.ChildRemoved), this.Element_OnChildRemoved);
            }

            private void Element_OnChildInserted (object sender, TreeNodeInsertedEventArgs e)
            {
                this.OnNodeAdded((SvgTreeElement)sender, e.InsertIndex, (SvgTreeElement)e.Node);
            }

            private void Element_OnChildRemoved (object sender, EventArgs<IObservableTreeNode> e)
            {
                this.OnNodeRemoved((SvgTreeElement)e.Value);
            }
        }
    }
}