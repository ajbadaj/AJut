namespace AJutShowRoomWinUI.UI.UxUtils
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using AJut.UX;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using DPUtils = AJut.UX.DPUtils<AJutSingleInstanceAppPage>;

    /// <summary>One line of the page's table</summary>
    public sealed record AJutSingleInstanceAppComparisonRow (string What, string WithAJut, string WithAppInstance);

    /// <summary>
    /// AJutSingleInstanceApp in use, and how it compares with Windows App SDK's own. Program.cs claims, and App.xaml.cs listens.
    /// </summary>
    public sealed partial class AJutSingleInstanceAppPage : Page
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutSingleInstanceAppPage ()
        {
            this.InitializeComponent();
        }

        // ===========[ Dependency Properties ]=================================
        public static readonly DependencyProperty LaunchArgumentsProperty = DPUtils.Register(_ => _.LaunchArguments, "--open \"my notes.txt\"");
        public string LaunchArguments
        {
            get => (string)this.GetValue(LaunchArgumentsProperty);
            set => this.SetValue(LaunchArgumentsProperty, value);
        }

        // ===========[ Properties ]============================================
        public ObservableCollection<string> Launches => App.OtherLaunches;

        public IReadOnlyList<AJutSingleInstanceAppComparisonRow> Comparison { get; } = new[]
        {
            new AJutSingleInstanceAppComparisonRow("Working folder", "Given", "Not sent"),
            new AJutSingleInstanceAppComparisonRow("Arguments", "A list, as Main gets them", "One string, which starts with the program's path when unpackaged"),
            new AJutSingleInstanceAppComparisonRow("Files, links, and notifications", "In the event's Activation", "The same object"),
            new AJutSingleInstanceAppComparisonRow("Time limit", "AnswerTimeout, 3 seconds by default", "None: the second copy waits until it is answered"),
            new AJutSingleInstanceAppComparisonRow("A hung app", "Counts as not answering, and the app decides what happens", "Still answers, since its event is raised on a background thread"),
            new AJutSingleInstanceAppComparisonRow("The same app in two folders", "One app, if the key is the same", "Always two apps"),
        };

        // ===========[ Events ]================================================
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

        // ===========[ Helper Methods ]========================================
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
