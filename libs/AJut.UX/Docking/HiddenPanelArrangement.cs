namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    // ===========[ HiddenPanelArrangement ]=====================================
    /// <summary>
    /// How the panels under one root zone were arranged, the hidden ones included, so showing a hidden panel puts it back where
    /// it was: at its place in the same tabs, or in the same place in the same split at the share of it that it had. Every panel
    /// hidden from the same root shares one. Kept in memory only, for as long as any of them is hidden.
    /// </summary>
    /// <remarks>
    /// Hiding a panel changes the tree it leaves, and a lot more can change before it is shown again. A zone it was alone in
    /// goes, a split left with one child collapses into it, and a root split takes that child's contents by copy, so the zones
    /// around a hidden panel are often not there to come back to. The panels in them are, wherever their zones went. So this
    /// keeps a tree of panels rather than zones, and finds a panel's way back by the ones it was among that are docked now: any
    /// in its tabs, then the nearest on either side of it in its split, then in each split around that.
    ///
    /// Each panel hidden takes the tree again as it is at that point, with the panels already hidden put back into it where they
    /// would go if they were shown then. A panel's place is so always known relative to the other hidden ones too, which is what
    /// brings a whole layout back as it was after every panel in it was hidden, whatever order they are shown in, and what was
    /// moved around in between is followed rather than undone.
    ///
    /// It never leads to another root: a panel hidden from the main window doesn't follow a neighbor out into a tearoff.
    /// </remarks>
    internal sealed class HiddenPanelArrangement
    {
        private Node m_tree;

        // ===========[ Setup/Construction/Teardown ]===========================
        private HiddenPanelArrangement (DockZoneViewModel root)
        {
            this.Root = root;
            m_tree = new Node(root, keepZones: false);
        }

        /// <summary>
        /// The arrangement <paramref name="panel"/> is part of, brought up to date before it is taken out, or null when it isn't
        /// docked. <paramref name="alreadyHidden"/> is every panel hidden before it.
        /// </summary>
        public static HiddenPanelArrangement? Remember (DockingContentAdapterModel panel, IReadOnlyList<DockPanelAddRemoveUISync.HiddenPanelRecord> alreadyHidden)
        {
            if (panel.Location == null)
            {
                return null;
            }

            DockZoneViewModel root = panel.Location.FindRoot();
            HiddenPanelArrangement? existing = alreadyHidden.Select(hidden => hidden.Arrangement).FirstOrDefault(arrangement => arrangement?.Root == root);
            if (existing == null)
            {
                return new HiddenPanelArrangement(root);
            }

            var current = new Node(root, keepZones: false);
            foreach (DockPanelAddRemoveUISync.HiddenPanelRecord hidden in alreadyHidden.Where(h => h.Arrangement == existing))
            {
                existing.FindSpot(hidden.Adapter, current).Add(hidden.Adapter);
            }

            existing.m_tree = current;
            return existing;
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The root zone these panels were docked under. Set when the tearoff that root was in closed and another was made in
        /// its place, so the panels hidden from it all go back to the one window.
        /// </summary>
        public DockZoneViewModel Root { get; set; }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// Docks <paramref name="panel"/> back where it was and selects it. When nothing it was among is docked, it goes in the
        /// first zone under the same root that takes panels. False, with nothing docked, when that root is gone.
        /// </summary>
        public bool TryRestore (DockingContentAdapterModel panel, IDockingManager manager)
        {
            if (!manager.GetAllRoots().Contains(this.Root))
            {
                return false;
            }

            Spot spot = this.FindSpot(panel, new Node(this.Root, keepZones: true));
            return spot.Direction == eDockInsertionDirection.AddToTabbedDisplay
                ? DockInTabs(panel, spot)
                : DockInSplit(panel, spot, manager);
        }

        // ===========[ Helper Methods ]========================================
        // Where panel goes in current, which is what is docked under the root now
        private Spot FindSpot (DockingContentAdapterModel panel, Node current)
        {
            Node? place = m_tree.FindLeafWith(panel);
            if (place != null)
            {
                // 1. Into its tabs, wherever the first of them still docked is
                foreach (DockingContentAdapterModel tab in place.Panels.Where(other => other != panel))
                {
                    if (current.FindLeafWith(tab) is Node tabs)
                    {
                        return Spot.InTabs(tabs, FindTabIndex(panel, place, tabs));
                    }
                }

                // 2. Beside the nearest thing it was beside, from its own split outward. The one after it is tried before the
                //    one before it at the same distance.
                for (Node child = place; child.Parent is Node split; child = child.Parent)
                {
                    int index = split.Children.IndexOf(child);
                    for (int distance = 1; distance < split.Children.Count; ++distance)
                    {
                        if (split.Children.ElementAtOrDefault(index + distance) is Node after
                            && FindBeside(after, current, split.Orientation, isBefore: true) is Node beforeThis)
                        {
                            return Spot.Beside(beforeThis, split.Orientation, isBefore: true, ShareOf(child, current));
                        }

                        if (index - distance >= 0
                            && FindBeside(split.Children[index - distance], current, split.Orientation, isBefore: false) is Node afterThis)
                        {
                            return Spot.Beside(afterThis, split.Orientation, isBefore: false, ShareOf(child, current));
                        }
                    }
                }
            }

            // 3. Nothing it was among is docked
            Node firstLeaf = current;
            while (firstLeaf.Children.Count > 0)
            {
                firstLeaf = firstLeaf.Children[0];
            }

            return Spot.InTabs(firstLeaf, firstLeaf.Panels.Count());
        }

        // Where in current to go to be beside what neighbor was, or null when none of its panels is docked now. That is what
        //  holds all of the ones that are and no others, or else what the first of them is in.
        private static Node? FindBeside (Node neighbor, Node current, eDockOrientation orientation, bool isBefore)
        {
            List<DockingContentAdapterModel> panels = neighbor.AllPanels().ToList();
            List<Node> leaves = panels.Select(current.FindLeafWith).Where(leaf => leaf != null).Select(leaf => leaf!).Distinct().ToList();
            if (leaves.Count == 0)
            {
                return null;
            }

            Node holder = leaves[0];
            while (!leaves.All(holder.Holds))
            {
                holder = holder.Parent!;
            }

            if (!holder.AllPanels().All(panels.Contains))
            {
                holder = leaves[0];
            }

            // Beside a split that runs the same way is beside the child at that end of it, or one split would end up nested in
            //  another running the same way
            while (holder.Children.Count > 0 && holder.Orientation == orientation)
            {
                holder = isBefore ? holder.Children[0] : holder.Children[holder.Children.Count - 1];
            }

            return holder;
        }

        // The part of its split child takes up once it is back among the rest of the split that is docked now, or null when the
        //  split was never measured
        private static double? ShareOf (Node child, Node current)
        {
            double docked = child.Parent!.Children
                .Where(other => other != child && other.AllPanels().Any(panel => current.FindLeafWith(panel) != null))
                .Sum(other => other.Size);

            return (child.Size > 0.0 && docked > 0.0) ? child.Size / (child.Size + docked) : null;
        }

        // Where in tabs the panel goes: after the nearest of the ones that were before it, or before the nearest of the ones
        //  that were after it, or last when none of them is there
        private static int FindTabIndex (DockingContentAdapterModel panel, Node place, Node tabs)
        {
            List<DockingContentAdapterModel> order = place.Panels.ToList();
            List<DockingContentAdapterModel> present = tabs.Panels.ToList();
            int ownIndex = order.IndexOf(panel);
            for (int index = ownIndex - 1; index >= 0; --index)
            {
                if (present.Contains(order[index]))
                {
                    return present.IndexOf(order[index]) + 1;
                }
            }

            for (int index = ownIndex + 1; index < order.Count; ++index)
            {
                if (present.Contains(order[index]))
                {
                    return present.IndexOf(order[index]);
                }
            }

            return present.Count;
        }

        private static bool DockInTabs (DockingContentAdapterModel panel, Spot spot)
        {
            DockZoneViewModel zone = spot.Target.Zone!;
            if (!zone.InsertDockedContent(spot.TabIndex, panel))
            {
                return false;
            }

            zone.SelectedIndex = spot.TabIndex;
            return true;
        }

        private static bool DockInSplit (DockingContentAdapterModel panel, Spot spot, IDockingManager manager)
        {
            DockZoneViewModel zone = spot.Target.Zone!;
            bool isHorizontal = spot.Orientation == eDockOrientation.Horizontal;

            // 1. How the split it goes into is divided now: one that already runs the right way takes it as another child, and
            //    otherwise the zone it goes beside is split in two
            IEnumerable<DockZoneViewModel> divided = zone.Parent?.Orientation == spot.Orientation
                ? zone.Parent!.Children
                : new[] { zone };
            List<double> sizes = divided.Select(child => LengthOf(child, isHorizontal)).ToList();
            double total = sizes.Sum();
            bool canSize = (spot.Share != null) && sizes.All(size => size > 0.0);
            double share = spot.Share ?? 0.0;

            // 2. Dropped in the way a drag would be. A stack's zone control divides a split by the sizes its children pass along,
            //    so this passes along the one that comes to its share once the rest have made room for it.
            var ownZone = new DockZoneViewModel(manager);
            ownZone.AddDockedContent(panel);
            if (canSize)
            {
                double length = total * share / (1.0 - share);
                double breadth = LengthOf(zone, !isHorizontal);
                ownZone.StorePassAlongUISize(isHorizontal ? new DockZoneSize(length, breadth) : new DockZoneSize(breadth, length));
            }

            if (!zone.DropAddSiblingIntoDock(ownZone, spot.Direction))
            {
                ownZone.RemoveDockedContent(panel);
                return false;
            }

            // 3. It takes its share, and the rest keep their proportions to each other
            if (canSize && ownZone.Parent is DockZoneViewModel split)
            {
                List<double> targetSizes = sizes.Select(size => size * (1.0 - share)).ToList();
                targetSizes.Insert(split.Children.IndexOf(ownZone), total * share);
                DockZoneViewModel.EnforceMinPanelDimensions(targetSizes, total, manager.MinPanelDimension);
                split.UI?.SetTargetSizeAsync(targetSizes);
            }

            return true;
        }

        // A zone's width or height, 0 before it has a control to measure
        private static double LengthOf (DockZoneViewModel zone, bool isHorizontal)
        {
            DockZoneSize size = zone.UI?.RenderSize ?? DockZoneSize.Empty;
            return isHorizontal ? size.Width : size.Height;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>Where a panel goes in a tree: into the tabs of a leaf, or beside a node in a split</summary>
        private readonly record struct Spot (Node Target, eDockInsertionDirection Direction, int TabIndex, double? Share)
        {
            public static Spot InTabs (Node leaf, int tabIndex) => new Spot(leaf, eDockInsertionDirection.AddToTabbedDisplay, tabIndex, null);

            public static Spot Beside (Node target, eDockOrientation orientation, bool isBefore, double? share)
            {
                eDockInsertionDirection direction = orientation == eDockOrientation.Horizontal
                    ? (isBefore ? eDockInsertionDirection.Left : eDockInsertionDirection.Right)
                    : (isBefore ? eDockInsertionDirection.Top : eDockInsertionDirection.Bottom);
                return new Spot(target, direction, 0, share);
            }

            /// <summary>Which way the split it goes into runs</summary>
            public eDockOrientation Orientation => this.Direction is eDockInsertionDirection.Left or eDockInsertionDirection.Right
                ? eDockOrientation.Horizontal
                : eDockOrientation.Vertical;

            /// <summary>Puts the panel at this spot in the tree, the way docking it there changes the zones</summary>
            public void Add (DockingContentAdapterModel panel)
            {
                if (this.Direction == eDockInsertionDirection.AddToTabbedDisplay)
                {
                    this.Target.InsertPanel(this.TabIndex, panel);
                    return;
                }

                bool isBefore = this.Direction is eDockInsertionDirection.Left or eDockInsertionDirection.Top;
                this.Target.SplitFor(panel, this.Orientation, isBefore, this.Share);
            }
        }

        /// <summary>
        /// A dock zone as a remembered arrangement keeps it: a split's children and how they divide it, or a leaf's panels in tab
        /// order
        /// </summary>
        private sealed class Node
        {
            // Weak, since a panel closed for good while others are hidden must not be kept by them
            private readonly List<WeakReference<DockingContentAdapterModel>> m_panels = new List<WeakReference<DockingContentAdapterModel>>();

            private Node () { }

            /// <summary>Copies a zone and everything in it. The zones themselves are only kept on request, for a tree used at once.</summary>
            public Node (DockZoneViewModel zone, bool keepZones)
            {
                this.Zone = keepZones ? zone : null;
                this.Orientation = zone.Orientation;
                foreach (DockingContentAdapterModel panel in zone.DockedContent)
                {
                    this.InsertPanel(m_panels.Count, panel);
                }

                foreach (DockZoneViewModel childZone in zone.Children)
                {
                    this.Children.Add(new Node(childZone, keepZones)
                    {
                        Parent = this,
                        Size = LengthOf(childZone, zone.Orientation == eDockOrientation.Horizontal),
                    });
                }
            }

            public DockZoneViewModel? Zone { get; }
            public Node? Parent { get; private set; }
            public List<Node> Children { get; } = new List<Node>();
            public eDockOrientation Orientation { get; private set; }

            /// <summary>How much of its split it takes up, relative to the split's other children. 0 when it was never measured.</summary>
            public double Size { get; private set; }

            /// <summary>The panels in its tabs, in order, without those closed for good since</summary>
            public IEnumerable<DockingContentAdapterModel> Panels
            {
                get
                {
                    foreach (WeakReference<DockingContentAdapterModel> reference in m_panels)
                    {
                        if (reference.TryGetTarget(out DockingContentAdapterModel? panel))
                        {
                            yield return panel;
                        }
                    }
                }
            }

            public IEnumerable<DockingContentAdapterModel> AllPanels () => this.Panels.Concat(this.Children.SelectMany(child => child.AllPanels()));

            public Node? FindLeafWith (DockingContentAdapterModel panel)
                => this.Panels.Contains(panel) ? this : this.Children.Select(child => child.FindLeafWith(panel)).FirstOrDefault(leaf => leaf != null);

            /// <summary>Whether a node is this one or anywhere inside it</summary>
            public bool Holds (Node node) => (node == this) || (node.Parent != null && this.Holds(node.Parent));

            public void InsertPanel (int index, DockingContentAdapterModel panel) => m_panels.Insert(index, new WeakReference<DockingContentAdapterModel>(panel));

            /// <summary>
            /// Adds a leaf holding a panel beside this node: as another child of its split when that runs the right way, or else
            /// by splitting this node in two
            /// </summary>
            public void SplitFor (DockingContentAdapterModel panel, eDockOrientation orientation, bool isBefore, double? share)
            {
                var added = new Node { Orientation = eDockOrientation.Single };
                added.InsertPanel(0, panel);

                Node split = this;
                int index;
                if (this.Parent?.Orientation == orientation)
                {
                    split = this.Parent;
                    index = split.Children.IndexOf(this) + (isBefore ? 0 : 1);
                }
                else
                {
                    // This node becomes the split, so whatever refers to it (its parent, or the tree it is the root of) still does
                    var contents = new Node { Orientation = this.Orientation, Parent = this, Size = 1.0 };
                    contents.m_panels.AddRange(m_panels);
                    contents.Children.AddRange(this.Children);
                    contents.Children.ForEach(child => child.Parent = contents);

                    m_panels.Clear();
                    this.Children.Clear();
                    this.Children.Add(contents);
                    this.Orientation = orientation;
                    index = isBefore ? 0 : 1;
                }

                double rest = split.Children.Sum(child => child.Size);
                added.Parent = split;
                added.Size = share != null ? rest * share.Value / (1.0 - share.Value) : 0.0;
                split.Children.Insert(index, added);
            }
        }
    }
}
