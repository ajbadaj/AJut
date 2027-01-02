namespace AJutShowRoomGtk.UI.Utilities
{
    using System;
    using System.Collections.Specialized;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using AJut.UX.Controls;

    // AJutSingleInstanceApp in use, and how it compares with GTK's own. Program.cs claims and listens.
    public sealed class AJutSingleInstanceAppPage : ShowroomPage
    {
        private readonly Gtk.Entry m_arguments = Gtk.Entry.New();
        private readonly AJutButton m_start = MakeButton("Start another copy");
        private readonly AJutButton m_startAndHang = MakeButton("Start one, then hang for 10 seconds");
        private readonly Gtk.Label m_launches = ShowroomStyle.Body(String.Empty);

        // ===========[ Setup/Construction/Teardown ]===========================
        public AJutSingleInstanceAppPage ()
            : base("AJutSingleInstanceApp (optional)", "An app can keep to one running copy. It is up to the app: nothing in AJut turns this on. This showroom does call AJutSingleInstanceApp.TryClaim, in Program.cs, and keeps to one copy per build folder. Start it again, from here or from a terminal, and the new copy hands over its arguments and working folder, this window comes to the front, and the launch is listed below.")
        {
            const int kMostCharacters = 200;
            const int kArgumentsWidth = 300;

            // 1. Try it
            this.AddHeading("Try it");
            m_arguments.SetMaxLength(kMostCharacters);
            m_arguments.SetSizeRequest(kArgumentsWidth, -1);
            m_arguments.SetText("--open \"my notes.txt\"");
            this.AddLabeledDemo("Arguments for the new copy", m_arguments);

            m_start.Clicked += this.OnStartClicked;
            this.AddDemo(m_start);
            m_startAndHang.Clicked += this.OnStartAndHangClicked;
            this.AddDemo(m_startAndHang);
            this.AddText("When this window hangs, the new copy waits 3 seconds, then asks what to do.");

            this.AddLabeledDemo("Launches, newest first", m_launches);
            ShowroomApp.OtherLaunches.CollectionChanged += this.OnLaunchesChanged;
            this.RefreshLaunches();

            this.AddCode(
@"public static int Main ()
{
    if (!AJutSingleInstanceApp.TryClaim(new AJutSingleInstanceAppConfig(""My App"")))
    {
        return 0;
    }

    AJutSingleInstanceApp.AnotherLaunchArrived += OnAnotherLaunchArrived; // e.Arguments, e.WorkingFolder
    Gtk.Application app = Gtk.Application.New(""com.example.MyApp"", Gio.ApplicationFlags.NonUnique);
    ...
}"
            );

            // 2. The other way
            this.AddHeading("The other way: Gtk.Application");
            this.AddText("GTK has its own: a Gtk.Application with an id keeps to one copy by itself, and an app that uses it needs none of this. What an app gets from each:");
            this.AddComparison("Arguments and folder", "Given", "With the HandlesCommandLine flag. Without it, only that it was started again");
            this.AddComparison("Time limit", "AnswerTimeout, 3 seconds by default", "None with HandlesCommandLine: the second copy waits until it is answered");
            this.AddComparison("A hung app", "Counts as not answering, and the app decides what happens", "The second copy waits for it");
            this.AddComparison("Files, actions, and notifications from the desktop", "Only as arguments", "Signals for each");
            this.AddComparison("Other stacks", "The same on WPF, WinUI3, and AppKit", "GTK only");
        }

        protected override void OnTeardown ()
        {
            m_start.Clicked -= this.OnStartClicked;
            m_startAndHang.Clicked -= this.OnStartAndHangClicked;
            ShowroomApp.OtherLaunches.CollectionChanged -= this.OnLaunchesChanged;
        }

        // ===========[ Events ]================================================
        private void OnStartClicked (object sender, EventArgs e) => this.StartAnotherCopy();

        private void OnStartAndHangClicked (object sender, EventArgs e)
        {
            TimeSpan kHangTime = TimeSpan.FromSeconds(10);
            this.StartAnotherCopy();
            Thread.Sleep(kHangTime);
        }

        private void OnLaunchesChanged (object sender, NotifyCollectionChangedEventArgs e) => this.RefreshLaunches();

        // ===========[ Helper Methods ]========================================
        private void StartAnotherCopy ()
        {
            // Somewhere other than this copy's own folder, so the list shows whose folder arrived
            using Process copy = Process.Start(new ProcessStartInfo(Environment.ProcessPath, m_arguments.GetText())
            {
                WorkingDirectory = Path.GetTempPath(),
            });
        }

        private void RefreshLaunches ()
            => m_launches.SetText((ShowroomApp.OtherLaunches.Count == 0) ? "(none yet)" : String.Join("\n", ShowroomApp.OtherLaunches));

        private void AddComparison (string what, string withAJut, string withGtk)
            => this.AddLabeledDemo(what, ShowroomStyle.Body($"AJutSingleInstanceApp: {withAJut}.\nGtk.Application: {withGtk}."));

        private static AJutButton MakeButton (string title)
        {
            AJutButton button = AJutButton.New();
            button.Title = title;
            return button;
        }
    }
}
