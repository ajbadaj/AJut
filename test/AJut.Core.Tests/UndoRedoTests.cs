namespace AJut.Core.UnitTests
{
    using AJut.MathUtilities;
    using AJut.UndoRedo;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Linq;

    [TestClass]
    public class UndoRedoTests
    {
        [TestMethod]
        public void UndoRedo_ProofOfConcept_SmokeTest ()
        {
            var manager = new UndoRedoManager();

            int value = 3;

            Assert.IsFalse(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
            Assert.AreEqual(0, manager.UndoStack.Count);
            Assert.AreEqual(0, manager.RedoStack.Count);
            manager.ExecuteAction(new LambdaUndoableAction("Multiply x2", () => value *= 2, () => value /= 2, "MATH"));
            Assert.AreEqual(6, value);
            Assert.IsTrue(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
            Assert.AreEqual(1, manager.UndoStack.Count);
            Assert.AreEqual(0, manager.RedoStack.Count);

            manager.ExecuteAction(new LambdaUndoableAction("Multiply x4", () => value *= 4, () => value /= 4, "MATH"));
            Assert.AreEqual(24, value);
            Assert.IsTrue(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
            Assert.AreEqual(2, manager.UndoStack.Count);
            Assert.AreEqual(0, manager.RedoStack.Count);

            Assert.IsTrue(manager.Undo());
            Assert.AreEqual(6, value);
            Assert.IsTrue(manager.AnyUndos);
            Assert.IsTrue(manager.AnyRedos);
            Assert.AreEqual(1, manager.UndoStack.Count);
            Assert.AreEqual(1, manager.RedoStack.Count);

            Assert.IsTrue(manager.Undo());
            Assert.AreEqual(3, value);
            Assert.IsFalse(manager.AnyUndos);
            Assert.IsTrue(manager.AnyRedos);
            Assert.AreEqual(0, manager.UndoStack.Count);
            Assert.AreEqual(2, manager.RedoStack.Count);

            Assert.IsTrue(manager.Redo());
            Assert.AreEqual(6, value);
            Assert.IsTrue(manager.AnyUndos);
            Assert.IsTrue(manager.AnyRedos);
            Assert.AreEqual(1, manager.UndoStack.Count);
            Assert.AreEqual(1, manager.RedoStack.Count);
        }

        [TestMethod]
        public void UndoRedo_GroupTest ()
        {
            var manager = new UndoRedoManager();

            int value = 9;

            var groupAction = new UndoableGroupAction("Lots of math", "MATH");
            groupAction.Add(new LambdaUndoableAction("Add 3", () => value += 3, () => value -= 3));
            groupAction.Add(new LambdaUndoableAction("Div 2", () => value /= 2, () => value *= 2));


            Assert.IsFalse(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
            Assert.AreEqual(0, manager.UndoStack.Count);
            Assert.AreEqual(0, manager.RedoStack.Count);

            manager.ExecuteAction(groupAction);
            Assert.AreEqual(6, value);
            Assert.IsTrue(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
            Assert.AreEqual(1, manager.UndoStack.Count);
            Assert.AreEqual(0, manager.RedoStack.Count);

            Assert.IsTrue(manager.Undo());
            Assert.AreEqual(9, value);
            Assert.IsFalse(manager.AnyUndos);
            Assert.IsTrue(manager.AnyRedos);
            Assert.AreEqual(0, manager.UndoStack.Count);
            Assert.AreEqual(1, manager.RedoStack.Count);

            Assert.IsTrue(manager.Redo());
            Assert.AreEqual(6, value);
            Assert.IsTrue(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
            Assert.AreEqual(1, manager.UndoStack.Count);
            Assert.AreEqual(0, manager.RedoStack.Count);
        }


        [TestMethod]
        public void UndoRedo_SubstackTest ()
        {
            var undoredo = new UndoRedoManager();

            int value = 9;

            //manager.StartCaptureGroup();
            var substackId = undoredo.CreateSubsidiaryStack();
            UndoRedoManager undoredoSubstack = undoredo.GetSubstack(substackId);
            undoredo.ExecuteAction(substackId, new LambdaUndoableAction("Add 3", () => value += 3, () => value -= 3));
            undoredo.ExecuteAction(substackId, new LambdaUndoableAction("Div 2", () => value /= 2, () => value *= 2));
            Assert.AreEqual(6, value);

            // main stack
            Assert.IsFalse(undoredo.AnyUndos);
            Assert.IsFalse(undoredo.AnyRedos);
            Assert.AreEqual(0, undoredo.UndoStack.Count);
            Assert.AreEqual(0, undoredo.RedoStack.Count);

            // substack
            Assert.IsTrue(undoredoSubstack.AnyUndos);
            Assert.AreEqual(2, undoredoSubstack.UndoStack.Count);

            undoredo.CommitSubstack(substackId, "Lots of math", "MATH");

            // main stack
            Assert.IsTrue(undoredo.AnyUndos);
            Assert.IsFalse(undoredo.AnyRedos);
            Assert.AreEqual(1, undoredo.UndoStack.Count);
            Assert.AreEqual(0, undoredo.RedoStack.Count);

            // Undo the whole substack
            Assert.IsTrue(undoredo.Undo());
            Assert.AreEqual(9, value);
            Assert.IsFalse(undoredo.AnyUndos);
            Assert.IsTrue(undoredo.AnyRedos);
            Assert.AreEqual(0, undoredo.UndoStack.Count);
            Assert.AreEqual(1, undoredo.RedoStack.Count);

            Assert.IsTrue(undoredo.Redo());
            Assert.AreEqual(6, value);
            Assert.IsTrue(undoredo.AnyUndos);
            Assert.IsFalse(undoredo.AnyRedos);
            Assert.AreEqual(1, undoredo.UndoStack.Count);
            Assert.AreEqual(0, undoredo.RedoStack.Count);
        }

        [TestMethod]
        public void UndoRedo_GroupTest_EmptyGroupsAreNotAdded ()
        {
            var manager = new UndoRedoManager();
            manager.ExecuteAction(new UndoableGroupAction("w/e"));
            Assert.IsFalse(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);

            manager.AddAction(new UndoableGroupAction("w/e"));
            Assert.IsFalse(manager.AnyUndos);
            Assert.IsFalse(manager.AnyRedos);
        }

        [TestMethod]
        public void UndoRedo_GroupTest_SingleGroupItemCollapses ()
        {
            var undoredo = new UndoRedoManager();

            var group = new UndoableGroupAction("w/e");
            group.Add(new LambdaUndoableAction("Nothing", () => { }, () => { }));
            undoredo.ExecuteAction(group);
            Assert.IsTrue(undoredo.AnyUndos);
            Assert.AreEqual(1, undoredo.UndoStack.Count);
            Assert.AreEqual("Nothing", undoredo.UndoStack.First().DisplayName);
        }

        [TestMethod]
        public void UndoRedo_SubstackOverride_BasicUsage ()
        {
            var undoRedo = new UndoRedoManager();
            int mathTarget = 10;

            // Stock the current undo/redo with an undoable
            undoRedo.ExecuteAction(new LambdaUndoableAction("SimpleMath", () => mathTarget += 5, () => mathTarget -= 5));
            Assert.AreEqual(15, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);

            // Create the substack and set it as the override
            UndoRedoManager.SubstackOverride overrideSubstack = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            Assert.IsNotNull(overrideSubstack);
            Assert.IsTrue(overrideSubstack.IsActive);

            // Perform some simple undoable actions (should apply to the substack, not the main stack)
            undoRedo.ExecuteAction(new LambdaUndoableAction("SimpleMath", () => mathTarget += 7, () => mathTarget -= 7));
            Assert.AreEqual(22, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.AreEqual(1, undoRedo.GetSubstack(overrideSubstack.Id).UndoStack.Count);
            Assert.AreEqual(0, undoRedo.GetSubstack(overrideSubstack.Id).RedoStack.Count);

            undoRedo.ExecuteAction(new LambdaUndoableAction("SimpleMath", () => mathTarget += 10, () => mathTarget -= 10));
            Assert.AreEqual(32, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.AreEqual(2, undoRedo.GetSubstack(overrideSubstack.Id).UndoStack.Count);
            Assert.AreEqual(0, undoRedo.GetSubstack(overrideSubstack.Id).RedoStack.Count);

            // Undo, this should undo something done on the substack - not on the main stack!
            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(22, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.AreEqual(1, undoRedo.GetSubstack(overrideSubstack.Id).UndoStack.Count);
            Assert.AreEqual(1, undoRedo.GetSubstack(overrideSubstack.Id).RedoStack.Count);

            // Redo, this should redo something done on the substack - not on the main stack!
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(32, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.AreEqual(2, undoRedo.GetSubstack(overrideSubstack.Id).UndoStack.Count);
            Assert.AreEqual(0, undoRedo.GetSubstack(overrideSubstack.Id).RedoStack.Count);

            // Commit the substack, this should now add the second entry to the main stack as a grouped entry
            Assert.IsTrue(overrideSubstack.CommitAndEndOverride("Grouped Math"));
            Assert.AreEqual(32, mathTarget);
            Assert.AreEqual(2, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);

            // Undo should now undo the group entry
            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(15, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(1, undoRedo.RedoStack.Count);

            // Undo should now undo the first entry that was made directly to the main stack
            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(10, mathTarget);
            Assert.AreEqual(0, undoRedo.UndoStack.Count);
            Assert.AreEqual(2, undoRedo.RedoStack.Count);
            Assert.IsFalse(undoRedo.Undo());

            // Redo should now put the main stack to how it started with the first entry
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(15, mathTarget);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(1, undoRedo.RedoStack.Count);

            // Redo should now apply the group that represents the comitted substack
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(32, mathTarget);
            Assert.AreEqual(2, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.IsFalse(undoRedo.Redo());
        }

        [TestMethod]
        public void UndoRedo_ClearUndos_WithNoRedos_RaisesAnyUndosChange ()
        {
            var undoRedo = new UndoRedoManager();
            undoRedo.AddAction(new LambdaUndoableAction("Nothing", () => { }, () => { }));
            Assert.IsFalse(undoRedo.AnyRedos);

            var recorder = new PropertyChangeRecorder();
            undoRedo.PropertyChanged += recorder.OnPropertyChanged;
            undoRedo.ClearUndos();
            undoRedo.PropertyChanged -= recorder.OnPropertyChanged;

            Assert.IsFalse(undoRedo.AnyUndos);
            CollectionAssert.Contains(recorder.PropertyNames, nameof(UndoRedoManager.AnyUndos));
        }

        [TestMethod]
        public void UndoRedo_Redo_OfLastRedoOntoEmptyUndoStack_RaisesAnyRedosChange ()
        {
            var undoRedo = new UndoRedoManager();
            undoRedo.AddAction(new LambdaUndoableAction("Nothing", () => { }, () => { }));
            Assert.IsTrue(undoRedo.Undo());

            var recorder = new PropertyChangeRecorder();
            undoRedo.PropertyChanged += recorder.OnPropertyChanged;
            Assert.IsTrue(undoRedo.Redo());
            undoRedo.PropertyChanged -= recorder.OnPropertyChanged;

            Assert.IsFalse(undoRedo.AnyRedos);
            CollectionAssert.Contains(recorder.PropertyNames, nameof(UndoRedoManager.AnyUndos));
            CollectionAssert.Contains(recorder.PropertyNames, nameof(UndoRedoManager.AnyRedos));
        }

        [TestMethod]
        public void UndoRedo_CommitSubstack_OfOverridingSubstack_RoutesUndoBackToMainStack ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;

            UndoRedoManager.SubstackOverride substackOverride = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5));

            // Committed by id on the manager, rather than through the override
            Assert.IsTrue(undoRedo.CommitSubstack(substackOverride.Id, "Batch"));
            Assert.IsFalse(substackOverride.IsActive);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);

            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(10, value);
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(15, value);
        }

        [TestMethod]
        public void UndoRedo_Undo_WhenTheActionThrows_KeepsItOnTheUndoStack ()
        {
            var undoRedo = new UndoRedoManager();
            var failing = new LambdaUndoableAction(
                "Fails to undo",
                () => { },
                () => throw new InvalidOperationException("undo failed")
            );
            undoRedo.AddAction(failing);

            Assert.ThrowsExactly<InvalidOperationException>(() => undoRedo.Undo());

            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreSame(failing, undoRedo.UndoStack[0]);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.IsTrue(undoRedo.AnyUndos);
        }

        [TestMethod]
        public void UndoRedo_Redo_WhenTheActionThrows_KeepsItOnTheRedoStack ()
        {
            var undoRedo = new UndoRedoManager();
            bool failRedo = false;
            var failing = new LambdaUndoableAction(
                "Fails to redo",
                () =>
                {
                    if (failRedo)
                    {
                        throw new InvalidOperationException("redo failed");
                    }
                },
                () => { }
            );

            undoRedo.ExecuteAction(failing);
            Assert.IsTrue(undoRedo.Undo());
            failRedo = true;

            Assert.ThrowsExactly<InvalidOperationException>(() => undoRedo.Redo());

            Assert.AreEqual(0, undoRedo.UndoStack.Count);
            Assert.AreEqual(1, undoRedo.RedoStack.Count);
            Assert.AreSame(failing, undoRedo.RedoStack[0]);
            Assert.IsTrue(undoRedo.AnyRedos);
        }

        [TestMethod]
        public void UndoRedo_AddAction_ThroughTheParent_FollowsASubstacksOwnOverride ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;

            UndoRedoManager.SubstackOverride outer = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            UndoRedoManager outerSubstack = undoRedo.GetSubstack(outer.Id);
            UndoRedoManager.SubstackOverride inner = outerSubstack.OverrideUndoRedoCallsToUseNewSubstack();

            // Undo through the parent already follows the substack's own override, so adding must too
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5));
            Assert.AreEqual(1, outerSubstack.GetSubstack(inner.Id).UndoStack.Count);
            Assert.AreEqual(0, outerSubstack.UndoStack.Count);

            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(10, value);
        }

        [TestMethod]
        public void UndoRedo_HistoryCountLimit_DropsAndReleasesTheOldestUndo ()
        {
            var undoRedo = new UndoRedoManager { HistoryCountLimit = 2 };
            var first = new TrackedAction("First");
            var second = new TrackedAction("Second");
            var third = new TrackedAction("Third");

            undoRedo.AddAction(first);
            undoRedo.AddAction(second);
            undoRedo.AddAction(third);

            CollectionAssert.AreEqual(new[] { third, second }, undoRedo.UndoStack.ToList());
            Assert.AreEqual(1, first.ReleaseCount);
            Assert.AreEqual(0, second.ReleaseCount);
            Assert.AreEqual(0, third.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_HistoryMemoryLimit_DropsOldestUntilWithin_AndKeepsTheNewestEvenWhenItAloneIsOver ()
        {
            var undoRedo = new UndoRedoManager { HistoryMemoryLimit = 100 };
            var a = new TrackedAction("A", 40);
            var b = new TrackedAction("B", 40);
            var c = new TrackedAction("C", 40);
            var huge = new TrackedAction("Huge", 500);

            undoRedo.AddAction(a);
            undoRedo.AddAction(b);
            Assert.AreEqual(80, undoRedo.ApproximateHistoryMemorySize);

            undoRedo.AddAction(c);
            CollectionAssert.AreEqual(new[] { c, b }, undoRedo.UndoStack.ToList());
            Assert.AreEqual(80, undoRedo.ApproximateHistoryMemorySize);
            Assert.AreEqual(1, a.ReleaseCount);

            undoRedo.AddAction(huge);
            CollectionAssert.AreEqual(new[] { huge }, undoRedo.UndoStack.ToList());
            Assert.AreEqual(500, undoRedo.ApproximateHistoryMemorySize);
            Assert.AreEqual(1, b.ReleaseCount);
            Assert.AreEqual(1, c.ReleaseCount);
            Assert.AreEqual(0, huge.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_LoweringALimit_TrimsRightAway_OldestUndosThenFarthestRedos ()
        {
            var undoRedo = new UndoRedoManager();
            var a = new TrackedAction("A");
            var b = new TrackedAction("B");
            var c = new TrackedAction("C");
            var d = new TrackedAction("D");
            undoRedo.AddAction(a);
            undoRedo.AddAction(b);
            undoRedo.AddAction(c);
            undoRedo.AddAction(d);
            Assert.IsTrue(undoRedo.Undo());
            Assert.IsTrue(undoRedo.Undo());

            // Undos: B, A; Redos: C, D
            undoRedo.HistoryCountLimit = 3;
            CollectionAssert.AreEqual(new[] { b }, undoRedo.UndoStack.ToList());
            CollectionAssert.AreEqual(new[] { c, d }, undoRedo.RedoStack.ToList());
            Assert.AreEqual(1, a.ReleaseCount);

            undoRedo.HistoryCountLimit = 1;
            CollectionAssert.AreEqual(new[] { b }, undoRedo.UndoStack.ToList());
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.AreEqual(1, c.ReleaseCount);
            Assert.AreEqual(1, d.ReleaseCount);
            Assert.AreEqual(0, b.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_UndoAndRedo_NeverTrim ()
        {
            var undoRedo = new UndoRedoManager { HistoryCountLimit = 2 };
            var a = new TrackedAction("A");
            var b = new TrackedAction("B");
            undoRedo.AddAction(a);
            undoRedo.AddAction(b);

            Assert.IsTrue(undoRedo.Undo());
            Assert.IsTrue(undoRedo.Undo());
            Assert.IsTrue(undoRedo.Redo());

            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(1, undoRedo.RedoStack.Count);
            Assert.AreEqual(0, a.ReleaseCount);
            Assert.AreEqual(0, b.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_AddAction_ReleasesTheRedosItDiscards ()
        {
            var undoRedo = new UndoRedoManager();
            var undone = new TrackedAction("Undone", 30);
            undoRedo.AddAction(undone);
            Assert.IsTrue(undoRedo.Undo());

            undoRedo.AddAction(new TrackedAction("New future", 5));

            Assert.AreEqual(1, undone.ReleaseCount);
            Assert.AreEqual(0, undoRedo.RedoStack.Count);
            Assert.AreEqual(5, undoRedo.ApproximateHistoryMemorySize);
        }

        [TestMethod]
        public void UndoRedo_Clear_ReleasesEverything_EvenWithNoLimits ()
        {
            var undoRedo = new UndoRedoManager();
            var stillDone = new TrackedAction("Still done", 10);
            var undone = new TrackedAction("Undone", 20);
            undoRedo.AddAction(stillDone);
            undoRedo.AddAction(undone);
            Assert.IsTrue(undoRedo.Undo());

            undoRedo.Clear();

            Assert.AreEqual(1, stillDone.ReleaseCount);
            Assert.AreEqual(1, undone.ReleaseCount);
            Assert.AreEqual(0, undoRedo.ApproximateHistoryMemorySize);
        }

        [TestMethod]
        public void UndoRedo_ASizeThatChangesAfterAdding_DoesNotThrowOffTheTotal ()
        {
            var undoRedo = new UndoRedoManager();
            var growing = new TrackedAction("Growing", 10);
            undoRedo.AddAction(growing);

            growing.Size = 1000;
            Assert.AreEqual(10, undoRedo.ApproximateHistoryMemorySize);

            undoRedo.ClearUndos();
            Assert.AreEqual(0, undoRedo.ApproximateHistoryMemorySize);
        }

        [TestMethod]
        public void UndoRedo_GroupAction_SizeIsItsChildrenSummed_AndReleasingItReleasesThem ()
        {
            var undoRedo = new UndoRedoManager { HistoryCountLimit = 1 };
            var childA = new TrackedAction("Child A", 15);
            var childB = new TrackedAction("Child B", 25);
            var group = new UndoableGroupAction("Group");
            group.Add(childA);
            group.Add(childB);

            undoRedo.AddAction(group);
            Assert.AreEqual(40, undoRedo.ApproximateHistoryMemorySize);

            undoRedo.AddAction(new TrackedAction("Next"));
            Assert.AreEqual(1, childA.ReleaseCount);
            Assert.AreEqual(1, childB.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_AnOpenBatch_CountsTowardTheMemoryLimit_AndTrimsOlderHistoryButNeverItself ()
        {
            var undoRedo = new UndoRedoManager { HistoryMemoryLimit = 100 };
            var older = new TrackedAction("Older", 30);
            var old = new TrackedAction("Old", 30);
            undoRedo.AddAction(older);
            undoRedo.AddAction(old);

            UndoRedoManager.SubstackOverride batch = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            var step1 = new TrackedAction("Step 1", 50);
            var step2 = new TrackedAction("Step 2", 50);
            var step3 = new TrackedAction("Step 3", 50);

            undoRedo.AddAction(step1);
            Assert.AreEqual(1, older.ReleaseCount);
            Assert.AreEqual(0, old.ReleaseCount);
            Assert.AreEqual(80, undoRedo.ApproximateHistoryMemorySize);

            // The newest committed undo stays, and nothing in the open batch is dropped, so the history sits over the limit
            undoRedo.AddAction(step2);
            undoRedo.AddAction(step3);
            Assert.AreEqual(0, old.ReleaseCount);
            Assert.AreEqual(180, undoRedo.ApproximateHistoryMemorySize);
            Assert.AreEqual(3, undoRedo.GetSubstack(batch.Id).UndoStack.Count);

            // Once committed, the batch is the newest entry, and the older history makes room for it
            Assert.IsTrue(batch.CommitAndEndOverride("Batch"));
            Assert.AreEqual(1, old.ReleaseCount);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(150, undoRedo.ApproximateHistoryMemorySize);
            Assert.AreEqual(0, step1.ReleaseCount + step2.ReleaseCount + step3.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_HistoryCountLimit_DoesNotCountAnOpenBatchsEntries ()
        {
            var undoRedo = new UndoRedoManager { HistoryCountLimit = 2 };
            var a = new TrackedAction("A");
            undoRedo.AddAction(a);

            UndoRedoManager.SubstackOverride batch = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            undoRedo.AddAction(new TrackedAction("Step 1"));
            undoRedo.AddAction(new TrackedAction("Step 2"));
            undoRedo.AddAction(new TrackedAction("Step 3"));
            Assert.AreEqual(0, a.ReleaseCount);

            Assert.IsTrue(batch.CommitAndEndOverride("Batch"));
            Assert.AreEqual(2, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, a.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_CommittingABatch_ReleasesTheStepsUndoneWithinIt ()
        {
            var undoRedo = new UndoRedoManager();
            UndoRedoManager.SubstackOverride batch = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            var kept = new TrackedAction("Kept", 10);
            var undone = new TrackedAction("Undone", 20);
            undoRedo.AddAction(kept);
            undoRedo.AddAction(undone);
            Assert.IsTrue(undoRedo.Undo());

            Assert.IsTrue(batch.CommitAndEndOverride("Batch"));

            Assert.AreEqual(1, undone.ReleaseCount);
            Assert.AreEqual(0, kept.ReleaseCount);
            Assert.AreEqual(10, undoRedo.ApproximateHistoryMemorySize);
        }

        [TestMethod]
        public void UndoRedo_SettingLimitsOnASubstack_Throws ()
        {
            var undoRedo = new UndoRedoManager();
            UndoRedoManager substack = undoRedo.GetSubstack(undoRedo.CreateSubsidiaryStack());

            Assert.ThrowsExactly<InvalidOperationException>(() => substack.HistoryCountLimit = 5);
            Assert.ThrowsExactly<InvalidOperationException>(() => substack.HistoryMemoryLimit = 5);
        }

        [TestMethod]
        public void UndoRedo_ANegativeLimit_Throws ()
        {
            var undoRedo = new UndoRedoManager();
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => undoRedo.HistoryCountLimit = -1);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => undoRedo.HistoryMemoryLimit = -1);
        }

        [TestMethod]
        public void UndoRedo_ApproximateHistoryMemorySize_RaisesWhenItChanges ()
        {
            var undoRedo = new UndoRedoManager();
            var recorder = new PropertyChangeRecorder();
            undoRedo.PropertyChanged += recorder.OnPropertyChanged;
            undoRedo.AddAction(new TrackedAction("Sized", 10));
            undoRedo.PropertyChanged -= recorder.OnPropertyChanged;

            CollectionAssert.Contains(recorder.PropertyNames, nameof(UndoRedoManager.ApproximateHistoryMemorySize));
        }

        [TestMethod]
        public void UndoRedo_LambdaUndoableAction_RunsItsReleaseOnce ()
        {
            int releases = 0;
            var action = new LambdaUndoableAction(
                "Sized",
                () => { },
                () => { },
                typing: null,
                approximateMemorySize: 64,
                release: () => ++releases
            );
            Assert.AreEqual(64, action.ApproximateMemorySize);

            action.Dispose();
            action.Dispose();
            Assert.AreEqual(1, releases);
        }

        [TestMethod]
        public void UndoRedo_LambdaUndoableAction_FourArgumentForm_StillSetsTheTyping ()
        {
            const int kTyping = 7;
            var action = new LambdaUndoableAction("Typed", () => { }, () => { }, kTyping);

            Assert.AreEqual(kTyping, action.DisplayTyping);
            Assert.AreEqual(0, action.ApproximateMemorySize);
        }

        [TestMethod]
        public void UndoRedo_DisposingAnUncommittedOverride_RollsTheBatchBack ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;
            int releases = 0;
            void CountRelease () => ++releases;

            using (UndoRedoManager.SubstackOverride batch = undoRedo.OverrideUndoRedoCallsToUseNewSubstack())
            {
                undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5, null, 0, CountRelease));
                undoRedo.ExecuteAction(new LambdaUndoableAction("Double", () => value *= 2, () => value /= 2, null, 0, CountRelease));
                Assert.AreEqual(30, value);
            }

            Assert.AreEqual(10, value);
            Assert.AreEqual(2, releases);
            Assert.IsFalse(undoRedo.AnyUndos);

            // The routing ended, so calls reach the manager again
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 1", () => value += 1, () => value -= 1));
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
        }

        [TestMethod]
        public void UndoRedo_DisposingACommittedOverride_DoesNothing ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;
            var step = new TrackedAction("Step");

            using (UndoRedoManager.SubstackOverride batch = undoRedo.OverrideUndoRedoCallsToUseNewSubstack())
            {
                undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5));
                undoRedo.AddAction(step);
                Assert.IsTrue(batch.CommitAndEndOverride("Batch"));
            }

            Assert.AreEqual(15, value);
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(0, step.ReleaseCount);
        }

        [TestMethod]
        public void UndoRedo_DisposingAnOverrideOfAnExistingSubstack_OnlyEndsTheRouting ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;
            Guid substackId = undoRedo.CreateSubsidiaryStack();

            UndoRedoManager.SubstackOverride routing = undoRedo.OverrideUndoRedoCallsToUse(substackId);
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5));
            routing.Dispose();

            Assert.IsFalse(routing.IsActive);
            Assert.AreEqual(15, value);
            Assert.AreEqual(1, undoRedo.GetSubstack(substackId).UndoStack.Count);
        }

        [TestMethod]
        public void UndoRedo_NestedOverrides_TheInnerBatchCommitsIntoTheOuter ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;

            UndoRedoManager.SubstackOverride outer = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5));

            UndoRedoManager.SubstackOverride inner = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            Assert.IsTrue(inner.IsActive);
            undoRedo.ExecuteAction(new LambdaUndoableAction("Double", () => value *= 2, () => value /= 2));
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 1", () => value += 1, () => value -= 1));
            Assert.AreEqual(31, value);

            Assert.IsTrue(inner.CommitAndEndOverride("Inner"));
            Assert.AreEqual(2, undoRedo.GetSubstack(outer.Id).UndoStack.Count);

            Assert.IsTrue(outer.CommitAndEndOverride("Outer"));
            Assert.AreEqual(1, undoRedo.UndoStack.Count);

            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(10, value);
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(31, value);
        }

        [TestMethod]
        public void UndoRedo_NestedOverrides_DisposingTheOuterRollsBackTheOpenInnerToo ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;

            UndoRedoManager.SubstackOverride outer = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            undoRedo.ExecuteAction(new LambdaUndoableAction("Add 5", () => value += 5, () => value -= 5));
            undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            undoRedo.ExecuteAction(new LambdaUndoableAction("Double", () => value *= 2, () => value /= 2));
            Assert.AreEqual(30, value);

            outer.Dispose();

            Assert.AreEqual(10, value);
            Assert.IsFalse(undoRedo.AnyUndos);
            Assert.AreEqual(0, undoRedo.ApproximateHistoryMemorySize);
        }

        [TestMethod]
        public void UndoRedo_DiscardSubstack_UndoesAndReleasesWhatItHeld ()
        {
            var undoRedo = new UndoRedoManager();
            int value = 10;
            int releases = 0;
            Guid substackId = undoRedo.CreateSubsidiaryStack();
            var addFive = new LambdaUndoableAction(
                "Add 5",
                () => value += 5,
                () => value -= 5,
                typing: null,
                approximateMemorySize: 8,
                release: () => ++releases
            );
            undoRedo.ExecuteAction(substackId, addFive);
            Assert.AreEqual(8, undoRedo.ApproximateHistoryMemorySize);

            Assert.IsTrue(undoRedo.DiscardSubstack(substackId));

            Assert.AreEqual(10, value);
            Assert.AreEqual(1, releases);
            Assert.IsNull(undoRedo.GetSubstack(substackId));
            Assert.AreEqual(0, undoRedo.ApproximateHistoryMemorySize);
            Assert.IsFalse(undoRedo.DiscardSubstack(substackId));
        }

        [TestMethod]
        public void UndoRedo_KeepLast_KeepsTheFirstUndoAndTheLatestDo_ReleasingEachStepInBetween ()
        {
            var undoRedo = new UndoRedoManager();
            int position = 0;
            var released = new List<int>();

            UndoRedoManager.SubstackOverride drag = undoRedo.OverrideUndoRedoCallsToUseNewSubstack(eSubstackRetention.KeepLast);
            for (int frame = 1; frame <= 5; ++frame)
            {
                int previous = position;
                int next = frame * 10;
                int capturedFrame = frame;
                undoRedo.ExecuteAction(new LambdaUndoableAction(
                    "Move",
                    () => position = next,
                    () => position = previous,
                    typing: null,
                    approximateMemorySize: 100,
                    release: () => released.Add(capturedFrame)
                ));
            }

            // The first frame and the latest are held; frames 2 to 4 were released as each was replaced
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, released);
            Assert.AreEqual(200, undoRedo.ApproximateHistoryMemorySize);

            Assert.IsTrue(drag.CommitAndEndOverride("Move node"));
            Assert.AreEqual(1, undoRedo.UndoStack.Count);
            Assert.AreEqual(50, position);

            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(0, position);
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(50, position);
        }

        [TestMethod]
        public void UndoRedo_KeepLast_UndoMidBatch_GoesBackToTheStart_AndANewStepStartsTheBatchOver ()
        {
            var undoRedo = new UndoRedoManager();
            int position = 0;

            UndoRedoManager.SubstackOverride drag = undoRedo.OverrideUndoRedoCallsToUseNewSubstack(eSubstackRetention.KeepLast);
            undoRedo.ExecuteAction(new LambdaUndoableAction("Move", () => position = 10, () => position = 0));
            undoRedo.ExecuteAction(new LambdaUndoableAction("Move", () => position = 20, () => position = 10));

            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(0, position);
            Assert.IsFalse(undoRedo.Undo());
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(20, position);
            Assert.IsTrue(undoRedo.Undo());

            undoRedo.ExecuteAction(new LambdaUndoableAction("Move", () => position = 5, () => position = 0));
            Assert.IsTrue(drag.CommitAndEndOverride("Move node"));

            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(0, position);
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(5, position);
        }

        [TestMethod]
        public void UndoRedo_KeepLast_TheCommittedEntryKeepsItsCommitName_WhereAPlainSingleStepBatchUnwraps ()
        {
            var undoRedo = new UndoRedoManager();
            int position = 0;

            UndoRedoManager.SubstackOverride drag = undoRedo.OverrideUndoRedoCallsToUseNewSubstack(eSubstackRetention.KeepLast);
            undoRedo.ExecuteAction(new LambdaUndoableAction("Move", () => position = 10, () => position = 0));
            undoRedo.ExecuteAction(new LambdaUndoableAction("Move", () => position = 20, () => position = 10));
            Assert.IsTrue(drag.CommitAndEndOverride("Move node"));
            Assert.AreEqual("Move node", undoRedo.UndoStack[0].DisplayName);

            UndoRedoManager.SubstackOverride singleStepDrag = undoRedo.OverrideUndoRedoCallsToUseNewSubstack(eSubstackRetention.KeepLast);
            undoRedo.ExecuteAction(new LambdaUndoableAction("Move", () => position = 30, () => position = 20));
            Assert.IsTrue(singleStepDrag.CommitAndEndOverride("Nudge node"));
            Assert.AreEqual("Nudge node", undoRedo.UndoStack[0].DisplayName);

            UndoRedoManager.SubstackOverride plain = undoRedo.OverrideUndoRedoCallsToUseNewSubstack();
            undoRedo.ExecuteAction(new LambdaUndoableAction("Rename", () => { }, () => { }));
            Assert.IsTrue(plain.CommitAndEndOverride("Rename node"));
            Assert.AreEqual("Rename", undoRedo.UndoStack[0].DisplayName);

            Assert.IsTrue(undoRedo.Undo());
            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(20, position);
            Assert.IsTrue(undoRedo.Undo());
            Assert.AreEqual(0, position);
            Assert.IsTrue(undoRedo.Redo());
            Assert.AreEqual(20, position);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// An action that does nothing, reports a size that can change, and counts its releases
        /// </summary>
        private sealed class TrackedAction : IUndoableAction, IDisposable
        {
            public TrackedAction (string name, long size = 0)
            {
                this.DisplayName = name;
                this.Size = size;
            }

            public string DisplayName { get; }
            public object DisplayTyping => null;
            public long Size { get; set; }
            public int ReleaseCount { get; private set; }

            public long ApproximateMemorySize => this.Size;

            public void Do () { }
            public void Undo () { }
            public void Dispose () => ++this.ReleaseCount;
        }

        private sealed class PropertyChangeRecorder
        {
            public List<string> PropertyNames { get; } = new List<string>();

            public void OnPropertyChanged (object sender, PropertyChangedEventArgs e)
            {
                this.PropertyNames.Add(e.PropertyName);
            }
        }
    }
}
