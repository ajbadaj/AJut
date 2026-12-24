#nullable enable
namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.ComponentModel;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// The toggle strip's item model in AJut.UX, which every toolkit's ToggleStrip runs on: selection rules, the change
    /// it reports to its strip, naming, order flags, and keeping in step with an items source.
    /// </summary>
    [TestClass]
    public class ToggleStripModelTests
    {
        // ===========[ Selection ]===================================
        [TestMethod]
        public void SingleSelect_SelectingAnItem_DeselectsTheOthers_AndReportsOneChange ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B", "C");
            host.Changes.Clear();

            items[1].IsSelected = true;

            Assert.IsFalse(items[0].IsSelected);
            Assert.IsTrue(items[1].IsSelected);
            Assert.AreEqual(1, host.Changes.Count, "A single-select swap is one change");
            ToggleStripSelectionChange change = host.Changes[0];
            Assert.AreSame(items[1], change.Selected);
            Assert.AreEqual("B", change.SelectedItem);
            CollectionAssert.AreEqual(new[] { "B" }, change.CurrentSelection);
        }

        [TestMethod]
        public void DeselectingTheLastSelectedItem_IsRefused_AndStillRaisesIsSelected ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B");
            host.Changes.Clear();
            var raised = new List<string?>();
            items[0].PropertyChanged += _OnPropertyChanged;

            items[0].IsSelected = false;
            items[0].PropertyChanged -= _OnPropertyChanged;

            Assert.IsTrue(items[0].IsSelected, "The only selected item stays selected");
            CollectionAssert.Contains(raised, nameof(ToggleStripItem.IsSelected), "A refused deselect still raises, so a flipped toggle flips back");
            Assert.AreEqual(0, host.Changes.Count);

            void _OnPropertyChanged (object? sender, PropertyChangedEventArgs e) => raised.Add(e.PropertyName);
        }

        [TestMethod]
        public void AllowNoSelection_LetsTheLastItemBeDeselected ()
        {
            var host = new TestHost { AllowNoSelection = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            items[0].IsSelected = true;
            host.Changes.Clear();

            items[0].IsSelected = false;

            Assert.IsFalse(items[0].IsSelected);
            Assert.AreEqual(1, host.Changes.Count);
            Assert.IsNull(host.Changes[0].Selected, "A deselect has no selected item");
            Assert.AreEqual(0, host.Changes[0].CurrentSelection.Count);
        }

        [TestMethod]
        public void MultiSelect_KeepsEverySelection_InStripOrder ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B", "C");

            items[2].IsSelected = true;

            CollectionAssert.AreEqual(new[] { "A", "C" }, host.Changes.Last().CurrentSelection);
            Assert.AreEqual("C", host.Changes.Last().SelectedItem);

            items[0].IsSelected = false;
            ToggleStripSelectionChange deselect = host.Changes.Last();
            Assert.IsNull(deselect.Selected);
            CollectionAssert.AreEqual(new[] { "A", "C" }, deselect.PreviousSelection);
            CollectionAssert.AreEqual(new[] { "C" }, deselect.CurrentSelection);
        }

        [TestMethod]
        public void SelectData_SelectsTheMatchingItem ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B");

            Assert.IsTrue(items.SelectData("B"));
            Assert.IsTrue(items[1].IsSelected);
            Assert.IsFalse(items.SelectData("Z"), "No item has that data");
        }

        [TestMethod]
        public void MultiSelect_DeselectingTheLastSelectedItem_IsRefused_AndReportsNothing ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            host.Changes.Clear();

            items[0].IsSelected = false;

            Assert.IsTrue(items[0].IsSelected);
            Assert.AreEqual(0, host.Changes.Count);
        }

        // ===========[ Selection set from outside ]===================================
        [TestMethod]
        public void SelectOnly_SelectsExactlyWhatItNames_AsOneChange ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B", "C");
            host.Changes.Clear();

            Assert.IsTrue(items.SelectOnly(new[] { "C", "B" }));

            Assert.AreEqual(1, host.Changes.Count);
            ToggleStripSelectionChange change = host.Changes[0];
            CollectionAssert.AreEqual(new[] { "A" }, change.PreviousSelection);
            CollectionAssert.AreEqual(new[] { "B", "C" }, change.CurrentSelection, "In strip order");
            Assert.AreEqual("C", change.SelectedItem, "The last item newly selected");
            Assert.AreSame(items[2], change.Selected);
        }

        [TestMethod]
        public void SelectOnly_TheSelectionItAlreadyHas_ReportsNothing ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            host.Changes.Clear();

            Assert.IsTrue(items.SelectOnly(new[] { "A" }));
            Assert.AreEqual(0, host.Changes.Count);
        }

        [TestMethod]
        public void SelectOnly_PassesOverDataWithNoItem_AndSaysSo ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");

            Assert.IsFalse(items.SelectOnly(new[] { "B", "Zed" }), "Zed has no item, so the selection is not what was named");
            CollectionAssert.AreEqual(new[] { "B" }, items.CaptureSelection());
        }

        [TestMethod]
        public void SelectOnly_InSingleSelect_SelectsTheItemNamedLast ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B", "C");

            Assert.IsFalse(items.SelectOnly(new[] { "C", "B", "Zed" }));
            CollectionAssert.AreEqual(new[] { "B" }, items.CaptureSelection());
            Assert.AreEqual("B", items.SelectedItem);
        }

        [TestMethod]
        public void SelectOnly_Nothing_IsRefused_WhenTheStripNeedsASelection ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            host.Changes.Clear();

            Assert.IsFalse(items.SelectOnly(null));
            CollectionAssert.AreEqual(new[] { "A" }, items.CaptureSelection());
            Assert.AreEqual(0, host.Changes.Count);
        }

        [TestMethod]
        public void SelectOnly_Nothing_ClearsTheSelection_WhenTheStripAllowsNone ()
        {
            var host = new TestHost { AllowNoSelection = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            items[1].IsSelected = true;
            host.Changes.Clear();

            Assert.IsTrue(items.SelectOnly(Array.Empty<object>()));
            Assert.AreEqual(0, items.CaptureSelection().Count);
            Assert.IsNull(items.SelectedItem);
            Assert.AreEqual(1, host.Changes.Count);
        }

        [TestMethod]
        public void FollowSelectionList_SelectsWhatAnObservableListNames_AsItChanges ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B", "C");
            var list = new ObservableCollection<object> { "B" };

            Assert.IsTrue(items.FollowSelectionList(list));
            CollectionAssert.AreEqual(new[] { "B" }, items.CaptureSelection());

            list.Add("C");
            CollectionAssert.AreEqual(new[] { "B", "C" }, items.CaptureSelection());

            // A list no longer followed changes nothing.
            items.FollowSelectionList(null);
            list.Remove("C");
            CollectionAssert.AreEqual(new[] { "B", "C" }, items.CaptureSelection());
        }

        [TestMethod]
        public void FollowSelectionList_WritesBackWhatWasSelected_WhenTheListNamesWhatTheStripCanNotSelect ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            var list = new List<object> { "B", "Zed" };

            Assert.IsTrue(items.FollowSelectionList(list), "A list that can be changed is written back");
            CollectionAssert.AreEqual(new[] { "B" }, list);
            Assert.IsFalse(items.FollowSelectionList(new object[] { "A", "Zed" }), "An array can't be, so the strip replaces it");
        }

        [TestMethod]
        public void FollowSelectionList_BeforeTheItems_SelectsWhatItNamesOnceTheyArrive ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            var items = new ToggleStripItemCollection(host);
            var list = new List<object> { "B", "C" };

            Assert.IsTrue(items.FollowSelectionList(list));
            CollectionAssert.AreEqual(new[] { "B", "C" }, list, "Nothing is written back while there are no items");

            items.ResetFromSource(new[] { "A", "B", "C" }, previousSelection: null);
            CollectionAssert.AreEqual(new[] { "B", "C" }, items.CaptureSelection());
            Assert.AreEqual(1, host.Changes.Count, "The items arriving with their selection is one change");
        }

        [TestMethod]
        public void FillSelectionList_IsNotTakenAsAChangeFromOutside ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            var list = new ObservableCollection<object> { "A" };
            items.FollowSelectionList(list);
            host.Changes.Clear();

            // Halfway through, the list is empty, which would deselect everything if it were followed.
            items.FillSelectionList(list, new List<object> { "A" });

            CollectionAssert.AreEqual(new[] { "A" }, items.CaptureSelection());
            Assert.AreEqual(0, host.Changes.Count);
        }

        [TestMethod]
        public void FollowSelectionList_DoesNotKeepTheItemsAlive ()
        {
            const int kCollectionPasses = 4;
            var list = new ObservableCollection<object> { "A" };
            WeakReference items = FollowAndAbandon(list);
            for (int pass = 0; pass < kCollectionPasses; ++pass)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            Assert.IsFalse(items.IsAlive, "A list that outlives the strip does not keep its items alive");
            list.Add("B");
            GC.KeepAlive(list);
        }

        // ===========[ Who made the change ]===================================
        [TestMethod]
        public void AnItemSelectedThroughItsIsSelected_IsTheUsersChange ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            host.Changes.Clear();

            items[1].IsSelected = true;
            items[0].IsSelected = false;

            Assert.IsTrue(host.Changes.All(change => change.IsUserChange), "A click sets IsSelected, so a select and a deselect are both the user's");
        }

        [TestMethod]
        public void TheSelectionSetFromOutside_IsNotTheUsersChange ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B", "C");
            host.Changes.Clear();

            items.SelectOnly(new[] { "B" });
            items.SelectData("C");
            items.FollowSelectionList(new List<object> { "A" });

            Assert.AreEqual(3, host.Changes.Count);
            Assert.IsFalse(host.Changes.Any(change => change.IsUserChange));
        }

        [TestMethod]
        public void TheItemsSourceTakingTheSelectionAway_IsNotTheUsersChange ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B" };
            using SourceFollower follower = Follow(host, source);
            host.Changes.Clear();

            source.RemoveAt(0);
            source.Add("C");
            follower.Items.ApplySourceChange(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

            Assert.IsTrue(host.Changes.Count > 0);
            Assert.IsFalse(host.Changes.Any(change => change.IsUserChange));
        }

        // ===========[ Items source ]===================================
        [TestMethod]
        public void ResetFromSource_SelectsTheFirstItem ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B");
            Assert.IsTrue(items[0].IsSelected);
            Assert.AreEqual("A", items.SelectedItem);
        }

        [TestMethod]
        public void ResetFromSource_RestoresThePreviousSelectionByValue ()
        {
            var host = new TestHost();
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(new object[] { 1, 2, 3 }, previousSelection: 2);

            Assert.IsTrue(items[1].IsSelected, "A boxed 2 matches the new boxed 2");
            Assert.IsFalse(items[0].IsSelected);
        }

        [TestMethod]
        public void ResetFromSource_WithNoSelectionAllowed_SelectsNothing ()
        {
            var host = new TestHost { AllowNoSelection = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            Assert.IsFalse(items.Any(item => item.IsSelected));
        }

        [TestMethod]
        public void ResetFromSource_Null_ClearsTheItems ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B");
            items.ResetFromSource(null, previousSelection: null);
            Assert.AreEqual(0, items.Count);
        }

        [TestMethod]
        public void ApplySourceChange_AddAtTheEnd_AppendsAnItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B" };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(source, previousSelection: null);
            source.CollectionChanged += _OnSourceChanged;

            source.Add("C");
            source.CollectionChanged -= _OnSourceChanged;

            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, items.Select(item => item.Data).ToArray());

            void _OnSourceChanged (object? sender, NotifyCollectionChangedEventArgs e) => items.ApplySourceChange(e);
        }

        [TestMethod]
        public void ApplySourceChange_ResetOfAnEmptiedSource_ClearsTheItems ()
        {
            var host = new TestHost();
            var source = new List<string> { "A", "B" };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(source, previousSelection: null);
            host.Changes.Clear();

            source.Clear();
            items.ApplySourceChange(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

            Assert.AreEqual(0, items.Count);
            Assert.AreEqual(1, host.Changes.Count, "Losing the selection to a reset is a selection change");
            Assert.AreEqual(0, host.Changes[0].CurrentSelection.Count);
        }

        [TestMethod]
        public void ApplySourceChange_InsertAtAnIndex_InsertsThere ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;

            source.Insert(1, "X");

            Assert.AreEqual("A,X,B,C", string.Join(",", items.Select(item => item.Data)));
        }

        [TestMethod]
        public void ApplySourceChange_Remove_RemovesThatItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;

            source.RemoveAt(1);

            Assert.AreEqual("A,C", string.Join(",", items.Select(item => item.Data)));
        }

        [TestMethod]
        public void ApplySourceChange_Move_MovesThatItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;

            source.Move(0, 2);

            Assert.AreEqual("B,C,A", string.Join(",", items.Select(item => item.Data)));
        }

        [TestMethod]
        public void ApplySourceChange_Replace_ReplacesInPlace ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;

            source[1] = "Y";

            Assert.AreEqual("A,Y,C", string.Join(",", items.Select(item => item.Data)));
        }

        [TestMethod]
        public void ApplySourceChange_RemovingTheSelectedItem_SelectsAnotherAndReportsIt ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;
            host.Changes.Clear();

            source.RemoveAt(0);

            Assert.IsTrue(items.Any(item => item.IsSelected), "A single-select strip that needs a selection keeps one");
            Assert.AreEqual(1, host.Changes.Count, "Losing the selected item is a selection change");
            CollectionAssert.AreEqual(new[] { "A" }, host.Changes[0].PreviousSelection);
            CollectionAssert.AreEqual(new[] { "B" }, host.Changes[0].CurrentSelection);
            Assert.AreEqual("B", items.SelectedItem);
        }

        [TestMethod]
        public void ApplySourceChange_RemovingASelectedItem_InMultiSelect_ReportsIt ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;
            items[2].IsSelected = true;
            host.Changes.Clear();

            source.RemoveAt(2);

            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "A", "C" }, host.Changes[0].PreviousSelection);
            CollectionAssert.AreEqual(new[] { "A" }, host.Changes[0].CurrentSelection);
            Assert.AreEqual("A", items.SelectedItem, "The selected item was the one removed, so it moves to the last one left");
        }

        [TestMethod]
        public void ApplySourceChange_ReplacingTheSelectedItem_ReportsIt ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B" };
            using SourceFollower follow = Follow(host, source);
            ToggleStripItemCollection items = follow.Items;
            host.Changes.Clear();

            source[0] = "Z";

            Assert.IsTrue(items.Any(item => item.IsSelected), "A single-select strip that needs a selection keeps one");
            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "A" }, host.Changes[0].PreviousSelection);
        }

        [TestMethod]
        public void ApplySourceChange_Reset_RebuildsFromTheSource ()
        {
            var host = new TestHost();
            var source = new List<string> { "A", "B" };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(source, previousSelection: null);

            // A source that is not an ObservableCollection reports a bulk change as a Reset.
            source.Add("C");
            items.ApplySourceChange(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

            Assert.AreEqual("A,B,C", string.Join(",", items.Select(item => item.Data)));
            Assert.AreEqual("A", items.SelectedItem, "The selection is restored by value");
        }

        [TestMethod]
        public void ApplySourceChange_Reset_InMultiSelect_KeepsEverySelectedItemStillThere ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            var source = new List<string> { "A", "B", "C" };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(source, previousSelection: null);
            items[2].IsSelected = true;

            source.Insert(0, "Z");
            items.ApplySourceChange(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

            CollectionAssert.AreEqual(new[] { "A", "C" }, items.Where(item => item.IsSelected).Select(item => item.Data).ToList());
        }

        [TestMethod]
        public void SingleSelectSwap_PreviousSelection_HasTheItemSwappedOut ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B");
            host.Changes.Clear();

            items[1].IsSelected = true;

            CollectionAssert.AreEqual(new[] { "A" }, host.Changes.Single().PreviousSelection);
        }

        [TestMethod]
        public void DeselectingTheSelectedItem_MovesSelectedItemToTheLastOneLeft ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B", "C");
            items[2].IsSelected = true;
            Assert.AreEqual("C", items.SelectedItem);

            items[2].IsSelected = false;

            Assert.AreEqual("A", items.SelectedItem);
            Assert.AreEqual("A", host.Changes.Last().SelectedItem);
        }

        [TestMethod]
        public void DeselectVeto_CountsTheItemsStillSelected_AfterOneIsRemoved ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            ToggleStripItemCollection items = Make(host, "A", "B");
            items[1].IsSelected = true;

            // The items source removes B, which leaves A as the only selected item.
            items.RemoveAt(1);
            items[0].IsSelected = false;

            Assert.IsTrue(items[0].IsSelected, "The last selected item cannot be deselected");
        }

        // ===========[ A source cleared and refilled ]===================================
        [TestMethod]
        public void Refill_WithTheUsersPickAddedLast_SelectsIt_AndReportsNoOtherItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[2].IsSelected = true;
            host.Changes.Clear();

            Refill(source, "A", "B", "C");

            CollectionAssert.AreEqual(new[] { "C" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { null, "C" }, SelectedItemsReported(host), "Emptying the source, then the pick coming back");
            Assert.IsFalse(host.Changes.Any(change => change.IsUserChange));
        }

        [TestMethod]
        public void Refill_WithoutTheUsersPick_LightsTheFirstItem_AndReportsItOnlyOncePicked ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[1].IsSelected = true;
            host.Changes.Clear();

            Refill(source, "A", "C");

            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items), "A strip that needs a selection shows one");
            CollectionAssert.AreEqual(new object?[] { null }, SelectedItemsReported(host), "The user never picked A");
            Assert.IsNull(follow.Items.SelectedItem);

            // What a click does to a lit item
            follow.Items[0].IsSelected = false;

            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { null, "A" }, SelectedItemsReported(host), "Clicking the lit item picks it");
            Assert.IsTrue(host.Changes[1].IsUserChange);
            Assert.AreEqual(0, host.Changes[1].PreviousSelection.Count);

            follow.Items[0].IsSelected = false;
            Assert.AreEqual(2, host.Changes.Count, "Once picked, deselecting it is refused as usual");
        }

        [TestMethod]
        public void FirstFill_WithNothingChosen_ReportsTheFirstItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string>();
            using SourceFollower follow = Follow(host, source);

            source.Add("A");
            source.Add("B");

            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { "A" }, SelectedItemsReported(host));
            Assert.IsFalse(host.Changes[0].IsUserChange);
        }

        [TestMethod]
        public void Refill_InMultiSelect_BringsEverySelectedItemBack_AsOneChange ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            var source = new ObservableCollection<string> { "A", "B", "C", "D" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[3].IsSelected = true;
            follow.Items[1].IsSelected = true;
            follow.Items[0].IsSelected = false;
            host.Changes.Clear();

            Refill(source, "A", "B", "C", "D");

            CollectionAssert.AreEqual(new[] { "B", "D" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { null, "B" }, SelectedItemsReported(host), "The selected item is the one picked last");
            CollectionAssert.AreEqual(new[] { "B", "D" }, host.Changes[1].CurrentSelection);
            Assert.AreEqual(0, host.Changes[1].PreviousSelection.Count);
        }

        [TestMethod]
        public void Refill_WhenNoSelectionIsAllowed_LightsOnlyWhatWasPicked ()
        {
            var host = new TestHost { AllowNoSelection = true };
            var source = new ObservableCollection<string> { "A", "B" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[1].IsSelected = true;

            Refill(source, "A");
            Assert.AreEqual(0, LitNames(follow.Items).Length);

            source.Add("B");
            CollectionAssert.AreEqual(new[] { "B" }, LitNames(follow.Items));
        }

        [TestMethod]
        public void Refill_PickingAnotherItemBeforeTheOldPickReturns_KeepsTheNewPick ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B", "C" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[1].IsSelected = true;
            Refill(source, "A", "C");
            host.Changes.Clear();

            follow.Items[1].IsSelected = true;
            source.Add("B");

            CollectionAssert.AreEqual(new[] { "C" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { "C" }, SelectedItemsReported(host));
        }

        [TestMethod]
        public void Refill_AfterTheSelectionWasClearedFromCode_StartsFromTheFirstItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[1].IsSelected = true;
            source.Clear();
            follow.Items.SelectOnly(null);
            host.Changes.Clear();

            source.Add("A");
            source.Add("B");

            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { "A" }, SelectedItemsReported(host));
        }

        [TestMethod]
        public void SelectData_BeforeItsItem_SelectsItOnceItIsAdded_AndReportsNoOtherItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string>();
            using SourceFollower follow = Follow(host, source);

            Assert.IsFalse(follow.Items.SelectData("B"), "No item has it yet");
            source.Add("A");
            source.Add("B");

            CollectionAssert.AreEqual(new[] { "B" }, LitNames(follow.Items));
            CollectionAssert.AreEqual(new object?[] { "B" }, SelectedItemsReported(host));
        }

        [TestMethod]
        public void SelectData_BeforeTheItemsSource_SelectsItOnceTheItemsArrive ()
        {
            var host = new TestHost();
            var items = new ToggleStripItemCollection(host);

            items.SelectData("B");
            items.ResetFromSource(new[] { "A", "B" }, previousSelection: null);

            CollectionAssert.AreEqual(new[] { "B" }, LitNames(items));
            CollectionAssert.AreEqual(new object?[] { "B" }, SelectedItemsReported(host));
        }

        [TestMethod]
        public void SelectData_WithNoItemForIt_LeavesTheSelection_UntilItsItemIsAdded ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A" };
            using SourceFollower follow = Follow(host, source);
            host.Changes.Clear();

            follow.Items.SelectData("B");
            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items));
            Assert.AreEqual(0, host.Changes.Count);

            source.Add("B");
            CollectionAssert.AreEqual(new[] { "B" }, LitNames(follow.Items));
            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "A" }, host.Changes[0].PreviousSelection);
        }

        [TestMethod]
        public void SelectData_ThenSelectingNothing_BeforeItsItem_ForgetsIt ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A" };
            using SourceFollower follow = Follow(host, source);
            follow.Items.SelectData("B");
            host.Changes.Clear();

            follow.Items.SelectOnly(null);
            source.Add("B");

            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items));
            Assert.AreEqual("A", follow.Items.SelectedItem);
            Assert.AreEqual(0, host.Changes.Count);
        }

        [TestMethod]
        public void FollowSelectionList_BeforeItemsAddedOneAtATime_SelectsEveryItemItNames_AsOneChange ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            var source = new ObservableCollection<string>();
            using SourceFollower follow = Follow(host, source);
            follow.Items.FollowSelectionList(new List<object> { "B", "C" });

            source.Add("A");
            source.Add("B");
            source.Add("C");

            CollectionAssert.AreEqual(new[] { "B", "C" }, LitNames(follow.Items));
            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "B", "C" }, host.Changes[0].CurrentSelection);
        }

        // ===========[ The same source shown again ]===================================
        [TestMethod]
        public void ResetFromSource_TheSameSource_WithTheSameSelection_ReportsNothing ()
        {
            var host = new TestHost { AllowMultiSelect = true };
            var source = new[] { "A", "B", "C" };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(source, previousSelection: null);
            items[2].IsSelected = true;
            items[1].IsSelected = true;
            items[0].IsSelected = false;
            host.Changes.Clear();
            items.FollowSelectionList(new List<object> { "B", "C" });

            items.ResetFromSource(source, items.SelectedItem);

            Assert.AreEqual(0, host.Changes.Count, "A strip that catches up as it enters a window has not changed its selection");
            CollectionAssert.AreEqual(new[] { "B", "C" }, LitNames(items));
            Assert.AreEqual("B", items.SelectedItem, "Still the one picked last");
        }

        [TestMethod]
        public void ResetFromSource_TheSameSource_StillWithoutTheUsersPick_ReportsNoOtherItem ()
        {
            var host = new TestHost();
            var source = new ObservableCollection<string> { "A", "B" };
            using SourceFollower follow = Follow(host, source);
            follow.Items[1].IsSelected = true;
            Refill(source, "A");
            host.Changes.Clear();

            follow.Items.ResetFromSource(source, previousSelection: null);
            Assert.AreEqual(0, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "A" }, LitNames(follow.Items));

            source.Add("B");
            CollectionAssert.AreEqual(new[] { "B" }, LitNames(follow.Items));
        }

        // ===========[ Order and naming ]===================================
        [TestMethod]
        public void OrderFlags_FollowInsertions ()
        {
            var host = new TestHost();
            ToggleStripItemCollection items = Make(host, "A", "B");
            Assert.IsTrue(items[0].IsFirstItem);
            Assert.IsTrue(items[1].IsLastItem);

            items.Add(new ToggleStripItem(host, "C", -1));

            Assert.IsFalse(items[1].IsLastItem, "The old last item stops being last");
            Assert.IsTrue(items[2].IsLastItem);
            Assert.AreEqual(2, items[2].ItemIndex);
        }

        [TestMethod]
        public void Naming_UsesThePath_ThenToString_ThenPosition ()
        {
            var host = new TestHost { DisplayPropertyPath = nameof(Named.Label) };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(new object[] { new Named("first"), new object() }, previousSelection: null);

            Assert.AreEqual("first", items[0].Name, "The display property path");
            Assert.AreEqual("Item 1", items[1].Name, "A type-name ToString falls back to the position");

            host.DisplayPropertyPath = null;
            items.ResetNames();
            Assert.AreEqual("Named first", items[0].Name, "An overridden ToString");
        }

        [TestMethod]
        public void Naming_TheSelectorWinsOverThePath ()
        {
            var host = new TestHost { DisplayPropertyPath = nameof(Named.Label), ItemNameSelector = data => "picked" };
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(new object[] { new Named("first") }, previousSelection: null);
            Assert.AreEqual("picked", items[0].Name);
        }

        // ===========[ None and All choices ]===================================
        [TestMethod]
        public void PickingAll_SelectsEveryItem_AndLightsAllBesideThem ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            host.Changes.Clear();

            items.AllChoice!.IsSelected = true;

            CollectionAssert.AreEqual(new[] { "All", "R", "G", "B" }, LitNames(items));
            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "R", "G", "B" }, host.Changes[0].CurrentSelection);
            Assert.AreEqual("B", host.Changes[0].SelectedItem, "All's selected item is the last item in strip order");
            CollectionAssert.AreEqual(new[] { "R", "G", "B" }, items.CaptureSelection());
        }

        [TestMethod]
        public void PickingNone_SelectsNothing_AndLightsNoneAlone ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            items.SelectOnly(new[] { "R", "B" });
            host.Changes.Clear();

            items.NoneChoice!.IsSelected = true;

            CollectionAssert.AreEqual(new[] { "None" }, LitNames(items));
            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "R", "B" }, host.Changes[0].PreviousSelection);
            Assert.AreEqual(0, host.Changes[0].CurrentSelection.Count);
            Assert.IsNull(host.Changes[0].SelectedItem);
        }

        [TestMethod]
        public void DeselectingAnItem_WhileAllIsLit_KeepsTheRest_AndPutsAllOut ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            items.AllChoice!.IsSelected = true;
            host.Changes.Clear();

            Item(items, "G").IsSelected = false;

            CollectionAssert.AreEqual(new[] { "R", "B" }, LitNames(items));
            Assert.AreEqual(1, host.Changes.Count);
            CollectionAssert.AreEqual(new[] { "R", "G", "B" }, host.Changes[0].PreviousSelection);
            CollectionAssert.AreEqual(new[] { "R", "B" }, host.Changes[0].CurrentSelection);
            Assert.AreEqual("B", host.Changes[0].SelectedItem, "The selected item stays the last item, which is still selected");
        }

        [TestMethod]
        public void PickingAnItem_WhileNoneIsLit_SelectsItAlone ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            Assert.IsTrue(items.NoneChoice!.IsSelected, "A strip that can be left empty starts with None lit");

            Item(items, "G").IsSelected = true;

            CollectionAssert.AreEqual(new[] { "G" }, LitNames(items));
            CollectionAssert.AreEqual(new[] { "G" }, items.CaptureSelection());
        }

        [TestMethod]
        public void PickingTheLastUnlitItem_LightsAll ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            items.SelectOnly(new[] { "R", "G" });
            host.Changes.Clear();

            Item(items, "B").IsSelected = true;

            CollectionAssert.AreEqual(new[] { "All", "R", "G", "B" }, LitNames(items));
            CollectionAssert.AreEqual(new[] { "R", "G", "B" }, host.Changes.Single().CurrentSelection);
            Assert.AreEqual("B", host.Changes.Single().SelectedItem);
        }

        [TestMethod]
        public void UnlightingTheLastLitItem_LightsNone ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            Item(items, "G").IsSelected = true;
            host.Changes.Clear();

            Item(items, "G").IsSelected = false;

            CollectionAssert.AreEqual(new[] { "None" }, LitNames(items));
            Assert.AreEqual(1, host.Changes.Count);
            Assert.AreEqual(0, host.Changes[0].CurrentSelection.Count);
        }

        [TestMethod]
        public void ALitChoice_CannotBeDeselected ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            host.Changes.Clear();

            items.NoneChoice!.IsSelected = false;
            Assert.IsTrue(items.NoneChoice.IsSelected, "Clicking a lit None does nothing");

            items.AllChoice!.IsSelected = true;
            host.Changes.Clear();
            items.AllChoice.IsSelected = false;
            Assert.IsTrue(items.AllChoice.IsSelected, "Clicking a lit All does nothing");
            Assert.AreEqual(0, host.Changes.Count);
        }

        [TestMethod]
        public void SelectionSetFromCode_ShowsAllOrNone ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");

            items.SelectOnly(new[] { "B", "R", "G" });
            CollectionAssert.AreEqual(new[] { "All", "R", "G", "B" }, LitNames(items));
            Assert.IsFalse(host.Changes.Last().IsUserChange);

            items.SelectOnly(null);
            CollectionAssert.AreEqual(new[] { "None" }, LitNames(items));

            items.SelectOnly(new[] { "G" });
            CollectionAssert.AreEqual(new[] { "G" }, LitNames(items));
        }

        [TestMethod]
        public void SelectData_OfAnItem_WhileAllIsLit_ChangesNothing ()
        {
            var host = ChoicesHost();
            ToggleStripItemCollection items = Make(host, "R", "G", "B");
            items.AllChoice!.IsSelected = true;
            host.Changes.Clear();

            Assert.IsTrue(items.SelectData("G"));

            CollectionAssert.AreEqual(new[] { "All", "R", "G", "B" }, LitNames(items), "G is already selected, so All stays lit");
            Assert.AreEqual(0, host.Changes.Count);
        }

        [TestMethod]
        public void Choices_NoneComesBeforeAll_AtEitherEnd ()
        {
            var host = ChoicesHost();
            Assert.AreEqual("None,All,R,G,B", Names(Make(host, "R", "G", "B")));

            host.NonePlacement = eToggleStripChoicePlacement.Last;
            host.AllPlacement = eToggleStripChoicePlacement.Last;
            Assert.AreEqual("R,G,B,None,All", Names(Make(host, "R", "G", "B")));

            host.AllPlacement = eToggleStripChoicePlacement.First;
            Assert.AreEqual("All,R,G,B,None", Names(Make(host, "R", "G", "B")));
        }

        [TestMethod]
        public void AddNone_NeedsAllowNoSelection_AndAddAll_NeedsMultiSelect ()
        {
            var host = ChoicesHost();
            host.AllowNoSelection = false;
            Assert.AreEqual("All,R,G", Names(Make(host, "R", "G")));

            host.AllowNoSelection = true;
            host.AllowMultiSelect = false;
            Assert.AreEqual("None,R,G", Names(Make(host, "R", "G")));
        }

        [TestMethod]
        public void SingleSelect_None_ClearsTheSelection_AndAnItemTakesIt ()
        {
            var host = ChoicesHost();
            host.AllowMultiSelect = false;
            ToggleStripItemCollection items = Make(host, "R", "G");
            Item(items, "R").IsSelected = true;

            items.NoneChoice!.IsSelected = true;
            Assert.AreEqual(0, items.CaptureSelection().Count);
            Assert.IsNull(items.SelectedItem);

            Item(items, "G").IsSelected = true;
            CollectionAssert.AreEqual(new[] { "G" }, LitNames(items));
        }

        [TestMethod]
        public void Choices_ShowOnlyWhileThereAreItems ()
        {
            var host = ChoicesHost();
            var source = new ObservableCollection<string>();
            using SourceFollower follow = Follow(host, source);
            Assert.AreEqual(0, follow.Items.Count);

            source.Add("R");
            Assert.AreEqual("None,All,R", Names(follow.Items));

            source.RemoveAt(0);
            Assert.AreEqual(0, follow.Items.Count);
        }

        [TestMethod]
        public void ApplySourceChange_IndexesCountPastTheChoicesBeforeTheItems ()
        {
            var host = ChoicesHost();
            host.AllPlacement = eToggleStripChoicePlacement.Last;
            var source = new ObservableCollection<string> { "R", "G" };
            using SourceFollower follow = Follow(host, source);

            source.Insert(0, "Y");
            source.Add("B");
            source.Move(0, 2);
            source.RemoveAt(1);

            Assert.AreEqual("None,R,Y,B,All", Names(follow.Items));
            CollectionAssert.AreEqual(source.ToList(), follow.Items.ValueItems.Select(item => item.Data).ToList());
        }

        [TestMethod]
        public void ApplySourceChange_AddingAnItem_WhileAllIsLit_KeepsWhatWasSelected ()
        {
            var host = ChoicesHost();
            var source = new ObservableCollection<string> { "R", "G" };
            using SourceFollower follow = Follow(host, source);
            follow.Items.AllChoice!.IsSelected = true;

            source.Add("B");

            CollectionAssert.AreEqual(new[] { "R", "G" }, LitNames(follow.Items), "Not every item is selected now, so All goes out");
            CollectionAssert.AreEqual(new[] { "R", "G" }, follow.Items.CaptureSelection());
        }

        [TestMethod]
        public void ApplySourceChange_RemovingTheOnlyItemNotSelected_LightsAll ()
        {
            var host = ChoicesHost();
            var source = new ObservableCollection<string> { "R", "G", "B" };
            using SourceFollower follow = Follow(host, source);
            follow.Items.SelectOnly(new[] { "R", "B" });

            source.Remove("G");

            CollectionAssert.AreEqual(new[] { "All", "R", "B" }, LitNames(follow.Items));
        }

        [TestMethod]
        public void RefreshChoices_KeepsTheSelection_AsTheChoicesComeAndGo ()
        {
            var host = new TestHost { AllowMultiSelect = true, AllowNoSelection = true };
            ToggleStripItemCollection items = Make(host, "R", "G");
            items.SelectOnly(new[] { "R", "G" });
            host.Changes.Clear();

            host.AddAll = true;
            items.RefreshChoices();
            CollectionAssert.AreEqual(new[] { "All", "R", "G" }, LitNames(items));

            host.AddAll = false;
            items.RefreshChoices();
            CollectionAssert.AreEqual(new[] { "R", "G" }, LitNames(items));
            Assert.AreEqual(0, host.Changes.Count, "Showing the same selection another way is no change");
        }

        [TestMethod]
        public void AnAddedChoice_IsNamedByItsLabel_NeverThePath ()
        {
            var host = ChoicesHost();
            host.DisplayPropertyPath = nameof(Named.Label);
            host.NoneLabel = "Plain";
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(new object[] { new Named("first") }, previousSelection: null);

            Assert.AreEqual("Plain", items.NoneChoice!.Name);
            Assert.IsTrue(items.NoneChoice.IsAddedChoice);
            Assert.AreEqual("first", items.ValueItems.Single().Name);
        }

        // ===========[ Helper Methods ]===================================
        // A multi-select strip that can be left empty, adding None and All before its items
        private static TestHost ChoicesHost () => new TestHost { AllowMultiSelect = true, AllowNoSelection = true, AddNone = true, AddAll = true };

        private static ToggleStripItem Item (ToggleStripItemCollection items, string data) => items.First(item => Equals(item.Data, data));

        private static string[] LitNames (ToggleStripItemCollection items) => items.Where(item => item.IsSelected).Select(item => item.Name!).ToArray();

        private static string Names (ToggleStripItemCollection items) => string.Join(",", items.Select(item => item.Name));

        private static ToggleStripItemCollection Make (TestHost host, params string[] data)
        {
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(data, previousSelection: null);
            return items;
        }

        // Kept out of line so no local in the caller holds the items.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference FollowAndAbandon (ObservableCollection<object> list)
        {
            ToggleStripItemCollection items = Make(new TestHost { AllowMultiSelect = true }, "A", "B");
            items.FollowSelectionList(list);
            return new WeakReference(items);
        }

        // The usual refresh of an observable source: cleared, then filled again one item at a time
        private static void Refill (ObservableCollection<string> source, params string[] data)
        {
            source.Clear();
            foreach (string item in data)
            {
                source.Add(item);
            }
        }

        // What a two way binding to the strip's selected item would have written, in order
        private static List<object?> SelectedItemsReported (TestHost host) => host.Changes.Select(change => change.SelectedItem).ToList();

        // Items that follow an observable source, the way a strip wires its ItemsSource, until the follower is disposed.
        private static SourceFollower Follow (TestHost host, ObservableCollection<string> source)
        {
            var items = new ToggleStripItemCollection(host);
            items.ResetFromSource(source, previousSelection: null);
            return new SourceFollower(source, items);
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class SourceFollower : IDisposable
        {
            private readonly ObservableCollection<string> m_source;

            public SourceFollower (ObservableCollection<string> source, ToggleStripItemCollection items)
            {
                m_source = source;
                this.Items = items;
                m_source.CollectionChanged += this.OnSourceChanged;
            }

            public ToggleStripItemCollection Items { get; }

            public void Dispose () => m_source.CollectionChanged -= this.OnSourceChanged;

            private void OnSourceChanged (object? sender, NotifyCollectionChangedEventArgs e) => this.Items.ApplySourceChange(e);
        }

        private sealed class TestHost : IToggleStripHost
        {
            public bool AllowMultiSelect { get; set; }

            public bool AllowNoSelection { get; set; }

            public string? DisplayPropertyPath { get; set; }

            public Func<object, string?>? ItemNameSelector { get; set; }

            public bool AddNone { get; set; }

            public bool AddAll { get; set; }

            public string NoneLabel { get; set; } = IToggleStripHost.kDefaultNoneLabel;

            public string AllLabel { get; set; } = IToggleStripHost.kDefaultAllLabel;

            public eToggleStripChoicePlacement NonePlacement { get; set; }

            public eToggleStripChoicePlacement AllPlacement { get; set; }

            public List<ToggleStripSelectionChange> Changes { get; } = new List<ToggleStripSelectionChange>();

            public void OnSelectionChanged (ToggleStripSelectionChange change) => this.Changes.Add(change);
        }

        private sealed class Named
        {
            public Named (string label)
            {
                this.Label = label;
            }

            public string Label { get; }

            public override string ToString () => $"Named {this.Label}";
        }
    }
}
