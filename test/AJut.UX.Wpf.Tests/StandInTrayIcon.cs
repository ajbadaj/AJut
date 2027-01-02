namespace AJut.UX.Tests
{
    /// <summary>A tray icon that counts as shown, with nothing put in the real notification area</summary>
    internal sealed class StandInTrayIcon : TrayIconBase
    {
        protected override void OnShow () { }
        protected override void OnHide () { }
        protected override void OnToolTipChanged () { }
        protected override void OnImageChanged () { }
        protected override void OnDispose () { }
    }
}
