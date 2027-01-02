namespace AJutShowRoomAppKit.UI.Utilities
{
    using System;
    using System.Collections.Specialized;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using AJut.UX.Controls;
    using AppKit;

    // AJutSingleInstanceApp in use, and which part of it the Mac does by itself. Program.cs claims, and AppDelegate.cs listens.
    public sealed class AJutSingleInstanceAppPage : ShowroomPage
    {
        private readonly ThemedTextField m_arguments = new ThemedTextField { StringValue = "--open \"my notes.txt\"" };
        private readonly AJutButton m_start = new AJutButton { Title = "Start another copy" };
        private readonly AJutButton m_startAndHang = new AJutButton { Title = "Start one, then hang for 10 seconds" };
        private readonly NSTextField m_launches = ShowroomStyle.Body(String.Empty);

        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutSingleInstanceAppPage ()
            : base("AJutSingleInstanceApp (optional)", "An app can keep to one running copy. It is up to the app: nothing in AJut turns this on. This showroom does call AJutSingleInstanceApp.TryClaim, in Program.cs, and keeps to one copy per build folder. Start it again from here, and the new copy hands over its arguments and working folder, this window comes to the front, and the launch is listed below.")
        {
            const double kArgumentsWidth = 300.0;

            // 1. Try it
            this.AddHeading("Try it");
            m_arguments.TranslatesAutoresizingMaskIntoConstraints = false;
            m_arguments.WidthAnchor.ConstraintEqualTo((nfloat)kArgumentsWidth).Active = true;
            this.AddLabeledDemo("Arguments for the new copy", m_arguments);

            m_start.Activated += this.OnStartActivated;
            this.AddDemo(m_start, eFillStackCrossAlignment.Start);
            m_startAndHang.Activated += this.OnStartAndHangActivated;
            this.AddDemo(m_startAndHang, eFillStackCrossAlignment.Start);
            this.AddText("When this window hangs, the new copy waits 3 seconds, then asks what to do.");

            this.AddHeading("Launches, newest first");
            this.AddDemo(m_launches);
            AppDelegate.OtherLaunches.CollectionChanged += this.OnLaunchesChanged;
            this.RefreshLaunches();

            this.AddCode(
@"public static void Main (string[] args)
{
    if (!AJutSingleInstanceApp.TryClaim(new AJutSingleInstanceAppConfig(""My App"")))
    {
        return;
    }

    AJutSingleInstanceApp.AnotherLaunchArrived += OnAnotherLaunchArrived; // e.Arguments, e.WorkingFolder
    NSApplication.Init();
    ...
}"
            );

            // 2. What the Mac does
            this.AddHeading("What the Mac does by itself");
            this.AddText("Opening an app that is running, from Finder, the Dock, or a file, starts no second copy, and the app's own delegate hears of it. Open this showroom again in Finder, and the list says so. What an app gets from each:");
            this.AddComparison("Opened from Finder or the Dock", "not raised, as there is no second copy", "ApplicationShouldHandleReopen");
            this.AddComparison("Opened with a file or a link", "not raised", "OpenUrls");
            this.AddComparison("Started from a terminal, or by another program", "given to the running copy", "a second copy starts");
            this.AddComparison("Arguments and working folder", "given", "not sent");
            this.AddComparison("A hung app", "counts as not answering, and the app decides what happens", "opening it does nothing");
        }

        protected override void OnTeardown ()
        {
            m_start.Activated -= this.OnStartActivated;
            m_startAndHang.Activated -= this.OnStartAndHangActivated;
            AppDelegate.OtherLaunches.CollectionChanged -= this.OnLaunchesChanged;
        }

        // ===========[ Events ]================================================
        private void OnStartActivated (object sender, EventArgs e) => this.StartAnotherCopy();

        private void OnStartAndHangActivated (object sender, EventArgs e)
        {
            TimeSpan kHangTime = TimeSpan.FromSeconds(10);
            this.StartAnotherCopy();
            Thread.Sleep(kHangTime);
        }

        private void OnLaunchesChanged (object sender, NotifyCollectionChangedEventArgs e) => this.RefreshLaunches();

        // ===========[ Helper Methods ]========================================
        private void StartAnotherCopy ()
        {
            // Somewhere other than this copy's own folder, so the list shows whose folder arrived. .NET moves the new copy to its
            //  .app folder before its Main runs, so the folder has to be in PWD too, which is where a terminal has it.
            string folder = Path.GetTempPath();
            var start = new ProcessStartInfo(Environment.ProcessPath, m_arguments.StringValue) { WorkingDirectory = folder };
            start.Environment["PWD"] = folder;
            using Process copy = Process.Start(start);
        }

        private void RefreshLaunches ()
            => m_launches.StringValue = (AppDelegate.OtherLaunches.Count == 0) ? "(none yet)" : String.Join("\n", AppDelegate.OtherLaunches);

        private void AddComparison (string what, string withAJut, string withTheMac)
            => this.AddText($"{what}\n    AJutSingleInstanceApp: {withAJut}\n    The Mac: {withTheMac}");
    }
}
