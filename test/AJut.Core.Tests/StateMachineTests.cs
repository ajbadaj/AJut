namespace AJut.Core.UnitTests
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Threading;
    using AJut.StateMachines;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class StateMachineTests
    {
        // ------ Transitions and settling
        [TestMethod]
        public void AnyState_IsCheckedBeforeTheStatesOwn_AndTheFirstAddedWins ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            State a = def.AddState("A");
            State b = def.AddState("B");
            State c = def.AddState("C");
            a.AddTransition(b, m => m.Get(go));
            def.AnyState.AddTransition(c, m => m.Get(go));
            def.AnyState.AddTransition(b, m => m.Get(go));

            var machine = new StateMachine(def);
            machine.Start();
            machine.Set(go, true);

            // In C, Any State's first passing transition enters C itself, so it moves nothing, and the settle rests there
            //  rather than going on to Any State's transition to B
            Assert.AreEqual(c, machine.CurrentState);
        }

        [TestMethod]
        public void ButtonLooks_AlwaysShowWhatTheCurrentFactsGive ()
        {
            var machine = new StateMachine(ButtonLooks.Definition);
            var recorder = new Recorder(machine);
            machine.Start();
            Assert.AreEqual(ButtonLooks.Normal, machine.CurrentState);

            SetFacts(machine, isEnabled: true, isPointerOver: true, isPressed: false);
            Assert.AreEqual(ButtonLooks.PointerOver, machine.CurrentState);

            SetFacts(machine, isEnabled: true, isPointerOver: true, isPressed: true);
            Assert.AreEqual(ButtonLooks.Pressed, machine.CurrentState);

            // Disabled while pressed, with the pointer gone: one re-read of the facts lands on Disabled, whatever was missed
            SetFacts(machine, isEnabled: false, isPointerOver: false, isPressed: false);
            Assert.AreEqual(ButtonLooks.Disabled, machine.CurrentState);

            SetFacts(machine, isEnabled: true, isPointerOver: false, isPressed: false);
            Assert.AreEqual(ButtonLooks.Normal, machine.CurrentState);

            CollectionAssert.AreEqual(
                new[]
                {
                    "changed: -> Normal",
                    "changed:Normal -> PointerOver",
                    "changed:PointerOver -> Pressed",
                    "changed:Pressed -> Disabled",
                    "changed:Disabled -> Normal",
                },
                recorder.Changes
            );
        }

        [TestMethod]
        public void Settle_TakesTransitionsUntilNoneLeftPass ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            State a = def.AddState("A");
            State b = def.AddState("B");
            State c = def.AddState("C");
            a.AddTransition(b, m => m.Get(go));
            b.AddTransition(c, m => m.Get(go));

            var machine = new StateMachine(def);
            machine.Start();
            machine.Set(go, true);

            Assert.AreEqual(c, machine.CurrentState);
        }

        [TestMethod]
        public void Settle_ThatNeverComesToRest_ThrowsNamingTheStatesItWentThrough ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            State ping = def.AddState("Ping");
            State pong = def.AddState("Pong");
            ping.AddTransition(pong, m => m.Get(go));
            pong.AddTransition(ping, m => m.Get(go));

            var machine = new StateMachine(def);
            machine.Start();

            InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(() => machine.Set(go, true));
            StringAssert.Contains(error.Message, "Pong -> Ping -> Pong");
        }

        [TestMethod]
        public void MaxStepsPerSettle_IsHowManyTransitionsOneSettleTakesBeforeItThrows ()
        {
            const int kChainLength = 40;

            // A chain of 40 transitions that all pass at once comes to rest at its end with a limit of 40, and throws one short
            StateMachine atTheLimit = BuildChain(kChainLength, kChainLength, out State last);
            atTheLimit.Start();
            Assert.AreEqual(last, atTheLimit.CurrentState);

            StateMachine oneShort = BuildChain(kChainLength, kChainLength - 1, out _);
            Assert.ThrowsExactly<InvalidOperationException>(() => oneShort.Start());
        }

        [TestMethod]
        public void Settle_ThatThrows_NamesTheLastStatesItWentThrough_InOrder ()
        {
            // 20 steps taken, then the 21st refused: the exception names the last 16 states entered, S5 to S20
            StateMachine longLimit = BuildChain(30, 20, out _);
            InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(() => longLimit.Start());
            StringAssert.EndsWith(
                error.Message,
                "It went through: ... -> S5 -> S6 -> S7 -> S8 -> S9 -> S10 -> S11 -> S12 -> S13 -> S14 -> S15 -> S16 -> S17 -> S18 -> S19 -> S20"
            );

            // A limit under 16 keeps the whole path
            StateMachine shortLimit = BuildChain(30, 3, out _);
            error = Assert.ThrowsExactly<InvalidOperationException>(() => shortLimit.Start());
            StringAssert.EndsWith(error.Message, "It went through: S1 -> S2 -> S3");
        }

        [TestMethod]
        public void BeginUpdate_GroupsWritesIntoOneSettleAtTheEndOfTheOutermostBlock ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> first = def.AddParameter("First", false);
            StateParameter<bool> second = def.AddParameter("Second", false);
            State rest = def.AddState("Rest");
            State firstOnly = def.AddState("FirstOnly");
            State both = def.AddState("Both");
            rest.AddTransition(firstOnly, m => m.Get(first) && !m.Get(second));
            rest.AddTransition(both, m => m.Get(first) && m.Get(second));

            var machine = new StateMachine(def);
            var recorder = new Recorder(machine);
            machine.Start();
            recorder.Clear();

            using (machine.BeginUpdate())
            {
                using (machine.BeginUpdate())
                {
                    machine.Set(first, true);
                }

                Assert.AreEqual(rest, machine.CurrentState, "Only the outermost block's end settles");
                machine.Set(second, true);
            }

            Assert.AreEqual(both, machine.CurrentState);
            CollectionAssert.AreEqual(
                new[] { "exit:Rest", "enter:Both" },
                recorder.Hooks,
                "One settle, which never saw First without Second"
            );
            CollectionAssert.AreEqual(new[] { "changed:Rest -> Both" }, recorder.Changes);
        }

        [TestMethod]
        public void Set_OfAnEqualValue_DoesNotSettle ()
        {
            var def = new StateMachineDefinition();
            StateParameter<int> level = def.AddParameter("Level", 3);
            State a = def.AddState("A");
            State b = def.AddState("B");
            int checks = 0;
            a.AddTransition(b, _CountedCheck);

            var machine = new StateMachine(def);
            machine.Start();
            int checksAfterStart = checks;

            machine.Set(level, 3);
            Assert.AreEqual(checksAfterStart, checks);

            machine.Set(level, 4);
            Assert.AreEqual(checksAfterStart + 1, checks);

            bool _CountedCheck (IStateMachineView m)
            {
                ++checks;
                return m.Get(level) > 10;
            }
        }

        [TestMethod]
        public void Parameters_HoldEverySupportedTypeExactly ()
        {
            var def = new StateMachineDefinition();
            StateParameter<float> speed = def.AddParameter("Speed", 1.5f);
            StateParameter<long> offset = def.AddParameter("Offset", 0L);
            StateParameter<eSmallMode> mode = def.AddParameter("Mode", eSmallMode.First);
            StateParameter<int> count = def.AddParameter("Count", 0);
            def.AddState("Only");

            var machine = new StateMachine(def);
            Assert.AreEqual(1.5f, machine.Get(speed), "Defaults come through");

            machine.Set(speed, -0.125f);
            machine.Set(offset, Int64.MinValue + 7);
            machine.Set(mode, eSmallMode.Last);
            machine.Set(count, -42);

            Assert.AreEqual(-0.125f, machine.Get(speed));
            Assert.AreEqual(Int64.MinValue + 7, machine.Get(offset));
            Assert.AreEqual(eSmallMode.Last, machine.Get(mode));
            Assert.AreEqual(-42, machine.Get(count));
        }

        // ------ Triggers
        [TestMethod]
        public void Trigger_IsDroppedWhenItsSettleEnds_TakenOrNot ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> isReady = def.AddParameter("IsReady", false);
            StateTrigger go = def.AddTrigger("Go");
            State waiting = def.AddState("Waiting");
            State going = def.AddState("Going");
            waiting.AddTransition(going, m => m.Get(go) && m.Get(isReady));

            var machine = new StateMachine(def);
            machine.Start();
            machine.Fire(go);
            Assert.IsFalse(machine.Get(go));

            machine.Set(isReady, true);
            Assert.AreEqual(waiting, machine.CurrentState, "A trigger fired before the machine was ready does not fire later");

            machine.Fire(go);
            Assert.AreEqual(going, machine.CurrentState);
        }

        [TestMethod]
        public void Trigger_IsUsedUpByTheTransitionTakenOnIt ()
        {
            var def = new StateMachineDefinition();
            StateTrigger flip = def.AddTrigger("Flip");
            StateTrigger again = def.AddTrigger("Again");
            State off = def.AddState("Off");
            State on = def.AddState("On");
            off.AddTransition(on, m => m.Get(flip));
            on.AddTransition(off, m => m.Get(flip));
            on.AddTransition(on, m => m.Get(again));

            var machine = new StateMachine(def);
            var recorder = new Recorder(machine);
            machine.Start();

            machine.Fire(flip);
            Assert.AreEqual(on, machine.CurrentState, "One fire flips once rather than cycling");

            recorder.Clear();
            machine.Fire(again);
            CollectionAssert.AreEqual(new[] { "exit:On", "enter:On" }, recorder.Hooks, "A self transition on a trigger re-enters once");
            Assert.AreEqual(0, recorder.Changes.Count, "A settle that ends where it began reports no change");
        }

        // ------ Re-entry
        [TestMethod]
        public void SelfTransition_ReEnters_ButAnyStateToTheCurrentStateIsSkipped ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> isActive = def.AddParameter("IsActive", true);
            State pulse = def.AddState("Pulse");
            def.AnyState.AddTransition(pulse, m => m.Get(isActive));
            pulse.AddTransition(pulse, after: 10L);

            var machine = new StateMachine(def);
            var recorder = new Recorder(machine);
            machine.Start();
            recorder.Clear();

            machine.Tick(4L);
            Assert.AreEqual(0, recorder.Hooks.Count, "Any State's transition into the state the machine is in is never taken");

            machine.Tick(6L);
            CollectionAssert.AreEqual(new[] { "exit:Pulse", "enter:Pulse" }, recorder.Hooks);
            Assert.AreEqual(0L, machine.TimeInState);
        }

        // ------ Time
        [TestMethod]
        public void After_WaitsForAFixedTimeInState ()
        {
            var def = new StateMachineDefinition();
            State a = def.AddState("A");
            State b = def.AddState("B");
            a.AddTransition(b, after: 100L);

            var machine = new StateMachine(def);
            machine.Start();
            machine.Tick(99L);
            Assert.AreEqual(a, machine.CurrentState);

            machine.Tick(1L);
            Assert.AreEqual(b, machine.CurrentState);
        }

        [TestMethod]
        public void After_FromAParameter_ReadsItsValueEachTimeItIsChecked ()
        {
            var def = new StateMachineDefinition();
            StateParameter<long> delay = def.AddParameter("Delay", 50L);
            State a = def.AddState("A");
            State b = def.AddState("B");
            a.AddTransition(b, delay);

            var machine = new StateMachine(def);
            machine.Start();
            machine.Tick(40L);
            Assert.AreEqual(a, machine.CurrentState);

            machine.Set(delay, 30L);
            Assert.AreEqual(b, machine.CurrentState);
            Assert.AreEqual(10L, machine.TimeInState, "The time past the wait carries into the next state");
        }

        [TestMethod]
        public void Tick_CarriesItsOvershootThroughSeveralTimedStates_RaisingEveryHook ()
        {
            var def = new StateMachineDefinition();
            State a = def.AddState("A");
            State b = def.AddState("B");
            State c = def.AddState("C");
            a.AddTransition(b, after: 100L);
            b.AddTransition(c, after: 100L);

            var machine = new StateMachine(def);
            var recorder = new Recorder(machine);
            machine.Start();
            recorder.Clear();

            machine.Tick(250L);

            Assert.AreEqual(c, machine.CurrentState);
            Assert.AreEqual(50L, machine.TimeInState);
            CollectionAssert.AreEqual(new[] { "exit:A", "enter:B", "exit:B", "enter:C" }, recorder.Hooks);
            CollectionAssert.AreEqual(new[] { "changed:A -> C" }, recorder.Changes);
        }

        [TestMethod]
        public void UntimedTransition_StartsTheNextStateAtZero ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            State a = def.AddState("A");
            State b = def.AddState("B");
            a.AddTransition(b, m => m.Get(go));

            var machine = new StateMachine(def);
            machine.Start();
            machine.Tick(70L);
            machine.Set(go, true);

            Assert.AreEqual(0L, machine.TimeInState);
        }

        [TestMethod]
        public void Tick_WorthMorePassesThanTheLimit_Throws_UnlessMaxTickDeltaCutsIt_OrTheLimitIsRaised ()
        {
            // A repeat every 50, handed a 2000 stall from a stopwatch: 40 passes' worth
            const long kInterval = 50L;
            const long kStall = 2000L;
            const int kPassesInTheStall = 40;
            const int kDefaultLimit = 32;

            StateMachine unlimited = _BuildRepeat(maxTickDelta: 0L, maxStepsPerSettle: kDefaultLimit, out _);
            Assert.ThrowsExactly<InvalidOperationException>(() => unlimited.Tick(kStall), "No tick limit, and more passes than steps");

            StateMachine cut = _BuildRepeat(maxTickDelta: kInterval, maxStepsPerSettle: kDefaultLimit, out Recorder cutRecorder);
            cut.Tick(kStall);
            CollectionAssert.AreEqual(new[] { "exit:Repeating", "enter:Repeating" }, cutRecorder.Hooks, "The tick is cut to one pass");
            Assert.AreEqual(0L, cut.TimeInState, "What the tick limit cut is dropped, not carried");

            StateMachine raised = _BuildRepeat(maxTickDelta: 0L, maxStepsPerSettle: kPassesInTheStall, out Recorder raisedRecorder);
            raised.Tick(kStall);
            Assert.AreEqual(kPassesInTheStall * 2, raisedRecorder.Hooks.Count, "Every pass is taken, each an exit and an enter");
            Assert.AreEqual(0L, raised.TimeInState);

            static StateMachine _BuildRepeat (long maxTickDelta, int maxStepsPerSettle, out Recorder recorder)
            {
                var def = new StateMachineDefinition { MaxTickDelta = maxTickDelta, MaxStepsPerSettle = maxStepsPerSettle };
                State repeating = def.AddState("Repeating");
                repeating.AddTransition(repeating, after: kInterval);

                var machine = new StateMachine(def);
                recorder = new Recorder(machine);
                machine.Start();
                recorder.Clear();
                return machine;
            }
        }

        // ------ Reporting
        [TestMethod]
        public void StateChanged_AHandlerThatWrites_StillReportsEveryChangeInOrderToTheRest ()
        {
            var def = new StateMachineDefinition();
            StateParameter<int> step = def.AddParameter("Step", 0);
            State a = def.AddState("A");
            State b = def.AddState("B");
            State c = def.AddState("C");
            a.AddTransition(b, m => m.Get(step) == 1);
            b.AddTransition(c, m => m.Get(step) == 2);

            var machine = new StateMachine(def);
            machine.Start();
            State stateAfterTheWrite = null;
            machine.StateChanged += _MoveOnFromB;
            var recorder = new Recorder(machine);

            machine.Set(step, 1);

            Assert.AreEqual(c, stateAfterTheWrite, "A write from a handler takes effect at once");
            CollectionAssert.AreEqual(new[] { "changed:A -> B", "changed:B -> C" }, recorder.Changes);

            void _MoveOnFromB (object sender, StateChangedEventArgs e)
            {
                if (e.To == b)
                {
                    machine.Set(step, 2);
                    stateAfterTheWrite = machine.CurrentState;
                }
            }
        }

        // ------ Starting, forcing and cancellation
        [TestMethod]
        public void Start_EntersTheStartStateWithTheValuesAlreadySet_AndReportsWhereItRests ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            State a = def.AddState("A");
            State b = def.AddState("B");
            a.AddTransition(b, m => m.Get(go));

            var machine = new StateMachine(def);
            var recorder = new Recorder(machine);
            machine.Set(go, true);
            Assert.IsNull(machine.CurrentState, "Nothing settles before Start");

            machine.Start();

            Assert.AreEqual(b, machine.CurrentState);
            CollectionAssert.AreEqual(new[] { "enter:A", "exit:A", "enter:B" }, recorder.Hooks);
            CollectionAssert.AreEqual(new[] { "changed: -> B" }, recorder.Changes);
            Assert.ThrowsExactly<InvalidOperationException>(machine.Start);
        }

        [TestMethod]
        public void ForceState_EntersTheStateAtZeroTime_ThenSettlesFromThere ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> isDone = def.AddParameter("IsDone", true);
            State idle = def.AddState("Idle");
            State working = def.AddState("Working");
            State finished = def.AddState("Finished");
            working.AddTransition(finished, m => m.Get(isDone));

            var machine = new StateMachine(def);
            var recorder = new Recorder(machine);
            machine.Start();
            machine.Tick(30L);
            recorder.Clear();

            machine.ForceState(idle);
            Assert.AreEqual(0, recorder.Hooks.Count, "Forcing the state the machine is in does nothing");
            Assert.AreEqual(30L, machine.TimeInState);

            machine.ForceState(working);
            Assert.AreEqual(finished, machine.CurrentState);
            Assert.AreEqual(0L, machine.TimeInState);
            CollectionAssert.AreEqual(new[] { "exit:Idle", "enter:Working", "exit:Working", "enter:Finished" }, recorder.Hooks);
        }

        [TestMethod]
        public void StateCancellation_IsCancelledWhenItsStateIsLeft ()
        {
            var def = new StateMachineDefinition();
            StateTrigger next = def.AddTrigger("Next");
            State a = def.AddState("A");
            State b = def.AddState("B");
            a.AddTransition(b, m => m.Get(next));

            var machine = new StateMachine(def);
            Assert.IsFalse(machine.StateCancellation.CanBeCanceled, "Before Start there is no state to leave");

            machine.Start();
            CancellationToken forA = machine.StateCancellation;
            Assert.IsFalse(forA.IsCancellationRequested);

            machine.Fire(next);
            Assert.IsTrue(forA.IsCancellationRequested);
            Assert.IsFalse(machine.StateCancellation.IsCancellationRequested, "The new state has its own");
        }

        [TestMethod]
        public void HookThatThrows_LeavesTheStateItEntered_AndTheNextSettleReportsIt ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            StateParameter<int> unrelated = def.AddParameter("Unrelated", 0);
            State a = def.AddState("A");
            State b = def.AddState("B");
            a.AddTransition(b, m => m.Get(go));

            var machine = new StateMachine(def);
            machine.Start();
            var recorder = new Recorder(machine);
            machine.StateEntered += _ThrowOnEnteringB;

            Assert.ThrowsExactly<InvalidOperationException>(() => machine.Set(go, true));
            Assert.AreEqual(b, machine.CurrentState);
            Assert.AreEqual(0, recorder.Changes.Count);

            machine.StateEntered -= _ThrowOnEnteringB;
            machine.Set(unrelated, 1);
            CollectionAssert.AreEqual(new[] { "changed:A -> B" }, recorder.Changes);

            void _ThrowOnEnteringB (object sender, State entered)
            {
                if (entered == b)
                {
                    throw new InvalidOperationException("Hook failure");
                }
            }
        }

        // ------ The definition
        [TestMethod]
        public void Definition_LocksWhenTheFirstMachineIsMadeFromIt ()
        {
            var def = new StateMachineDefinition();
            State a = def.AddState("A");
            Assert.IsFalse(def.IsLocked);

            _ = new StateMachine(def);

            Assert.IsTrue(def.IsLocked);
            Assert.ThrowsExactly<InvalidOperationException>(() => def.AddState("B"));
            Assert.ThrowsExactly<InvalidOperationException>(() => def.AddParameter("P", true));
            Assert.ThrowsExactly<InvalidOperationException>(() => def.AddTrigger("T"));
            Assert.ThrowsExactly<InvalidOperationException>(() => a.AddTransition(a, m => true));
            Assert.ThrowsExactly<InvalidOperationException>(() => { def.MaxStepsPerSettle = 64; });
            Assert.ThrowsExactly<InvalidOperationException>(() => { def.MaxTickDelta = 50L; });
        }

        [TestMethod]
        public void Definition_RefusesWhatNoMachineCouldRun ()
        {
            var def = new StateMachineDefinition();
            var other = new StateMachineDefinition();
            State a = def.AddState("A");
            State elsewhere = other.AddState("Elsewhere");
            StateParameter<bool> foreignParameter = other.AddParameter("Foreign", false);
            def.AddParameter("Taken", 0);

            Assert.ThrowsExactly<InvalidOperationException>(() => new StateMachine(new StateMachineDefinition()), "No states");
            Assert.ThrowsExactly<ArgumentException>(() => def.AddParameter("Unsupported", 1.0), "double is not a parameter type");
            Assert.ThrowsExactly<ArgumentException>(() => def.AddTrigger("Taken"), "Parameters and triggers share names");
            Assert.ThrowsExactly<ArgumentException>(() => def.AddState("A"));
            Assert.ThrowsExactly<ArgumentException>(() => a.AddTransition(elsewhere, m => true));
            Assert.ThrowsExactly<ArgumentException>(() => a.AddTransition(def.AnyState, m => true));
            Assert.ThrowsExactly<ArgumentException>(() => def.GetParameter<bool>("Taken"), "Taken holds an int");
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => { def.MaxStepsPerSettle = 0; }, "A settle must be able to move");
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => { def.MaxTickDelta = -1L; }, "0 is no limit; below it means nothing");

            var machine = new StateMachine(def);
            Assert.ThrowsExactly<ArgumentException>(() => machine.Set(foreignParameter, true));
        }

        // ------ Threads
        [TestMethod]
        public void WriteFromAnotherThread_IsPostedToTheOwnerContext_AndLandsWhenItRuns ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            StateTrigger poke = def.AddTrigger("Poke");
            State a = def.AddState("A");
            State b = def.AddState("B");
            State c = def.AddState("C");
            a.AddTransition(b, m => m.Get(go));
            b.AddTransition(c, m => m.Get(poke));

            var ownerContext = new QueueingContext();
            var machine = new StateMachine(def, ownerContext);
            machine.Start();

            Assert.IsNull(RunOnAnotherThread(() => machine.Set(go, true)));
            Assert.AreEqual(a, machine.CurrentState, "Not landed until the owner context runs it");

            ownerContext.RunPosted();
            Assert.AreEqual(b, machine.CurrentState);

            Assert.IsNull(RunOnAnotherThread(() => machine.Fire(poke)));
            ownerContext.RunPosted();
            Assert.AreEqual(c, machine.CurrentState);
        }

        [TestMethod]
        public void WriteFromAnotherThread_WithNoOwnerContext_Throws ()
        {
            var def = new StateMachineDefinition();
            StateParameter<bool> go = def.AddParameter("Go", false);
            def.AddState("A");
            var machine = new StateMachine(def);
            machine.Start();

            Assert.IsInstanceOfType<InvalidOperationException>(RunOnAnotherThread(() => machine.Set(go, true)));
            Assert.IsInstanceOfType<InvalidOperationException>(RunOnAnotherThread(() => machine.Tick(1L)));
        }

        // ------ Allocation
        [TestMethod]
        public void Settle_AllocatesNothing ()
        {
            const int kWarmUpRounds = 200;
            const int kMeasuredRounds = 1000;

            var machine = new StateMachine(ButtonLooks.Definition);
            var timed = new StateMachine(TimedLoop.Definition);
            var recorder = new CountingHandlers();
            recorder.Attach(machine);
            recorder.Attach(timed);
            machine.Start();
            timed.Start();

            for (int round = 0; round < kWarmUpRounds; ++round)
            {
                _RunRound(machine, timed);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int round = 0; round < kMeasuredRounds; ++round)
            {
                _RunRound(machine, timed);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated, $"Settling allocated {allocated} bytes over {kMeasuredRounds} rounds");
            Assert.IsTrue(recorder.Changes > kMeasuredRounds, "The rounds really moved the machines");

            static void _RunRound (StateMachine buttonMachine, StateMachine timedMachine)
            {
                SetFacts(buttonMachine, isEnabled: true, isPointerOver: true, isPressed: false);
                SetFacts(buttonMachine, isEnabled: true, isPointerOver: true, isPressed: true);
                buttonMachine.Set(ButtonLooks.IsEnabled, false);
                buttonMachine.Set(ButtonLooks.IsEnabled, true);
                SetFacts(buttonMachine, isEnabled: true, isPointerOver: false, isPressed: false);

                timedMachine.Tick(25L);
                timedMachine.Fire(TimedLoop.Restart);
            }
        }

        // ===========[ Helpers ]================================================
        /// <summary>
        /// Runs <paramref name="write"/> on a thread of its own and returns what it threw, or null. A dedicated thread
        /// rather than Task.Run, since waiting on a task that has not started can run it inline on the waiting thread,
        /// which would be the machine's owner.
        /// </summary>
        private static Exception RunOnAnotherThread (Action write)
        {
            Exception thrown = null;
            var thread = new Thread(_Run);
            thread.Start();
            thread.Join();
            return thrown;

            void _Run ()
            {
                try
                {
                    write();
                }
                catch (Exception error)
                {
                    thrown = error;
                }
            }
        }

        /// <summary>
        /// A machine whose definition passes straight from S0 to S1 and on, <paramref name="transitionCount"/> transitions
        /// long, all taken by the first settle, under a limit of <paramref name="maxStepsPerSettle"/>
        /// </summary>
        private static StateMachine BuildChain (int transitionCount, int maxStepsPerSettle, out State last)
        {
            var def = new StateMachineDefinition { MaxStepsPerSettle = maxStepsPerSettle };
            State previous = def.AddState("S0");
            for (int index = 1; index <= transitionCount; ++index)
            {
                State next = def.AddState($"S{index}");
                previous.AddTransition(next, static m => true);
                previous = next;
            }

            last = previous;
            return new StateMachine(def);
        }

        private static void SetFacts (StateMachine machine, bool isEnabled, bool isPointerOver, bool isPressed)
        {
            using (machine.BeginUpdate())
            {
                machine.Set(ButtonLooks.IsEnabled, isEnabled);
                machine.Set(ButtonLooks.IsPointerOver, isPointerOver);
                machine.Set(ButtonLooks.IsPressed, isPressed);
            }
        }

        // ===========[ Subclasses/structs ]=====================================
        /// <summary>The button family's looks definition, as its design writes it</summary>
        private static class ButtonLooks
        {
            public static readonly StateMachineDefinition Definition;
            public static readonly StateParameter<bool> IsEnabled, IsPointerOver, IsPressed;
            public static readonly State Normal, PointerOver, Pressed, Disabled;

            static ButtonLooks ()
            {
                var def = new StateMachineDefinition();
                IsEnabled = def.AddParameter("IsEnabled", true);
                IsPointerOver = def.AddParameter("IsPointerOver", false);
                IsPressed = def.AddParameter("IsPressed", false);

                Normal = def.AddState("Normal");
                PointerOver = def.AddState("PointerOver");
                Pressed = def.AddState("Pressed");
                Disabled = def.AddState("Disabled");

                def.AnyState.AddTransition(Disabled, static m => !m.Get(IsEnabled));
                def.AnyState.AddTransition(Pressed, static m => m.Get(IsPressed));
                def.AnyState.AddTransition(PointerOver, static m => m.Get(IsPointerOver));
                def.AnyState.AddTransition(Normal, static m => true);

                Definition = def;
            }
        }

        /// <summary>Timed states and a trigger, for the allocation check</summary>
        private static class TimedLoop
        {
            public static readonly StateMachineDefinition Definition;
            public static readonly StateParameter<long> Delay;
            public static readonly StateTrigger Restart;

            static TimedLoop ()
            {
                var def = new StateMachineDefinition();
                Delay = def.AddParameter("Delay", 20L);
                Restart = def.AddTrigger("Restart");
                State first = def.AddState("First");
                State second = def.AddState("Second");
                State third = def.AddState("Third");
                first.AddTransition(second, after: 10L);
                second.AddTransition(third, Delay);
                def.AnyState.AddTransition(first, static m => m.Get(Restart));
                third.AddTransition(first, static m => m.TimeInState > 1000L);

                Definition = def;
            }
        }

        private enum eSmallMode : byte
        {
            First,
            Middle,
            Last = 255,
        }

        /// <summary>
        /// Records hooks and changes as text, for comparing whole sequences. The machine and its recorder live and die with
        /// the one test, so nothing is unhooked.
        /// </summary>
        private sealed class Recorder
        {
            public Recorder (StateMachine machine)
            {
                machine.StateEntered += this.Machine_OnStateEntered;
                machine.StateExited += this.Machine_OnStateExited;
                machine.StateChanged += this.Machine_OnStateChanged;
            }

            public List<string> Hooks { get; } = new List<string>();
            public List<string> Changes { get; } = new List<string>();

            public void Clear ()
            {
                this.Hooks.Clear();
                this.Changes.Clear();
            }

            private void Machine_OnStateEntered (object sender, State state) => this.Hooks.Add($"enter:{state.Name}");
            private void Machine_OnStateExited (object sender, State state) => this.Hooks.Add($"exit:{state.Name}");
            private void Machine_OnStateChanged (object sender, StateChangedEventArgs e)
            {
                this.Changes.Add($"changed:{e.From?.Name} -> {e.To.Name}");
            }
        }

        /// <summary>
        /// Handlers that count without allocating, so the allocation check runs with every hook attached. The machines and
        /// their handlers live and die with the one test, so nothing is unhooked.
        /// </summary>
        private sealed class CountingHandlers
        {
            public int Entered { get; private set; }
            public int Exited { get; private set; }
            public int Changes { get; private set; }

            public void Attach (StateMachine machine)
            {
                machine.StateEntered += this.Machine_OnStateEntered;
                machine.StateExited += this.Machine_OnStateExited;
                machine.StateChanged += this.Machine_OnStateChanged;
            }

            private void Machine_OnStateEntered (object sender, State state) => ++this.Entered;
            private void Machine_OnStateExited (object sender, State state) => ++this.Exited;
            private void Machine_OnStateChanged (object sender, StateChangedEventArgs e) => ++this.Changes;
        }

        /// <summary>Stands in for a UI thread's context: posted work waits until the test runs it, on the test's thread</summary>
        private sealed class QueueingContext : SynchronizationContext
        {
            private readonly ConcurrentQueue<PostedWork> m_posted = new ConcurrentQueue<PostedWork>();

            public override void Post (SendOrPostCallback callback, object state) => m_posted.Enqueue(new PostedWork(callback, state));

            public void RunPosted ()
            {
                while (m_posted.TryDequeue(out PostedWork work))
                {
                    work.Callback(work.State);
                }
            }

            private readonly record struct PostedWork (SendOrPostCallback Callback, object State);
        }
    }
}
