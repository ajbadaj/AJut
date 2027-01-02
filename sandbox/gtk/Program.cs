namespace AJutShowRoomGtk
{
    using System;
    using AJut.UX;
    using AJutShowRoomGtk.UI;

    public static class Program
    {
        // The desktop knows the app by this: its icon and window grouping
        private const string kAppId = "dev.ajut.showroom.gtk";

        private static ShowroomWindow g_window;

        public static int Main ()
        {
            // Keeping to one copy is optional. Without this the showroom starts as many as it's asked to, or GTK keeps it to one if
            //  the application below isn't NonUnique. The folder is in the key so that showrooms built in different places still run
            //  side by side.
            var config = new AJutSingleInstanceAppConfig($"AJut Show Room GTK|{AppContext.BaseDirectory}")
            {
                OnRunningAppNotAnswering = NotAnsweringDialog.Ask,
            };

            if (!AJutSingleInstanceApp.TryClaim(config))
            {
                return 0;
            }

            // Lives as long as the app, so it's never unsubscribed
            AJutSingleInstanceApp.AnotherLaunchArrived += OnAnotherLaunchArrived;

            Gtk.Application app = Gtk.Application.New(kAppId, Gio.ApplicationFlags.NonUnique);
            app.OnActivate += OnActivate;
            app.OnShutdown += OnShutdown;
            app.SetAccelsForAction("window.close", new[] { "<Control>w", "<Control>q" });
            return app.RunWithSynchronizationContext(null);
        }

        private static void OnActivate (Gio.Application sender, EventArgs e)
        {
            ShowroomApp.SetUp();
            ShowroomApp.StartTheming();
            g_window = ShowroomWindow.New();
            ((Gtk.Application)sender).AddWindow(g_window);
            g_window.Present();
        }

        private static void OnAnotherLaunchArrived (object sender, AnotherLaunchEventArgs e)
        {
            ShowroomApp.OtherLaunches.Insert(0, $"{DateTime.Now:T}   {e.Arguments.Count} argument(s): [{String.Join("] [", e.Arguments)}]   from {e.WorkingFolder}");
            g_window?.Present();
        }

        private static void OnShutdown (Gio.Application sender, EventArgs e) => ShowroomApp.StopTheming();
    }
}
