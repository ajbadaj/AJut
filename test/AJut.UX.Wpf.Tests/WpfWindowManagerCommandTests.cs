namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WPF WindowManager sending a command raised anywhere in its windows back to the element that handles it. WPF objects
    /// need an STA thread, so each test runs on one, and no window is ever shown.
    /// </summary>
    [TestClass]
    public class WpfWindowManagerCommandTests
    {
        [TestMethod]
        public void WpfWindowManagerCommand_RaisedOutsideTheHandlingElement_RunsOnIt ()
        {
            StaTestThread.Run(() =>
            {
                using var windows = new WindowsUnderTest();
                windows.Manager.StartCommandRouteBackRetargettingFor(windows.Player);

                Assert.IsTrue(windows.Play.CanExecute("intro", windows.Elsewhere));
                windows.Play.Execute("intro", windows.Elsewhere);

                CollectionAssert.AreEqual(new[] { "intro" }, windows.Played);
            });
        }

        [TestMethod]
        public void WpfWindowManagerCommand_TheHandlingElementCannotRunNow_IsUnavailable ()
        {
            StaTestThread.Run(() =>
            {
                using var windows = new WindowsUnderTest { CanPlay = false };
                windows.Manager.StartCommandRouteBackRetargettingFor(windows.Player);

                Assert.IsFalse(windows.Play.CanExecute("intro", windows.Elsewhere));
                Assert.IsFalse(windows.Play.CanExecute("intro", windows.Player));
            });
        }

        [TestMethod]
        public void WpfWindowManagerCommand_HandledByATrackedWindow_ReachesItFromAnotherWindow ()
        {
            StaTestThread.Run(() =>
            {
                using var windows = new WindowsUnderTest();
                windows.Root.CommandBindings.Add(windows.MakePlayBinding());

                windows.Manager.StartCommandRouteBackRetargettingFor(windows.Root);
                Window tools = windows.TrackAWindow();

                Assert.AreEqual(1, windows.Root.CommandBindings.Count, "The window handling the command has no need of a route back to itself");
                windows.Play.Execute("intro", tools);
                CollectionAssert.AreEqual(new[] { "intro" }, windows.Played);
            });
        }

        [TestMethod]
        public void WpfWindowManagerCommand_AfterTheElementStopped_LaterWindowsDoNotReachIt ()
        {
            StaTestThread.Run(() =>
            {
                using var windows = new WindowsUnderTest();
                windows.Manager.StartCommandRouteBackRetargettingFor(windows.Player);
                windows.Manager.StopCommandRouteBackRetargettingFor(windows.Player);

                Window tools = windows.TrackAWindow();

                Assert.AreEqual(0, tools.CommandBindings.Count);
            });
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A root window holding a player that handles the Play command, and an element beside it that doesn't</summary>
        private sealed class WindowsUnderTest : IDisposable
        {
            // Past any real route, and far short of the stack running out, which nothing can catch and would end the whole run
            private const int kMostTimesTheRootIsAsked = 50;
            private int m_timesTheRootWasAsked;

            public WindowsUnderTest ()
            {
                this.Player.CommandBindings.Add(this.MakePlayBinding());

                var content = new StackPanel();
                content.Children.Add(this.Player);
                content.Children.Add(this.Elsewhere);
                this.Root = new Window { Content = content };
                CommandManager.AddPreviewCanExecuteHandler(this.Root, this.OnRootAsked);
                CommandManager.AddPreviewExecutedHandler(this.Root, this.OnRootAsked);

                // A window can't be owned by one that was never shown
                this.Manager = new TestWindowManager(this.Root) { SetOwnerAsRootForEachChildWindow = false };
            }

            public RoutedCommand Play { get; } = new RoutedCommand("Play", typeof(WindowsUnderTest));
            public bool CanPlay { get; set; } = true;
            public List<object> Played { get; } = new List<object>();
            public Border Player { get; } = new Border();
            public Border Elsewhere { get; } = new Border();
            public Window Root { get; }
            public TestWindowManager Manager { get; }

            public CommandBinding MakePlayBinding ()
                => new CommandBinding(this.Play, (s, e) => this.Played.Add(e.Parameter), (s, e) => e.CanExecute = this.CanPlay);

            public Window TrackAWindow ()
            {
                var window = new Window();
                this.Manager.ReportTracked(window);
                return window;
            }

            public void Dispose () => this.Manager.Dispose();

            private void OnRootAsked (object sender, RoutedEventArgs e)
            {
                if (++m_timesTheRootWasAsked > kMostTimesTheRootIsAsked)
                {
                    throw new InvalidOperationException("The command kept coming back to the root window without end");
                }
            }
        }

        /// <summary>Track shows the window it's given, so this reports one tracked without that</summary>
        private sealed class TestWindowManager : WindowManager
        {
            public TestWindowManager (Window root) : base(root)
            {
            }

            public void ReportTracked (Window window) => this.OnChildTracked(window);
        }
    }
}
