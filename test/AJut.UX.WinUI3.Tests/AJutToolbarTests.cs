namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Windows.Input;
    using AJut.UX.Controls;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Data;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Media.Imaging;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Windows.Foundation;

    /// <summary>
    /// What an <see cref="AJutToolbar"/> does with a layout: which items it reports hidden and when, what its overflow menu
    /// lists for each kind of item, and what picking an entry does. The layout math itself is AJutToolbarRules', tested in
    /// AJut.UX.Tests; these pass measured lengths in, since a control off the visual tree gets no template to measure.
    /// </summary>
    /// <remarks>
    /// A WinUI3 control can only be made on a thread with XAML started, so each test runs on a dispatcher queue thread of
    /// its own, hands its results back, and asserts here (debug fact winui3-tests-can-make-dependency).
    /// </remarks>
    [TestClass]
    public class AJutToolbarTests
    {
        private static readonly TimeSpan kGenerousWait = TimeSpan.FromSeconds(60);
        private const double kFullLength = 100.0;
        private const double kSmallLength = 40.0;
        private const double kOverflowButtonLength = 30.0;
        private const double kVerticalItemHeight = 32.0;

        // The overflow button's resources the bar picks the check column from (AJutToolbar.xaml)
        private const string kOverflowCheckColumnKey = "AJut_AJutToolbarOverflowCheckColumn";
        private const string kOverflowCheckAndIconColumnsKey = "AJut_AJutToolbarOverflowCheckAndIconColumns";
        private const string kOverflowToggleCheckWidthKey = "AJut_AJutToolbarOverflowToggleCheckWidth";
        private const string kOverflowNoCheckColumnKey = "AJut_AJutToolbarOverflowNoCheckColumn";
        private const string kOverflowIconColumnOnlyKey = "AJut_AJutToolbarOverflowIconColumnOnly";
        private const string kOverflowNoToggleCheckWidthKey = "AJut_AJutToolbarOverflowNoToggleCheckWidth";
        private const string kOverflowToggleEntryStyleKey = "AJut_AJutToolbarOverflowToggleEntryStyle";

        [TestMethod]
        public void LayOut_TooShort_HidesLowestPriorityAndReportsHiddenItemsInBarOrder ()
        {
            HiddenOutcome outcome = RunOnXamlThread(() =>
            {
                var first = new AJutToolbarButton { Label = "First" };
                var kept = new AJutToolbarButton { Label = "Kept", Priority = 5 };
                var last = new AJutToolbarButton { Label = "Last" };
                AJutToolbar toolbar = BuildToolbar(first, kept, last);
                var changes = new HiddenItemsChangeCounter(toolbar);

                // Small, the three take 120; hiding Last (tied lowest, nearest the end) leaves 80 plus the overflow
                //  button, still too long, so First goes too
                LayOutButtons(toolbar, 90.0);
                return new HiddenOutcome(Names(toolbar.HiddenItems), changes.Count, kept.IsSmall);
            });

            CollectionAssert.AreEqual(new[] { "First", "Last" }, outcome.HiddenNames);
            Assert.AreEqual(1, outcome.HiddenItemsChangedCount);
            Assert.IsTrue(outcome.IsKeptItemSmall, "While anything is hidden, every item still shown is small");
        }

        [TestMethod]
        public void LayOut_SameItemsHiddenAgain_RaisesNoChange ()
        {
            HiddenOutcome outcome = RunOnXamlThread(() =>
            {
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "A" }, new AJutToolbarButton { Label = "B" });
                var changes = new HiddenItemsChangeCounter(toolbar);

                LayOutButtons(toolbar, 75.0);
                LayOutButtons(toolbar, 76.0);
                return new HiddenOutcome(Names(toolbar.HiddenItems), changes.Count, false);
            });

            CollectionAssert.AreEqual(new[] { "B" }, outcome.HiddenNames);
            Assert.AreEqual(1, outcome.HiddenItemsChangedCount);
        }

        [TestMethod]
        public void LayOut_RoomAgain_ReportsNothingHiddenAndItemsFull ()
        {
            HiddenOutcome outcome = RunOnXamlThread(() =>
            {
                var item = new AJutToolbarButton { Label = "A" };
                AJutToolbar toolbar = BuildToolbar(item, new AJutToolbarButton { Label = "B" });
                var changes = new HiddenItemsChangeCounter(toolbar);

                LayOutButtons(toolbar, 75.0);
                LayOutButtons(toolbar, 500.0);
                return new HiddenOutcome(Names(toolbar.HiddenItems), changes.Count, item.IsSmall);
            });

            Assert.AreEqual(0, outcome.HiddenNames.Length);
            Assert.AreEqual(2, outcome.HiddenItemsChangedCount);
            Assert.IsFalse(outcome.IsKeptItemSmall);
        }

        [TestMethod]
        public void LayOut_VerticalBarShortOfHeight_HidesAndKeepsLabels_AndANarrowOneRemovesThem ()
        {
            VerticalOutcome outcome = RunOnXamlThread(() =>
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
                double wideBar = kFullLength * 2;
                toolbar.LayOut(toolbar.Items.ToList(), measures, barHeight, kOverflowButtonLength, wideBar, kFullLength);
                var shortOfHeight = new HiddenOutcome(Names(toolbar.HiddenItems), 0, kept.IsSmall);

                // The same height on a bar narrower than its widest item
                double narrowBar = kFullLength / 2;
                toolbar.LayOut(toolbar.Items.ToList(), measures, barHeight, kOverflowButtonLength, narrowBar, kFullLength);
                var narrow = new HiddenOutcome(Names(toolbar.HiddenItems), 0, kept.IsSmall);
                return new VerticalOutcome(shortOfHeight, narrow);
            });

            CollectionAssert.AreEqual(new[] { "Hidden" }, outcome.ShortOfHeight.HiddenNames);
            Assert.IsFalse(outcome.ShortOfHeight.IsKeptItemSmall, "Removing a label saves no height, so a wide enough vertical bar keeps them");
            Assert.IsTrue(outcome.Narrow.IsKeptItemSmall);
        }

        [TestMethod]
        public void ShownText_LabelOnlyItemSmall_IsItsInitials_OrItsOwn_UnderInitialsOnly ()
        {
            ShownTextOutcome outcome = RunOnXamlThread(() =>
            {
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbarItemCore core = ((IAJutToolbarItem)resetZoom).ToolbarItemCore;
                string full = core.ShownText(false, null, "Reset zoom", null);
                string initials = core.ShownText(true, null, "Reset zoom", null);
                string own = core.ShownText(true, null, "Reset zoom", "Rz");
                string withIcon = core.ShownText(true, "\uE8A3", "Reset zoom", null);
                core.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Ellipsis;
                string trimmed = core.ShownText(true, null, "Reset zoom", null);
                return new ShownTextOutcome(full, initials, own, withIcon, trimmed);
            });

            Assert.AreEqual("Reset zoom", outcome.Full, "At full size the label shows");
            Assert.AreEqual("RZ", outcome.Initials, "Small, a label-only item shows its initials");
            Assert.AreEqual("Rz", outcome.OwnInitials, "The item's own initials win over the ones worked out from its label");
            Assert.AreEqual("Reset zoom", outcome.WithIcon, "An item with an icon has nothing to shrink, its icon shows instead");
            Assert.AreEqual("Reset zoom", outcome.Trimmed, "Under Ellipsis the whole label is kept, to be trimmed to its room");
        }

        [TestMethod]
        public void UpdateLabelStandIns_LabelOnlyItemSmall_TakesItsLabelAsTooltip ()
        {
            // The core is called directly: on a test's own XAML thread, a later test's item may not hear its own property
            //  changes (debug fact net-enum-dependency-property), so IsSmall changing is not relied on to call it
            object[] toolTips = RunOnXamlThread(() =>
            {
                var resetZoom = new AJutToolbarButton();
                AJutToolbarItemCore core = ((IAJutToolbarItem)resetZoom).ToolbarItemCore;
                core.UpdateLabelStandIns(true, "Reset zoom");
                object whenSmall = ToolTipService.GetToolTip(resetZoom);
                core.UpdateLabelStandIns(false, "Reset zoom");
                return new[] { whenSmall, ToolTipService.GetToolTip(resetZoom) };
            });

            Assert.AreEqual("Reset zoom", toolTips[0], "Small, its label is shrunk, so the whole label is its tooltip");
            Assert.IsNull(toolTips[1], "At full size its whole label shows, so it takes no tooltip");
        }

        [TestMethod]
        public void UpdateLabelStandIns_BoundToolTipAndNameStillNull_KeepsTheirBindings ()
        {
            bool[] isBound = RunOnXamlThread(() =>
            {
                // There is nothing to undo yet, so both are null as the bar runs out of room
                var undo = new AJutToolbarButton();
                undo.SetBinding(ToolTipService.ToolTipProperty, new Binding { Source = null });
                undo.SetBinding(AutomationProperties.NameProperty, new Binding { Source = null });
                ((IAJutToolbarItem)undo).ToolbarItemCore.UpdateLabelStandIns(true, "Undo");
                return new[]
                {
                    undo.GetBindingExpression(ToolTipService.ToolTipProperty) != null,
                    undo.GetBindingExpression(AutomationProperties.NameProperty) != null,
                };
            });

            Assert.IsTrue(isBound[0], "The tooltip still follows its binding");
            Assert.IsTrue(isBound[1], "The automation name still follows its binding");
        }

        [TestMethod]
        public void ApplyItemSettings_HandsEachItemTheBarsShrinkSettings_AndAVerticalBarItsWidth ()
        {
            SettingsOutcome outcome = RunOnXamlThread(() =>
            {
                var resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
                AJutToolbar toolbar = BuildToolbar(resetZoom);
                toolbar.MinItemSize = 44;
                toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Clip;
                AJutToolbarItemCore core = ((IAJutToolbarItem)resetZoom).ToolbarItemCore;

                toolbar.ApplyItemSettings(toolbar.Items.ToList(), 120.0);
                double horizontalBarWidth = core.VerticalBarWidth;

                toolbar.Orientation = Orientation.Vertical;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), 120.0);
                return new SettingsOutcome(core.MinItemSize, core.LabelOnlyShrinkEffect, horizontalBarWidth, core.VerticalBarWidth);
            });

            Assert.AreEqual(44.0, outcome.MinItemSize);
            Assert.AreEqual(eToolbarLabelOnlyShrinkEffect.Clip, outcome.LabelOnlyShrinkEffect);
            Assert.IsTrue(double.IsNaN(outcome.OnHorizontalBar), "On a horizontal bar a shrunk label has only its own small width");
            Assert.AreEqual(120.0, outcome.OnVerticalBar, "On a vertical bar a shrunk label trims to the bar's width");
        }

        [TestMethod]
        public void ApplyItemSettings_VerticalBarWithAnIcon_EveryItemKeepsOne_AndAHorizontalOrIconlessBarNone ()
        {
            IconSlotsOutcome outcome = RunOnXamlThread(() =>
            {
                var draw = new AJutToolbarButton { Label = "Draw", Icon = "\uE70F" };
                var snap = new AJutToolbarToggleButton { Label = "Snap" };
                AJutToolbar toolbar = BuildToolbar(draw, new AJutToolbarSeparator(), snap);

                // 1. Vertical, with one icon: the item without one keeps its slot, so the labels line up
                toolbar.Orientation = Orientation.Vertical;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), double.PositiveInfinity);
                bool onVertical = KeepsIconSlot(snap);

                // 2. The same bar horizontal
                toolbar.Orientation = Orientation.Horizontal;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), double.PositiveInfinity);
                bool onHorizontal = KeepsIconSlot(snap);

                // 3. Vertical again, once the only icon is empty text, which shows nothing
                toolbar.Orientation = Orientation.Vertical;
                draw.Icon = string.Empty;
                toolbar.ApplyItemSettings(toolbar.Items.ToList(), double.PositiveInfinity);
                bool withNoIcons = KeepsIconSlot(snap);
                return new IconSlotsOutcome(onVertical, onHorizontal, withNoIcons);
            });

            Assert.IsTrue(outcome.OnVerticalBarWithAnIcon, "On a vertical bar with an icon, an item with none keeps an icon slot");
            Assert.IsFalse(outcome.OnHorizontalBar, "A horizontal bar keeps no icon slots");
            Assert.IsFalse(outcome.OnVerticalBarWithNoIcons, "A vertical bar with no icons keeps no icon slots");
        }

        [TestMethod]
        public void LayOut_OverflowButtonOff_StillReportsHiddenItems ()
        {
            HiddenOutcome outcome = RunOnXamlThread(() =>
            {
                AJutToolbar toolbar = BuildToolbar(new AJutToolbarButton { Label = "A" }, new AJutToolbarButton { Label = "B" });
                toolbar.ShowOverflowButton = false;
                var changes = new HiddenItemsChangeCounter(toolbar);

                // With no overflow button, nothing is paid for one
                toolbar.LayOut(toolbar.Items.ToList(), Measures(toolbar.Items), 50.0, 0.0);
                return new HiddenOutcome(Names(toolbar.HiddenItems), changes.Count, false);
            });

            CollectionAssert.AreEqual(new[] { "B" }, outcome.HiddenNames);
            Assert.AreEqual(1, outcome.HiddenItemsChangedCount);
        }

        [TestMethod]
        public void BuildOverflowMenu_EveryKindHidden_ListsEachAsItsOwnEntry ()
        {
            MenuOutcome outcome = RunOnXamlThread(() =>
            {
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(new MenuFlyoutItem { Text = "Row" });
                dropDown.MenuItems.Add(new MenuFlyoutItem { Text = "Column" });
                AJutToolbar toolbar = BuildToolbar(
                    new AJutToolbarButton { Label = "Cut", IsEnabled = false },
                    new AJutToolbarRepeatButton { Label = "Zoom in" },
                    new AJutToolbarSeparator(),
                    new AJutToolbarToggleButton { Label = "Bold", IsChecked = true },
                    dropDown
                );

                LayOutButtons(toolbar, 0.0);
                return DescribeMenu(toolbar.BuildOverflowMenu());
            });

            CollectionAssert.AreEqual(
                new[] { "item Cut disabled", "item Zoom in", "separator", "toggle Bold checked", "submenu Insert [Row, Column]" },
                outcome.Entries
            );
        }

        [TestMethod]
        public void BuildOverflowMenu_HiddenDropDownReopened_ListsCopiesAndLeavesItsItemsInItsOwnMenu ()
        {
            CopyOutcome outcome = RunOnXamlThread(() =>
            {
                var row = new MenuFlyoutItem { Text = "Row" };
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(row);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                // Opened twice with nothing handed back between: the drop down's own item never leaves its own menu
                toolbar.BuildOverflowMenu();
                List<MenuFlyoutItemBase> reopened = toolbar.BuildOverflowMenu();
                MenuFlyoutItemBase listed = reopened.OfType<MenuFlyoutSubItem>().Single().Items.Single();
                return new CopyOutcome(DescribeMenu(reopened).Entries, ReferenceEquals(listed, row), dropDown.MenuItems.Single() == row);
            });

            CollectionAssert.AreEqual(new[] { "submenu Insert [Row]" }, outcome.Entries);
            Assert.IsFalse(outcome.IsListedEntryTheOriginal, "The submenu lists a copy, never the drop down's own item");
            Assert.IsTrue(outcome.IsOriginalStillTheDropDowns);
        }

        [TestMethod]
        public void BuildOverflowMenu_HiddenDropDownsCollapsedItems_AreLeftOut ()
        {
            MenuOutcome outcome = RunOnXamlThread(() =>
            {
                var more = new MenuFlyoutSubItem { Text = "More" };
                more.Items.Add(new MenuFlyoutItem { Text = "Shown" });
                more.Items.Add(new MenuFlyoutItem { Text = "Collapsed", Visibility = Visibility.Collapsed });
                var dropDown = new AJutToolbarDropDownButton { Label = "File" };
                dropDown.MenuItems.Add(more);
                dropDown.MenuItems.Add(new MenuFlyoutSeparator { Visibility = Visibility.Collapsed });
                dropDown.MenuItems.Add(new ToggleMenuFlyoutItem { Text = "Admin", Visibility = Visibility.Collapsed });
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                return DescribeMenu(toolbar.BuildOverflowMenu().OfType<MenuFlyoutSubItem>().Single().Items.ToList());
            });

            CollectionAssert.AreEqual(new[] { "submenu More [Shown]" }, outcome.Entries);
        }

        [TestMethod]
        public void PickCopiedMenuItem_Item_ClicksTheOriginalAndRunsItsCommand ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var row = new MenuFlyoutItem { Text = "Row", Command = command };
                var clicks = new MenuItemClickCounter(row);
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(row);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                // The copy is picked the way a click on it would: its own Click, raised through its automation peer
                var copy = (MenuFlyoutItem)toolbar.BuildOverflowMenu().OfType<MenuFlyoutSubItem>().Single().Items.Single();
                ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(copy)).Invoke();
                return new PickOutcome(clicks.Count, command.Executed, false);
            });

            Assert.AreEqual(1, outcome.Clicks);
            Assert.AreEqual(1, outcome.CommandRuns);
        }

        [TestMethod]
        public void PickCopiedMenuItem_CommandBoundThroughTheDropDownsDataContext_RunsTheCurrentOne ()
        {
            int[] runs = RunOnXamlThread(() =>
            {
                // The drop down's own menu has never opened, which is all that hands its items a DataContext otherwise
                var row = new MenuFlyoutItem { Text = "Row" };
                row.SetBinding(MenuFlyoutItem.CommandProperty, new Binding());
                var table = new MenuFlyoutSubItem { Text = "Table" };
                table.Items.Add(row);
                var first = new CountingCommand(canExecute: true);
                var second = new CountingCommand(canExecute: true);
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert", DataContext = first };
                dropDown.MenuItems.Add(table);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                PickRow(toolbar);
                dropDown.DataContext = second;
                PickRow(toolbar);
                return new[] { first.Executed, second.Executed };
            });

            CollectionAssert.AreEqual(new[] { 1, 1 }, runs);

            static void PickRow (AJutToolbar toolbar)
            {
                var tableCopy = (MenuFlyoutSubItem)toolbar.BuildOverflowMenu().OfType<MenuFlyoutSubItem>().Single().Items.Single();
                ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(tableCopy.Items.Single())).Invoke();
            }
        }

        [TestMethod]
        public void PickCopiedMenuItem_ToggleInASubmenu_TogglesTheOriginal ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var wrap = new ToggleMenuFlyoutItem { Text = "Wrap" };
                var clicks = new MenuItemClickCounter(wrap);
                var options = new MenuFlyoutSubItem { Text = "Options" };
                options.Items.Add(wrap);
                var dropDown = new AJutToolbarDropDownButton { Label = "View" };
                dropDown.MenuItems.Add(options);
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                var optionsCopy = (MenuFlyoutSubItem)toolbar.BuildOverflowMenu().OfType<MenuFlyoutSubItem>().Single().Items.Single();
                var wrapCopy = (ToggleMenuFlyoutItem)optionsCopy.Items.Single();
                ((IToggleProvider)FrameworkElementAutomationPeer.CreatePeerForElement(wrapCopy)).Toggle();
                return new PickOutcome(clicks.Count, 0, wrap.IsChecked);
            });

            Assert.AreEqual(1, outcome.Clicks);
            Assert.IsTrue(outcome.IsChecked);
        }

        [TestMethod]
        public void BuildOverflowMenu_EachKindOfIcon_GetsAMenuIconItCanShow ()
        {
            IconKindsOutcome outcome = RunOnXamlThread(() =>
            {
                var geometry = new RectangleGeometry { Rect = new Rect(1, 2, 3, 4) };
                AJutToolbar toolbar = BuildToolbar(
                    new AJutToolbarButton { Label = "Symbol source", Icon = new SymbolIconSource { Symbol = Symbol.Copy } },
                    new AJutToolbarButton { Label = "Glyph", Icon = "" },
                    new AJutToolbarButton { Label = "Emoji", Icon = "\U0001F3A8" },
                    new AJutToolbarButton { Label = "Word", Icon = "B" },
                    new AJutToolbarButton { Label = "Svg", Icon = new Uri("ms-appx:///Assets/Icon.svg") },
                    new AJutToolbarButton { Label = "Geometry", Icon = geometry },
                    new AJutToolbarButton { Label = "Templated", Icon = "B", IconTemplate = new DataTemplate() }
                );

                LayOutButtons(toolbar, 0.0);
                List<MenuFlyoutItemBase> entries = toolbar.BuildOverflowMenu();
                Geometry menuGeometry = ((PathIcon)((MenuFlyoutItem)entries[5]).Icon).Data;
                return new IconKindsOutcome(
                    entries.Cast<MenuFlyoutItem>().Select(entry => $"{entry.Text}: {DescribeIcon(entry.Icon)}{DescribeTemplatedIcon(entry)}").ToArray(),
                    ReferenceEquals(menuGeometry, geometry),
                    (menuGeometry as RectangleGeometry)?.Rect ?? Rect.Empty
                );
            });

            CollectionAssert.AreEqual(
                new[]
                {
                    "Symbol source: IconSourceElement",
                    "Glyph: FontIcon symbol font",
                    "Emoji: FontIcon Segoe UI Emoji",
                    "Word: FontIcon Segoe UI Variable, Segoe UI",
                    "Svg: ImageIcon SvgImageSource",
                    "Geometry: PathIcon RectangleGeometry",
                    "Templated: collapsed placeholder, templated String B",
                },
                outcome.Entries
            );
            Assert.IsFalse(outcome.IsMenuGeometryTheItems, "A Geometry backs one element, and the item's own icon already has it");
            Assert.AreEqual(new Rect(1, 2, 3, 4), outcome.MenuGeometryRect);
        }

        [TestMethod]
        public void BuildOverflowMenu_TemplatedIconOnEachKindOfItem_HandsEachEntryTheIconAndTemplate ()
        {
            TemplatedOutcome outcome = RunOnXamlThread(() =>
            {
                var template = new DataTemplate();
                var geometry = new EllipseGeometry { RadiusX = 3, RadiusY = 2 };
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert", Icon = new Uri("ms-appx:///Assets/Icon.png"), IconTemplate = template };
                dropDown.MenuItems.Add(new MenuFlyoutItem { Text = "Row" });
                AJutToolbar toolbar = BuildToolbar(
                    new AJutToolbarButton { Label = "Button", Icon = "anything", IconTemplate = template },
                    new AJutToolbarRepeatButton { Label = "Repeat", Icon = 4, IconTemplate = template },
                    new AJutToolbarToggleButton { Label = "Toggle", Icon = geometry, IconTemplate = template },
                    dropDown
                );

                LayOutButtons(toolbar, 0.0);
                List<MenuFlyoutItemBase> entries = toolbar.BuildOverflowMenu();
                return new TemplatedOutcome(
                    entries.Select(entry => $"{DescribeMenu([entry]).Entries[0]}: {DescribeIcon(EntryIcon(entry))}{DescribeTemplatedIcon(entry)}").ToArray(),
                    entries.All(entry => ReferenceEquals(AJutToolbar.GetOverflowEntryIconTemplate(entry), template)),
                    ReferenceEquals(AJutToolbar.GetOverflowEntryIcon(entries[2]), geometry)
                );
            });

            // A Uri goes as the image it names, as the bar's own templates take it, since a binding would hand a Uri on as text
            CollectionAssert.AreEqual(
                new[]
                {
                    "item Button: collapsed placeholder, templated String anything",
                    "item Repeat: collapsed placeholder, templated Int32 4",
                    "toggle Toggle: collapsed placeholder, templated EllipseGeometry",
                    "submenu Insert [Row]: collapsed placeholder, templated BitmapImage",
                },
                outcome.Entries
            );
            Assert.IsTrue(outcome.IsEachTemplateTheItems);
            Assert.IsFalse(outcome.IsToggleGeometryTheItems, "A templated Geometry goes to the menu as a copy, since the bar's item holds the original");
        }

        [TestMethod]
        public void BuildOverflowMenu_HiddenDropDownsPathIcon_CopiesItsGeometry ()
        {
            CopiedPathOutcome outcome = RunOnXamlThread(() =>
            {
                var geometry = new EllipseGeometry { Center = new Point(8, 8), RadiusX = 7, RadiusY = 5 };
                var dropDown = new AJutToolbarDropDownButton { Label = "Insert" };
                dropDown.MenuItems.Add(new MenuFlyoutItem { Text = "Row", Icon = new PathIcon { Data = geometry } });
                AJutToolbar toolbar = BuildToolbar(dropDown);
                LayOutButtons(toolbar, 0.0);

                var copy = (MenuFlyoutItem)toolbar.BuildOverflowMenu().OfType<MenuFlyoutSubItem>().Single().Items.Single();
                var copiedGeometry = (EllipseGeometry)((PathIcon)copy.Icon).Data;
                return new CopiedPathOutcome(ReferenceEquals(copiedGeometry, geometry), $"{copiedGeometry.Center} {copiedGeometry.RadiusX} {copiedGeometry.RadiusY}");
            });

            Assert.IsFalse(outcome.IsTheOriginal);
            Assert.AreEqual("8,8 7 5", outcome.Shape);
        }

        [TestMethod]
        public void IconTemplateSelector_PicksTheLookFromWhatTheIconIs ()
        {
            PickedOutcome outcome = RunOnXamlThread(() =>
            {
                var selector = new AJutToolbarIconTemplateSelector
                {
                    IconSourceTemplate = new DataTemplate(),
                    ImageSourceTemplate = new DataTemplate(),
                    GeometryTemplate = new DataTemplate(),
                    UriTemplate = new DataTemplate(),
                    SymbolGlyphTemplate = new DataTemplate(),
                    EmojiTemplate = new DataTemplate(),
                    TextTemplate = new DataTemplate(),
                };

                var names = new Dictionary<DataTemplate, string>
                {
                    { selector.IconSourceTemplate, "icon source" },
                    { selector.ImageSourceTemplate, "image source" },
                    { selector.GeometryTemplate, "geometry" },
                    { selector.UriTemplate, "uri" },
                    { selector.SymbolGlyphTemplate, "symbol glyph" },
                    { selector.EmojiTemplate, "emoji" },
                    { selector.TextTemplate, "text" },
                };

                object[] icons =
                {
                    new SymbolIconSource(), new SvgImageSource(), new RectangleGeometry(), new Uri("ms-appx:///Assets/Icon.png"),
                    "", "\U0001F3A8", "B", 42,
                };

                return new PickedOutcome(icons.Select(icon => selector.SelectTemplate(icon) is DataTemplate picked ? names[picked] : "none").ToArray());
            });

            CollectionAssert.AreEqual(
                new[] { "icon source", "image source", "geometry", "uri", "symbol glyph", "emoji", "text", "none" },
                outcome.Picked
            );
        }

        [TestMethod]
        public void PickOverflowItem_Button_ClicksAndRunsCommand ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var button = new AJutToolbarButton { Label = "Cut", Command = command };
                var clicks = new ClickCounter(button);
                AJutToolbar toolbar = BuildToolbar(button);

                toolbar.PickOverflowItem(button);
                return new PickOutcome(clicks.Count, command.Executed, false);
            });

            Assert.AreEqual(1, outcome.Clicks);
            Assert.AreEqual(1, outcome.CommandRuns);
        }

        // WinUI3 sets IsPressed from its own pointer and key handling only, so a hold cannot be made from a test; what a
        //  hold does is click once per repeat, which this runs, and AJutRepeatButtonTests covers the repeat clicks' route
        [TestMethod]
        public void AJutToolbarRepeatButton_EachRepeat_ClicksAndRunsCommand ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var zoomIn = new AJutToolbarRepeatButton { Label = "Zoom in", Command = command };
                var clicks = new ClickCounter(zoomIn);
                BuildToolbar(zoomIn);

                zoomIn.RaiseRepeatClick();
                zoomIn.RaiseRepeatClick();
                zoomIn.RaiseRepeatClick();
                return new PickOutcome(clicks.Count, command.Executed, false);
            });

            Assert.AreEqual(3, outcome.Clicks);
            Assert.AreEqual(3, outcome.CommandRuns);
        }

        [TestMethod]
        public void PickOverflowItem_RepeatButton_ClicksOnceAndRunsCommand ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var zoomIn = new AJutToolbarRepeatButton { Label = "Zoom in", Command = command };
                var clicks = new ClickCounter(zoomIn);
                AJutToolbar toolbar = BuildToolbar(zoomIn);

                toolbar.PickOverflowItem(zoomIn);
                return new PickOutcome(clicks.Count, command.Executed, false);
            });

            Assert.AreEqual(1, outcome.Clicks);
            Assert.AreEqual(1, outcome.CommandRuns);
        }

        [TestMethod]
        public void PickOverflowItem_DisabledButton_DoesNothing ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: false);
                var button = new AJutToolbarButton { Label = "Cut", Command = command };
                var clicks = new ClickCounter(button);
                AJutToolbar toolbar = BuildToolbar(button);

                // A Command that cannot execute disables the button, and its automation peer throws on a disabled button
                toolbar.PickOverflowItem(button);
                return new PickOutcome(clicks.Count, command.Executed, false);
            });

            Assert.AreEqual(0, outcome.Clicks);
            Assert.AreEqual(0, outcome.CommandRuns);
        }

        [TestMethod]
        public void PickOverflowItem_Toggle_TogglesAndRunsCommand ()
        {
            PickOutcome outcome = RunOnXamlThread(() =>
            {
                var command = new CountingCommand(canExecute: true);
                var toggle = new AJutToolbarToggleButton { Label = "Bold", Command = command };
                AJutToolbar toolbar = BuildToolbar(toggle);

                toolbar.PickOverflowItem(toggle);
                return new PickOutcome(0, command.Executed, toggle.IsChecked == true);
            });

            Assert.IsTrue(outcome.IsChecked);
            Assert.AreEqual(1, outcome.CommandRuns);
        }

        [TestMethod]
        public void NarrowCheckColumn_KeepsACheckColumnOnlyAtALevelWithACheckedToggle ()
        {
            CheckColumnOutcome outcome = RunOnXamlThread(() =>
            {
                // Each look is told apart by its value alone, so the test reads which one an entry was given
                var looks = new ResourceDictionary
                {
                    [kOverflowCheckColumnKey] = new Thickness(1, 0, 0, 0),
                    [kOverflowCheckAndIconColumnsKey] = new Thickness(2, 0, 0, 0),
                    [kOverflowToggleCheckWidthKey] = 3.0,
                    [kOverflowNoCheckColumnKey] = new Thickness(4, 0, 0, 0),
                    [kOverflowIconColumnOnlyKey] = new Thickness(5, 0, 0, 0),
                    [kOverflowNoToggleCheckWidthKey] = 6.0,
                    [kOverflowToggleEntryStyleKey] = new Style(typeof(ToggleMenuFlyoutItem)),
                };

                // The top level's toggle is unchecked; its submenu's is checked; the last level has no toggle at all
                var open = new MenuFlyoutItem { Text = "Open" };
                var wrap = new ToggleMenuFlyoutItem { Text = "Wrap" };
                var row = new MenuFlyoutItem { Text = "Row" };
                var bold = new ToggleMenuFlyoutItem { Text = "Bold", IsChecked = true };
                var cut = new MenuFlyoutItem { Text = "Cut" };
                var format = new MenuFlyoutSubItem { Text = "Format" };
                format.Items.Add(row);
                format.Items.Add(bold);
                var edit = new MenuFlyoutSubItem { Text = "Edit" };
                edit.Items.Add(cut);
                var topLevel = new List<MenuFlyoutItemBase> { open, wrap, format, edit };

                AJutToolbar.NarrowCheckColumn(topLevel, looks);
                return new CheckColumnOutcome(
                    Columns(open),
                    Columns(format),
                    ToggleCheckWidth(wrap),
                    Columns(row),
                    ToggleCheckWidth(bold),
                    Columns(cut)
                );
            });

            Assert.AreEqual("4 5", outcome.UncheckedLevelEntry, "Nothing checked: no check column, then the icon column alone");
            Assert.AreEqual("4 5", outcome.UncheckedLevelSubmenu);
            Assert.AreEqual(6.0, outcome.UncheckedLevelToggleCheckWidth);
            Assert.AreEqual("1 2", outcome.CheckedLevelEntry, "A checked toggle: the check column, then the icons after it");
            Assert.AreEqual(3.0, outcome.CheckedLevelToggleCheckWidth);
            // An element's Resources answers with the stock value where nothing was set on it
            Assert.IsFalse(outcome.ToggleFreeLevelEntry is "1 2" or "4 5", "A level with no toggle keeps the stock columns");
        }

        // ===========[ Helpers ]===================================
        // The check and icon columns an entry has, through the two stock resources its template reads them from
        private static string Columns (MenuFlyoutItemBase entry)
        {
            return entry.Resources.TryGetValue("MenuFlyoutItemPlaceholderThemeThickness", out object check)
                && entry.Resources.TryGetValue("MenuFlyoutItemDoublePlaceholderThemeThickness", out object checkAndIcon)
                    ? $"{((Thickness)check).Left} {((Thickness)checkAndIcon).Left}"
                    : string.Empty;
        }

        // The width of the check column a toggle entry was given
        private static double ToggleCheckWidth (ToggleMenuFlyoutItem toggle)
        {
            return toggle.Resources.TryGetValue(kOverflowToggleCheckWidthKey, out object width) ? (double)width : double.NaN;
        }
        private static AJutToolbar BuildToolbar (params FrameworkElement[] items)
        {
            // An enum dependency property's default is boxed by the first XAML thread that reads it, and reads back wrong on
            //  any later one: null for a .NET enum, and not its default for a WinRT one (Orientation came back as something
            //  other than Horizontal). Each test here runs on a XAML thread of its own, so every enum property the bar reads
            //  while it lays out is set to its default explicitly. An app's UI thread never meets this.
            var toolbar = new AJutToolbar
            {
                HorizontalShrinkEffect = eToolbarShrinkEffect.RemoveLabelsOnOverflow,
                Orientation = Orientation.Horizontal,
                LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials,
            };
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

        private static MenuOutcome DescribeMenu (List<MenuFlyoutItemBase> entries)
        {
            return new MenuOutcome(
                entries.Select(
                    entry => entry switch
                    {
                        MenuFlyoutSeparator => "separator",
                        ToggleMenuFlyoutItem toggle => $"toggle {toggle.Text}{(toggle.IsChecked ? " checked" : string.Empty)}{(toggle.IsEnabled ? string.Empty : " disabled")}",
                        MenuFlyoutItem item => $"item {item.Text}{(item.IsEnabled ? string.Empty : " disabled")}",
                        MenuFlyoutSubItem submenu => $"submenu {submenu.Text} [{string.Join(", ", submenu.Items.OfType<MenuFlyoutItem>().Select(i => i.Text))}]",
                        _ => entry.GetType().Name,
                    }
                ).ToArray()
            );
        }

        // A FontIcon with no font of its own draws in the symbol font
        private static string DescribeIcon (IconElement icon)
        {
            return icon switch
            {
                null => "none",
                FontIcon font when font.ReadLocalValue(FontIcon.FontFamilyProperty) == DependencyProperty.UnsetValue => "FontIcon symbol font",
                FontIcon font => $"FontIcon {font.FontFamily.Source}",
                ImageIcon image => $"ImageIcon {image.Source?.GetType().Name}",
                PathIcon path when path.Data == null && path.Visibility == Visibility.Collapsed => "collapsed placeholder",
                PathIcon path => $"PathIcon {path.Data?.GetType().Name}",
                _ => icon.GetType().Name,
            };
        }

        // What an entry hands its icon slot for a templated icon, if anything
        private static string DescribeTemplatedIcon (MenuFlyoutItemBase entry)
        {
            if (AJutToolbar.GetOverflowEntryIconTemplate(entry) == null)
            {
                return string.Empty;
            }

            object icon = AJutToolbar.GetOverflowEntryIcon(entry);
            return icon is string or int ? $", templated {icon.GetType().Name} {icon}" : $", templated {icon?.GetType().Name}";
        }

        private static IconElement EntryIcon (MenuFlyoutItemBase entry)
        {
            return entry switch
            {
                MenuFlyoutItem item => item.Icon,
                MenuFlyoutSubItem submenu => submenu.Icon,
                _ => null,
            };
        }

        /// <summary>Runs work on a dispatcher queue thread with XAML started, and hands back what it returns</summary>
        private static TOutcome RunOnXamlThread<TOutcome> (Func<TOutcome> work)
        {
            DispatcherQueueController controller = DispatcherQueueController.CreateOnDedicatedThread();
            var finished = new ManualResetEventSlim(false);
            TOutcome outcome = default;
            Exception failure = null;

            bool queued = controller.DispatcherQueue.TryEnqueue(() =>
            {
                WindowsXamlManager xaml = null;
                try
                {
                    xaml = WindowsXamlManager.InitializeForCurrentThread();
                    outcome = work();
                }
                catch (Exception e)
                {
                    failure = e;
                }
                finally
                {
                    xaml?.Dispose();
                    finished.Set();
                }
            });

            Assert.IsTrue(queued, "The work was queued");
            bool didFinish = finished.Wait(kGenerousWait);
            controller.ShutdownQueueAsync().AsTask().Wait(kGenerousWait);

            if (failure != null)
            {
                throw new AssertFailedException("The work on the XAML thread threw: " + failure);
            }

            Assert.IsTrue(didFinish, "The work on the XAML thread finished");
            return outcome;
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record HiddenOutcome (string[] HiddenNames, int HiddenItemsChangedCount, bool IsKeptItemSmall);
        private sealed record MenuOutcome (string[] Entries);
        private sealed record CheckColumnOutcome (string UncheckedLevelEntry, string UncheckedLevelSubmenu, double UncheckedLevelToggleCheckWidth, string CheckedLevelEntry, double CheckedLevelToggleCheckWidth, string ToggleFreeLevelEntry);
        private sealed record IconKindsOutcome (string[] Entries, bool IsMenuGeometryTheItems, Rect MenuGeometryRect);
        private sealed record TemplatedOutcome (string[] Entries, bool IsEachTemplateTheItems, bool IsToggleGeometryTheItems);
        private sealed record CopiedPathOutcome (bool IsTheOriginal, string Shape);
        private sealed record PickedOutcome (string[] Picked);
        private sealed record PickOutcome (int Clicks, int CommandRuns, bool IsChecked);
        private sealed record CopyOutcome (string[] Entries, bool IsListedEntryTheOriginal, bool IsOriginalStillTheDropDowns);
        private sealed record VerticalOutcome (HiddenOutcome ShortOfHeight, HiddenOutcome Narrow);
        private sealed record IconSlotsOutcome (bool OnVerticalBarWithAnIcon, bool OnHorizontalBar, bool OnVerticalBarWithNoIcons);
        private sealed record ShownTextOutcome (string Full, string Initials, string OwnInitials, string WithIcon, string Trimmed);
        private sealed record SettingsOutcome (double MinItemSize, eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect, double OnHorizontalBar, double OnVerticalBar);

        // The toolbar and button these watch live only as long as the test, so they are never unsubscribed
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
            public ClickCounter (ButtonBase button)
            {
                button.Click += this.OnClick;
            }

            public int Count { get; private set; }

            private void OnClick (object sender, RoutedEventArgs e) => ++this.Count;
        }

        private sealed class MenuItemClickCounter
        {
            public MenuItemClickCounter (MenuFlyoutItem item)
            {
                item.Click += this.OnClick;
            }

            public int Count { get; private set; }

            private void OnClick (object sender, RoutedEventArgs e) => ++this.Count;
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
