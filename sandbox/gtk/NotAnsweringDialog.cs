namespace AJutShowRoomGtk
{
    using System;
    using System.Threading.Tasks;
    using AJut.UX;

    /// <summary>What a second copy of the showroom asks when the running one is hung. It has no application yet, so it runs GTK for just this.</summary>
    internal static class NotAnsweringDialog
    {
        // In the order of the dialog's buttons
        private static readonly eUnansweredLaunchResponse[] kResponses =
        {
            eUnansweredLaunchResponse.EndThisCopy,
            eUnansweredLaunchResponse.RunAnyway,
            eUnansweredLaunchResponse.TryAgain,
        };

        public static eUnansweredLaunchResponse Ask (UnansweredLaunch unanswered)
        {
            string why = unanswered.Reason == eUnansweredLaunchReason.AccessDenied
                ? "It can't be reached. One of the two was probably run with sudo."
                : $"It isn't answering (process {unanswered.RunningProcessId}).";

            Gtk.Module.Initialize();
            Gtk.AlertDialog dialog = Gtk.AlertDialog.NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            dialog.Message = "The show room is already running";
            dialog.Detail = why;
            dialog.Buttons = new[] { "Close this one", "Start this one anyway", "Try it again" };
            dialog.CancelButton = 0;

            Task<int> choice = dialog.ChooseAsync(null);
            while (!choice.IsCompleted)
            {
                GLib.MainContext.Default().Iteration(true);
            }

            return kResponses[choice.GetAwaiter().GetResult()];
        }
    }
}
