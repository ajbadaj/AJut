namespace TheAJutShowRoom.UI.Controls.UxUtils
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Windows;
    using System.Windows.Controls;
    using AJut.UX;
    using DPUtils = AJut.UX.DPUtils<AJutSingleInstanceAppExample>;

    public partial class AJutSingleInstanceAppExample : UserControl
    {
        public AJutSingleInstanceAppExample ()
        {
            this.InitializeComponent();
        }

        public static readonly DependencyProperty LaunchArgumentsProperty = DPUtils.Register(_ => _.LaunchArguments, "--open \"my notes.txt\"");
        public string LaunchArguments
        {
            get => (string)this.GetValue(LaunchArgumentsProperty);
            set => this.SetValue(LaunchArgumentsProperty, value);
        }

        private void StartAnotherCopy_OnClick (object sender, RoutedEventArgs e)
        {
            this.StartAnotherCopy();
        }

        private void StartAnotherCopyAndHang_OnClick (object sender, RoutedEventArgs e)
        {
            TimeSpan kHangTime = TimeSpan.FromSeconds(10);
            this.StartAnotherCopy();
            Thread.Sleep(kHangTime);
        }

        private void StartAnotherCopy ()
        {
            // Somewhere other than this copy's own folder, so the list shows whose folder arrived
            using Process? copy = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, this.LaunchArguments)
            {
                WorkingDirectory = Path.GetTempPath(),
            });
        }
    }
}
