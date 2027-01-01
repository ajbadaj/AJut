namespace AJut.UX.Tests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Data;
    using System.Windows.Media;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The WPF ToggleStrip: its item buttons, realized from its default template, each drawing its share of the strip's
    /// separators and rounded corners; its items following their source; and its selection, set from outside and as
    /// SelectionChanged reports it. WPF objects need an STA thread, so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfToggleStripTests
    {
        private const double kSeparator = 2.0;
        private static readonly Size kMeasureSize = new Size(600, 600);
        private static readonly CornerRadius kStripCorners = new CornerRadius(4);

        // ===========[ Item edges follow the items ]=========================
        [TestMethod]
        public void WpfToggleStrip_ItemAddedAfterTheLast_TheOldLastGetsItsSeparatorAndSquareEnd ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A" };
                ToggleStrip strip = MakeStrip(source);
                StackPanel host = MakeHost(strip);
                Assert.AreEqual(new Thickness(0), InnerBorderOf(strip, "A").BorderThickness, "An only item draws no separator");
                Assert.AreEqual(eCorner.All, RoundedCornersOf(strip, "A"), "An only item takes all of the strip's corners");

                source.Add("B");
                LayOut(host);

                Assert.AreEqual(new Thickness(kSeparator, 0, 0, 0), InnerBorderOf(strip, "B").BorderThickness, "B draws the separator between them, on its leading edge");
                Assert.AreEqual(new Thickness(0), InnerBorderOf(strip, "A").BorderThickness, "The first item draws no separator");
                Assert.AreEqual(eCorner.TopLeft | eCorner.BottomLeft, RoundedCornersOf(strip, "A"), "Once B follows it, A only rounds its left end");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_LastItemRemoved_TheItemLeftTakesAllTheCorners ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "A", "B" });
                StackPanel host = MakeHost(strip);
                Assert.AreEqual(eCorner.TopLeft | eCorner.BottomLeft, RoundedCornersOf(strip, "A"), "With B after it, A only rounds its left end");

                // Removed through the strip's own items; a remove from the source is in the tests further down
                strip.Items.RemoveAt(1);
                LayOut(host);

                Assert.AreEqual(new Thickness(0), InnerBorderOf(strip, "A").BorderThickness, "With B gone, A is the only item and draws no separator");
                Assert.AreEqual(eCorner.All, RoundedCornersOf(strip, "A"), "With B gone, A takes all of the strip's corners");
            });
        }

        // ===========[ The items follow their source ]=========================
        [TestMethod]
        public void WpfToggleStrip_SourceRemove_TheItemLeavesTheStrip ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                ToggleStrip strip = MakeStrip(source);

                source.Remove("B");

                Assert.AreEqual("A, C", DataOf(strip), "The item taken out of the source leaves the strip");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SourceInsert_TheItemGoesWhereTheSourcePutIt ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                ToggleStrip strip = MakeStrip(source);

                source.Insert(1, "X");

                Assert.AreEqual("A, X, B, C", DataOf(strip), "The item inserted into the source sits at the same place in the strip");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SourceReplace_TheItemIsReplacedInPlace ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                ToggleStrip strip = MakeStrip(source);

                source[1] = "Y";

                Assert.AreEqual("A, Y, C", DataOf(strip), "The replaced item is swapped where it was");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SourceMove_TheItemsFollowWithoutDuplicates ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                ToggleStrip strip = MakeStrip(source);

                source.Move(0, 2);

                Assert.AreEqual("B, C, A", DataOf(strip), "The strip takes the source's new order, each item once");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SelectedItemRemovedFromSource_LeavesTheSelection ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                ToggleStrip strip = MakeStrip(source);
                strip.AllowMultiSelect = true;
                strip.AllowNoSelection = true;
                strip.Items[1].IsSelected = true;
                Assert.AreEqual("A, B", string.Join(", ", strip.SelectedItems.OfType<object>()), "A, selected first, and B are selected");

                int selectionChanges = 0;
                strip.SelectionChanged += _OnSelectionChanged;
                source.Remove("B");
                strip.SelectionChanged -= _OnSelectionChanged;

                Assert.AreEqual("A", string.Join(", ", strip.SelectedItems.OfType<object>()), "B leaves the selection with its item");
                Assert.AreEqual("A", strip.SelectedItem, "The selected item is one that is still in the strip");
                Assert.AreEqual(1, selectionChanges, "Losing a selected item is a selection change");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => ++selectionChanges;
            });
        }

        [TestMethod]
        public void WpfToggleStrip_OnlySelectionRemovedFromSource_SingleSelectSelectsTheFirstAgain ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                ToggleStrip strip = MakeStrip(source);
                Assert.AreEqual("A", strip.SelectedItem, "A single-select strip starts on its first item");

                source.Remove("A");

                Assert.AreEqual("B", strip.SelectedItem, "A strip that needs a selection selects its first item again");
                Assert.IsTrue(strip.Items[0].IsSelected, "The new first item shows as selected");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SourceReset_RebuildsFromTheSource_KeepingTheSelectionByValue ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ResettingSource("A", "B", "C");
                ToggleStrip strip = MakeStrip(source);
                strip.Items[1].IsSelected = true;

                source.ReplaceAllWith("C", "B", "D");

                Assert.AreEqual("C, B, D", DataOf(strip), "A reset rebuilds the items from the source");
                Assert.AreEqual("B", strip.SelectedItem, "The value that was selected is still selected");
                Assert.IsTrue(strip.Items[1].IsSelected, "And shows as selected where it now sits");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SetItemsSource_ShowsNamesAndFollowsTheItemsAsItemsSourceDoes ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<LabeledSample> { new LabeledSample("Red"), new LabeledSample("Blue") };
                var strip = new ToggleStrip { DisplayPropertyPath = nameof(LabeledSample.Label) };

                strip.SetItemsSource(source);

                Assert.AreSame(source, strip.ItemsSource, "The items given are the strip's ItemsSource");
                Assert.AreEqual("Red, Blue", string.Join(", ", strip.Items.Select(item => item.Name)), "Each item is named from the property DisplayPropertyPath names");

                source.Add(new LabeledSample("Green"));

                Assert.AreEqual("Red, Blue, Green", string.Join(", ", strip.Items.Select(item => item.Name)), "An item added to the source joins the strip");
            });
        }

        // ===========[ Selection set from outside ]=============================
        [TestMethod]
        public void WpfToggleStrip_SelectedItemsSetFromOutside_SelectsExactlyThoseItems_AsOneChange ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: true, "A", "B", "C");
                int raised = 0;
                strip.SelectionChanged += _OnSelectionChanged;
                strip.SelectedItems = new List<object> { "B", "C" };
                strip.SelectionChanged -= _OnSelectionChanged;

                SelectionOutcome outcome = SelectionOutcome.Of(strip, raised);
                CollectionAssert.AreEqual(new[] { "B", "C" }, outcome.Selected, outcome.Describe());
                Assert.AreEqual(1, outcome.Raised, "Setting the selection is one change");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => ++raised;
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SelectedItemsSetFromOutside_InSingleSelect_SelectsThatItem ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: false, "A", "B", "C");
                strip.SelectedItems = new List<object> { "C" };

                SelectionOutcome outcome = SelectionOutcome.Of(strip, 0);
                CollectionAssert.AreEqual(new[] { "C" }, outcome.Selected, outcome.Describe());
                Assert.AreEqual("C", outcome.SelectedItem);
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SelectedItemsChangedInPlace_SelectsWhatItNames ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: true, "A", "B", "C");
                var selection = new ObservableCollection<object> { "A" };
                strip.SelectedItems = selection;

                selection.Add("C");

                SelectionOutcome outcome = SelectionOutcome.Of(strip, 0);
                CollectionAssert.AreEqual(new[] { "A", "C" }, outcome.Selected, outcome.Describe());
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SelectedItemsSetBeforeTheItems_SelectsThemWhenTheItemsArrive ()
        {
            StaTestThread.Run(() =>
            {
                // Bindings in XAML can land in either order, so the selection may come before ItemsSource
                var strip = new ToggleStrip { AllowMultiSelect = true };
                strip.SelectedItems = new List<object> { "B", "C" };
                strip.ItemsSource = new[] { "A", "B", "C" };

                SelectionOutcome outcome = SelectionOutcome.Of(strip, 0);
                CollectionAssert.AreEqual(new[] { "B", "C" }, outcome.Selected, outcome.Describe());
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SelectedItemsNamingDataTheStripDoesNotHave_SelectsTheRest_AndListsWhatIsSelected ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: true, "A", "B", "C");
                strip.SelectedItems = new List<object> { "B", "Zed" };

                SelectionOutcome outcome = SelectionOutcome.Of(strip, 0);
                CollectionAssert.AreEqual(new[] { "B" }, outcome.Selected, outcome.Describe());
                CollectionAssert.AreEqual(new[] { "B" }, outcome.SelectedItems, "SelectedItems says what the strip actually selected");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SelectedItemSetToNull_WithNoSelectionAllowed_DeselectsEverything ()
        {
            StaTestThread.Run(() =>
            {
                var strip = new ToggleStrip { AllowMultiSelect = true, AllowNoSelection = true, ItemsSource = new[] { "A", "B" } };
                strip.Items[0].IsSelected = true;
                strip.Items[1].IsSelected = true;

                strip.SelectedItem = null;

                SelectionOutcome outcome = SelectionOutcome.Of(strip, 0);
                Assert.AreEqual(0, outcome.Selected.Length, "Nothing is left selected; " + outcome.Describe());
                Assert.AreEqual(0, outcome.SelectedItems.Length);
            });
        }

        // ===========[ A source cleared and refilled under a bound model ]=====
        [TestMethod]
        public void WpfToggleStrip_SourceRefilled_TheBoundModelKeepsTheUsersPick_AndHearsNoOtherItem ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string> { "A", "B", "C" };
                var model = new ChoiceModel();
                ToggleStrip strip = MakeStrip(source);
                strip.SetBinding(ToggleStrip.SelectedItemProperty, new Binding(nameof(ChoiceModel.Choice)) { Source = model, Mode = BindingMode.TwoWay });
                strip.Items[2].IsSelected = true;
                model.Written.Clear();

                source.Clear();
                source.Add("A");
                source.Add("B");
                source.Add("C");

                Assert.AreEqual("C", model.Choice);
                Assert.IsTrue(strip.Items[2].IsSelected);
                CollectionAssert.IsSubsetOf(model.Written, new[] { null, "C" }, "Emptied, then the pick again, and never another item");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_ModelBoundBeforeTheSourceFills_KeepsItsValue ()
        {
            StaTestThread.Run(() =>
            {
                var source = new ObservableCollection<string>();
                var model = new ChoiceModel { Choice = "B" };
                ToggleStrip strip = MakeStrip(source);
                strip.SetBinding(ToggleStrip.SelectedItemProperty, new Binding(nameof(ChoiceModel.Choice)) { Source = model, Mode = BindingMode.TwoWay });
                model.Written.Clear();

                source.Add("A");
                source.Add("B");

                Assert.IsTrue(strip.Items[1].IsSelected);
                Assert.IsFalse(strip.Items[0].IsSelected);
                Assert.AreEqual("B", model.Choice);
                CollectionAssert.IsSubsetOf(model.Written, new[] { "B" });
            });
        }

        // ===========[ What SelectionChanged reports ]=========================
        [TestMethod]
        public void WpfToggleStrip_SelectionSetFromCode_RaisesSelectionChanged_AsNotTheUsersChange ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: true, "A", "B", "C");
                var isUserChange = new List<bool>();
                strip.SelectionChanged += _OnSelectionChanged;
                strip.SelectedItems = new List<object> { "B" };
                strip.SelectedItem = "C";
                strip.ItemsSource = new[] { "X", "Y" };
                strip.SelectionChanged -= _OnSelectionChanged;

                CollectionAssert.AreEqual(new[] { false, false, false }, isUserChange, "SelectedItems, SelectedItem and a new ItemsSource each raise one change, none of them the user's");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => isUserChange.Add(e.IsUserChange);
            });
        }

        [TestMethod]
        public void WpfToggleStrip_ItemSelected_RaisesSelectionChanged_AsTheUsersChange ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: true, "A", "B");
                var isUserChange = new List<bool>();
                strip.SelectionChanged += _OnSelectionChanged;
                strip.Items[1].IsSelected = true;
                strip.Items[1].IsSelected = false;
                strip.SelectionChanged -= _OnSelectionChanged;

                CollectionAssert.AreEqual(new[] { true, true }, isUserChange, "A select and a deselect through an item, the way a click makes them, are the user's");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => isUserChange.Add(e.IsUserChange);
            });
        }

        [TestMethod]
        public void WpfToggleStrip_SingleSelectSwap_WithAnObservableSelectedItems_PreviousSelectionIsTheItemSwappedOut ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: false, "A", "B", "C");
                strip.SelectedItems = new ObservableCollection<object> { "A" };
                object[] previous = null;
                bool isPreviousTheCurrentList = false;
                strip.SelectionChanged += _OnSelectionChanged;
                strip.Items[1].IsSelected = true;
                strip.SelectionChanged -= _OnSelectionChanged;

                Assert.AreEqual("A", string.Join(", ", previous ?? new object[0]), "PreviousSelection holds the item the swap took away");
                Assert.IsFalse(isPreviousTheCurrentList, "PreviousSelection is a snapshot, never the list CurrentSelection is");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
                {
                    previous = e.PreviousSelection.Cast<object>().ToArray();
                    isPreviousTheCurrentList = ReferenceEquals(e.PreviousSelection, e.CurrentSelection);
                }
            });
        }

        [TestMethod]
        public void WpfToggleStrip_MultiSelectDeselect_SelectedItemMovesToTheLastItemStillSelected ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: true, "A", "B", "C");
                strip.Items[1].IsSelected = true;
                Assert.AreEqual("B", strip.SelectedItem, "B, selected last, is the selected item");

                strip.Items[1].IsSelected = false;

                Assert.AreEqual("A", strip.SelectedItem, "With B deselected, the selected item is A, the one still selected");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_ItemsSourceSwapped_PreviousSelectionIsTheSelectionBefore ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeSelectionStrip(allowMultiSelect: false, "A", "B");
                strip.Items[1].IsSelected = true;
                object[] previous = null;
                strip.SelectionChanged += _OnSelectionChanged;
                strip.ItemsSource = new[] { "X", "Y" };
                strip.SelectionChanged -= _OnSelectionChanged;

                Assert.AreEqual("B", string.Join(", ", previous ?? new object[0]), "The change a new items source makes comes from B, what was selected");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => previous = e.PreviousSelection.Cast<object>().ToArray();
            });
        }

        // ===========[ What the strip holds on to ]============================
        [TestMethod]
        public void WpfToggleStrip_ItemsSourceThatOutlivesTheStrip_DoesNotKeepItAlive ()
        {
            const int kCollectionPasses = 4;
            StaTestThread.Run(() =>
            {
                // A view model's list outlives each view that shows it, and a view rebuilt on navigating back makes a new strip
                var source = new ObservableCollection<string> { "A", "B" };
                WeakReference withoutSource = MakeAbandonedStrip(null);
                WeakReference withSource = MakeAbandonedStrip(source);
                for (int pass = 0; pass < kCollectionPasses; ++pass)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }

                GC.KeepAlive(source);
                Assert.IsFalse(withoutSource.IsAlive, "A strip with no items source is collected, so the check itself can see a strip go");
                Assert.IsFalse(withSource.IsAlive, "The items source does not keep the strip alive");
            });
        }

        // ===========[ The selected look ]=====================================
        [TestMethod]
        public void WpfEnumToggleStrip_Themed_SelectedItemLooksLikeAToggleStrips ()
        {
            StaTestThread.Run(() =>
            {
                StackPanel host = MakeThemedHost();
                ToggleStrip strip = MakeStrip(new[] { "A", "B" });
                var enumStrip = new EnumToggleStrip { SelectedItem = eSample.First };
                host.Children.Add(strip);
                host.Children.Add(enumStrip);
                LayOut(host);

                Color[] expected = SelectedStopColors(strip, "A");
                Color[] actual = SelectedStopColors(enumStrip.PART_ToggleStrip, eSample.First);
                CollectionAssert.AreEqual(
                    expected,
                    actual,
                    $"A themed EnumToggleStrip's selected item takes the same pressed-in gradient as a themed ToggleStrip's: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]"
                );
            });
        }

        // ===========[ Corners and the overflow edge ]=========================
        [TestMethod]
        public void WpfToggleStrip_Overflowing_LastShownItemDrawsATrailingSeparatorAndStaysSquare ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" });
                strip.OverflowBehavior = eToggleStripOverflow.OverflowPopup;
                strip.Width = 150;
                strip.HorizontalAlignment = HorizontalAlignment.Left;
                MakeHost(strip);
                Assert.IsTrue(strip.HasOverflow, "Seven items do not fit 150 wide");

                string lastShown = strip.Items.Last(item => !item.IsInOverflow).Data as string;
                Assert.AreNotEqual("One", lastShown, "More than one item fits");
                Assert.AreEqual(kSeparator, InnerBorderOf(strip, lastShown).BorderThickness.Right, "The last item showing is separated from the overflow button");
                Assert.AreEqual(eCorner.None, RoundedCornersOf(strip, lastShown), "The strip's border rounds the overflow button's end, not the last item showing");
                Assert.AreEqual(eCorner.TopLeft | eCorner.BottomLeft, RoundedCornersOf(strip, "One"), "The first item still rounds the strip's left end");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_Overflowing_PopupItemsAreASquareListSeparatedTopToBottom ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" });
                strip.OverflowBehavior = eToggleStripOverflow.OverflowPopup;
                strip.Width = 150;
                strip.HorizontalAlignment = HorizontalAlignment.Left;
                MakeHost(strip);

                ToggleStrip.ToggleItem[] inPopup = strip.Items.Where(item => item.IsInOverflow).ToArray();
                Assert.IsTrue(inPopup.Length > 1, "More than one item overflows");
                Assert.AreEqual(default(ToggleStripItemEdges), inPopup[0].Edges, "The first in the popup has no separator and square corners");
                Assert.AreEqual(new ToggleStripItemEdges(false, true, false, false, false, false, false, false), inPopup[1].Edges, "The rest are separated along the top, and square");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_MultiSelectOverflowing_AnItemPickedFromThePopupComesIntoTheStrip ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" });
                strip.AllowMultiSelect = true;
                strip.OverflowBehavior = eToggleStripOverflow.OverflowPopup;
                strip.Width = 150;
                strip.HorizontalAlignment = HorizontalAlignment.Left;
                StackPanel host = MakeHost(strip);
                strip.Items[1].IsSelected = true;
                strip.Items[2].IsSelected = true;
                LayOut(host);
                Assert.IsTrue(strip.Items[6].IsInOverflow, "Seven starts in the popup");

                // What the popup's button does when it is clicked
                strip.Items[6].IsSelected = true;
                LayOut(host);

                Assert.IsFalse(strip.Items[6].IsInOverflow, "The item just picked comes into the strip, ahead of the ones selected before it");
            });
        }

        // ===========[ Orientation ]===========================================
        [TestMethod]
        public void WpfToggleStrip_Vertical_StacksTopToBottom_EachAsWideAsTheWidest ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "A", "A much longer one", "C" });
                strip.Orientation = Orientation.Vertical;
                MakeHost(strip);

                Point[] tops = new[] { "A", "A much longer one", "C" }.Select(data => FindButton(strip, data).TranslatePoint(new Point(0, 0), strip)).ToArray();
                Assert.IsTrue((tops[0].Y < tops[1].Y) && (tops[1].Y < tops[2].Y), "The buttons run top to bottom");
                Assert.AreEqual(tops[0].X, tops[2].X, "Every button starts at the same left edge");
                Assert.AreEqual(FindButton(strip, "A much longer one").ActualWidth, FindButton(strip, "A").ActualWidth, "A short button stretches to the widest");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_OrientationChangedAfterLayout_TheEdgesFollow ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "A", "B" });
                StackPanel host = MakeHost(strip);
                Assert.AreEqual(new Thickness(kSeparator, 0, 0, 0), InnerBorderOf(strip, "B").BorderThickness);

                strip.Orientation = Orientation.Vertical;
                LayOut(host);

                Assert.AreEqual(new Thickness(0, kSeparator, 0, 0), InnerBorderOf(strip, "B").BorderThickness, "The separator moves to the top");
                Assert.AreEqual(eCorner.TopLeft | eCorner.TopRight, RoundedCornersOf(strip, "A"), "The rounded end moves to the top");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_Vertical_OverflowPopup_MovesWhatDoesNotFitItsHeight ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "1", "2", "3", "4", "5", "6", "7" });
                strip.Orientation = Orientation.Vertical;
                strip.OverflowBehavior = eToggleStripOverflow.OverflowPopup;
                strip.Height = 90;
                MakeHost(strip);

                Assert.IsTrue(strip.HasOverflow, "Seven buttons do not fit 90 tall");
                Assert.IsFalse(strip.Items[0].IsInOverflow, "The selected first item stays in the strip");
                Assert.IsTrue(strip.Items[6].IsInOverflow, "The last item moves to the popup");
            });
        }

        // ===========[ Wrap ]==================================================
        [TestMethod]
        public void WpfToggleStrip_Wrap_ItemsThatDoNotFitFlowOntoTheNextRow_NoneHidden ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" });
                strip.OverflowBehavior = eToggleStripOverflow.Wrap;
                strip.HorizontalAlignment = HorizontalAlignment.Left;
                strip.MaxWidth = 120;
                MakeHost(strip);

                Assert.IsFalse(strip.HasOverflow, "A wrapping strip never overflows");
                Assert.IsFalse(strip.Items.Any(item => item.IsInOverflow), "Every item stays in the strip");
                Point one = PositionOf(strip, "One");
                Assert.AreEqual(one.Y, PositionOf(strip, "Two").Y, "Two fits beside One, on the first row");
                Assert.IsTrue(PositionOf(strip, "Seven").Y > one.Y, "Seven, past the first row's room, goes on a later row");
                Assert.IsTrue(strip.ActualWidth <= 120, "The rows stay inside the strip's MaxWidth");
            });
        }

        [TestMethod]
        public void WpfToggleStrip_Wrap_Vertical_ItemsThatDoNotFitFlowIntoTheNextColumn ()
        {
            StaTestThread.Run(() =>
            {
                ToggleStrip strip = MakeStrip(new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" });
                strip.Orientation = Orientation.Vertical;
                strip.OverflowBehavior = eToggleStripOverflow.Wrap;
                strip.VerticalAlignment = VerticalAlignment.Top;
                strip.MaxHeight = 70;
                MakeHost(strip);

                Assert.IsFalse(strip.Items.Any(item => item.IsInOverflow), "Every item stays in the strip");
                Point one = PositionOf(strip, "One");
                Assert.AreEqual(one.X, PositionOf(strip, "Two").X, "Two fits under One, in the first column");
                Assert.IsTrue(PositionOf(strip, "Seven").X > one.X, "Seven, past the first column's room, goes in a later column");
                Assert.IsTrue(strip.ActualHeight <= 70, "The columns stay inside the strip's MaxHeight");
            });
        }

        [TestMethod]
        [DataRow(Orientation.Horizontal, DisplayName = "Horizontal")]
        [DataRow(Orientation.Vertical, DisplayName = "Vertical")]
        public void WpfToggleStrip_Wrap_GivenJustTheRoomARowNeeds_FillsIt_AndASeparatorLessTakesOneItemFewer (Orientation orientation)
        {
            StaTestThread.Run(() =>
            {
                string[] items = new[] { "One", "Two", "Three", "Seventeen", "Four", "Five" };
                bool isVertical = orientation == Orientation.Vertical;

                // Offered no limit it is one row, and every item is one length, so each one taken off a row frees the same room
                ToggleStrip oneRow = _LayOutAt(double.NaN);
                double rowOfAll = isVertical ? oneRow.ActualHeight : oneRow.ActualWidth;
                double itemAndSeparator = _StartOf(oneRow, 2) - _StartOf(oneRow, 1);
                Assert.AreEqual(1, _CountRows(oneRow));

                // One, two, and three rows
                foreach (int itemsInARow in new[] { 6, 3, 2 })
                {
                    double needed = rowOfAll - ((items.Length - itemsInARow) * itemAndSeparator);

                    Assert.AreEqual(_RowsOf(itemsInARow), _CountRows(_LayOutAt(needed)), $"{itemsInARow} in a row, just enough room");
                    Assert.AreEqual(_RowsOf(itemsInARow), _CountRows(_LayOutAt(needed + kSeparator)), $"{itemsInARow} in a row, a separator more than that");
                    Assert.AreEqual(_RowsOf(itemsInARow - 1), _CountRows(_LayOutAt(needed - kSeparator)), $"{itemsInARow} in a row, a separator less than that");
                }

                ToggleStrip _LayOutAt (double length)
                {
                    ToggleStrip strip = MakeStrip(items);
                    strip.Orientation = orientation;
                    strip.OverflowBehavior = eToggleStripOverflow.Wrap;
                    strip.EnsureUniformSize = true;
                    strip.HorizontalAlignment = HorizontalAlignment.Left;
                    strip.VerticalAlignment = VerticalAlignment.Top;
                    if (isVertical)
                    {
                        strip.Height = length;
                    }
                    else
                    {
                        strip.Width = length;
                    }

                    // A canvas offers what it holds no limit, so only a length set above splits the rows
                    var host = new Canvas();
                    host.Children.Add(strip);
                    LayOut(host);
                    return strip;
                }

                int _RowsOf (int inEach) => (items.Length + inEach - 1) / inEach;
                double _StartOf (ToggleStrip strip, int index) => isVertical ? PositionOf(strip, items[index]).Y : PositionOf(strip, items[index]).X;
                int _CountRows (ToggleStrip strip) => items.Select(item => PositionOf(strip, item)).Select(at => Math.Round(isVertical ? at.X : at.Y)).Distinct().Count();
            });
        }

        // ===========[ Measuring with the separators ]=========================
        [TestMethod]
        [DataRow(eToggleStripOverflow.Clip, Orientation.Horizontal, DisplayName = "Clip, horizontal")]
        [DataRow(eToggleStripOverflow.Clip, Orientation.Vertical, DisplayName = "Clip, vertical")]
        [DataRow(eToggleStripOverflow.Scroll, Orientation.Horizontal, DisplayName = "Scroll, horizontal")]
        [DataRow(eToggleStripOverflow.Scroll, Orientation.Vertical, DisplayName = "Scroll, vertical")]
        [DataRow(eToggleStripOverflow.OverflowPopup, Orientation.Horizontal, DisplayName = "OverflowPopup, horizontal")]
        [DataRow(eToggleStripOverflow.OverflowPopup, Orientation.Vertical, DisplayName = "OverflowPopup, vertical")]
        [DataRow(eToggleStripOverflow.Wrap, Orientation.Horizontal, DisplayName = "Wrap, horizontal")]
        [DataRow(eToggleStripOverflow.Wrap, Orientation.Vertical, DisplayName = "Wrap, vertical")]
        public void WpfToggleStrip_FirstLayout_MeasuresEveryButtonWithItsSeparators (eToggleStripOverflow overflow, Orientation orientation)
        {
            StaTestThread.Run(() =>
            {
                bool isVertical = orientation == Orientation.Vertical;
                double tooShort = isVertical ? 70 : 150;
                var wrong = new List<string>();
                foreach (bool isUniform in new[] { false, true })
                {
                    foreach (double length in new[] { double.NaN, tooShort })
                    {
                        ToggleStrip strip = MakeStrip(new[] { "One", "Two", "Three", "Four", "Five", "Six" });
                        strip.OverflowBehavior = overflow;
                        strip.Orientation = orientation;
                        strip.EnsureUniformSize = isUniform;
                        strip.HorizontalAlignment = HorizontalAlignment.Left;
                        strip.VerticalAlignment = VerticalAlignment.Top;
                        strip.Width = isVertical ? double.NaN : length;
                        strip.Height = isVertical ? length : double.NaN;

                        // A canvas offers what it holds no limit
                        var host = new Canvas();
                        host.Children.Add(strip);
                        LayOut(host);
                        string first = _SizesOf(strip);

                        // Measuring everything over again has nothing left to correct
                        _InvalidateAll(strip);
                        host.UpdateLayout();
                        string again = _SizesOf(strip);
                        if (first != again)
                        {
                            wrong.Add($"{(isUniform ? "uniform" : "natural")}, length {length}: {first} became {again}");
                        }
                    }
                }

                Assert.AreEqual(0, wrong.Count, string.Join(Environment.NewLine, wrong));
            });

            string _SizesOf (ToggleStrip strip)
            {
                IEnumerable<string> buttons = strip.Items.Select(item => $"{item.Data} {_Format(FindButton(strip, item.Data).DesiredSize)}");
                return $"[strip {_Format(strip.DesiredSize)}, {string.Join(", ", buttons)}]";
            }

            string _Format (Size size) => FormattableString.Invariant($"{size.Width:0.##}x{size.Height:0.##}");

            void _InvalidateAll (DependencyObject parent)
            {
                (parent as UIElement)?.InvalidateMeasure();
                for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); ++index)
                {
                    _InvalidateAll(VisualTreeHelper.GetChild(parent, index));
                }
            }
        }

        [TestMethod]
        [DataRow(eToggleStripOverflow.OverflowPopup, false, DisplayName = "OverflowPopup")]
        [DataRow(eToggleStripOverflow.OverflowPopup, true, DisplayName = "OverflowPopup, uniform")]
        [DataRow(eToggleStripOverflow.Wrap, false, DisplayName = "Wrap")]
        [DataRow(eToggleStripOverflow.Wrap, true, DisplayName = "Wrap, uniform")]
        public void WpfToggleStrip_AtAnyWidth_TheItemsShowingFit_AndTheLayoutSettles (eToggleStripOverflow overflow, bool isUniform)
        {
            StaTestThread.Run(() =>
            {
                const double kOverflowButtonLength = 28;
                const double kStep = 2.5;
                string[] items = new[] { "One", "Two", "Three", "Four", "Five", "Six" };
                ToggleStrip withRoomForAll = _LayOutAt(double.NaN);
                double widthOfAll = withRoomForAll.ActualWidth;

                // From a width a few items fit to one with room to spare, through the one that is just enough
                for (double width = 90; width <= widthOfAll + 2; width += kStep)
                {
                    _Check(width);
                }

                _Check(widthOfAll);
                Assert.IsFalse(_LayOutAt(widthOfAll).HasOverflow, "Just enough room for every item is enough");

                void _Check (double width)
                {
                    ToggleStrip strip = _LayOutAt(width);
                    Assert.IsTrue(_IsSettled(strip), $"At {width} the strip is still due for a measure after its layout");

                    ToggleButton[] showing = strip.Items.Where(item => !item.IsInOverflow).Select(item => FindButton(strip, item.Data)).ToArray();
                    double end = showing.Max(button => button.TranslatePoint(new Point(button.ActualWidth, 0), strip).X);
                    double room = width - (strip.HasOverflow ? kOverflowButtonLength : 0);
                    Assert.IsTrue(end <= room + 0.01, $"At {width} the items showing run to {end}, past the {room} they have");
                    if (overflow == eToggleStripOverflow.OverflowPopup)
                    {
                        Assert.AreEqual(withRoomForAll.ActualHeight, strip.ActualHeight, 0.01, $"At {width} the items in the popup change how tall the strip is");
                    }
                }

                ToggleStrip _LayOutAt (double width)
                {
                    ToggleStrip strip = MakeStrip(items);
                    strip.OverflowBehavior = overflow;
                    strip.EnsureUniformSize = isUniform;
                    strip.HorizontalAlignment = HorizontalAlignment.Left;
                    strip.BorderThickness = new Thickness(0);
                    strip.Width = width;
                    var host = new Canvas();
                    host.Children.Add(strip);
                    LayOut(host);
                    return strip;
                }

                // WPF gives up on a layout that keeps asking for another one, and leaves it due
                bool _IsSettled (DependencyObject parent)
                {
                    if (parent is UIElement element)
                    {
                        // What is collapsed is not laid out, so it stays due
                        if (element.Visibility == Visibility.Collapsed)
                        {
                            return true;
                        }

                        if (!element.IsMeasureValid || !element.IsArrangeValid)
                        {
                            return false;
                        }
                    }

                    return Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent)).All(index => _IsSettled(VisualTreeHelper.GetChild(parent, index)));
                }
            });
        }

        // ===========[ EnumToggleStrip's layout settings ]=====================
        [TestMethod]
        public void WpfEnumToggleStrip_Wrap_ValuesThatDoNotFitFlowOntoTheNextRow ()
        {
            StaTestThread.Run(() =>
            {
                var enumStrip = new EnumToggleStrip
                {
                    SelectedItem = eWeekday.Monday,
                    OverflowBehavior = eToggleStripOverflow.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    MaxWidth = 120,
                };
                MakeHost(enumStrip);

                ToggleStrip strip = enumStrip.PART_ToggleStrip;
                Assert.IsFalse(strip.Items.Any(item => item.IsInOverflow), "Every value stays in the strip");
                Point monday = PositionOf(strip, eWeekday.Monday);
                Assert.AreEqual(monday.Y, PositionOf(strip, eWeekday.Tuesday).Y, "Tuesday fits beside Monday, on the first row");
                Assert.IsTrue(PositionOf(strip, eWeekday.Sunday).Y > monday.Y, "Sunday, past the first row's room, goes on a later row");
            });
        }

        [TestMethod]
        public void WpfEnumToggleStrip_EnsureUniformSize_EveryValueIsAsWideAsTheWidest ()
        {
            StaTestThread.Run(() =>
            {
                var enumStrip = new EnumToggleStrip
                {
                    SelectedItem = eWeekday.Monday,
                    EnsureUniformSize = true,
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                MakeHost(enumStrip);

                ToggleStrip strip = enumStrip.PART_ToggleStrip;
                double widest = FindButton(strip, eWeekday.Wednesday).ActualWidth;
                Assert.AreEqual(widest, FindButton(strip, eWeekday.Friday).ActualWidth, "Friday is as wide as Wednesday, the widest value");
            });
        }

        // ===========[ EnumToggleStrip's [Flags] selection ]===================
        [TestMethod]
        public void WpfEnumToggleStrip_MultiSelectFlags_PickingNoneTurnsTheRestOff ()
        {
            StaTestThread.Run(() =>
            {
                var enumStrip = new EnumToggleStrip { AllowMultiSelect = true, SelectedItem = eParts.Head | eParts.Tail };
                MakeHost(enumStrip);
                ToggleStrip strip = enumStrip.PART_ToggleStrip;
                Assert.AreEqual("Head, Tail", string.Join(", ", enumStrip.SelectedItems.OfType<object>()), "Head and Tail start picked");

                // A click sets the item's IsSelected, through the button's binding; None is the first option
                strip.Items[0].IsSelected = true;
                Assert.AreEqual(eParts.None, enumStrip.SelectedItem, "Picking None makes the value None");
                Assert.AreEqual(0, enumStrip.SelectedItems.Count, "None is no flag, so no flag is left picked");
                Assert.AreEqual("None", string.Join(", ", strip.Items.Where(item => item.IsSelected).Select(item => item.Data)), "Only None is lit");

                strip.Items[2].IsSelected = true;
                Assert.AreEqual(eParts.Body, enumStrip.SelectedItem, "Picking a flag after None makes the value that flag");
                Assert.AreEqual("Body", string.Join(", ", enumStrip.SelectedItems.OfType<object>()), "Picking a flag turns None off");
            });
        }

        // ===========[ None and All choices ]==================================
        [TestMethod]
        public void WpfToggleStrip_AddNoneAndAddAll_PickingAll_SelectsEveryItem_AndChecksEveryButton ()
        {
            StaTestThread.Run(() =>
            {
                var strip = new ToggleStrip { AllowMultiSelect = true, AllowNoSelection = true, AddNone = true, AddAll = true, ItemsSource = new[] { "A", "B", "C" } };
                MakeHost(strip);
                Assert.AreEqual("None, All, A, B, C", string.Join(", ", strip.Items.Select(item => item.Name)));
                int raised = 0;
                strip.SelectionChanged += _OnSelectionChanged;

                strip.Items.AllChoice.IsSelected = true;
                strip.SelectionChanged -= _OnSelectionChanged;

                Assert.AreEqual("A, B, C", string.Join(", ", strip.SelectedItems.Cast<object>()));
                Assert.AreEqual("C", strip.SelectedItem, "All's selected item is the last item");
                Assert.AreEqual(1, raised);
                Assert.IsTrue(ButtonFor(strip, strip.Items.AllChoice).IsChecked == true, "All's button is checked");
                Assert.IsTrue(strip.Items.ValueItems.All(item => ButtonFor(strip, item).IsChecked == true), "Every item's button is checked beside All's");
                Assert.IsFalse(ButtonFor(strip, strip.Items.NoneChoice).IsChecked == true, "None's button is unchecked");

                void _OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e) => ++raised;
            });
        }

        [TestMethod]
        public void WpfToggleStrip_AddAllTurnedOnAndOff_KeepsTheSelection ()
        {
            StaTestThread.Run(() =>
            {
                var strip = new ToggleStrip { AllowMultiSelect = true, ItemsSource = new[] { "A", "B" } };
                strip.SelectedItems = new List<object> { "A", "B" };

                strip.AddAll = true;
                Assert.IsTrue(strip.Items.AllChoice.IsSelected, "Every item is selected, so All lights");

                strip.AddAll = false;
                Assert.IsNull(strip.Items.AllChoice);
                Assert.AreEqual("A, B", string.Join(", ", strip.SelectedItems.Cast<object>()));
                Assert.AreEqual("A, B", string.Join(", ", strip.Items.Where(item => item.IsSelected).Select(item => item.Data)));
            });
        }

        [TestMethod]
        public void WpfToggleStrip_AddNone_IsIgnoredUntilNoSelectionIsAllowed ()
        {
            StaTestThread.Run(() =>
            {
                var strip = new ToggleStrip { AddNone = true, ItemsSource = new[] { "A", "B" } };
                Assert.IsNull(strip.Items.NoneChoice);

                strip.AllowNoSelection = true;
                Assert.IsNotNull(strip.Items.NoneChoice);
            });
        }

        [TestMethod]
        public void WpfEnumToggleStrip_MultiSelectFlags_AddAll_StandsForEveryShownFlag ()
        {
            StaTestThread.Run(() =>
            {
                var enumStrip = new EnumToggleStrip { AllowMultiSelect = true, AddAll = true, SelectedItem = eParts.Head };
                MakeHost(enumStrip);
                ToggleStrip strip = enumStrip.PART_ToggleStrip;

                strip.Items.AllChoice.IsSelected = true;
                Assert.AreEqual(eParts.Head | eParts.Body | eParts.Tail, enumStrip.SelectedItem);
                Assert.AreEqual("Head, Body, Tail", string.Join(", ", enumStrip.SelectedItems.OfType<object>()));

                enumStrip.SelectedItem = eParts.Body;
                Assert.AreEqual("Body", string.Join(", ", strip.Items.Where(item => item.IsSelected).Select(item => item.Name)), "A value of one flag lights that flag alone");
            });
        }

        [TestMethod]
        public void WpfEnumToggleStrip_MultiSelectFlags_TheDeclaredAllLightsBesideEveryFlag ()
        {
            StaTestThread.Run(() =>
            {
                var enumStrip = new EnumToggleStrip { AllowMultiSelect = true, SelectedItem = eToppings.Cheese };
                MakeHost(enumStrip);
                ToggleStrip strip = enumStrip.PART_ToggleStrip;

                enumStrip.SelectedItem = eToppings.All;

                Assert.AreEqual("Cheese, Ham, Olives, All", string.Join(", ", strip.Items.Where(item => item.IsSelected).Select(item => item.Data)));
                Assert.AreEqual("Cheese, Ham, Olives", string.Join(", ", enumStrip.SelectedItems.OfType<object>()));

                strip.Items.First(item => Equals(item.Data, eToppings.Ham)).IsSelected = false;
                Assert.AreEqual(eToppings.Cheese | eToppings.Olives, enumStrip.SelectedItem, "Clicking a flag off while All is lit keeps the rest");
                Assert.AreEqual("Cheese, Olives", string.Join(", ", strip.Items.Where(item => item.IsSelected).Select(item => item.Data)), "All goes out");
            });
        }

        [TestMethod]
        public void WpfEnumToggleStrip_PlainEnum_AddNone_PickingItClearsTheValue ()
        {
            StaTestThread.Run(() =>
            {
                var enumStrip = new EnumToggleStrip { AllowNoSelection = true, AddNone = true, SelectedItem = eSample.Second };
                MakeHost(enumStrip);
                ToggleStrip strip = enumStrip.PART_ToggleStrip;

                strip.Items.NoneChoice.IsSelected = true;

                Assert.IsNull(enumStrip.SelectedItem);
                Assert.AreEqual(0, enumStrip.SelectedItems.Count);
            });
        }

        // ===========[ Helpers ]===============================================
        private static ToggleStrip MakeStrip (IEnumerable itemsSource)
        {
            return new ToggleStrip
            {
                ItemsSource = itemsSource,
                SeparatorThickness = kSeparator,
                CornerRadius = kStripCorners,
            };
        }

        private static ToggleStrip MakeSelectionStrip (bool allowMultiSelect, params string[] data)
        {
            return new ToggleStrip { AllowMultiSelect = allowMultiSelect, ItemsSource = data };
        }

        // Kept out of line so no local in the caller holds the strip
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference MakeAbandonedStrip (IEnumerable source)
        {
            var strip = new ToggleStrip { ItemsSource = source };
            return new WeakReference(strip);
        }

        // A measure and arrange applies the strip's template and makes its item buttons
        private static StackPanel MakeHost (FrameworkElement strip)
        {
            var host = new StackPanel();
            host.Children.Add(strip);
            LayOut(host);
            return host;
        }

        // The AJut theme as an app merges it: the dark palette, then the themed control styles over it
        private static StackPanel MakeThemedHost ()
        {
            var host = new StackPanel();
            host.Resources.MergedDictionaries.Add(LoadAJutResources("Resources/DarkThemeColorsBase.xaml"));
            host.Resources.MergedDictionaries.Add(LoadAJutResources("Resources/ThemedControlStylesBase.xaml"));
            return host;
        }

        // UpdateLayout runs the layout WPF has queued for anything invalidated inside (as an app's dispatcher would), which a
        // second Measure of the host at the same size would skip
        private static void LayOut (FrameworkElement host)
        {
            host.Measure(kMeasureSize);
            host.Arrange(new Rect(kMeasureSize));
            host.UpdateLayout();
        }

        // The item template's inner border draws the separator, its outer border the rounded corners
        private static Border InnerBorderOf (ToggleStrip strip, string data) => TemplatePartOf(strip, data, "InnerBorder");
        private static Border RootBorderOf (ToggleStrip strip, string data) => TemplatePartOf(strip, data, "RootBorder");

        private static Border TemplatePartOf (ToggleStrip strip, string data, string partName)
        {
            ToggleButton button = FindButton(strip, data);
            Assert.IsNotNull(button, $"No button was made for {data}");
            return (Border)button.Template.FindName(partName, button);
        }

        // Which of an item's corners its template rounds. How far it rounds them is a look, so only rounded against square
        // is told apart.
        private static eCorner RoundedCornersOf (ToggleStrip strip, string data)
        {
            CornerRadius corners = RootBorderOf(strip, data).CornerRadius;
            return ((corners.TopLeft > 0) ? eCorner.TopLeft : eCorner.None)
                | ((corners.TopRight > 0) ? eCorner.TopRight : eCorner.None)
                | ((corners.BottomRight > 0) ? eCorner.BottomRight : eCorner.None)
                | ((corners.BottomLeft > 0) ? eCorner.BottomLeft : eCorner.None);
        }

        // The colors of the selected item's background, the IsChecked trigger's gradient
        private static Color[] SelectedStopColors (ToggleStrip strip, object data)
        {
            ToggleButton button = FindButton(strip, data);
            Assert.IsNotNull(button, $"No button was made for {data}");
            Assert.IsTrue(button.IsChecked == true, $"{data} is selected");
            var root = (Border)button.Template.FindName("RootBorder", button);
            var gradient = root.Background as LinearGradientBrush;
            Assert.IsNotNull(gradient, "A selected item's background is the pressed gradient");
            return gradient.GradientStops.Select(stop => stop.Color).ToArray();
        }

        // The strip's items' data in order, so a wrong order or a duplicate shows in the failure message
        private static string DataOf (ToggleStrip strip) => string.Join(", ", strip.Items.Select(item => item.Data));

        private static ResourceDictionary LoadAJutResources (string path)
        {
            return (ResourceDictionary)Application.LoadComponent(new System.Uri($"/AJut.UX.Wpf;component/{path}", System.UriKind.Relative));
        }

        // Where an item's button sits in the strip, once laid out
        private static Point PositionOf (ToggleStrip strip, object data) => FindButton(strip, data).TranslatePoint(new Point(0, 0), strip);

        // An item's button by the item itself, which finds the None and All choices the strip adds, whose data is its own
        private static ToggleButton ButtonFor (DependencyObject parent, ToggleStrip.ToggleItem item)
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); ++index)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, index);
                if ((child is ToggleButton button) && ReferenceEquals(button.DataContext, item))
                {
                    return button;
                }

                ToggleButton found = ButtonFor(child, item);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static ToggleButton FindButton (DependencyObject parent, object data)
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); ++index)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, index);
                if ((child is ToggleButton button) && (button.DataContext is ToggleStrip.ToggleItem item) && Equals(item.Data, data))
                {
                    return button;
                }

                ToggleButton found = FindButton(child, data);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        // ===========[ Subclasses/structs ]====================================
        public enum eSample
        {
            First,
            Second,
        }

        /// <summary>A [Flags] enum with a None, the options a multi-select EnumToggleStrip combines</summary>
        [Flags]
        public enum eParts
        {
            None = 0,
            Head = 1 << 0,
            Body = 1 << 1,
            Tail = 1 << 2,
        }

        /// <summary>A [Flags] enum with its own None and All, which are the strip's None and All choices</summary>
        [Flags]
        public enum eToppings
        {
            None = 0,
            Cheese = 1 << 0,
            Ham = 1 << 1,
            Olives = 1 << 2,
            All = Cheese | Ham | Olives,
        }

        /// <summary>Seven values of differing lengths, too many for one short row</summary>
        public enum eWeekday
        {
            Monday,
            Tuesday,
            Wednesday,
            Thursday,
            Friday,
            Saturday,
            Sunday,
        }

        /// <summary>An item whose ToString is not its label, so a name read from Label can only come from the path</summary>
        public sealed record LabeledSample (string Label);

        /// <summary>What a strip has selected, by its items, its SelectedItems and its SelectedItem, and how many changes it raised</summary>
        private sealed record SelectionOutcome (object[] Selected, object[] SelectedItems, object SelectedItem, int Raised)
        {
            public static SelectionOutcome Of (ToggleStrip strip, int raised)
            {
                return new SelectionOutcome(
                    strip.Items.Where(item => item.IsSelected).Select(item => item.Data).ToArray(),
                    strip.SelectedItems?.Cast<object>().ToArray() ?? new object[0],
                    strip.SelectedItem,
                    raised
                );
            }

            public string Describe () => $"selected [{string.Join(", ", this.Selected)}], SelectedItems [{string.Join(", ", this.SelectedItems)}], SelectedItem {this.SelectedItem ?? "null"}, raised {this.Raised}";
        }

        /// <summary>
        /// An item button's corners, to say which of them it rounds
        /// </summary>
        [System.Flags]
        private enum eCorner
        {
            None = 0,
            TopLeft = 1,
            TopRight = 2,
            BottomRight = 4,
            BottomLeft = 8,
            All = TopLeft | TopRight | BottomRight | BottomLeft,
        }

        /// <summary>A bound view model, with every value written to its Choice</summary>
        private sealed class ChoiceModel : INotifyPropertyChanged
        {
            private string m_choice;

            public event PropertyChangedEventHandler PropertyChanged;

            public List<string> Written { get; } = new List<string>();

            public string Choice
            {
                get => m_choice;
                set
                {
                    m_choice = value;
                    this.Written.Add(value);
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.Choice)));
                }
            }
        }

        /// <summary>
        /// A source that only ever reports a Reset, the way a collection that is not an ObservableCollection reports a
        /// bulk change
        /// </summary>
        private sealed class ResettingSource : IEnumerable, INotifyCollectionChanged
        {
            private List<string> m_items;

            public ResettingSource (params string[] items)
            {
                m_items = new List<string>(items);
            }

            public event NotifyCollectionChangedEventHandler CollectionChanged;

            public void ReplaceAllWith (params string[] items)
            {
                m_items = new List<string>(items);
                this.CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }

            public IEnumerator GetEnumerator () => m_items.GetEnumerator();
        }
    }
}
