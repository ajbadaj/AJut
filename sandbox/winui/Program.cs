namespace AJutShowRoomWinUI
{
    using System;
    using AJut.UX;

    /// <summary>
    /// The showroom's own Main, in place of the one the XAML compiler writes, so a second launch is handed over before XAML
    /// starts. Keeping to one copy is optional: without this file, and DISABLE_XAML_GENERATED_MAIN in the project, the
    /// showroom starts as many copies as it's asked to.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main ()
        {
            // The folder is in the key so that showrooms built in different places still run side by side
            var config = new AJutSingleInstanceAppConfig($"AJut Show Room WinUI|{AppContext.BaseDirectory}")
            {
                OnRunningAppNotAnswering = AskWhatToDo,
            };

            if (!AJutSingleInstanceApp.TryClaim(config))
            {
                return;
            }

            // What the XAML compiler's own Main would have done
            XamlGeneratedProgram.XamlGeneratedMain();
        }

        private static eUnansweredLaunchResponse AskWhatToDo (UnansweredLaunch unanswered)
        {
            string why = unanswered.Reason == eUnansweredLaunchReason.AccessDenied
                ? "The show room is already running, and can't be reached. One of the two was probably run as administrator."
                : $"The show room is already running, and isn't answering (process {unanswered.RunningProcessId}).";

            switch (Win32MessageBox.AskYesNoCancel("AJut Show Room", $"{why}\n\nYes: try it again\nNo: start this one anyway\nCancel: close this one"))
            {
                case Win32MessageBox.eAnswer.Yes:
                    return eUnansweredLaunchResponse.TryAgain;

                case Win32MessageBox.eAnswer.No:
                    return eUnansweredLaunchResponse.RunAnyway;

                default:
                    return eUnansweredLaunchResponse.EndThisCopy;
            }
        }
    }
}
