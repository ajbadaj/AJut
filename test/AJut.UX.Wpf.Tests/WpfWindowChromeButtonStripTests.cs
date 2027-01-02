namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Interop;
    using AJut.UX.AttachedProperties;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Which of a <see cref="WindowChromeButtonStrip"/>'s buttons can be pressed once its window has been hidden and shown again
    /// </summary>
    [TestClass]
    public class WpfWindowChromeButtonStripTests
    {
        [TestMethod]
        public void WpfWindowChromeButtonStrip_WindowHiddenThenShown_ButtonsCanBePressedAgain ()
        {
            StaTestThread.Run(() =>
            {
                using var trayIcon = new StandInTrayIcon();
                trayIcon.Show();

                // 1. The strip puts its commands on the window it loads in. They are handed on to what stands in for that window
                //     here: an element WPF counts as visible, in a handle that never is.
                var strip = new WindowChromeButtonStrip { AllowMinimizeToTray = true };
                var window = new Window { Content = strip };
                strip.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                var root = new Grid();
                root.CommandBindings.AddRange(window.CommandBindings);
                window.Content = null;
                root.Children.Add(strip);

                using var source = new HwndSource(new HwndSourceParameters("strip test", 600, 60) { WindowStyle = 0 });
                source.RootVisual = root;
                RefreshCommands();
                ICommand[] commands = { SystemCommands.MinimizeWindowCommand, SystemCommands.MaximizeWindowCommand, WindowXTA.ToggleFullscreenCommand, WindowXTA.MinimizeToTrayCommand };
                AssertEnabled(strip, commands, true, "Shown");

                // 2. Hiding a window takes the focus from it, and WPF asks about every command again when the focus moves
                root.Visibility = Visibility.Collapsed;
                RefreshCommands();
                AssertEnabled(strip, commands, false, "Hidden");

                // 3. Nothing else happens as it comes back: no key, no click, and no change of focus
                root.Visibility = Visibility.Visible;
                StaTestThread.PumpDispatcher();
                AssertEnabled(strip, commands, true, "Shown again");
                window.Close();
            });
        }

        [TestMethod]
        [DataRow(true, eCloseWithNoTrayIcon.ClosesWindow, true)]
        [DataRow(false, eCloseWithNoTrayIcon.ClosesWindow, false)]
        [DataRow(false, eCloseWithNoTrayIcon.MinimizesToTrayAnyway, true)]
        public void WpfWindowChromeButtonStrip_MinimizeToTrayButton_NeedsAWayBack (bool showTrayIcon, eCloseWithNoTrayIcon closeWithNoTrayIcon, bool expected)
        {
            StaTestThread.Run(() =>
            {
                using var trayIcon = new StandInTrayIcon();
                if (showTrayIcon)
                {
                    trayIcon.Show();
                }

                // A strip counts as visible only under a source, and its commands are put on the window it loads in
                var strip = new WindowChromeButtonStrip { AllowMinimizeToTray = true };
                var window = new Window { Content = strip };
                WindowXTA.SetCloseWithNoTrayIcon(window, closeWithNoTrayIcon);
                strip.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                var root = new Grid();
                root.CommandBindings.AddRange(window.CommandBindings);
                window.Content = null;
                root.Children.Add(strip);
                using var source = new HwndSource(new HwndSourceParameters("strip test", 600, 60) { WindowStyle = 0 });
                source.RootVisual = root;

                Assert.AreEqual(expected, WindowXTA.MinimizeToTrayCommand.CanExecute(null, strip));
                window.Close();
            });
        }

        // ===========[ Helper Methods ]========================================
        private static void RefreshCommands ()
        {
            CommandManager.InvalidateRequerySuggested();
            StaTestThread.PumpDispatcher();
        }

        private static void AssertEnabled (WindowChromeButtonStrip strip, ICommand[] commands, bool expected, string when)
        {
            Button[] buttons = FindButtons(strip).ToArray();
            foreach (ICommand command in commands)
            {
                Button button = buttons.Single(b => b.Command == command);
                Assert.AreEqual(expected, button.IsEnabled, $"{when}: {((RoutedCommand)command).Name}");
            }
        }

        private static IEnumerable<Button> FindButtons (DependencyObject from)
        {
            return from.GetVisualChildren().SelectMany(child => child is Button button ? new[] { button } : FindButtons(child));
        }
    }
}
