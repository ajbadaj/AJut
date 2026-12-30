namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Windows;
    using System.Windows.Automation;
    using System.Windows.Automation.Peers;
    using System.Windows.Automation.Provider;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Data;
    using System.Windows.Input;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using System.Windows.Threading;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What a WPF <see cref="AJutToolbar"/> does with a layout: which items it reports hidden and when, what its overflow
    /// menu lists for each kind of item, and what picking an entry does. The layout math itself is AJutToolbarRules', tested
    /// in AJut.UX.Tests; these pass measured lengths in, so nothing is shown or measured. WPF objects need an STA thread, so
    /// each test runs on one.
    /// </summary>
    [TestClass]
    public class WpfAJutToolbarTests
    {
        private const double kFullLength = 100.0;
        private const double kSmallLength = 40.0;
        private const double kOverflowButtonLength = 30.0;
        private const double kVerticalItemHeight = 32.0;

        [TestMethod]
        public void WpfLayOut_TooShort_HidesLowestPriorityAndReportsHiddenItemsInBarOrder ()
        {
            StaTestThread.Run(() =>
            {
                var first = new AJutToolbarButton { Label = "First" };
                var kept = new AJutToolbarButton { Label = "Kept", Priority = 5 };
                var last = new AJutToolbarButton { Label = "Last" };
                AJutToolbar toolbar = BuildToolbar(first, kept, last);
                var changes = new HiddenItemsChangeCounter(toolbar);

                // Small, the three take 120; hiding Last (tied lowest, nearest the end) leaves 80 plus the overflow
                //  button, still too long, so First goes too
                LayOutButtons(toolbar, 90.0);

                CollectionAssert.AreEqual(new[] { "First", "Last" }, Names(toolbar.HiddenItems));
                Assert.AreEqual(1, changes.Count);
                Assert.IsTrue(kept.IsSmall, "While anything is hidden, every item still shown is small");
            });
        }

        [TestMethod]
        public void WpfLayOut_SameItemsHiddenAgain_RaisesNoChange ()
        {
            StaTestThread.Run(() =>
            {
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "A" }, new AJutToolbarButton { Label = "B" });
                var changes = new HiddenItemsChangeCounter(toolbar);

                LayOutButtons(toolbar, 75.0);
                LayOutButtons(toolbar, 76.0);

                CollectionAssert.AreEqual(new[] { "B" }, Names(toolbar.HiddenItems));
                Assert.AreEqual(1, changes.Count);
            });
        }

        [TestMethod]
        public void WpfLayOut_RoomAgain_ReportsNothingHiddenAndItemsFull ()
        {
            StaTestThread.Run(() =>
            {
                var item = new AJutToolbarButton { Label = "A" };
                AJutToolbar toolbar = BuildToolbar(item, new AJutToolbarButton { Label = "B" });
                var changes = new HiddenItemsChangeCounter(toolbar);

                LayOutButtons(toolbar, 75.0);
                LayOutButtons(toolbar, 500.0);

                Assert.AreEqual(0, toolbar.HiddenItems.Count);
                Assert.AreEqual(2, changes.Count);
                Assert.IsFalse(item.IsSmall);
            });
        }

        [TestMethod]
        public void WpfLayOut_VerticalBarShortOfHeight_HidesAndKeepsLabels_AndANarrowOneRemovesThem ()
        {
            StaTestThread.Run(() =>
            {
                var kept = new AJutToolbarButton { Label = "Kept", Priority = 1 };
                AJutToolbar toolbar = BuildToolbar(kept, new AJutToolbarButton { Label = "Hidden" });
                toolbar.Orientation = Orientation.Vertical;

                // In a vertical bar the label sits beside the icon, so an item is as tall small as full
                var measures = new List<AJutToolbarItemMeasure>
                {
                    new AJutToolbarItemMeasure(kVerticalItemHeight, kVerticalItemHeight, 1, false),
                    new AJutToolbarItemMeasure(kVerticalItemHeight, kVerticalItemHeight, 0, false),
                };

                // Room for one item and the overflow button, on a bar wider than its widest item
                double barHeight = kVerticalItemHeight + kOverflowButtonLength;
                toolbar.LayOut(toolbar.Items.ToList(), measures, barHeight, kOverflowButtonLength, kFullLength * 2, kFullLength);
                CollectionAssert.AreEqual(new[] { "Hidden" }, Names(toolbar.HiddenItems));
                Assert.IsFalse(kept.IsSmall, "Removing a label saves no height, so a wide enough vertical bar keeps them");

                // The same height on a bar narrower than its widest item
                toolbar.LayOut(toolbar.Items.ToList(), measures, barHeight, kOverflowButtonLength, kFullLength / 2, kFullLength);
                Assert.IsTrue(kept.IsSmall);
            });
        }

        [TestMethod]
        public void WpfApplyItemSettings_VerticalBarWithAnIcon_EveryItemKeepsOne_AndAHorizontalOrIconlessBarNone ()
        {
            StaTestThread.Run(() =>
            {
                var draw = new AJutToolbarButton { Label = "Draw", Icon = "\uE70F" };
                var snap = new AJutToolbarToggleButton { Label = "Snap" };
                AJutToolbar toolbar = BuildToolbar(draw, new AJutToolbarSeparator(), snap);

                // 1. Vertical, with one icon: the item without one keeps its slot, so the labels line up
                toolbar.Orientation = Orientation.Vertical;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), double.PositiveInfinity);
                Assert.IsTrue(KeepsIconSlot(snap), "On a vertical bar with an icon, an item with none keeps an icon slot");

                // 2. The same bar horizontal
                toolbar.Orientation = Orientation.Horizontal;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), double.PositiveInfinity);
                Assert.IsFalse(KeepsIconSlot(snap), "A horizontal bar keeps no icon slots");

                // 3. Vertical again, once the only icon is empty text, which shows nothing
                toolbar.Orientation = Orientation.Vertical;
                draw.Icon = string.Empty;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), double.PositiveInfinity);
                Assert.IsFalse(KeepsIconSlot(snap), "A vertical bar with no icons keeps no icon slots");
            });
        }

        [TestMethod]
        public void WpfLayOut_OverflowButtonOff_StillReportsHiddenItems ()
        {
            StaTestThread.Run(() =>
            {
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "A" }, new AJutToolbarButton { Label = "B" });
                toolbar.ShowOverflowButton = false;
                var changes = new HiddenItemsChangeCounter(toolbar);

                // With no overflow button, nothing is paid for one
                toolbar.LayOut(toolbar.Items.ToList(), Measures(toolbar.Items), 50.0, 0.0);

                CollectionAssert.AreEqual(new[] { "B" }, Names(toolbar.HiddenItems));
                Assert.AreEqual(1, changes.Count);
            });
        }

        [TestMethod]
        public void WpfBuildOverflowMenu_EveryKindHidden_ListsEachAsItsOwnEntry ()
        {
            StaTestThread.Run(() =>
            {
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(new MenuItem { Header = "Row" });
                dropDown.MenuItems.Add(new MenuItem { Header = "Column" });
                AJutToolbar toolbar = BuildToolbar(
                    new AJutToolbarButton { Label = "Cut", IsEnabled = false },
                    new AJutToolbarSeparator(),
                    new AJutToolbarToggleButton { Label = "Bold", IsChecked = true },
                    dropDown
                );

                LayOutButtons(toolbar, 0.0);

                CollectionAssert.AreEqual(
                    new[] { "item Cut disabled", "separator", "toggle Bold checked", "submenu Insert [Row, Column]" },
                    DescribeMenu(toolbar.BuildOverflowMenu())
                );
            });
        }

        [TestMethod]
        public void WpfBuildOverflowMenu_HiddenDropDownReopened_ListsCopiesAndLeavesItsItemsInItsOwnMenu ()
        {
            StaTestThread.Run(() =>
            {
                var row = new MenuItem { Header = "Row" };
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(row);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                // Opened twice: the drop down's own item never leaves its own menu
                toolbar.BuildOverflowMenu();
                List<Control> reopened = toolbar.BuildOverflowMenu();
                object listed = ((MenuItem)reopened.Single()).Items.Cast<object>().Single();

                CollectionAssert.AreEqual(new[] { "submenu Insert [Row]" }, DescribeMenu(reopened));
                Assert.AreNotSame(row, listed, "The submenu lists a copy, never the drop down's own item");
                Assert.AreSame(row, dropDown.MenuItems.Single());
            });
        }

        [TestMethod]
        public void WpfPickCopiedMenuItem_Item_ClicksTheOriginalAndRunsItsCommand ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var row = new MenuItem { Header = "Row", Command = command };
                var clicks = new ClickCounter(row);
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(row);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                // The copy is picked the way a click on it would: its own click, run through its automation peer
                var copy = (MenuItem)((MenuItem)toolbar.BuildOverflowMenu().Single()).Items[0];
                Invoke(copy);

                Assert.AreEqual(1, clicks.Count);
                Assert.AreEqual(1, command.Executed);
            });
        }

        [TestMethod]
        public void WpfPickCopiedMenuItem_CheckableInASubmenu_TogglesTheOriginal ()
        {
            StaTestThread.Run(() =>
            {
                var wrap = new MenuItem { Header = "Wrap", IsCheckable = true };
                var clicks = new ClickCounter(wrap);
                var options = new MenuItem { Header = "Options" };
                options.Items.Add(wrap);
                var dropDown = new AJutToolbarDropDownButton { Label = "View" };
                dropDown.MenuItems.Add(options);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                var optionsCopy = (MenuItem)((MenuItem)toolbar.BuildOverflowMenu().Single()).Items[0];
                Invoke((MenuItem)optionsCopy.Items[0]);

                Assert.AreEqual(1, clicks.Count);
                Assert.IsTrue(wrap.IsChecked);
            });
        }

        [TestMethod]
        public void WpfBuildOverflowMenu_EachKindOfIcon_GetsAMenuIcon_ButAnElement ()
        {
            StaTestThread.Run(() =>
            {
                AJutToolbar toolbar = BuildToolbar(
                    new AJutToolbarButton { Label = "Image", Icon = new BitmapImage() },
                    new AJutToolbarButton { Label = "Glyph", Icon = "" },
                    new AJutToolbarButton { Label = "Geometry", Icon = new RectangleGeometry() },
                    new AJutToolbarButton { Label = "Templated", Icon = 42, IconTemplate = new DataTemplate() },
                    new AJutToolbarButton { Label = "Element", Icon = new Border() },
                    new AJutToolbarButton { Label = "Empty text", Icon = string.Empty }
                );

                LayOutButtons(toolbar, 0.0);
                string[] described = toolbar.BuildOverflowMenu().Cast<MenuItem>().Select(entry => $"{entry.Header}: {(entry.Icon == null ? "none" : "icon")}").ToArray();

                CollectionAssert.AreEqual(
                    new[] { "Image: icon", "Glyph: icon", "Geometry: icon", "Templated: icon", "Element: none", "Empty text: none" },
                    described
                );
            });
        }

        [TestMethod]
        public void WpfIconTemplateSelector_PicksTheLookFromWhatTheIconIs ()
        {
            StaTestThread.Run(() =>
            {
                var selector = new AJutToolbarIconTemplateSelector
                {
                    ImageSourceTemplate = new DataTemplate(),
                    SvgSourceTemplate = new DataTemplate(),
                    GeometryTemplate = new DataTemplate(),
                    SvgUriTemplate = new DataTemplate(),
                    UriTemplate = new DataTemplate(),
                    SymbolGlyphTemplate = new DataTemplate(),
                    EmojiTemplate = new DataTemplate(),
                    TextTemplate = new DataTemplate(),
                };

                var names = new Dictionary<DataTemplate, string>
                {
                    { selector.ImageSourceTemplate, "image source" },
                    { selector.SvgSourceTemplate, "svg source" },
                    { selector.GeometryTemplate, "geometry" },
                    { selector.SvgUriTemplate, "svg uri" },
                    { selector.UriTemplate, "uri" },
                    { selector.SymbolGlyphTemplate, "symbol glyph" },
                    { selector.EmojiTemplate, "emoji" },
                    { selector.TextTemplate, "text" },
                };

                object[] icons =
                {
                    new BitmapImage(), new SvgSource(), new RectangleGeometry(), new Uri("pack://application:,,,/Images/Icon.SVG"),
                    new Uri("pack://application:,,,/Images/Icon.png"), "", "\U0001F3A8", "B", 42,
                };

                string[] picked = icons.Select(icon => selector.SelectTemplate(icon, null) is DataTemplate template ? names[template] : "none").ToArray();
                CollectionAssert.AreEqual(
                    new[] { "image source", "svg source", "geometry", "svg uri", "uri", "symbol glyph", "emoji", "text", "none" },
                    picked
                );
            });
        }

        [TestMethod]
        public void WpfPickOverflowItem_Button_ClicksAndRunsCommand ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var button = new AJutToolbarButton { Label = "Cut", Command = command };
                var clicks = new ClickCounter(button);
                AJutToolbar toolbar = BuildToolbar(button);

                toolbar.PickOverflowItem(button);

                Assert.AreEqual(1, clicks.Count);
                Assert.AreEqual(1, command.Executed);
            });
        }

        [TestMethod]
        public void WpfPickOverflowItem_DisabledButton_DoesNothing ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand(canExecute: false);
                var button = new AJutToolbarButton { Label = "Cut", Command = command };
                var clicks = new ClickCounter(button);
                AJutToolbar toolbar = BuildToolbar(button);

                // A Command that cannot execute disables the button
                toolbar.PickOverflowItem(button);

                Assert.AreEqual(0, clicks.Count);
                Assert.AreEqual(0, command.Executed);
            });
        }

        [TestMethod]
        public void WpfAJutToolbarRepeatButton_Held_ClicksAndRunsItsCommandOnEveryRepeatUntilLetGo ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var zoomIn = new PressableToolbarRepeatButton { Label = "Zoom in", Command = command };
                var clicks = new ClickCounter(zoomIn);
                BuildToolbar(zoomIn);

                zoomIn.Hold();
                zoomIn.OnRepeatTimerElapsed();
                zoomIn.OnRepeatTimerElapsed();
                zoomIn.LetGo();
                zoomIn.OnRepeatTimerElapsed();

                Assert.AreEqual(2, clicks.Count, "Each repeat while held clicks, and none after it is let go");
                Assert.AreEqual(2, command.Executed);
            });
        }

        [TestMethod]
        public void WpfBuildOverflowMenu_HiddenRepeatButton_ListsItAsAnItem ()
        {
            StaTestThread.Run(() =>
            {
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarRepeatButton { Label = "Zoom in", Icon = "" });

                LayOutButtons(toolbar, 0.0);
                List<Control> entries = toolbar.BuildOverflowMenu();

                CollectionAssert.AreEqual(new[] { "item Zoom in" }, DescribeMenu(entries));
                Assert.IsNotNull(((MenuItem)entries[0]).Icon, "It shows its icon, as a button's entry does");
            });
        }

        [TestMethod]
        public void WpfPickOverflowItem_RepeatButton_ClicksOnceAndRunsCommand ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var zoomIn = new AJutToolbarRepeatButton { Label = "Zoom in", Command = command };
                var clicks = new ClickCounter(zoomIn);
                AJutToolbar toolbar = BuildToolbar(zoomIn);

                toolbar.PickOverflowItem(zoomIn);

                Assert.AreEqual(1, clicks.Count);
                Assert.AreEqual(1, command.Executed);
                Assert.IsNull(zoomIn.TimeUntilNextRepeat, "A menu entry cannot be held, so no repeat follows the click");
            });
        }

        [TestMethod]
        public void WpfPickOverflowItem_Toggle_TogglesClicksAndRunsCommand ()
        {
            StaTestThread.Run(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var toggle = new AJutToolbarToggleButton { Label = "Bold", Command = command };
                var clicks = new ClickCounter(toggle);
                AJutToolbar toolbar = BuildToolbar(toggle);

                toolbar.PickOverflowItem(toggle);

                Assert.IsTrue(toggle.IsChecked == true);
                Assert.AreEqual(1, clicks.Count);
                Assert.AreEqual(1, command.Executed);
            });
        }

        [TestMethod]
        public void WpfBuildOverflowMenu_HiddenDropDownsSubmenuFilledByItemsSource_ListsItsItems ()
        {
            StaTestThread.Run(() =>
            {
                var recent = new MenuItem { Header = "Recent", ItemsSource = new[] { "a.txt", "b.txt" }, ItemContainerStyle = new Style(typeof(MenuItem)) };
                var dropDown = new AJutToolbarDropDownButton { Label = "File" };
                dropDown.MenuItems.Add(recent);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                var recentCopy = (MenuItem)((MenuItem)toolbar.BuildOverflowMenu().Single()).Items[0];

                CollectionAssert.AreEqual(new[] { "a.txt", "b.txt" }, recentCopy.Items);
                Assert.AreSame(recent.ItemContainerStyle, recentCopy.ItemContainerStyle, "Each entry is made the way the drop down's own menu makes it");
            });
        }

        [TestMethod]
        public void WpfPickCopiedMenuItem_MadeFromItemsSource_ClicksItsSubmenusOriginalOnce ()
        {
            StaTestThread.Run(() =>
            {
                // An app hears which file was picked from its submenu's Click, which each entry's click bubbles to
                var recent = new MenuItem { Header = "Recent", ItemsSource = new[] { "a.txt", "b.txt" } };
                var file = new MenuItem { Header = "File" };
                file.Items.Add(recent);
                var clicks = new ClickCounter(recent);
                var dropDown = new AJutToolbarDropDownButton { Label = "Menu" };
                dropDown.MenuItems.Add(file);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                var fileCopy = (MenuItem)((MenuItem)toolbar.BuildOverflowMenu().Single()).Items[0];
                var recentCopy = (MenuItem)fileCopy.Items[0];
                Assert.AreEqual(2, recentCopy.Items.Count);
                MenuItem picked = MakeEntryFor(recentCopy, 1);

                // Off the tree the entry is not in its submenu yet, so its click is raised where it bubbles to
                recentCopy.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, picked));

                Assert.AreEqual(1, clicks.Count);
                Assert.AreEqual("b.txt", (clicks.LastSource as MenuItem)?.Header);
            });
        }

        [TestMethod]
        public void WpfBuildOverflowMenu_HiddenDropDownsCollapsedItems_AreLeftOut ()
        {
            StaTestThread.Run(() =>
            {
                var more = new MenuItem { Header = "More" };
                more.Items.Add(new MenuItem { Header = "Shown" });
                more.Items.Add(new MenuItem { Header = "Collapsed", Visibility = Visibility.Collapsed });
                var dropDown = new AJutToolbarDropDownButton { Label = "File" };
                dropDown.MenuItems.Add(more);
                dropDown.MenuItems.Add(new Separator { Visibility = Visibility.Collapsed });
                dropDown.MenuItems.Add(new MenuItem { Header = "Admin", Visibility = Visibility.Collapsed });
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                var submenu = (MenuItem)toolbar.BuildOverflowMenu().Single();

                CollectionAssert.AreEqual(new[] { "submenu More [Shown]" }, DescribeMenu(submenu.Items.Cast<Control>().ToList()));
            });
        }

        [TestMethod]
        public void WpfToolbarItem_BoundToolTipAndNameNullWhenMadeSmall_StillFollowTheirBindings ()
        {
            StaTestThread.Run(() =>
            {
                // There is nothing to undo yet, so both are null as the bar runs out of room
                var model = new UndoModel();
                var undo = new AJutToolbarButton { Label = "Undo", Icon = "\uE7A7" };
                undo.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(UndoModel.Description)) { Source = model });
                undo.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(UndoModel.Description)) { Source = model });
                AJutToolbar toolbar = BuildToolbar(undo);

                LayOutButtons(toolbar, kSmallLength);
                Assert.IsTrue(undo.IsSmall);
                undo.Label = "Undo last";
                model.Description = "Undo typing";

                Assert.AreEqual("Undo typing", undo.ToolTip);
                Assert.AreEqual("Undo typing", AutomationProperties.GetName(undo));
            });
        }

        // ===========[ Helpers ]===================================
        private static AJutToolbar BuildToolbar (params FrameworkElement[] items)
        {
            var toolbar = new AJutToolbar();
            foreach (FrameworkElement item in items)
            {
                toolbar.Items.Add(item);
            }

            return toolbar;
        }

        private static void LayOutButtons (AJutToolbar toolbar, double barLength)
        {
            toolbar.LayOut(toolbar.Items.ToList(), Measures(toolbar.Items), barLength, kOverflowButtonLength);
        }

        private static List<AJutToolbarItemMeasure> Measures (IEnumerable<FrameworkElement> items)
        {
            return items.Select(
                item => item switch
                {
                    AJutToolbarSeparator => new AJutToolbarItemMeasure(9.0, 9.0, 0, true),
                    AJutToolbarButton button => new AJutToolbarItemMeasure(kFullLength, kSmallLength, button.Priority, false),
                    AJutToolbarRepeatButton repeatButton => new AJutToolbarItemMeasure(kFullLength, kSmallLength, repeatButton.Priority, false),
                    AJutToolbarToggleButton toggle => new AJutToolbarItemMeasure(kFullLength, kSmallLength, toggle.Priority, false),
                    AJutToolbarDropDownButton dropDown => new AJutToolbarItemMeasure(kFullLength, kSmallLength, dropDown.Priority, false),
                    _ => throw new ArgumentException("Not a toolbar item", nameof(items)),
                }
            ).ToList();
        }

        private static string[] Names (IEnumerable<FrameworkElement> items) => items.OfType<AJutToolbarButton>().Select(b => b.Label).ToArray();

        private static bool KeepsIconSlot (FrameworkElement item) => ((IAJutToolbarItem)item).ToolbarItemCore.KeepsIconSlot;

        private static string[] DescribeMenu (List<Control> entries)
        {
            return entries.Select(
                entry => entry switch
                {
                    Separator => "separator",
                    MenuItem submenu when submenu.HasItems => $"submenu {submenu.Header} [{string.Join(", ", submenu.Items.OfType<MenuItem>().Select(i => i.Header))}]",
                    MenuItem toggle when toggle.IsCheckable => $"toggle {toggle.Header}{(toggle.IsChecked ? " checked" : string.Empty)}{(toggle.IsEnabled ? string.Empty : " disabled")}",
                    MenuItem item => $"item {item.Header}{(item.IsEnabled ? string.Empty : " disabled")}",
                    _ => entry.GetType().Name,
                }
            ).ToArray();
        }

        // The entry a menu makes for an item that is data, which it otherwise makes only as it opens
        private static MenuItem MakeEntryFor (MenuItem submenu, int index)
        {
            IItemContainerGenerator generator = submenu.ItemContainerGenerator;
            using (generator.StartAt(generator.GeneratorPositionFromIndex(index), GeneratorDirection.Forward, true))
            {
                var entry = (MenuItem)generator.GenerateNext();
                generator.PrepareItemContainer(entry);
                return entry;
            }
        }

        // A MenuItem raises Click and runs its Command after a dispatcher hop, once its menu has had the chance to close, so
        //  a pick is run through by running everything queued on this thread's dispatcher
        private static void Invoke (MenuItem item)
        {
            ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(item)).Invoke();
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new DispatcherOperationCallback(EndFrame), frame);
            Dispatcher.PushFrame(frame);
        }

        private static object EndFrame (object frame)
        {
            ((DispatcherFrame)frame).Continue = false;
            return null;
        }

        // ===========[ Subclasses/structs ]===================================
        // The toolbar and buttons these watch live only as long as the test, so they are never unsubscribed
        private sealed class HiddenItemsChangeCounter
        {
            public HiddenItemsChangeCounter (AJutToolbar toolbar)
            {
                toolbar.HiddenItemsChanged += this.OnHiddenItemsChanged;
            }

            public int Count { get; private set; }

            private void OnHiddenItemsChanged (object sender, EventArgs e) => ++this.Count;
        }

        private sealed class ClickCounter
        {
            public ClickCounter (UIElement clickable)
            {
                clickable.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(this.OnClick));
                clickable.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler(this.OnClick));
            }

            public int Count { get; private set; }

            public object LastSource { get; private set; }

            private void OnClick (object sender, RoutedEventArgs e)
            {
                ++this.Count;
                this.LastSource = e.OriginalSource;
            }
        }

        // The press comes in the way ButtonBase gives it, through IsPressed, which only a subclass can set
        private sealed class PressableToolbarRepeatButton : AJutToolbarRepeatButton
        {
            public void Hold () => this.IsPressed = true;
            public void LetGo () => this.IsPressed = false;
        }

        private sealed class UndoModel : NotifyPropertyChanged
        {
            private string m_description;
            public string Description
            {
                get => m_description;
                set => this.SetAndRaiseIfChanged(ref m_description, value);
            }
        }

        private sealed class CountingCommand : ICommand
        {
            private readonly bool m_canExecute;

            public CountingCommand (bool canExecute)
            {
                m_canExecute = canExecute;
            }

            public event EventHandler CanExecuteChanged { add { } remove { } }

            public int Executed { get; private set; }

            public bool CanExecute (object parameter) => m_canExecute;

            public void Execute (object parameter) => ++this.Executed;
        }
    }
}
