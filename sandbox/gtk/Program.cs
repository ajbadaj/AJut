namespace AJutShowRoomGtk
{
    using System;
    using AJutShowRoomGtk.UI;

    public static class Program
    {
        // The desktop knows the app by this: its icon and window grouping, and that a second start is the same app
        private const string kAppId = "dev.ajut.showroom.gtk";

        private static ShowroomWindow g_window;

        public static int Main ()
        {
            Gtk.Application app = Gtk.Application.New(kAppId, Gio.ApplicationFlags.DefaultFlags);
            app.OnActivate += OnActivate;
            app.OnShutdown += OnShutdown;
            app.SetAccelsForAction("window.close", new[] { "<Control>w", "<Control>q" });
            return app.RunWithSynchronizationContext(null);
        }

        // Raised again in the running app when a second one is started
        private static void OnActivate (Gio.Application sender, EventArgs e)
        {
            if (g_window == null)
            {
                ShowroomApp.SetUp();
                ShowroomApp.StartTheming();
                g_window = ShowroomWindow.New();
                ((Gtk.Application)sender).AddWindow(g_window);
            }

            g_window.Present();
        }

        private static void OnShutdown (Gio.Application sender, EventArgs e) => ShowroomApp.StopTheming();
    }
}
