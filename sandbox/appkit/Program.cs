namespace AJutShowRoomAppKit
{
    using System;
    using AJut.UX;
    using AppKit;

    public static class Program
    {
        public static void Main (string[] args)
        {
            // Keeping to one copy is optional. Without this, a second one starts when a terminal or another program asks for it. The
            //  folder is in the key so that showrooms built in different places still run side by side.
            var config = new AJutSingleInstanceAppConfig($"AJut Show Room AppKit|{AppContext.BaseDirectory}")
            {
                OnRunningAppNotAnswering = AskWhatToDo,
            };

            if (!AJutSingleInstanceApp.TryClaim(config))
            {
                return;
            }

            NSApplication.Init();
            NSApplication.SharedApplication.Delegate = new AppDelegate();
            NSApplication.Main(args);
        }

        private static eUnansweredLaunchResponse AskWhatToDo (UnansweredLaunch unanswered)
        {
            string why = unanswered.Reason == eUnansweredLaunchReason.AccessDenied
                ? "It can't be reached."
                : $"It isn't answering (process {unanswered.RunningProcessId}).";

            NSApplication.Init();
            NSApplication.SharedApplication.ActivationPolicy = NSApplicationActivationPolicy.Regular;
            using var alert = new NSAlert { MessageText = "The show room is already running", InformativeText = why };
            alert.AddButton("Try it again");
            alert.AddButton("Start this one anyway");
            alert.AddButton("Close this one");
            switch ((NSAlertButtonReturn)(long)alert.RunModal())
            {
                case NSAlertButtonReturn.First:
                    return eUnansweredLaunchResponse.TryAgain;

                case NSAlertButtonReturn.Second:
                    return eUnansweredLaunchResponse.RunAnyway;

                default:
                    return eUnansweredLaunchResponse.EndThisCopy;
            }
        }
    }
}
