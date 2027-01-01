namespace TheAJutShowRoom
{
    using System;
    using System.Windows;
    using AJut.UX;

    /// <summary>
    /// The showroom's own Main, in place of the one WPF writes, so a second launch is handed over before an App is made
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main ()
        {
            // The folder is in the key so that showrooms built in different places still run side by side
            var config = new AJutSingleInstanceAppConfig($"AJut Show Room WPF|{AppContext.BaseDirectory}")
            {
                OnRunningAppNotAnswering = AskWhatToDo,
            };

            if (!AJutSingleInstanceApp.TryClaim(config))
            {
                return 0;
            }

            var app = new App();
            app.InitializeComponent();
            return app.Run();
        }

        private static eUnansweredLaunchResponse AskWhatToDo (UnansweredLaunch unanswered)
        {
            string why = unanswered.Reason == eUnansweredLaunchReason.AccessDenied
                ? "The show room is already running, and can't be reached. One of the two was probably run as administrator."
                : $"The show room is already running, and isn't answering (process {unanswered.RunningProcessId}).";

            MessageBoxResult choice = MessageBox.Show(
                $"{why}\n\nYes: try it again\nNo: start this one anyway\nCancel: close this one",
                "AJut Show Room",
                MessageBoxButton.YesNoCancel
            );

            switch (choice)
            {
                case MessageBoxResult.Yes:
                    return eUnansweredLaunchResponse.TryAgain;

                case MessageBoxResult.No:
                    return eUnansweredLaunchResponse.RunAnyway;

                default:
                    return eUnansweredLaunchResponse.EndThisCopy;
            }
        }
    }
}
