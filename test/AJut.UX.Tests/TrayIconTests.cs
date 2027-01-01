namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Drawing;
    using System.Linq;
    using System.Runtime.Versioning;
    using System.Threading;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The tray icon's own rules: what it tells the taskbar and when, how it reads the taskbar's events, and the menu it
    /// builds. A stand-in shell takes the calls, so nothing reaches the real notification area and these run anywhere.
    /// </summary>
    [TestClass]
    [SupportedOSPlatform("windows")]
    public class TrayIconTests
    {
        // ===========[ In and out of the tray ]================================
        [TestMethod]
        public void Show_AddsTheIcon_ThenAsksForVersion4 ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell) { ToolTip = "Two new messages" };

            icon.Show();

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion" }, shell.TakeCalls());
            Assert.AreEqual("Two new messages", shell.LastEntry.ToolTip);
            Assert.AreEqual(StandInShell.kWindow, shell.LastEntry.Window);
            Assert.IsTrue(icon.IsShown);
        }

        [TestMethod]
        public void ShowAndHide_TwiceInARow_TellTheTaskbarOnce ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);

            icon.Show();
            icon.Show();
            icon.Hide();
            icon.Hide();

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion", "Delete" }, shell.TakeCalls());
            Assert.IsFalse(icon.IsShown);
        }

        [TestMethod]
        public void ANewTaskbar_GetsTheIconBack_WithItsVersion ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            icon.ToolTip = "Changed since";
            shell.TakeCalls();

            shell.Send(StandInShell.kTaskbarCreated);

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion" }, shell.TakeCalls());
            Assert.AreEqual("Changed since", shell.LastEntry.ToolTip);
        }

        [TestMethod]
        public void ANewTaskbar_IsNotGivenAHiddenIcon ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            icon.Hide();
            shell.TakeCalls();

            shell.Send(StandInShell.kTaskbarCreated);

            CollectionAssert.AreEqual(Array.Empty<string>(), shell.TakeCalls());
        }

        [TestMethod]
        public void IsAnyShown_UntilTheLastShownIconIsHiddenOrDisposed ()
        {
            var first = new TestTrayIcon(new StandInShell());
            using var second = new TestTrayIcon(new StandInShell());
            Assert.IsFalse(TrayIconBase.IsAnyShown);

            first.Show();
            second.Show();
            second.Hide();
            Assert.IsTrue(TrayIconBase.IsAnyShown);

            first.Dispose();
            first.Dispose();
            Assert.IsFalse(TrayIconBase.IsAnyShown);
        }

        /// <summary>A change of the display's scale announces a new taskbar too, when the old one kept its icons</summary>
        [TestMethod]
        public void ATaskbarThatStillHasTheIcon_HasItChangedInstead ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            shell.TakeCalls();
            shell.TakesAdd = false;

            shell.Send(StandInShell.kTaskbarCreated);
            icon.Hide();

            CollectionAssert.AreEqual(new[] { "Add", "Modify", "SetVersion", "Delete" }, shell.TakeCalls());
        }

        /// <summary>An app started at login can be running before the taskbar is</summary>
        [TestMethod]
        public void WithNoTaskbarYet_TheIconGoesInWhenThereIsOne ()
        {
            var shell = new StandInShell { TakesAdd = false, TakesModify = false };
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            Assert.IsTrue(icon.IsShown);
            shell.TakeCalls();

            shell.TakesAdd = true;
            shell.TakesModify = true;
            shell.Send(StandInShell.kTaskbarCreated);

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion" }, shell.TakeCalls());
        }

        [TestMethod]
        public void WhenTheTaskbarRefusedTheIcon_TheNextChangeTriesAgain ()
        {
            var shell = new StandInShell { TakesAdd = false, TakesModify = false };
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            shell.TakeCalls();
            shell.TakesAdd = true;

            icon.ToolTip = "Try again";

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion" }, shell.TakeCalls());
        }

        [TestMethod]
        public void Dispose_TakesTheIconOut_AndLetsGoOfTheWindowAndTheHandle ()
        {
            var shell = new StandInShell();
            var icon = new TestTrayIcon(shell);
            icon.Show();
            shell.TakeCalls();

            icon.Dispose();
            icon.Dispose();

            CollectionAssert.AreEqual(new[] { "Delete", "DestroyWindow" }, shell.TakeCalls());
            Assert.AreEqual(0, shell.LiveIcons.Count);
            Assert.ThrowsExactly<ObjectDisposedException>(icon.Show);
        }

        [TestMethod]
        public void UsedFromAnotherThread_Throws ()
        {
            using var icon = new TestTrayIcon(new StandInShell());

            Exception thrown = null;
            var otherThread = new Thread(() =>
            {
                try
                {
                    icon.Show();
                }
                catch (Exception exc)
                {
                    thrown = exc;
                }
            });
            otherThread.Start();
            otherThread.Join();

            Assert.IsInstanceOfType<InvalidOperationException>(thrown);
            Assert.IsFalse(icon.IsShown);
        }

        // ===========[ Tooltip and image ]=====================================
        [TestMethod]
        public void ALongToolTip_IsCutToWhatWindowsKeeps_NeverThroughACharacter ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();

            icon.ToolTip = new string('a', 200);
            Assert.AreEqual(new string('a', 127), shell.LastEntry.ToolTip);

            // The 127th and 128th are the two halves of one character
            icon.ToolTip = new string('a', 126) + Char.ConvertFromUtf32(0x1D11E) + "b";
            Assert.AreEqual(new string('a', 126), shell.LastEntry.ToolTip);
        }

        [TestMethod]
        public void SetImage_WhileShown_ChangesTheIcon_AndDropsTheOldHandle ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            nint appIcon = shell.LastEntry.Icon;
            shell.TakeCalls();

            icon.SetImage(Image(16));

            CollectionAssert.AreEqual(new[] { "Modify" }, shell.TakeCalls());
            Assert.AreNotEqual(appIcon, shell.LastEntry.Icon);
            CollectionAssert.AreEqual(new[] { shell.LastEntry.Icon }, shell.LiveIcons);
        }

        [TestMethod]
        public void TheImageNearestTheTraysSize_IsUsed_AndChosenAgainWhenThatChanges ()
        {
            var shell = new StandInShell { IconSize = 20 };
            using var icon = new TestTrayIcon(shell);
            icon.SetImage(Image(32), Image(16), Image(24));

            icon.Show();
            Assert.AreEqual(24, shell.LastImage.PixelHeight, "The smallest that fills 20 pixels");

            shell.IconSize = 40;
            shell.Send(WindowsTrayIconBase.kWmDpiChanged);
            Assert.AreEqual(32, shell.LastImage.PixelHeight, "None fills 40 pixels, so the biggest");
        }

        [TestMethod]
        public void SetImage_WithNone_GoesBackToTheAppsIcon ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.SetImage(Image(16));
            icon.Show();
            shell.AppIconLoads = 0;

            icon.SetImage();

            Assert.AreEqual(1, shell.AppIconLoads);
        }

        [TestMethod]
        [DataRow(1, "1")]
        [DataRow(9, "9")]
        [DataRow(10, "9+")]
        public void BadgeCount_IsDrawnOverTheIcon_AndZeroTakesItOff (int count, string expected)
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            Assert.AreEqual(0, shell.Badges.Count);

            icon.BadgeCount = count;
            CollectionAssert.AreEqual(new[] { expected }, shell.Badges);
            CollectionAssert.AreEqual(new[] { shell.LastEntry.Icon }, shell.LiveIcons, "The icon under the badge is let go of");

            icon.BadgeCount = 0;
            Assert.AreEqual(1, shell.Badges.Count);
            CollectionAssert.AreEqual(new[] { shell.LastEntry.Icon }, shell.LiveIcons);
        }

        [TestMethod]
        public void BadgeCount_StaysOnANewImage_AndANewSize ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell) { BadgeCount = 3 };
            icon.Show();
            icon.SetImage(Image(16));
            shell.IconSize = 32;
            shell.Send(StandInShell.kTaskbarCreated);

            CollectionAssert.AreEqual(new[] { "3", "3", "3" }, shell.Badges);
        }

        [TestMethod]
        public void BadgeCount_ThatReadsTheSame_LeavesTheTaskbarAlone ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell) { BadgeCount = 10 };
            icon.Show();
            shell.TakeCalls();

            icon.BadgeCount = 250;

            CollectionAssert.AreEqual(Array.Empty<string>(), shell.TakeCalls());
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => icon.BadgeCount = -1);
        }

        [TestMethod]
        public void EveryCount_HasPixelCharacters_ForASmallIcon ()
        {
            const int kSmallIcon = 16;
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            for (int count = 1; count <= 10; ++count)
            {
                icon.BadgeCount = count;
                byte[] text = TrayBadge.BuildPixelText(shell.Badges.Last(), kSmallIcon);
                Assert.IsTrue(text.Any(coverage => coverage != 0), $"A count of {count}");
            }
        }

        [TestMethod]
        [DataRow(0xE0, 0x6B, 0x1F, true, DisplayName = "A mid orange keeps a white count")]
        [DataRow(0xFF, 0xE0, 0x40, false, DisplayName = "A light yellow gets a black one")]
        public void BadgeColor_IsDrawn_WithACountThatReadsOnIt (int red, int green, int blue, bool isCountWhite)
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell) { BadgeCount = 3 };
            icon.Show();
            ColorArgb defaultColor = shell.LastBadge.Color;
            ColorArgb color = ColorArgb.FromRgb((byte)red, (byte)green, (byte)blue);

            icon.BadgeColor = color;
            Assert.AreEqual(color, shell.LastBadge.Color);
            Assert.AreEqual(isCountWhite ? ColorArgb.FromRgb(255, 255, 255) : ColorArgb.FromRgb(0, 0, 0), shell.LastBadge.TextColor);

            icon.BadgeColor = null;
            Assert.AreEqual(defaultColor, shell.LastBadge.Color);
        }

        [TestMethod]
        public void BadgeColor_WithNoCount_LeavesTheTaskbarAlone ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();
            shell.TakeCalls();

            icon.BadgeColor = ColorArgb.FromRgb(0, 0, 255);

            CollectionAssert.AreEqual(Array.Empty<string>(), shell.TakeCalls());
        }

        [TestMethod]
        public void ABadgeThatCantBeDrawn_LeavesTheIconWithoutOne ()
        {
            var shell = new StandInShell { CanDrawBadges = false };
            using var icon = new TestTrayIcon(shell) { BadgeCount = 3 };

            icon.Show();

            CollectionAssert.AreEqual(new[] { shell.LastEntry.Icon }, shell.LiveIcons);
        }

        [TestMethod]
        public void PremultipliedPixels_AreKeptStraight ()
        {
            // Half transparent orange, as a RenderTargetBitmap gives it, then a clear pixel and a solid one
            byte[] premultiplied = { 0, 64, 128, 128, 0, 0, 0, 0, 10, 20, 30, 255 };

            var image = new TrayIconImage(3, 1, premultiplied, isPremultiplied: true);

            CollectionAssert.AreEqual(new byte[] { 0, 128, 255, 128, 0, 0, 0, 0, 10, 20, 30, 255 }, image.Pixels.ToArray());
        }

        [TestMethod]
        public void AnImageWithTheWrongNumberOfBytes_IsRefused ()
        {
            Assert.ThrowsExactly<ArgumentException>(() => new TrayIconImage(16, 16, new byte[16 * 16], isPremultiplied: false));
        }

        // ===========[ Events ]================================================
        [TestMethod]
        [DataRow(WindowsTrayIconBase.kNinSelect, eTrayIconActivation.Mouse)]
        [DataRow(WindowsTrayIconBase.kNinKeySelect, eTrayIconActivation.Keyboard)]
        public void ASelect_RaisesActivated_SayingWhichWay (uint trayEvent, eTrayIconActivation expected)
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            var heard = new List<eTrayIconActivation>();
            icon.Activated += (s, e) => heard.Add(e.Value);
            icon.Show();

            shell.SendTrayEvent(trayEvent);

            CollectionAssert.AreEqual(new[] { expected }, heard);
        }

        [TestMethod]
        public void Enter_WhichWindowsReportsTwice_ActivatesOnce_AndPressedAgainActivatesAgain ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            int activations = 0;
            icon.Activated += (s, e) => ++activations;
            icon.Show();

            shell.SendTrayEvent(WindowsTrayIconBase.kNinKeySelect);
            shell.TickCount += 1;
            shell.SendTrayEvent(WindowsTrayIconBase.kNinKeySelect);
            Assert.AreEqual(1, activations);

            shell.TickCount += 500;
            shell.SendTrayEvent(WindowsTrayIconBase.kNinKeySelect);
            Assert.AreEqual(2, activations);
        }

        [TestMethod]
        public void OtherMouseMessages_AreNotActivations ()
        {
            const uint kWmMouseMove = 0x0200;
            const uint kWmLeftButtonUp = 0x0202;
            const uint kNinPopupOpen = 0x0406;

            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            int events = 0;
            icon.Activated += (s, e) => ++events;
            icon.MenuRequested += (s, e) => ++events;
            icon.Show();

            shell.SendTrayEvent(kWmMouseMove);
            shell.SendTrayEvent(kWmLeftButtonUp);
            shell.SendTrayEvent(kNinPopupOpen);

            Assert.AreEqual(0, events);
        }

        [TestMethod]
        public void AClickStillOnItsWay_WhenTheIconIsHidden_IsDropped ()
        {
            var shell = new StandInShell { HoldsPosts = true };
            using var icon = new TestTrayIcon(shell);
            int activations = 0;
            icon.Activated += (s, e) => ++activations;
            icon.Show();

            shell.SendTrayEvent(WindowsTrayIconBase.kNinSelect);
            icon.Hide();
            shell.DeliverPosts();

            Assert.AreEqual(0, activations);
        }

        [TestMethod]
        public void AHandlerThatThrows_ThrowsFromTheUIContext_NotIntoWindows ()
        {
            var context = new QueueingSynchronizationContext();
            SynchronizationContext before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                var shell = new StandInShell();
                using var icon = new TestTrayIcon(shell);
                icon.Activated += (s, e) => throw new NotSupportedException("From the app");
                icon.Show();

                shell.SendTrayEvent(WindowsTrayIconBase.kNinSelect);

                Assert.AreEqual("From the app", Assert.ThrowsExactly<NotSupportedException>(context.RunAll).Message);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(before);
            }
        }

        [TestMethod]
        public void BeingAskedToClose_LeavesTheWindowAlone ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.Show();

            Assert.IsTrue(shell.Send(WindowsTrayIconBase.kWmClose), "Handled, so Windows doesn't destroy the window");
        }

        // ===========[ The menu ]==============================================
        [TestMethod]
        public void AMenuRequest_OpensTheMenuWhereItWasAsked_AndPicksTheItem ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            var picked = new List<string>();
            var open = new PopupMenuItem("Open");
            var mute = new PopupMenuItem("Mute") { IsCheckable = true };
            open.Click += (s, e) => picked.Add("Open");
            mute.Click += (s, e) => picked.Add($"Mute {mute.IsChecked}");
            icon.MenuItems.Add(open);
            icon.MenuItems.Add(PopupMenuItem.CreateSeparator());
            icon.MenuItems.Add(mute);
            icon.Show();

            // On a monitor to the left of the primary one
            shell.PickText = "Mute";
            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu, x: -300, y: 1050);

            Assert.AreEqual(new Point(-300, 1050), shell.LastMenuPoint);
            CollectionAssert.AreEqual(new[] { "Mute True" }, picked);
        }

        [TestMethod]
        public void AMenuClosedWithNothingPicked_PicksNothing ()
        {
            var shell = new StandInShell { PickText = null };
            using var icon = new TestTrayIcon(shell);
            int clicks = 0;
            var open = new PopupMenuItem("Open");
            open.Click += (s, e) => ++clicks;
            icon.MenuItems.Add(open);
            icon.Show();

            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);

            Assert.AreEqual(1, shell.MenusShown);
            Assert.AreEqual(0, clicks);
        }

        [TestMethod]
        public void MenuRequested_ComesBeforeTheItemsAreRead ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.MenuRequested += (s, e) => icon.MenuItems.Add(new PopupMenuItem("Just added"));
            icon.Show();

            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);

            Assert.AreEqual("Just added", shell.LastMenu.Single().Text);
        }

        [TestMethod]
        public void WithNoItems_NoMenuOpens_ButTheRequestIsRaised ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            int requests = 0;
            icon.MenuRequested += (s, e) => ++requests;
            icon.Show();

            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);

            Assert.AreEqual(1, requests);
            Assert.AreEqual(0, shell.MenusShown);
        }

        [TestMethod]
        public void AskingAgainWhileTheMenuIsOpen_DoesNotOpenASecond ()
        {
            var shell = new StandInShell();
            using var icon = new TestTrayIcon(shell);
            icon.MenuItems.Add(new PopupMenuItem("Open"));
            icon.Show();
            shell.WhileMenuIsOpen = () => shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);

            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);
            Assert.AreEqual(1, shell.MenusShown);

            shell.WhileMenuIsOpen = null;
            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);
            Assert.AreEqual(2, shell.MenusShown, "It opens again once the first has closed");
        }

        [TestMethod]
        public void DisposedFromItsOwnMenu_StaysQuiet ()
        {
            var shell = new StandInShell { PickText = "Quit" };
            var icon = new TestTrayIcon(shell);
            var quit = new PopupMenuItem("Quit");
            quit.Click += (s, e) => icon.Dispose();
            icon.MenuItems.Add(quit);
            icon.Show();

            shell.SendTrayEvent(WindowsTrayIconBase.kWmContextMenu);

            CollectionAssert.AreEqual(new[] { "Add", "SetVersion", "Delete", "DestroyWindow" }, shell.TakeCalls());
        }

        [TestMethod]
        public void TheMenuTree_HasChecksGraysSeparatorsAndSubmenus ()
        {
            var parent = new PopupMenuItem("Snooze");
            var hour = new PopupMenuItem("An hour");
            parent.Items.Add(hour);
            var items = new[]
            {
                PopupMenuItem.CreateSeparator(),
                new PopupMenuItem("Save & close") { IsEnabled = false },
                PopupMenuItem.CreateSeparator(),
                PopupMenuItem.CreateSeparator(),
                new PopupMenuItem("Sound") { IsCheckable = true, IsChecked = true },
                new PopupMenuItem("Checked, but not checkable") { IsChecked = true },
                parent,
                PopupMenuItem.CreateSeparator(),
            };

            var menu = new WindowsTrayMenu(items);

            Assert.AreEqual(
                "[Save && close, gray] [-] [Sound, check] [Checked, but not checkable] [Snooze: [An hour]]",
                Describe(menu.Entries)
            );
            Assert.AreSame(hour, menu.FindPicked(menu.Entries[4].Submenu[0].Id));
            Assert.IsNull(menu.FindPicked(0));
        }

        // ===========[ Helper Methods ]========================================
        private static TrayIconImage Image (int size) => new TrayIconImage(size, size, new byte[size * size * 4], isPremultiplied: false);

        private static string Describe (IReadOnlyList<WindowsTrayMenu.Entry> entries)
        {
            return String.Join(" ", entries.Select(_DescribeOne));

            static string _DescribeOne (WindowsTrayMenu.Entry entry)
            {
                if (entry.IsSeparator)
                {
                    return "[-]";
                }

                string text = entry.Text + (entry.IsEnabled ? "" : ", gray") + (entry.IsChecked ? ", check" : "");
                return (entry.Submenu == null) ? $"[{text}]" : $"[{text}: {Describe(entry.Submenu)}]";
            }
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class TestTrayIcon : WindowsTrayIconBase
        {
            public TestTrayIcon (IWindowsTrayShell shell) : base(shell)
            {
            }
        }

        private sealed class QueueingSynchronizationContext : SynchronizationContext
        {
            private readonly Queue<Action> m_posted = new Queue<Action>();

            public override void Post (SendOrPostCallback callback, object state) => m_posted.Enqueue(() => callback(state));

            public void RunAll ()
            {
                while (m_posted.TryDequeue(out Action posted))
                {
                    posted();
                }
            }
        }

        private sealed class StandInShell : IWindowsTrayShell
        {
            public const uint kTaskbarCreated = 0xC123;
            public static readonly nint kWindow = 77;

            private readonly List<string> m_calls = new List<string>();
            private readonly Queue<HeldMessage> m_held = new Queue<HeldMessage>();
            private WindowsTrayMessageHandler m_handler;
            private nint m_nextIcon = 1000;

            public bool TakesAdd { get; set; } = true;
            public bool TakesModify { get; set; } = true;
            public bool HoldsPosts { get; set; }
            public int IconSize { get; set; } = 16;
            public string PickText { get; set; }
            public Action WhileMenuIsOpen { get; set; }
            public bool CanDrawBadges { get; set; } = true;
            public int AppIconLoads { get; set; }
            public int MenusShown { get; private set; }
            public Point LastMenuPoint { get; private set; }
            public IReadOnlyList<WindowsTrayMenu.Entry> LastMenu { get; private set; }
            public WindowsTrayIconEntry LastEntry { get; private set; }
            public TrayIconImage LastImage { get; private set; }
            public List<nint> LiveIcons { get; } = new List<nint>();
            public List<string> Badges { get; } = new List<string>();
            public WindowsTrayBadge LastBadge { get; private set; }

            public uint TaskbarCreatedMessage => kTaskbarCreated;
            public long TickCount { get; set; } = 1;

            public string[] TakeCalls ()
            {
                string[] calls = m_calls.ToArray();
                m_calls.Clear();
                return calls;
            }

            public bool Send (uint message, nint wParam = 0, nint lParam = 0) => m_handler(message, wParam, lParam);

            // As NOTIFYICON_VERSION_4 packs one: where in wParam, and the event and the icon's number in lParam
            public void SendTrayEvent (uint trayEvent, int x = 0, int y = 0)
            {
                nint wParam = (nint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));
                nint lParam = (nint)((this.LastEntry.Id << 16) | trayEvent);
                this.Send(this.LastEntry.CallbackMessage, wParam, lParam);
            }

            public void DeliverPosts ()
            {
                while (m_held.TryDequeue(out HeldMessage held))
                {
                    this.Send(held.Message, held.WParam, held.LParam);
                }
            }

            public nint CreateMessageWindow (WindowsTrayMessageHandler handler)
            {
                m_handler = handler;
                return kWindow;
            }

            public void DestroyMessageWindow (nint window) => m_calls.Add("DestroyWindow");

            public void PostToWindow (nint window, uint message, nint wParam, nint lParam)
            {
                m_held.Enqueue(new HeldMessage(message, wParam, lParam));
                if (!this.HoldsPosts)
                {
                    this.DeliverPosts();
                }
            }

            public int GetIconSize () => this.IconSize;

            public nint CreateIcon (TrayIconImage image)
            {
                this.LastImage = image;
                return this.MakeIcon();
            }

            public nint LoadAppIcon (int size)
            {
                ++this.AppIconLoads;
                return this.MakeIcon();
            }

            public nint CreateBadgedIcon (nint icon, int size, WindowsTrayBadge badge)
            {
                Assert.IsTrue(this.LiveIcons.Contains(icon), "The badge was to go over a handle that isn't an icon now");
                if (!this.CanDrawBadges)
                {
                    return 0;
                }

                this.Badges.Add(badge.Text);
                this.LastBadge = badge;
                return this.MakeIcon();
            }

            public void DestroyIcon (nint icon) => Assert.IsTrue(this.LiveIcons.Remove(icon), "Destroyed a handle that was already gone");

            public bool Add (in WindowsTrayIconEntry entry) => this.Take("Add", entry, this.TakesAdd);
            public bool SetVersion (in WindowsTrayIconEntry entry) => this.Take("SetVersion", entry, true);
            public bool Modify (in WindowsTrayIconEntry entry) => this.Take("Modify", entry, this.TakesModify);
            public bool Delete (in WindowsTrayIconEntry entry) => this.Take("Delete", entry, true);

            public int ShowMenu (nint window, IReadOnlyList<WindowsTrayMenu.Entry> entries, int x, int y)
            {
                ++this.MenusShown;
                this.LastMenu = entries;
                this.LastMenuPoint = new Point(x, y);
                this.WhileMenuIsOpen?.Invoke();
                return entries.FirstOrDefault(entry => (entry.Text != null) && (entry.Text == this.PickText))?.Id ?? 0;
            }

            private bool Take (string call, in WindowsTrayIconEntry entry, bool isTaken)
            {
                Assert.IsTrue(this.LiveIcons.Contains(entry.Icon), $"{call} was given a handle that isn't an icon now");
                m_calls.Add(call);
                this.LastEntry = entry;
                return isTaken;
            }

            private nint MakeIcon ()
            {
                nint icon = ++m_nextIcon;
                this.LiveIcons.Add(icon);
                return icon;
            }

            private readonly record struct HeldMessage (uint Message, nint WParam, nint LParam);
        }
    }
}
