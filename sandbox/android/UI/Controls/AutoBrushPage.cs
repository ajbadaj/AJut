namespace AJutShowRoomAndroid
{
    /// <summary>
    /// The Auto Brush page: what one color drives, the color math in AJut.UX behind it, and AutoBrushBorder. The AJut
    /// buttons' own accent is on the AJutButton page.
    /// </summary>
    public sealed class AutoBrushPage : ShowroomPage
    {
        public override string Title => "Auto Brush";

        public override int LayoutId => Resource.Layout.demo_auto_brush;

        public override int MarkupSourceId => Resource.Raw.demo_auto_brush_source;
    }
}
