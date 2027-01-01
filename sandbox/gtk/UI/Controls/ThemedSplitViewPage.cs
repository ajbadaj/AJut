namespace AJutShowRoomGtk.UI.Controls
{
    using AJut.UX.Controls;

    public sealed class ThemedSplitViewPage : ShowroomPage
    {
        private const int kDemoLength = 560;
        private const int kDemoHeight = 180;

        public ThemedSplitViewPage ()
            : base("ThemedSplitView", "Drag-to-resize panes, the role GridSplitter fills on WinUI3: any number of them, with a themed divider, a minimum pane size, and a starting split ratio. Drag a divider, or Tab to it and use the arrow keys.")
        {
            this.AddHeading("Side by side, starting at a third");
            this.AddDemo(MakeSplit(isVertical: true, ratio: 1.0 / 3.0, "Sidebar", "Contents"));

            this.AddHeading("Stacked, with a thicker divider and a 60 pixel minimum");
            ThemedSplitView stacked = MakeSplit(isVertical: false, ratio: 0.5, "Top", "Bottom");
            stacked.Thickness = 4.0;
            stacked.MinPanelSize = 60.0;
            this.AddDemo(stacked);

            this.AddHeading("Three panes, one to two to one");
            ThemedSplitView three = MakeSplit(isVertical: true, ratio: 0.5, "One", "Two", "One");
            three.SetPaneLengths(new[] { 1.0, 2.0, 1.0 });
            this.AddDemo(three);

            this.AddCode(
@"ThemedSplitView split = ThemedSplitView.New(isVertical: true);
split.InitialSplitRatio = 1.0 / 3.0;
split.MinPanelSize = 30.0;
split.AddPane(sidebar);
split.AddPane(contents);

// Every pane at once, as proportions or pixels
split.SetPaneLengths(new[] { 1.0, 2.0 });"
            );
        }

        private static ThemedSplitView MakeSplit (bool isVertical, double ratio, params string[] labels)
        {
            ThemedSplitView split = ThemedSplitView.New(isVertical);
            split.InitialSplitRatio = ratio;
            split.SetSizeRequest(kDemoLength, kDemoHeight);
            foreach (string label in labels)
            {
                split.AddPane(ShowroomStyle.Surface(ShowroomStyle.SidebarBackground, Gtk.Label.New(label)));
            }

            return split;
        }
    }
}
