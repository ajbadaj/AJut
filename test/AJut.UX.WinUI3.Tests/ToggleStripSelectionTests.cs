namespace AJut.UX.WinUI3.Tests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using AJut.UX.Controls;
    using Microsoft.UI.Dispatching;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Hosting;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Windows.Foundation;

    /// <summary>
    /// The WinUI3 ToggleStrip's selection set from outside, through SelectedItems and SelectedItem, before and after its
    /// items arrive, how a wrapping strip splits its rows, and what the strip holds on to. The strip is made without a
    /// template, the way it is before it loads.
    /// </summary>
    [TestClass]
    public class ToggleStripSelectionTests
    {
        private static readonly TimeSpan kGenerousWait = TimeSpan.FromSeconds(60);

        private static DispatcherQueueController g_xamlThread;
        private static WindowsXamlManager g_xaml;

        // ===========[ Setup/Construction/Teardown ]===================================
        [ClassInitialize]
        public static void StartXamlThread (TestContext context)
        {
            g_xamlThread = DispatcherQueueController.CreateOnDedicatedThread();
            RunOnXamlThread(() => g_xaml = WindowsXamlManager.InitializeForCurrentThread());
        }

        [ClassCleanup]
        public static void StopXamlThread ()
        {
            RunOnXamlThread(() =>
            {
                g_xaml.Dispose();
                return true;
            });

            g_xamlThread.ShutdownQueueAsync().AsTask().Wait(kGenerousWait);
        }

        // ===========[ SelectedItems set from outside ]===================================
        [TestMethod]
        public void SelectedItems_SetFromOutside_SelectsExactlyThoseItems_AsOneChange ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeStrip(allowMultiSelect: true, "A", "B", "C");
                int raised = 0;
                strip.SelectionChanged += _OnSelectionChanged;
                strip.SelectedItems = new List<object> { "B", "C" };
                strip.SelectionChanged -= _OnSelectionChanged;
                return SelectionOutcome.Of(strip, raised);

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => ++raised;
            });

            CollectionAssert.AreEqual(new[] { "B", "C" }, outcome.Selected, outcome.Describe());
            Assert.AreEqual(1, outcome.Raised, "Setting the selection is one change");
        }

        [TestMethod]
        public void SelectedItems_SetFromOutside_RaisesSelectionChanged_AsNotTheUsersChange ()
        {
            bool? isUserChange = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeStrip(allowMultiSelect: true, "A", "B");
                bool? raisedAsUsers = null;
                strip.SelectionChanged += _OnSelectionChanged;
                strip.SelectedItems = new List<object> { "B" };
                strip.SelectionChanged -= _OnSelectionChanged;
                return raisedAsUsers;

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => raisedAsUsers = e.IsUserChange;
            });

            Assert.AreEqual(false, isUserChange, "SelectionChanged is raised, saying the user did not make the change");
        }

        [TestMethod]
        public void SelectedItems_SetFromOutside_InSingleSelect_SelectsThatItem ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeStrip(allowMultiSelect: false, "A", "B", "C");
                strip.SelectedItems = new List<object> { "C" };
                return SelectionOutcome.Of(strip, 0);
            });

            CollectionAssert.AreEqual(new[] { "C" }, outcome.Selected, outcome.Describe());
            Assert.AreEqual("C", outcome.SelectedItem);
        }

        [TestMethod]
        public void SelectedItems_ChangedInPlace_SelectsWhatItNames ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeStrip(allowMultiSelect: true, "A", "B", "C");
                var selection = new ObservableCollection<object> { "A" };
                strip.SelectedItems = selection;

                selection.Add("C");
                return SelectionOutcome.Of(strip, 0);
            });

            CollectionAssert.AreEqual(new[] { "A", "C" }, outcome.Selected, outcome.Describe());
        }

        [TestMethod]
        public void SelectedItems_SetBeforeTheItems_SelectsThemWhenTheItemsArrive ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                // Bindings in XAML can land in either order, so the selection may come before ItemsSource.
                var strip = new ToggleStrip { AllowMultiSelect = true };
                strip.SelectedItems = new List<object> { "B", "C" };
                strip.ItemsSource = new[] { "A", "B", "C" };
                return SelectionOutcome.Of(strip, 0);
            });

            CollectionAssert.AreEqual(new[] { "B", "C" }, outcome.Selected, outcome.Describe());
        }

        [TestMethod]
        public void SelectedItems_NamingDataTheStripDoesNotHave_SelectsTheRest_AndListsWhatIsSelected ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeStrip(allowMultiSelect: true, "A", "B", "C");
                strip.SelectedItems = new List<object> { "B", "Zed" };
                return SelectionOutcome.Of(strip, 0);
            });

            CollectionAssert.AreEqual(new[] { "B" }, outcome.Selected, outcome.Describe());
            CollectionAssert.AreEqual(new[] { "B" }, outcome.SelectedItems, "SelectedItems says what the strip actually selected");
        }

        [TestMethod]
        public void SelectedItems_SetFromOutside_HoldsAsTheSourceChangesInPlace ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                var strip = new ToggleStrip { AllowMultiSelect = true, ItemsSource = source };
                strip.SelectedItems = new List<object> { "A", "C" };

                source.Remove("B");
                source.Insert(0, "Z");
                return SelectionOutcome.Of(strip, 0);
            });

            CollectionAssert.AreEqual(new[] { "A", "C" }, outcome.Selected, outcome.Describe());
        }

        // ===========[ SelectedItem set from outside ]===================================
        [TestMethod]
        public void SelectedItem_SetToNull_WithNoSelectionAllowed_DeselectsEverything ()
        {
            SelectionOutcome outcome = RunOnXamlThread(() =>
            {
                var strip = new ToggleStrip { AllowMultiSelect = true, AllowNoSelection = true, ItemsSource = new[] { "A", "B" } };
                strip.SelectedItems = new List<object> { "A", "B" };

                strip.SelectedItem = null;
                return SelectionOutcome.Of(strip, 0);
            });

            Assert.AreEqual(0, outcome.Selected.Length, "Nothing is left selected; " + outcome.Describe());
            Assert.AreEqual(0, outcome.SelectedItems.Length);
        }

        // ===========[ UI Automation ]===================================
        [TestMethod]
        public void AnItem_ShowsToAutomationAsASelectionItem_ThatSelectsTheWayATapDoes ()
        {
            bool[] outcome = RunOnXamlThread(() =>
            {
                var strip = new ToggleStrip { ItemsSource = new[] { "A", "B" } };
                ISelectionItemProvider choiceB = SelectionItemFor(strip, 1);
                bool wasSelected = choiceB.IsSelected;
                bool isUserChange = false;
                strip.SelectionChanged += _OnSelectionChanged;
                choiceB.Select();
                strip.SelectionChanged -= _OnSelectionChanged;
                return new[] { wasSelected, choiceB.IsSelected, strip.Items[1].IsSelected, strip.Items[0].IsSelected, isUserChange };

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => isUserChange = e.IsUserChange;
            });

            Assert.IsFalse(outcome[0], "B starts unselected");
            Assert.IsTrue(outcome[1], "The pattern says B is selected");
            Assert.IsTrue(outcome[2], "B's item is selected");
            Assert.IsFalse(outcome[3], "A single-select strip deselects A");
            Assert.IsTrue(outcome[4], "Selecting through automation is the user's change");
        }

        [TestMethod]
        public void AnItem_RemovedFromTheSelectionThroughAutomation_FollowsTheStripsRules ()
        {
            bool[] outcome = RunOnXamlThread(() =>
            {
                var strip = new ToggleStrip { AllowMultiSelect = true, ItemsSource = new[] { "A", "B", "C" } };
                ISelectionItemProvider choiceA = SelectionItemFor(strip, 0);
                ISelectionItemProvider choiceC = SelectionItemFor(strip, 2);

                choiceC.AddToSelection();
                bool bothSelected = strip.Items[0].IsSelected && strip.Items[2].IsSelected;
                choiceC.Select();
                bool onlyC = !strip.Items[0].IsSelected && strip.Items[2].IsSelected;
                choiceC.RemoveFromSelection();
                return new[] { bothSelected, onlyC, choiceC.IsSelected, choiceA.IsSelected };
            });

            Assert.IsTrue(outcome[0], "AddToSelection keeps A in a multi-select strip");
            Assert.IsTrue(outcome[1], "Select leaves only C");
            Assert.IsTrue(outcome[2], "C was the last selected item, so taking it out is refused");
            Assert.IsFalse(outcome[3]);
        }

        // ===========[ None and All choices ]===================================
        [TestMethod]
        public void AddNoneAndAddAll_SetAfterTheItems_AddTheChoices_AndPickingAllSelectsEveryItem ()
        {
            (string names, SelectionOutcome outcome) = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeChoicesStrip("A", "B", "C");
                string itemNames = string.Join(",", strip.Items.Select(item => item.Name));
                int raised = 0;
                strip.SelectionChanged += _OnSelectionChanged;
                strip.Items.AllChoice.IsSelected = true;
                strip.SelectionChanged -= _OnSelectionChanged;
                return (itemNames, SelectionOutcome.Of(strip, raised));

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => ++raised;
            });

            Assert.AreEqual("None,All,A,B,C", names);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, outcome.SelectedItems, outcome.Describe());
            Assert.AreEqual("C", outcome.SelectedItem, "All's selected item is the last item");
            Assert.AreEqual(1, outcome.Raised);
            Assert.AreEqual(4, outcome.Selected.Length, "All and every item are lit: " + outcome.Describe());
        }

        [TestMethod]
        public void TheAllChoice_SelectedThroughAutomation_SelectsEveryItem_AndCannotBeTakenOut ()
        {
            (object[] afterSelect, bool stillLit, object[] afterRemove) = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeChoicesStrip("A", "B", "C");
                strip.SelectedItems = new List<object> { "B" };
                ISelectionItemProvider all = SelectionItemFor(strip, strip.Items.IndexOf(strip.Items.AllChoice));

                // Automation's Select deselects everything else, but what All selects is every item, so they stay
                all.Select();
                object[] selected = strip.SelectedItems.Cast<object>().ToArray();
                all.RemoveFromSelection();
                return (selected, all.IsSelected, strip.SelectedItems.Cast<object>().ToArray());
            });

            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, afterSelect);
            Assert.IsTrue(stillLit, "Taking a lit All out does nothing");
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, afterRemove);
        }

        [TestMethod]
        public void SelectedItemsSetEmpty_LightsNone_AndSetToEveryItem_LightsAll ()
        {
            (string emptyLit, string fullLit) = RunOnXamlThread(() =>
            {
                ToggleStrip strip = MakeChoicesStrip("A", "B");
                strip.SelectedItems = new List<object> { "A", "B" };
                string whenFull = string.Join(",", strip.Items.Where(item => item.IsSelected).Select(item => item.Name));
                strip.SelectedItems = new List<object>();
                string whenEmpty = string.Join(",", strip.Items.Where(item => item.IsSelected).Select(item => item.Name));
                return (whenEmpty, whenFull);
            });

            Assert.AreEqual("None", emptyLit);
            Assert.AreEqual("All,A,B", fullLit);
        }

        // ===========[ Wrap ]===================================
        [TestMethod]
        [DataRow(false, DisplayName = "Horizontal")]
        [DataRow(true, DisplayName = "Vertical")]
        public void Wrap_GivenJustTheRoomARowNeeds_FillsIt_AndASeparatorLessTakesOneItemFewer (bool isVertical)
        {
            const double kSeparator = 3.0;
            const double kItemLength = 50.0;
            string[] items = new[] { "A", "B", "C", "D", "E", "F" };

            // One, two, and three rows
            foreach (int itemsInARow in new[] { 6, 3, 2 })
            {
                double needed = (itemsInARow * kItemLength) + ((itemsInARow - 1) * kSeparator);
                int[] rows = RunOnXamlThread(() => new[] { _CountRowsAt(needed), _CountRowsAt(needed + kSeparator), _CountRowsAt(needed - kSeparator) });

                Assert.AreEqual(_RowsOf(itemsInARow), rows[0], $"{itemsInARow} in a row, just enough room");
                Assert.AreEqual(_RowsOf(itemsInARow), rows[1], $"{itemsInARow} in a row, a separator more than that");
                Assert.AreEqual(_RowsOf(itemsInARow - 1), rows[2], $"{itemsInARow} in a row, a separator less than that");
            }

            int _RowsOf (int inEach) => (items.Length + inEach - 1) / inEach;
            int _CountRowsAt (double length)
            {
                StackPanel itemsPanel = LayOutWrapped(items, isVertical, kSeparator, kItemLength, length);
                Assert.AreEqual(items.Length, itemsPanel.Children.Cast<StackPanel>().Sum(row => row.Children.Count), "Every item is in a row");
                return itemsPanel.Children.Count;
            }
        }

        // ===========[ What the strip holds on to ]===================================
        [TestMethod]
        public void ItemsSource_ThatOutlivesTheStrip_DoesNotKeepItAlive ()
        {
            const int kCollectionPasses = 4;
            bool[] alive = RunOnXamlThread(() =>
            {
                // A view model's list outlives each view that shows it, and a view rebuilt on navigating back makes a new strip.
                var source = new ObservableCollection<string> { "A", "B" };
                WeakReference withoutSource = MakeAbandonedStrip(null);
                WeakReference withSource = MakeAbandonedStrip(source);
                for (int pass = 0; pass < kCollectionPasses; ++pass)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }

                GC.KeepAlive(source);
                return new[] { withoutSource.IsAlive, withSource.IsAlive };
            });

            Assert.IsFalse(alive[0], "A strip with no items source is collected, so the check itself can see a strip go");
            Assert.IsFalse(alive[1], "The items source does not keep the strip alive");
        }

        // ===========[ Helper Methods ]===================================
        private static ToggleStrip MakeStrip (bool allowMultiSelect, params string[] data)
        {
            return new ToggleStrip { AllowMultiSelect = allowMultiSelect, ItemsSource = data };
        }

        // A multi-select strip that can be left empty, given None and All after its items arrive
        private static ToggleStrip MakeChoicesStrip (params string[] data)
        {
            var strip = new ToggleStrip { AllowMultiSelect = true, AllowNoSelection = true, ItemsSource = data };
            strip.AddNone = true;
            strip.AddAll = true;
            return strip;
        }

        // Lays a Wrap strip out at the length given, and hands back the panel holding its rows. A strip outside a window gets
        // no template, so it is given the one part its rows go in, and its buttons take their size from a style.
        private static StackPanel LayOutWrapped (string[] data, bool isVertical, double separator, double itemLength, double length)
        {
            var itemStyle = new Style(typeof(Control));
            itemStyle.Setters.Add(new Setter(FrameworkElement.WidthProperty, itemLength));
            itemStyle.Setters.Add(new Setter(FrameworkElement.HeightProperty, itemLength));
            var strip = new ToggleStrip
            {
                Orientation = isVertical ? Orientation.Vertical : Orientation.Horizontal,
                OverflowBehavior = eToggleStripOverflow.Wrap,
                SeparatorThickness = separator,
                ToggleButtonItemStyle = itemStyle,
            };

            // The items come after the measure, so the rows are split once, at that length
            const double kRoomAcross = 1000.0;
            var itemsPanel = new StackPanel();
            typeof(ToggleStrip).GetField("PART_ItemsPanel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(strip, itemsPanel);
            strip.Measure(isVertical ? new Size(kRoomAcross, length) : new Size(length, kRoomAcross));
            strip.ItemsSource = data;
            return itemsPanel;
        }

        // A button for one of the strip's items, made the way the strip makes it, as UI Automation sees it.
        private static ISelectionItemProvider SelectionItemFor (ToggleStrip strip, int index)
        {
            var button = new ToggleStripButton { Item = strip.Items[index] };
            AutomationPeer peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
            Assert.AreEqual(AutomationControlType.ListItem, peer.GetAutomationControlType());
            return (ISelectionItemProvider)peer.GetPattern(PatternInterface.SelectionItem);
        }

        // Kept out of line so no local in the caller holds the strip.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeAbandonedStrip (IEnumerable source)
        {
            var strip = new ToggleStrip { ItemsSource = source };
            return new WeakReference(strip);
        }

        /// <summary>
        /// Runs work on the class's one XAML thread, and hands back what it returns. Every test shares the thread: once a
        /// XAML thread has been shut down, a strip made on a new one no longer hears its own property changes (its
        /// ItemsSource never builds its items), so a thread per test passes only the first test that runs.
        /// </summary>
        private static TOutcome RunOnXamlThread<TOutcome> (Func<TOutcome> work)
        {
            var finished = new ManualResetEventSlim(false);
            TOutcome outcome = default;
            Exception failure = null;

            bool queued = g_xamlThread.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    outcome = work();
                }
                catch (Exception e)
                {
                    failure = e;
                }
                finally
                {
                    finished.Set();
                }
            });

            Assert.IsTrue(queued, "The work was queued");
            bool didFinish = finished.Wait(kGenerousWait);

            if (failure != null)
            {
                throw new AssertFailedException("The work on the XAML thread threw: " + failure);
            }

            Assert.IsTrue(didFinish, "The work on the XAML thread finished");
            return outcome;
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed record SelectionOutcome (object[] Selected, object[] SelectedItems, object SelectedItem, int Raised)
        {
            public static SelectionOutcome Of (ToggleStrip strip, int raised)
            {
                return new SelectionOutcome(
                    strip.Items.Where(item => item.IsSelected).Select(item => item.Data).ToArray(),
                    strip.SelectedItems?.Cast<object>().ToArray() ?? Array.Empty<object>(),
                    strip.SelectedItem,
                    raised
                );
            }

            public string Describe () => $"selected [{string.Join(", ", this.Selected)}], SelectedItems [{string.Join(", ", this.SelectedItems)}], SelectedItem {this.SelectedItem ?? "null"}, raised {this.Raised}";
        }
    }
}
