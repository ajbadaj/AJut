namespace AJut.Core.UnitTests
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Text.RegularExpressions;
    using System.Threading;
    using AJut;
    using AJut.Core.CrashHost;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    // =====================================================================================
    // LoggerCriteriaTests
    // Pure unit tests for criteria, scenario, and manager classes.
    // No Logger, no files, no static state touched.
    // =====================================================================================

    [TestClass]
    public class LoggerCriteriaTests
    {
        // Long enough that a short raise is still running at the check right after it, even on a slow machine
        private static readonly TimeSpan kShortRaise = TimeSpan.FromSeconds(1);

        // How far past the end of a raise to check that it ran out, well over the step Environment.TickCount64 moves in
        private static readonly TimeSpan kPastTheRaise = TimeSpan.FromMilliseconds(250);

        // ---- LogTextMatchCriteria ----

        [TestMethod]
        public void TextMatch_Contains_MatchesWhenPresent ()
        {
            var c = new LogTextMatchCriteria { SearchText = "foo", SearchType = eLogSearch.Contains };
            Assert.IsTrue(c.Evaluate("has foo in it", false));
        }

        [TestMethod]
        public void TextMatch_Contains_NoMatchWhenAbsent ()
        {
            var c = new LogTextMatchCriteria { SearchText = "foo", SearchType = eLogSearch.Contains };
            Assert.IsFalse(c.Evaluate("nothing here", false));
        }

        [TestMethod]
        public void TextMatch_StartsWith_Matches ()
        {
            var c = new LogTextMatchCriteria { SearchText = "START", SearchType = eLogSearch.StartsWith };
            Assert.IsTrue(c.Evaluate("START of message", false));
            Assert.IsFalse(c.Evaluate("not START", false));
        }

        [TestMethod]
        public void TextMatch_EndsWith_Matches ()
        {
            var c = new LogTextMatchCriteria { SearchText = "END", SearchType = eLogSearch.EndsWith };
            Assert.IsTrue(c.Evaluate("message END", false));
            Assert.IsFalse(c.Evaluate("END not here", false));
        }

        [TestMethod]
        public void TextMatch_Regex_Matches ()
        {
            var c = new LogTextMatchCriteria { SearchText = @"\d{4}", SearchType = eLogSearch.Regex };
            Assert.IsTrue(c.Evaluate("code 2026 found", false));
            Assert.IsFalse(c.Evaluate("no digits", false));
        }

        [TestMethod]
        [DataRow(eLogSearch.Contains)]
        [DataRow(eLogSearch.StartsWith)]
        [DataRow(eLogSearch.EndsWith)]
        [DataRow(eLogSearch.Regex)]
        public void TextMatch_ANullMessage_MatchesNothing (eLogSearch searchType)
        {
            var c = new LogTextMatchCriteria { SearchText = "foo", SearchType = searchType };
            Assert.IsFalse(c.Evaluate(null, false));
        }

        [TestMethod]
        public void TextMatch_CaseInsensitive_ByDefault ()
        {
            var c = new LogTextMatchCriteria { SearchText = "TRIGGER", SearchType = eLogSearch.Contains };
            Assert.IsTrue(c.Evaluate("trigger found", false), "Default should be case-insensitive.");
        }

        [TestMethod]
        public void TextMatch_CaseSensitive_DoesNotMatchWrongCase ()
        {
            var c = new LogTextMatchCriteria { SearchText = "TRIGGER", SearchType = eLogSearch.Contains, CaseSensitive = true };
            Assert.IsFalse(c.Evaluate("trigger found", false), "Case-sensitive should not match different case.");
            Assert.IsTrue(c.Evaluate("TRIGGER found", false));
        }

        [TestMethod]
        public void TextMatch_RequiredMatchCount_DelaysReturn ()
        {
            var c = new LogTextMatchCriteria { SearchText = "HIT", SearchType = eLogSearch.Contains, RequiredMatchCount = 3 };
            Assert.IsFalse(c.Evaluate("HIT", false));
            Assert.IsFalse(c.Evaluate("HIT", false));
            Assert.IsTrue(c.Evaluate("HIT", false));
        }

        [TestMethod]
        public void TextMatch_InitiateScenario_ResetsMatchCount ()
        {
            var c = new LogTextMatchCriteria { SearchText = "HIT", SearchType = eLogSearch.Contains, RequiredMatchCount = 2 };
            c.Evaluate("HIT", false);    // count = 1
            c.InitiateScenario();        // reset to 0
            Assert.IsFalse(c.Evaluate("HIT", false), "After InitiateScenario, count should reset - needs 2 more matches.");
            Assert.IsTrue(c.Evaluate("HIT", false));
        }

        // ---- LogTimeCriteria ----

        [TestMethod]
        public void TimeCriteria_NotSatisfiedBeforeDuration ()
        {
            var c = new LogTimeCriteria { Duration = TimeSpan.FromSeconds(60) };
            c.InitiateScenario();
            Assert.IsFalse(c.Evaluate("", false));
        }

        [TestMethod]
        public void TimeCriteria_SatisfiedAfterDuration ()
        {
            var c = new LogTimeCriteria { Duration = TimeSpan.FromMilliseconds(30) };
            c.InitiateScenario();
            Thread.Sleep(60);
            Assert.IsTrue(c.Evaluate("", false));
        }

        [TestMethod]
        public void TimeCriteria_NotArmed_NeverSatisfied ()
        {
            var c = new LogTimeCriteria { Duration = TimeSpan.FromMilliseconds(0) };
            // Duration is 0 but never armed - m_armedAt is null
            Assert.IsFalse(c.Evaluate("", false));
        }

        [TestMethod]
        public void TimeCriteria_Reset_ClearsArmedTime ()
        {
            var c = new LogTimeCriteria { Duration = TimeSpan.FromMilliseconds(30) };
            c.InitiateScenario();
            Thread.Sleep(60);
            Assert.IsTrue(c.Evaluate("", false));
            c.Reset();
            Assert.IsFalse(c.Evaluate("", false), "After Reset, m_armedAt is null and Evaluate should return false.");
        }

        // ---- LogCriteriaCombination ----

        [TestMethod]
        public void Combination_And_AllMustPass ()
        {
            var combo = LogCriteriaCombination.And(
                new LogTextMatchCriteria { SearchText = "ALPHA", SearchType = eLogSearch.Contains },
                new LogTextMatchCriteria { SearchText = "BETA", SearchType = eLogSearch.Contains });

            Assert.IsFalse(combo.Evaluate("only ALPHA", false));
            Assert.IsFalse(combo.Evaluate("only BETA", false));
            Assert.IsTrue(combo.Evaluate("ALPHA and BETA", false));
        }

        [TestMethod]
        public void Combination_Or_AnyOneSuffices ()
        {
            var combo = LogCriteriaCombination.Or(
                new LogTextMatchCriteria { SearchText = "PATH_A", SearchType = eLogSearch.Contains },
                new LogTextMatchCriteria { SearchText = "PATH_B", SearchType = eLogSearch.Contains });

            Assert.IsFalse(combo.Evaluate("neither", false));
            Assert.IsTrue(combo.Evaluate("has PATH_A", false));
        }

        [TestMethod]
        public void Combination_Or_SecondPathAlsoSuffices ()
        {
            var combo = LogCriteriaCombination.Or(
                new LogTextMatchCriteria { SearchText = "PATH_A", SearchType = eLogSearch.Contains },
                new LogTextMatchCriteria { SearchText = "PATH_B", SearchType = eLogSearch.Contains });

            Assert.IsTrue(combo.Evaluate("only PATH_B", false));
        }

        [TestMethod]
        public void Combination_Nested_AndOfOrs ()
        {
            // AND( OR(A, B), OR(C, D) ) - needs one from each group
            var combo = LogCriteriaCombination.And(
                LogCriteriaCombination.Or(
                    new LogTextMatchCriteria { SearchText = "A", SearchType = eLogSearch.Contains },
                    new LogTextMatchCriteria { SearchText = "B", SearchType = eLogSearch.Contains }),
                LogCriteriaCombination.Or(
                    new LogTextMatchCriteria { SearchText = "C", SearchType = eLogSearch.Contains },
                    new LogTextMatchCriteria { SearchText = "D", SearchType = eLogSearch.Contains }));

            Assert.IsFalse(combo.Evaluate("only A - group 2 missing", false));
            Assert.IsFalse(combo.Evaluate("only C - group 1 missing", false));
            Assert.IsTrue(combo.Evaluate("A and D - one from each group", false));
        }

        [TestMethod]
        public void Combination_And_EvaluatesAllChildren_NoShortCircuit ()
        {
            // Verify that when A fails, B is still evaluated (so its RequiredMatchCount accumulates).
            // A: requires "ALPHA", count=1. B: requires "BETA", count=2.
            // Logging "BETA" lines when A fails should still accumulate B's count.
            var criteriaB = new LogTextMatchCriteria { SearchText = "BETA", SearchType = eLogSearch.Contains, RequiredMatchCount = 2 };
            var combo = LogCriteriaCombination.And(
                new LogTextMatchCriteria { SearchText = "ALPHA", SearchType = eLogSearch.Contains },
                criteriaB);

            combo.Evaluate("BETA only - A fails", false); // B count = 1
            combo.Evaluate("BETA only - A fails", false); // B count = 2 (satisfied), but A still fails -> AND = false
            Assert.IsFalse(combo.Evaluate("BETA only - A fails", false), "AND should be false when A fails, even if B is satisfied.");

            // Now A matches too - B count is already >= 2 from prior evaluations
            Assert.IsTrue(combo.Evaluate("ALPHA and BETA", false), "Should satisfy AND now: A matches (count=1>=1) and B was already counted to >= 2.");
        }

        [TestMethod]
        public void Combination_DefaultCtor_AllowsSerializationStyle ()
        {
            // Verify the default constructor + property assignment works (for serialization)
            var combo = new LogCriteriaCombination();
            combo.Combination = eLogCombination.Or;
            combo.Criteria.Add(new LogTextMatchCriteria { SearchText = "X", SearchType = eLogSearch.Contains });

            Assert.IsTrue(combo.Evaluate("has X", false));
        }

        // ---- LogVerbosityScenario ----

        [TestMethod]
        public void Scenario_ActivatesOnEnterCriteria ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "GO", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            Assert.IsFalse(scenario.IsCurrentlyActive);
            manager.ProcessLogLine("GO signal", false);
            Assert.IsTrue(scenario.IsCurrentlyActive);
        }

        [TestMethod]
        public void Scenario_DoesNotActivateBeforeEnterCriteria ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "GO", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            manager.ProcessLogLine("not yet", false);
            Assert.IsFalse(scenario.IsCurrentlyActive);
        }

        [TestMethod]
        public void Scenario_DeactivatesOnExitCriteria ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "START", SearchType = eLogSearch.Contains },
                ExitCriteria  = new LogTextMatchCriteria { SearchText = "STOP", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            manager.ProcessLogLine("START", false);
            Assert.IsTrue(scenario.IsCurrentlyActive);

            manager.ProcessLogLine("STOP", false);
            Assert.IsFalse(scenario.IsCurrentlyActive);
        }

        [TestMethod]
        public void Scenario_NoExitCriteria_StaysActive ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "START", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            manager.ProcessLogLine("START", false);
            Assert.IsTrue(scenario.IsCurrentlyActive);

            manager.ProcessLogLine("anything", false);
            manager.ProcessLogLine("else", false);
            Assert.IsTrue(scenario.IsCurrentlyActive, "No exit criteria - should stay active indefinitely.");
        }

        [TestMethod]
        public void Scenario_ReArmsAutomaticallyAfterDeactivation ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "START", SearchType = eLogSearch.Contains },
                ExitCriteria  = new LogTextMatchCriteria { SearchText = "STOP", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            manager.ProcessLogLine("START", false);
            manager.ProcessLogLine("STOP", false);
            Assert.IsFalse(scenario.IsCurrentlyActive);

            // Should be re-armed - can activate again
            manager.ProcessLogLine("START", false);
            Assert.IsTrue(scenario.IsCurrentlyActive, "Scenario should re-activate after being automatically re-armed by deactivation.");
        }

        [TestMethod]
        public void Scenario_Reset_ManuallyRearmsFromActiveState ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "START", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            manager.ProcessLogLine("START", false);
            Assert.IsTrue(scenario.IsCurrentlyActive);

            scenario.Reset();
            Assert.IsFalse(scenario.IsCurrentlyActive, "Reset() should deactivate the scenario.");

            manager.ProcessLogLine("START", false);
            Assert.IsTrue(scenario.IsCurrentlyActive, "Scenario should be re-activatable after Reset().");
        }

        [TestMethod]
        public void Scenario_IsEnabled_False_PreventsActivation ()
        {
            var manager = new LogVerbosityManager();
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                IsEnabled = false,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "GO", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            manager.ProcessLogLine("GO signal", false);
            Assert.IsFalse(scenario.IsCurrentlyActive, "Disabled scenario should not activate.");
        }

        // ---- LogVerbosityManager ----

        [TestMethod]
        public void Manager_EffectiveVerbosity_EqualsBaseWhenNoScenarios ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Detailed };
            Assert.AreEqual(eLogVerbositySetting.Detailed, manager.EffectiveVerbosity);
        }

        [TestMethod]
        public void Manager_EffectiveVerbosity_IsMaxOfBaseAndActiveScenarios ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "RAISE", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(scenario);

            Assert.AreEqual(eLogVerbositySetting.Normal, manager.EffectiveVerbosity);
            manager.ProcessLogLine("RAISE verbosity", false);
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.EffectiveVerbosity);
        }

        [TestMethod]
        public void Manager_EffectiveVerbosity_MultipleScenarios_UsesHighest ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };

            var s1 = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Detailed,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "RAISE_DETAILED", SearchType = eLogSearch.Contains },
            };
            var s2 = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "RAISE_VERBOSE", SearchType = eLogSearch.Contains },
            };
            manager.Scenarios.Add(s1);
            manager.Scenarios.Add(s2);

            manager.ProcessLogLine("RAISE_DETAILED", false);
            Assert.AreEqual(eLogVerbositySetting.Detailed, manager.EffectiveVerbosity);

            manager.ProcessLogLine("RAISE_VERBOSE", false);
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.EffectiveVerbosity, "EffectiveVerbosity should be the highest across all active scenarios.");
        }

        [TestMethod]
        public void Manager_EvaluateAllCriteria_ActivatesTimeBasedScenario ()
        {
            var manager = new LogVerbosityManager();
            var timeCriteria = new LogTimeCriteria { Duration = TimeSpan.FromMilliseconds(30) };
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = timeCriteria,
            };
            manager.Scenarios.Add(scenario);

            timeCriteria.InitiateScenario();
            Assert.IsFalse(scenario.IsCurrentlyActive);

            Thread.Sleep(60);
            manager.EvaluateAllCriteria();
            Assert.IsTrue(scenario.IsCurrentlyActive, "EvaluateAllCriteria should activate time-based scenario after duration elapses.");
        }

        // ---- Count exit window ----

        [TestMethod]
        public void Scenario_CountExit_AdmitsTheTriggerLinePlusCountMinusOneMore ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            manager.Scenarios.Add(new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "[TRIGGER]" },
                ExitCriteria = new LogCountCriteria { CountThreshold = 3 },
            });

            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("[TRIGGER] opens it", false), "The trigger line is inside the window.");
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("second", false));
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("third", false));
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.ProcessLogLine("fourth", false), "Count(3) is the trigger plus two more, the fourth line closes the window.");
        }

        [TestMethod]
        public void Scenario_CountExitOfOne_IsExactlyTheTriggerLine ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            manager.Scenarios.Add(new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "[TRIGGER]" },
                ExitCriteria = new LogCountCriteria { CountThreshold = 1 },
            });

            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("[TRIGGER] opens it", false));
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.ProcessLogLine("next", false));
        }

        // ---- Switching scenarios from code ----

        [TestMethod]
        public void Scenario_Activate_RaisesWithoutALogLine ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            var scenario = new LogVerbosityScenario { RaiseToLevel = eLogVerbositySetting.Verbose };
            manager.Scenarios.Add(scenario);

            scenario.Activate();

            Assert.IsTrue(scenario.IsCurrentlyActive);
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.EffectiveVerbosity, "Activating from code should update the manager straight away.");
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("any line", false));
        }

        [TestMethod]
        public void Scenario_Activate_StartsTheExitCriteriaWatchingFromThere ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                ExitCriteria = new LogCountCriteria { CountThreshold = 2 },
            };
            manager.Scenarios.Add(scenario);

            scenario.Activate();

            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("first line after activating", false));
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.ProcessLogLine("second line closes it", false));
            Assert.IsFalse(scenario.IsCurrentlyActive);
        }

        [TestMethod]
        public void Scenario_Deactivate_DropsTheRaiseAndReArms ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "GO" },
            };
            manager.Scenarios.Add(scenario);

            scenario.Activate();
            scenario.Deactivate();

            Assert.IsFalse(scenario.IsCurrentlyActive);
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.EffectiveVerbosity, "Deactivating from code should update the manager straight away.");

            manager.ProcessLogLine("GO again", false);
            Assert.IsTrue(scenario.IsCurrentlyActive, "Deactivating should leave the scenario armed to activate again.");
        }

        [TestMethod]
        public void Scenario_ActivateAndDeactivate_RaiseIsCurrentlyActiveChanged ()
        {
            var scenario = new LogVerbosityScenario();
            var recorder = new PropertyChangeRecorder();
            scenario.PropertyChanged += recorder.OnPropertyChanged;

            scenario.Activate();
            scenario.Activate();
            scenario.Deactivate();

            scenario.PropertyChanged -= recorder.OnPropertyChanged;
            CollectionAssert.AreEqual(
                new[] { nameof(LogVerbosityScenario.IsCurrentlyActive), nameof(LogVerbosityScenario.IsCurrentlyActive) },
                recorder.PropertyNames,
                "Expected one change on, one change off, and nothing for activating twice."
            );
        }

        [TestMethod]
        public void Scenarios_RemovingAnActiveScenario_DropsTheRaiseRightAway ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            var scenario = new LogVerbosityScenario { RaiseToLevel = eLogVerbositySetting.Verbose };
            manager.Scenarios.Add(scenario);
            scenario.Activate();

            manager.Scenarios.Remove(scenario);

            Assert.AreEqual(eLogVerbositySetting.Normal, manager.EffectiveVerbosity);
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.ProcessLogLine("any line", false));
        }

        // ---- Narrowing a raise ----

        [TestMethod]
        public void Scenario_AppliesTo_NarrowsWhichLinesTheRaiseCovers ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };
            var scenario = new TagOnlyScenario("[MINE]") { RaiseToLevel = eLogVerbositySetting.Verbose };
            manager.Scenarios.Add(scenario);
            scenario.Activate();

            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("[MINE] covered by the raise", false));
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.ProcessLogLine("[OTHER] not covered", false));
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.EffectiveVerbosity, "EffectiveVerbosity stays the broad answer, it doesn't consult AppliesTo.");
        }

        // ---- Timed raises ----

        [TestMethod]
        public void RaiseFor_RaisesUntilItRunsOut ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };

            manager.RaiseFor(eLogVerbositySetting.Verbose, kShortRaise);
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.EffectiveVerbosity);
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.ProcessLogLine("inside the raise", false));

            Thread.Sleep(kShortRaise + kPastTheRaise);
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.ProcessLogLine("after it ran out", false));
            Assert.AreEqual(eLogVerbositySetting.Normal, manager.EffectiveVerbosity);
        }

        [TestMethod]
        public void RaiseFor_Overlapping_HighestStillRunningWins ()
        {
            var manager = new LogVerbosityManager { BaseVerbosity = eLogVerbositySetting.Normal };

            manager.RaiseFor(eLogVerbositySetting.Detailed, TimeSpan.FromMinutes(5));
            manager.RaiseFor(eLogVerbositySetting.Verbose, kShortRaise);
            Assert.AreEqual(eLogVerbositySetting.Verbose, manager.EffectiveVerbosity);

            Thread.Sleep(kShortRaise + kPastTheRaise);
            manager.EvaluateAllCriteria();
            Assert.AreEqual(eLogVerbositySetting.Detailed, manager.EffectiveVerbosity, "Once the short raise runs out, the longer one should still hold.");
        }

        /// <summary>
        /// A scenario whose raise only covers lines carrying a given tag.
        /// </summary>
        private sealed class TagOnlyScenario : LogVerbosityScenario
        {
            private readonly string m_tag;

            public TagOnlyScenario (string tag)
            {
                m_tag = tag;
            }

            protected override bool AppliesTo (string message, bool isError) => message.Contains(m_tag);
        }

        private sealed class PropertyChangeRecorder
        {
            public List<string> PropertyNames { get; } = new List<string>();

            public void OnPropertyChanged (object sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                this.PropertyNames.Add(e.PropertyName);
            }
        }
    }


    // =====================================================================================
    // LoggerGateTests
    // Tests Logger's verbosity gate using SetSingleOverrideLogTarget.
    // No files, no temp dirs. TestInitialize resets Logger to a clean instance.
    // =====================================================================================

    [TestClass]
    public class LoggerGateTests
    {
        private List<string> m_loggedOutput;

        [TestInitialize]
        public void TestSetup ()
        {
            // Default settings, no file
            Logger.ResetToDefaults();
            Logger.ShouldLogToConsole = false;
            Logger.ShouldLogToTrace = false;

            m_loggedOutput = new List<string>();
            Logger.SetSingleOverrideLogTarget(msg => m_loggedOutput.Add(msg));
        }

        [TestCleanup]
        public void TestCleanup ()
        {
            Logger.ResetToDefaults();
        }

        private bool Captured (string fragment) => m_loggedOutput.Exists(s => s.Contains(fragment));

        // ---- Verbosity gate ----

        [TestMethod]
        public void Gate_DetailedMessage_SuppressedAtNormal ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Normal;
            Logger.LogInfo("DETAILED_MSG", eLogVerbosity.Detailed);
            Assert.IsFalse(Captured("DETAILED_MSG"));
        }

        [TestMethod]
        public void Gate_DetailedMessage_AppearsAtDetailed ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Detailed;
            Logger.LogInfo("DETAILED_MSG", eLogVerbosity.Detailed);
            Assert.IsTrue(Captured("DETAILED_MSG"));
        }

        [TestMethod]
        public void Gate_DetailedMessage_AppearsAtVerbose ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Verbose;
            Logger.LogInfo("DETAILED_MSG", eLogVerbosity.Detailed);
            Assert.IsTrue(Captured("DETAILED_MSG"));
        }

        [TestMethod]
        public void Gate_VerboseMessage_SuppressedAtDetailed ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Detailed;
            Logger.LogInfo("VERBOSE_MSG", eLogVerbosity.Verbose);
            Assert.IsFalse(Captured("VERBOSE_MSG"));
        }

        [TestMethod]
        public void Gate_NormalInfo_SuppressedAtNone ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.None;
            Logger.LogInfo("NORMAL_MSG");
            Assert.IsFalse(Captured("NORMAL_MSG"));
        }

        [TestMethod]
        public void Gate_NormalInfo_SuppressedAtErrorsOnly ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.ErrorsOnly;
            Logger.LogInfo("NORMAL_MSG");
            Assert.IsFalse(Captured("NORMAL_MSG"));
        }

        [TestMethod]
        public void Gate_Error_AppearsAtErrorsOnly ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.ErrorsOnly;
            Logger.LogError("ERROR_MSG");
            Assert.IsTrue(Captured("ERROR_MSG"));
        }

        [TestMethod]
        public void Gate_Error_AppearsAtNormalAndAbove ()
        {
            foreach (var setting in new[] { eLogVerbositySetting.Normal, eLogVerbositySetting.Detailed, eLogVerbositySetting.Verbose })
            {
                m_loggedOutput.Clear();
                Logger.VerbosityManager.BaseVerbosity = setting;
                Logger.LogError($"ERROR_AT_{setting}");
                Assert.IsTrue(Captured($"ERROR_AT_{setting}"), $"LogError should appear at {setting}.");
            }
        }

        [TestMethod]
        public void Gate_Error_SuppressedAtNone ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.None;
            Logger.LogError("ERROR_MSG");
            Assert.IsFalse(Captured("ERROR_MSG"));
        }

        // ---- Scenario triggers before gate check ----

        [TestMethod]
        public void Gate_ScenarioRaisesVerbosityBeforeGateCheck_MessageIsLogged ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.None;

            var scenario = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "RAISE_FROM_NONE", SearchType = eLogSearch.Contains },
            };
            Logger.VerbosityManager.Scenarios.Add(scenario);

            // This is at Normal verbosity, manager is at None - would normally be suppressed.
            // Scenario processes the message first, raises EffectiveVerbosity to Verbose, gate passes.
            Logger.LogInfo("RAISE_FROM_NONE triggers scenario before gate check.");

            Assert.IsTrue(Captured("RAISE_FROM_NONE"), "Message should be logged: scenario raised EffectiveVerbosity before gate was evaluated.");
        }

        [TestMethod]
        public void Gate_RaiseFor_LetsHigherVerbosityThrough ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Normal;
            Logger.VerbosityManager.RaiseFor(eLogVerbositySetting.Verbose, TimeSpan.FromMinutes(1));
            Logger.LogInfo("VERBOSE_MSG", eLogVerbosity.Verbose);
            Assert.IsTrue(Captured("VERBOSE_MSG"));
        }

        // ---- WouldLog ----

        [TestMethod]
        public void WouldLog_FollowsTheEffectiveVerbosity ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Normal;
            Assert.IsTrue(Logger.WouldLog(eLogVerbosity.Normal));
            Assert.IsFalse(Logger.WouldLog(eLogVerbosity.Detailed));

            Logger.VerbosityManager.RaiseFor(eLogVerbositySetting.Verbose, TimeSpan.FromMinutes(1));
            Assert.IsTrue(Logger.WouldLog(eLogVerbosity.Verbose), "A raise should show up in WouldLog straight away.");
        }

        [TestMethod]
        public void WouldLog_NoneMeansNoExceptForce ()
        {
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.None;
            Assert.IsFalse(Logger.WouldLog(eLogVerbosity.Normal));
            Assert.IsTrue(Logger.WouldLog(eLogVerbosity.Force));
        }

        [TestMethod]
        public void WouldLog_NothingWhileDisabled ()
        {
            Logger.Disable();
            Assert.IsFalse(Logger.WouldLog(eLogVerbosity.Force));
        }
    }


    // =====================================================================================
    // LoggerSplitTests
    // Tests file-split behavior. Uses temp dirs since we are testing actual stream/file logic.
    // Tests verify LogFilePath changes and file existence only - no file content reads.
    // =====================================================================================

    [TestClass]
    public class LoggerSplitTests
    {
        private const long kDefaultSplitSize = 5L * 1024L * 1024L;
        private string m_tempDir;

        [TestInitialize]
        public void TestSetup ()
        {
            Logger.ResetToDefaults();
            Logger.LogFileSplitSizeBytes = kDefaultSplitSize;
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            m_tempDir = Path.Combine(Path.GetTempPath(), $"AJut_SplitTests_{Guid.NewGuid():N}");
        }

        [TestCleanup]
        public void TestCleanup ()
        {
            Logger.ResetToDefaults();
            Logger.LogFileSplitSizeBytes = kDefaultSplitSize;
            try
            {
                if (Directory.Exists(m_tempDir))
                {
                    Directory.Delete(m_tempDir, true);
                }
            }
            catch { }
        }

        [TestMethod]
        public void LogSplit_PathChangesToDashOne_AfterThreshold ()
        {
            Logger.LogFileSplitSizeBytes = 10;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            string originalPath = Logger.LogFilePath;
            Logger.LogInfo("First message - long enough to exceed the 10-byte threshold.");

            string splitPath = Logger.LogFilePath;
            Assert.AreNotEqual(originalPath, splitPath, "LogFilePath should change after a split.");

            string ext = Path.GetExtension(originalPath);
            string baseName = originalPath.Substring(0, originalPath.Length - ext.Length);
            Assert.AreEqual($"{baseName}-1{ext}", splitPath, "Split file should be base + '-1' + extension.");
        }

        [TestMethod]
        public void LogSplit_MultipleSpits_IndexIncrementsCorrectly ()
        {
            Logger.LogFileSplitSizeBytes = 10;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            string originalPath = Logger.LogFilePath;
            string ext = Path.GetExtension(originalPath);
            string baseName = originalPath.Substring(0, originalPath.Length - ext.Length);

            Logger.LogInfo("Message 1.");
            Logger.LogInfo("Message 2.");
            Logger.LogInfo("Message 3.");

            Assert.AreEqual($"{baseName}-3{ext}", Logger.LogFilePath, "LogFilePath should point to the -3 file after 3 splits.");
            Assert.IsTrue(File.Exists(originalPath),           "Original file should exist.");
            Assert.IsTrue(File.Exists($"{baseName}-1{ext}"),   "-1 file should exist.");
            Assert.IsTrue(File.Exists($"{baseName}-2{ext}"),   "-2 file should exist.");
            Assert.IsTrue(File.Exists($"{baseName}-3{ext}"),   "-3 file should exist.");
        }

        [TestMethod]
        public void LogSplit_DisabledWhenSizeIsZero ()
        {
            Logger.LogFileSplitSizeBytes = 0;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            string originalPath = Logger.LogFilePath;
            for (int i = 0; i < 50; i++)
            {
                Logger.LogInfo($"Entry {i}: padding to ensure this would split if splitting were enabled.");
            }

            Assert.AreEqual(originalPath, Logger.LogFilePath, "LogFilePath should not change when splitting is disabled.");
            Assert.AreEqual(1, Directory.GetFiles(m_tempDir, "*.txt").Length, "Only one log file should exist.");
        }
    }


    // =====================================================================================
    // LoggerScenarioThreadingTests
    // Scenario evaluation with more than one thread logging. A PauseCriteria parks one
    // thread partway through its scenario pass, so each interleaving here is exact rather
    // than something a stress loop might happen to hit.
    // =====================================================================================

    [TestClass]
    public class LoggerScenarioThreadingTests
    {
        private readonly List<string> m_loggedOutput = new List<string>();

        [TestInitialize]
        public void TestSetup ()
        {
            Logger.ResetToDefaults();
            Logger.ShouldLogToConsole = false;
            Logger.ShouldLogToTrace = false;
            Logger.SetSingleOverrideLogTarget(this.CaptureOutput);
        }

        [TestCleanup]
        public void TestCleanup ()
        {
            Logger.ResetToDefaults();
        }

        [TestMethod]
        public void Scenario_TriggerLineIsLogged_WhenAnotherThreadClosesTheWindowMidPass ()
        {
            // A Count(1) exit means the window is exactly the line that opened it. Thread A opens the window and is
            //  parked before its line reaches the verbosity gate, thread B's line closes the window, then A resumes.
            //  A's own pass opened that window, so A's line has to come out no matter what B did in the meantime.
            Logger.VerbosityManager.BaseVerbosity = eLogVerbositySetting.Normal;
            var window = new LogVerbosityScenario
            {
                RaiseToLevel = eLogVerbositySetting.Verbose,
                EnterCriteria = new LogTextMatchCriteria { SearchText = "[TRIGGER]" },
                ExitCriteria = new LogCountCriteria { CountThreshold = 1 },
            };
            var pause = new PauseCriteria("[TRIGGER]");
            Logger.VerbosityManager.Scenarios.Add(window);
            Logger.VerbosityManager.Scenarios.Add(new LogVerbosityScenario { EnterCriteria = pause });

            var threadA = new LoggingThread("[TRIGGER] the line the window was opened for", eLogVerbosity.Verbose);
            Assert.IsTrue(pause.WaitUntilParked(), "Thread A never reached the pause point.");

            var threadB = new LoggingThread("[OTHER] a line from some other thread", eLogVerbosity.Verbose);
            Assert.IsTrue(LoggerTestHelpers.WaitFor(() => !window.IsCurrentlyActive), "Thread B never closed the window.");

            pause.Release();
            Assert.IsTrue(threadA.Join() && threadB.Join(), "The logging threads did not finish.");
            Assert.IsNull(threadA.Failure, $"Thread A threw: {threadA.Failure}");
            Assert.IsNull(threadB.Failure, $"Thread B threw: {threadB.Failure}");

            Assert.IsTrue(this.Captured("[TRIGGER]"), "The line that opened the window was dropped.");
        }

        [TestMethod]
        public void Scenarios_AddedWhileAnotherThreadIsMidPass_DoesNotThrowIntoThatThread ()
        {
            var pause = new PauseCriteria("[PARKED]");
            Logger.VerbosityManager.Scenarios.Add(new LogVerbosityScenario { EnterCriteria = pause });

            var parked = new LoggingThread("[PARKED] partway through the scenario pass", eLogVerbosity.Normal);
            Assert.IsTrue(pause.WaitUntilParked(), "The logging thread never reached the pause point.");

            Logger.VerbosityManager.Scenarios.Add(
                new LogVerbosityScenario { EnterCriteria = new LogTextMatchCriteria { SearchText = "[ADDED]" } }
            );
            pause.Release();

            Assert.IsTrue(parked.Join(), "The logging thread did not finish.");
            Assert.IsNull(parked.Failure, $"Adding a scenario threw into a thread that was logging: {parked.Failure}");
            Assert.IsTrue(this.Captured("[PARKED]"), "The parked line never made it out.");
        }

        private void CaptureOutput (string output)
        {
            lock (m_loggedOutput)
            {
                m_loggedOutput.Add(output);
            }
        }

        private bool Captured (string fragment)
        {
            lock (m_loggedOutput)
            {
                return m_loggedOutput.Exists(s => s.Contains(fragment));
            }
        }

        /// <summary>
        /// Criteria that never passes, but parks whichever thread evaluates a line containing the given text until
        /// released, so a test can hold one thread in the middle of its scenario pass.
        /// </summary>
        private sealed class PauseCriteria : LogScenarioCriteriaBase
        {
            private readonly string m_pauseOnText;
            private readonly ManualResetEventSlim m_parked = new ManualResetEventSlim(false);
            private readonly ManualResetEventSlim m_released = new ManualResetEventSlim(false);

            public PauseCriteria (string pauseOnText)
            {
                m_pauseOnText = pauseOnText;
            }

            public bool WaitUntilParked () => m_parked.Wait(LoggerTestHelpers.kWaitTimeout);

            public void Release () => m_released.Set();

            public override bool Evaluate (string message, bool isError)
            {
                if (message.Contains(m_pauseOnText))
                {
                    m_parked.Set();
                    m_released.Wait(LoggerTestHelpers.kWaitTimeout);
                }

                return false;
            }

            public override void InitiateScenario () { }

            public override void Reset () { }
        }
    }


    // =====================================================================================
    // LoggerFileBehaviorTests
    // What happens to the log file, and to the logger's settings, across retargets and
    // reads. Uses temp dirs, and reads each file back after the logger has let go of it.
    // =====================================================================================

    [TestClass]
    public class LoggerFileBehaviorTests
    {
        private const string kSortableTimestampFormat = "HH:mm:ss.fffffff";
        private const string kSlowWriteReportTag = "[Logger] Slow log write:";
        private const string kDroppedLinesTag = "[Logger] Dropped";
        private const string kLostLinesTag = "[Logger] File errors lost";

        // The default, spelled out so these tests don't move if it does
        private static readonly TimeSpan kShortWriteWaitLimit = TimeSpan.FromMilliseconds(20);

        // A limit nothing here ever gets to, for telling a call that didn't wait from one that waited its limit out
        private static readonly TimeSpan kEndlessWriteWaitLimit = TimeSpan.FromHours(1);

        private string m_tempDir;
        private bool m_defaultLogToConsole;
        private bool m_defaultLogToTrace;
        private StallableFileStream m_stallableLogFile;

        [TestInitialize]
        public void TestSetup ()
        {
            Logger.ResetToDefaults();
            m_defaultLogToConsole = Logger.ShouldLogToConsole;
            m_defaultLogToTrace = Logger.ShouldLogToTrace;

            Logger.ShouldLogToConsole = false;
            Logger.ShouldLogToTrace = false;

            // Every line in the file before its call returns, however busy the drive is. The stall tests set limits of their own.
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            m_tempDir = Path.Combine(Path.GetTempPath(), $"AJut_LoggerFileTests_{Guid.NewGuid():N}");
        }

        [TestCleanup]
        public void TestCleanup ()
        {
            // First, or a test that failed mid stall would leave the reset waiting on the write it stalled
            m_stallableLogFile?.Release();
            Logger.ResetToDefaults();
            try
            {
                if (Directory.Exists(m_tempDir))
                {
                    Directory.Delete(m_tempDir, true);
                }
            }
            catch { }
        }

        // ---- Retargeting keeps settings ----

        [TestMethod]
        public void Retarget_KeepsDateTimeFormat ()
        {
            Logger.DateTimeFormat = "[dd/MMM/yyyy HH:mm:ss.ffff]";
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            Assert.AreEqual("[dd/MMM/yyyy HH:mm:ss.ffff]", Logger.DateTimeFormat, "Starting a log file threw away the timestamp format.");
        }

        [TestMethod]
        public void Retarget_KeepsVerbosityManagerAndScenarios ()
        {
            LogVerbosityManager manager = Logger.VerbosityManager;
            var scenario = new LogVerbosityScenario { EnterCriteria = new LogTextMatchCriteria { SearchText = "[ANY]" } };
            manager.BaseVerbosity = eLogVerbositySetting.Verbose;
            manager.Scenarios.Add(scenario);

            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            Assert.AreSame(manager, Logger.VerbosityManager, "Starting a log file swapped out the verbosity manager.");
            Assert.AreEqual(eLogVerbositySetting.Verbose, Logger.VerbosityManager.BaseVerbosity);
            CollectionAssert.Contains(Logger.VerbosityManager.Scenarios, scenario);
        }

        [TestMethod]
        public void Retarget_KeepsOutputSwitches ()
        {
            // Flip each switch away from its default, so a reset to defaults can't pass by luck
            bool logToConsole = !m_defaultLogToConsole;
            bool logToTrace = !m_defaultLogToTrace;
            Logger.ShouldLogToConsole = logToConsole;
            Logger.ShouldLogToTrace = logToTrace;
            Logger.FlushMode = eLogFlushMode.Buffered;

            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            Assert.AreEqual(logToConsole, Logger.ShouldLogToConsole, "Starting a log file reset ShouldLogToConsole.");
            Assert.AreEqual(logToTrace, Logger.ShouldLogToTrace, "Starting a log file reset ShouldLogToTrace.");
            Assert.AreEqual(eLogFlushMode.Buffered, Logger.FlushMode, "Starting a log file reset FlushMode.");
        }

        // ---- Reading the live log ----

        [TestMethod]
        public void ReadCurrentLogFromDisk_LaterLinesAppendRatherThanOverwrite ()
        {
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            Logger.LogInfo("FIRST-LINE");
            Logger.LogInfo("SECOND-LINE");

            StringAssert.Contains(Logger.ReadCurrentLogFromDisk(), "FIRST-LINE");

            // Longer than the first two lines together, so writing from the start of the file would wipe both out
            Logger.LogInfo("THIRD-LINE, logged after the read, and long enough to cover everything written before it");
            string logPath = Logger.LogFilePath;
            Logger.CreateAndStartWritingToLogFileIn(null);

            string logText = File.ReadAllText(logPath);
            StringAssert.Contains(logText, "FIRST-LINE", "A line logged after reading the log overwrote the start of the file.");
            StringAssert.Contains(logText, "SECOND-LINE");
            StringAssert.Contains(logText, "THIRD-LINE");
        }

        // ---- Line order ----

        [TestMethod]
        public void LineOrder_TimestampsNeverRunBackward_ThroughAStall ()
        {
            const int kThreadCount = 8;
            const int kLinesPerThread = 200;

            // Format goes on after the retarget, so this test only ever trips on line order. The report is on for every write, as
            //  the logger stamps those itself.
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.WriteWaitLimit = kShortWriteWaitLimit;
            this.StartStallableLogFile();
            Logger.DateTimeFormat = kSortableTimestampFormat;
            Logger.SlowWriteThreshold = TimeSpan.FromTicks(1);
            this.StallWithOneLineStuck("STUCK-LINE");

            var loggers = new List<LoggingThread>();
            for (int index = 0; index < kThreadCount; ++index)
            {
                loggers.Add(new LoggingThread(LogALot));
            }

            // Let go partway, so that some of the lines queue behind the stall and the rest are logged as it clears
            Assert.IsTrue(loggers[0].Join(), "The first thread did not finish.");
            m_stallableLogFile.Release();
            foreach (LoggingThread logger in loggers)
            {
                Assert.IsTrue(logger.Join(), "A thread that was logging did not finish.");
            }

            string logPath = Logger.LogFilePath;
            Logger.CreateAndStartWritingToLogFileIn(null);
            string logText = File.ReadAllText(logPath);
            Assert.AreEqual(kThreadCount * kLinesPerThread, CountOccurrences(logText, "ONE-OF-MANY"), "Lines were lost.");
            List<DateTime> stamps = ReadTimestamps(logText);
            for (int index = 1; index < stamps.Count; ++index)
            {
                Assert.IsTrue(stamps[index] >= stamps[index - 1], $"Line {index} is stamped earlier than the line written before it.");
            }

            void LogALot ()
            {
                for (int index = 0; index < kLinesPerThread; ++index)
                {
                    Logger.LogInfo("ONE-OF-MANY");
                }
            }
        }

        // ---- Flush modes ----

        [TestMethod]
        public void FlushToOS_LineIsInTheFileTheMomentTheCallReturns ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            Logger.LogInfo("ALREADY-OUT");
            StringAssert.Contains(ReadLiveLog(), "ALREADY-OUT");
        }

        [TestMethod]
        public void Buffered_LineWaitsInTheProcessUntilFlushed ()
        {
            Logger.FlushMode = eLogFlushMode.Buffered;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);

            Logger.LogInfo("STILL-BUFFERED");
            Assert.IsFalse(ReadLiveLog().Contains("STILL-BUFFERED"), "A buffered line should not be in the file yet.");

            Logger.ForceFlushToFile();
            StringAssert.Contains(ReadLiveLog(), "STILL-BUFFERED");
        }

        // ---- A write that stalls ----

        [TestMethod]
        public void StalledWrite_DoesNotHoldTheThreadsThatLog ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.WriteWaitLimit = kShortWriteWaitLimit;
            this.StartStallableLogFile();
            Logger.LogInfo("BEFORE-LINE");

            m_stallableLogFile.Stall();
            var holder = new LoggingThread("HOLDER-LINE");
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The holder's line never got as far as the file.");
            var waiter = new LoggingThread("WAITING-LINE");

            // The file stays stalled until the release below, so getting past these at all is getting past a stalled write
            Assert.IsTrue(holder.Join(), "The thread whose line is stuck in the write was held for as long as the write was.");
            Assert.IsTrue(waiter.Join(), "A thread that logged behind the stuck write was held for as long as the write was.");

            m_stallableLogFile.Release();
            Logger.ForceFlushToFile();
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "BEFORE-LINE", "HOLDER-LINE", "WAITING-LINE");
        }

        [TestMethod]
        public void StalledWrite_NobodyWaitsAfterTheFirstCall ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("FIRST-LINE");

            // Waiting at all from here on would be waiting for an hour
            Logger.WriteWaitLimit = kEndlessWriteWaitLimit;
            var info = new LoggingThread("INFO-LINE");
            Assert.IsTrue(info.Join(), "An info line waited on a write that was already known to be stalled.");
            var error = new LoggingThread(() => Logger.LogError("ERROR-LINE"));
            Assert.IsTrue(error.Join(), "An error line waited on a write that was already known to be stalled.");

            m_stallableLogFile.Release();
            Logger.ForceFlushToFile();
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "FIRST-LINE", "INFO-LINE", "ERROR-LINE");
        }

        [TestMethod]
        public void StalledWrite_IsOverOnceTheLinesBehindItAreWritten_EvenIfThreadsKeepLogging ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");
            Logger.LogInfo("BEHIND-LINE");

            // Each time the file takes a write there is already another line queued, so the queue is never seen empty
            m_stallableLogFile.LetOneWriteThrough();
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The line behind the stuck one was never written.");
            Logger.LogInfo("STILL-LOGGING");
            m_stallableLogFile.LetOneWriteThrough();
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The last line was never written.");

            Logger.WriteWaitLimit = kEndlessWriteWaitLimit;
            var afterTheStall = new LoggingThread("AFTER-LINE");
            Assert.IsTrue(afterTheStall.WaitUntilBlocked(), "The stall is over, so a line should be back to waiting until it is written.");

            m_stallableLogFile.Release();
            Assert.IsTrue(afterTheStall.Join(), "The line logged after the stall never got written.");
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "STUCK-LINE", "BEHIND-LINE", "STILL-LOGGING", "AFTER-LINE");
        }

        [TestMethod]
        public void StalledWrite_IsOverOnceItClears_EvenIfItWasTheLoggersOwnNoticeThatStalled ()
        {
            // Gets a slow write report stuck on its way in, with the thread the report is about still waiting
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            Logger.SlowWriteThreshold = TimeSpan.FromTicks(1);
            m_stallableLogFile.Stall();
            var reportedOn = new LoggingThread("REPORTED-LINE");
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The line never got as far as the file.");
            Assert.IsTrue(reportedOn.WaitUntilBlocked(), "The call should be waiting for its line.");
            m_stallableLogFile.LetOneWriteThrough();
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The report never got as far as the file.");

            // Its limit runs out on the report, which makes that the stall, and then the stall clears
            Logger.WriteWaitLimit = kShortWriteWaitLimit;
            Assert.IsTrue(reportedOn.Join(), "The call should have been let go at its limit.");
            m_stallableLogFile.Release();
            Assert.IsTrue(LoggerTestHelpers.WaitFor(() => ReadLiveLog().Contains(kSlowWriteReportTag)), "The report was never written.");

            // The report shows up in the file a moment before the logger is done with it, and a line logged in that moment is
            //  still let go. So keep trying until one waits.
            m_stallableLogFile.Stall();
            Logger.WriteWaitLimit = kEndlessWriteWaitLimit;
            var afterward = new LoggingThread("AFTER-LINE");
            Assert.IsTrue(LoggerTestHelpers.WaitFor(ALineWaits), "Nothing is stalled any more, so a line should be back to waiting until it is written.");

            bool ALineWaits ()
            {
                if (afterward.HasFinished)
                {
                    afterward = new LoggingThread("AFTER-LINE");
                }

                return afterward.IsBlocked;
            }
        }

        [TestMethod]
        public void WriteWaitLimit_ChangedToForeverDuringAStall_WaitsForTheLine ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");

            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            var patient = new LoggingThread("PATIENT-LINE");
            Assert.IsTrue(patient.WaitUntilBlocked(), "With no limit, a line should be waited for even in a stall.");

            m_stallableLogFile.Release();
            Assert.IsTrue(patient.Join(), "The line never got written.");
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "STUCK-LINE", "PATIENT-LINE");
        }

        [TestMethod]
        public void WriteWaitLimit_LoweredWhileACallWaits_LetsItGo ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.WriteWaitLimit = Timeout.InfiniteTimeSpan;
            this.StartStallableLogFile();
            m_stallableLogFile.Stall();
            var waiter = new LoggingThread("WAITING-LINE");
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The line never got as far as the file.");
            Assert.IsTrue(waiter.WaitUntilBlocked(), "With no limit, the call should be waiting for its line.");

            Logger.WriteWaitLimit = kShortWriteWaitLimit;
            Assert.IsTrue(waiter.Join(), "The call carried on waiting under a limit that no longer applies.");
        }

        [TestMethod]
        public void InterruptedThread_KeepsTheInterruptForAWaitOfItsOwn ()
        {
            bool wasInterruptedInItsOwnWait = false;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            m_stallableLogFile.Stall();
            var logger = new LoggingThread(LogThenWait);
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The line never got as far as the file.");
            Assert.IsTrue(logger.WaitUntilBlocked(), "The call should be waiting for its line.");

            logger.Interrupt();
            Assert.IsTrue(logger.Join(), "The interrupted thread never finished.");
            Assert.IsNull(logger.Failure, $"The interrupt came out of the log call: {logger.Failure}");
            Assert.IsTrue(wasInterruptedInItsOwnWait, "The log call swallowed the interrupt.");

            void LogThenWait ()
            {
                Logger.LogInfo("INTERRUPTED-LINE");
                try
                {
                    Thread.Sleep(Timeout.Infinite);
                }
                catch (ThreadInterruptedException)
                {
                    wasInterruptedInItsOwnWait = true;
                }
            }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void TryFlush_DuringAStall_GivesUpAtItsOwnLimitAndSaysSo (bool isWaitingForever)
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");
            Logger.LogInfo("BEHIND-LINE");
            Logger.WriteWaitLimit = isWaitingForever ? Timeout.InfiniteTimeSpan : kShortWriteWaitLimit;

            Assert.IsFalse(Logger.TryFlush(eLogFlushMode.FlushToOS, kShortWriteWaitLimit), "Nothing can be flushed while the file is stalled.");

            m_stallableLogFile.Release();
            Assert.IsTrue(Logger.TryFlush(eLogFlushMode.FlushToOS, LoggerTestHelpers.kWaitTimeout), "The file is taking writes again, so the flush should have worked.");
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "STUCK-LINE", "BEHIND-LINE");
        }

        [TestMethod]
        public void TryFlush_BufferedLines_AreInTheFileOnceItReturns ()
        {
            Logger.FlushMode = eLogFlushMode.Buffered;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            Logger.LogInfo("BUFFERED-LINE");

            Assert.IsTrue(Logger.TryFlush(eLogFlushMode.Buffered, Timeout.InfiniteTimeSpan));
            StringAssert.Contains(ReadLiveLog(), "BUFFERED-LINE");
        }

        [TestMethod]
        public void TryFlush_NoLogFile_HasNothingToDo ()
        {
            Logger.LogInfo("GOES-NOWHERE");
            Assert.IsTrue(Logger.TryFlush(eLogFlushMode.FlushToDisk, Timeout.InfiniteTimeSpan));
        }

        [TestMethod]
        public void StalledWrite_FullQueueDropsInfoLinesAndSaysHowMany_ButNeverErrors ()
        {
            const int kLinesTooMany = 25;

            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.LogFileSplitSizeBytes = 0;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");
            for (int index = 0; index < Logger.kQueuedLineLimit + kLinesTooMany; ++index)
            {
                Logger.LogInfo("INFO-LINE");
            }

            Logger.LogError("ERROR-LINE");
            m_stallableLogFile.Release();
            Assert.IsTrue(LoggerTestHelpers.WaitFor(() => ReadLiveLog().Contains(kDroppedLinesTag)), "The dropped lines were never owned up to.");

            Logger.ForceFlushToFile();
            string logText = ReadLiveLog();
            Assert.AreEqual(Logger.kQueuedLineLimit, CountOccurrences(logText, "INFO-LINE"), "Only the lines past the limit should be dropped.");
            Assert.AreEqual(1, CountOccurrences(logText, "ERROR-LINE"), "An error was dropped.");
            Assert.AreEqual(1, CountOccurrences(logText, $"{kDroppedLinesTag} {kLinesTooMany} info lines"), "One line should say how many were dropped.");
            Assert.AreEqual(1, CountOccurrences(logText, kDroppedLinesTag));
        }

        [TestMethod]
        public void StalledWrite_LogClosedRightAfterwards_StillSaysWhatWasDropped ()
        {
            const int kLinesTooMany = 25;

            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.LogFileSplitSizeBytes = 0;
            this.StartStallableLogFile();
            string logPath = Logger.LogFilePath;
            this.StallWithOneLineStuck("STUCK-LINE");
            for (int index = 0; index < Logger.kQueuedLineLimit + kLinesTooMany; ++index)
            {
                Logger.LogInfo("INFO-LINE");
            }

            var closer = new LoggingThread(() => Logger.CreateAndStartWritingToLogFileIn(null));
            Assert.IsTrue(closer.WaitUntilBlocked(), "Closing the log should be waiting for the lines ahead of it.");
            m_stallableLogFile.Release();
            Assert.IsTrue(closer.Join(), "The log was never closed.");
            Assert.AreEqual(1, CountOccurrences(File.ReadAllText(logPath), $"{kDroppedLinesTag} {kLinesTooMany} info lines"), "Lines were dropped, and the log doesn't say so.");
        }

        [TestMethod]
        public void FullQueue_NothingStalled_HoldsLinesBackRatherThanDroppingThem ()
        {
            // Buffered lines aren't waited for, so a thread logging flat out can get this far ahead of a perfectly good drive
            Logger.FlushMode = eLogFlushMode.Buffered;
            Logger.LogFileSplitSizeBytes = 0;
            this.StartStallableLogFile();
            m_stallableLogFile.Stall();
            var flood = new LoggingThread(Flood);
            Assert.IsTrue(flood.WaitUntilBlocked(), "The thread should have been held back once the queue was full.");

            m_stallableLogFile.Release();
            Assert.IsTrue(flood.Join(), "The thread was never let go again.");
            Logger.ForceFlushToFile();
            string logText = ReadLiveLog();
            Assert.AreEqual(2 * Logger.kQueuedLineLimit, CountOccurrences(logText, "FLOOD-LINE"), "Lines were lost with nothing wrong.");
            Assert.AreEqual(0, CountOccurrences(logText, kDroppedLinesTag));

            static void Flood ()
            {
                for (int index = 0; index < 2 * Logger.kQueuedLineLimit; ++index)
                {
                    Logger.LogInfo("FLOOD-LINE");
                }
            }
        }

        [TestMethod]
        public void FullQueue_LongBacklogBeingWritten_MakesRoomAsItGoes ()
        {
            // How long it takes to get through a full queue depends on the drive and on how long the lines are. If there were no
            //  room until all of it was written, a big enough one would look like a stall to the threads waiting for room, and
            //  cost lines with nothing wrong. Under a tenth of a full queue goes through in each round here.
            const int kRounds = 4;
            const int kWritesPerRound = 50;
            int loggedCount = 0;

            Logger.FlushMode = eLogFlushMode.Buffered;
            Logger.WriteWaitLimit = kEndlessWriteWaitLimit;
            Logger.LogFileSplitSizeBytes = 0;
            this.StartStallableLogFile();
            m_stallableLogFile.Stall();
            var flood = new LoggingThread(Flood);
            Assert.IsTrue(flood.WaitUntilBlocked(), "The thread should have been held back once the queue was full.");
            for (int round = 0; round < kRounds; ++round)
            {
                int loggedBefore = Volatile.Read(ref loggedCount);
                for (int index = 0; index < kWritesPerRound; ++index)
                {
                    m_stallableLogFile.LetOneWriteThrough();
                }

                Assert.IsTrue(
                    LoggerTestHelpers.WaitFor(() => Volatile.Read(ref loggedCount) > loggedBefore),
                    $"Lines were being written, and in round {round} there was still no room for more."
                );
                Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The writes that were let through never happened.");
                Assert.IsTrue(flood.WaitUntilBlocked(), "The thread should be held back again.");
            }

            m_stallableLogFile.Release();
            Assert.IsTrue(flood.Join(), "The thread was never let go again.");

            void Flood ()
            {
                for (int index = 0; index < 4 * Logger.kQueuedLineLimit; ++index)
                {
                    Logger.LogInfo("FLOOD-LINE");
                    Interlocked.Increment(ref loggedCount);
                }
            }
        }

        [TestMethod]
        public void FullQueue_LinesStillBeingWritten_WaitsPastTheLimitForRoom ()
        {
            // Room never comes up here, since errors always get a place and there are more of them queued than get written. What
            //  counts is that some are written in every round, so the limit never runs out on any one stretch without progress.
            const int kLinesPastTheLimit = 10000;
            const int kRounds = 12;
            const int kWritesPerRound = 6; // Over 500 lines, which is the most the logger writes before it looks up
            TimeSpan roundLength = TimeSpan.FromMilliseconds(250);
            TimeSpan waitLimit = TimeSpan.FromSeconds(2);

            Logger.FlushMode = eLogFlushMode.Buffered;
            Logger.WriteWaitLimit = waitLimit;
            Logger.LogFileSplitSizeBytes = 0;
            this.StartStallableLogFile();
            m_stallableLogFile.Stall();
            for (int index = 0; index < Logger.kQueuedLineLimit + kLinesPastTheLimit; ++index)
            {
                Logger.LogError("ERROR-LINE");
            }

            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The errors never got as far as the file.");
            var timer = Stopwatch.StartNew();
            var waiter = new LoggingThread("INFO-LINE");
            for (int round = 0; round < kRounds; ++round)
            {
                for (int index = 0; index < kWritesPerRound; ++index)
                {
                    m_stallableLogFile.LetOneWriteThrough();
                }

                Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The writes that were let through never happened.");
                Thread.Sleep(roundLength);
            }

            Assert.IsTrue(timer.Elapsed > waitLimit, "The wait has to outlast the limit for this to show anything.");
            Assert.IsFalse(waiter.HasFinished, "Lines were being written the whole time, and the call still gave up on there being room.");

            m_stallableLogFile.Release();
            Assert.IsTrue(waiter.Join(), "The thread was never let go again.");
            Logger.ForceFlushToFile();
            string logText = ReadLiveLog();
            Assert.AreEqual(1, CountOccurrences(logText, "INFO-LINE"), "The line was lost with the file still taking lines.");
            Assert.AreEqual(0, CountOccurrences(logText, kDroppedLinesTag));
        }

        [TestMethod]
        public void UIThread_WaitingOnItsLine_TakesNoWindowMessages ()
        {
            if (!OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("Windows only: nothing else has window messages to let in");
            }

            // An answer in this time could only have come from the middle of the log call
            const int kAnswerLimitMs = 250;

            IntPtr window = IntPtr.Zero;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            m_stallableLogFile.Stall();
            var uiThread = new LoggingThread(LogWithAWindowOpen, ApartmentState.STA);
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The line never got as far as the file.");

            // Its line is stuck, so the thread has nowhere to go but into its wait
            bool wasAnswered = WindowNatives.SendMessageAndWait(window, kAnswerLimitMs);
            m_stallableLogFile.Release();
            Assert.IsTrue(uiThread.Join(), "The UI thread did not finish.");
            Assert.IsNull(uiThread.Failure, $"The UI thread threw: {uiThread.Failure}");
            Assert.IsFalse(wasAnswered, "A window message was handled in the middle of a log call.");

            void LogWithAWindowOpen ()
            {
                window = WindowNatives.CreateMessageWindow();
                Logger.LogInfo("UI-THREAD-LINE");
                WindowNatives.Destroy(window);
            }
        }

        [TestMethod]
        public void TryFlush_LogCallWasInterrupted_StillFlushes ()
        {
            bool didFlush = false;
            bool wasInterruptedInItsOwnWait = false;
            Logger.FlushMode = eLogFlushMode.Buffered;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            var logger = new LoggingThread(LogAndFlushWhileInterrupted);
            Assert.IsTrue(logger.Join(), "The interrupted thread never finished.");
            Assert.IsNull(logger.Failure, $"The interrupt came out of the flush: {logger.Failure}");
            Assert.IsTrue(didFlush, "The flush gave up over an interrupt that was not meant for it.");
            Assert.IsTrue(wasInterruptedInItsOwnWait, "The flush swallowed the interrupt.");
            StringAssert.Contains(ReadLiveLog(), "INTERRUPTED-LINE");

            void LogAndFlushWhileInterrupted ()
            {
                Thread.CurrentThread.Interrupt();
                Logger.LogInfo("INTERRUPTED-LINE");
                didFlush = Logger.TryFlush(eLogFlushMode.FlushToOS, LoggerTestHelpers.kWaitTimeout);
                try
                {
                    Thread.Sleep(Timeout.Infinite);
                }
                catch (ThreadInterruptedException)
                {
                    wasInterruptedInItsOwnWait = true;
                }
            }
        }

        [TestMethod]
        public void TryFlush_ToTheOS_DoesNotWaitOnTheDisk ()
        {
            bool didFlush = false;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");

            // Queued together, so the line's own trip to the disk is owed at the point the flush comes up
            Logger.FlushMode = eLogFlushMode.FlushToDisk;
            m_stallableLogFile.StallDiskFlushes();
            Logger.LogInfo("DISK-LINE");
            var flusher = new LoggingThread(() => didFlush = Logger.TryFlush(eLogFlushMode.FlushToOS, LoggerTestHelpers.kWaitTimeout / 2));
            Assert.IsTrue(flusher.WaitUntilBlocked(), "The flush should be waiting for the lines ahead of it.");

            m_stallableLogFile.LetOneWriteThrough();
            m_stallableLogFile.LetOneWriteThrough();
            Assert.IsTrue(flusher.Join(), "The flush never came back.");
            Assert.IsTrue(didFlush, "Everything was with the OS, which is as far as the flush was asked to go.");
        }

        [TestMethod]
        public void ExitFlush_AfterAFlushThatGaveUp_OnlyWaitsForWhatIsLeft ()
        {
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            TimeSpan wholeLimit = Logger.ExitFlushLimit;
            this.StallWithOneLineStuck("STUCK-LINE");

            TimeSpan givenUpAfter = TimeSpan.FromMilliseconds(200);
            Assert.IsFalse(Logger.TryFlush(eLogFlushMode.FlushToOS, givenUpAfter));
            Assert.IsTrue(Logger.ExitFlushLimit <= wholeLimit - givenUpAfter, "The time already spent on this stall should come off what the exit waits.");

            m_stallableLogFile.Release();
            Assert.IsTrue(Logger.TryFlush(eLogFlushMode.FlushToOS, LoggerTestHelpers.kWaitTimeout));
            Assert.AreEqual(wholeLimit, Logger.ExitFlushLimit, "The stall is over, so the next one gets the whole limit.");
        }

        [TestMethod]
        public void ExitFlush_AfterFlushesThatGaveUpTogether_TakesThatTimeOffOnce ()
        {
            const int kShortFlushCount = 10;
            TimeSpan shortLimit = TimeSpan.FromMilliseconds(200);
            TimeSpan longLimit = TimeSpan.FromMilliseconds(400);

            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            TimeSpan wholeLimit = Logger.ExitFlushLimit;
            this.StallWithOneLineStuck("STUCK-LINE");

            var timer = Stopwatch.StartNew();
            var flushes = new List<LoggingThread> { new LoggingThread(() => Logger.TryFlush(eLogFlushMode.FlushToOS, longLimit)) };
            for (int index = 0; index < kShortFlushCount; ++index)
            {
                flushes.Add(new LoggingThread(() => Logger.TryFlush(eLogFlushMode.FlushToOS, shortLimit)));
            }

            foreach (LoggingThread flush in flushes)
            {
                Assert.IsTrue(flush.Join(), "A flush went on past its limit.");
            }

            TimeSpan allTogether = timer.Elapsed;
            TimeSpan takenOff = wholeLimit - Logger.ExitFlushLimit;
            Assert.IsTrue(takenOff <= allTogether, $"The flushes were done in {allTogether.TotalMilliseconds}ms, and {takenOff.TotalMilliseconds}ms came off what the exit waits.");
            Assert.IsTrue(takenOff >= longLimit, $"The longest flush waited {longLimit.TotalMilliseconds}ms, and only {takenOff.TotalMilliseconds}ms came off what the exit waits.");
        }

        [TestMethod]
        public void ExitFlush_LineStillOwedATripToTheDisk_KeepsTheLoggersOwnNotice ()
        {
            string logAtExit = null;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.SlowWriteThreshold = TimeSpan.FromTicks(1);
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");

            // Queued together, so the exit has everything it asked for with the OS while the line's trip to the disk is still going
            Logger.FlushMode = eLogFlushMode.FlushToDisk;
            m_stallableLogFile.StallDiskFlushes();
            Logger.LogInfo("DISK-LINE");
            var exit = new LoggingThread(ExitAndReadTheLog);
            Assert.IsTrue(exit.WaitUntilBlocked(), "The exit should be waiting for the lines ahead of it.");
            m_stallableLogFile.LetOneWriteThrough();
            m_stallableLogFile.LetOneWriteThrough();
            Assert.IsTrue(m_stallableLogFile.WaitForStuckDiskFlush(LoggerTestHelpers.kWaitTimeout), "The line's trip to the disk never started.");
            Assert.IsTrue(exit.WaitUntilBlocked(), "The exit should be waiting for the report on the stall.");

            // The stall is over, and the report on it is the next thing written
            m_stallableLogFile.ReleaseDiskFlushes();
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The report never got as far as the file.");
            Assert.IsTrue(LoggerTestHelpers.WaitFor(() => exit.HasFinished || exit.IsBlocked));
            m_stallableLogFile.Release();
            Assert.IsTrue(exit.Join(), "The exit never finished.");
            Assert.AreEqual(1, CountOccurrences(logAtExit, kSlowWriteReportTag), "The process was let go before the report on the stall was in the file.");

            void ExitAndReadTheLog ()
            {
                Logger.FlushForExit(LoggerTestHelpers.kWaitTimeout);
                logAtExit = ReadLiveLog();
            }
        }

        // ---- The file, seen from outside ----

        [TestMethod]
        public void OutsideReader_FollowsTheFileWhileLinesAreLogged ()
        {
            const int kLineCount = 3000;

            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            using (var stream = new FileStream(Logger.LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                var logger = new LoggingThread(LogThemAll);

                string followed = String.Empty;
                Assert.IsTrue(LoggerTestHelpers.WaitFor(HasEveryLine), "A reader following along never got to the last line.");
                Assert.IsTrue(logger.Join(), "The thread that was logging did not finish.");
                for (int index = 0; index < kLineCount; ++index)
                {
                    Assert.AreEqual(1, CountOccurrences(followed, $"<{index}>"), $"Line {index} was not seen exactly once.");
                }

                bool HasEveryLine ()
                {
                    followed += reader.ReadToEnd();

                    // Only Windows is sure to never show a reader part of a write that is still going in
                    Assert.IsTrue(
                        (followed.Length == 0) || followed.EndsWith('>') || !OperatingSystem.IsWindows(),
                        "The file was caught with half a line in it."
                    );
                    return followed.EndsWith($"<{kLineCount - 1}>");
                }
            }

            static void LogThemAll ()
            {
                for (int index = 0; index < kLineCount; ++index)
                {
                    Logger.LogInfo($"<{index}>");
                }
            }
        }

        [TestMethod]
        public void ReadCurrentLogFromDisk_DuringAStall_WaitsForEverythingLoggedBeforeIt ()
        {
            string logText = null;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");
            Logger.LogInfo("BEHIND-LINE");

            var reader = new LoggingThread(() => logText = Logger.ReadCurrentLogFromDisk());
            Assert.IsTrue(reader.WaitUntilBlocked(), "The read should be waiting for the lines ahead of it.");
            m_stallableLogFile.Release();
            Assert.IsTrue(reader.Join(), "The read never finished.");
            AssertHoldsOnceEachInOrder(logText, "STUCK-LINE", "BEHIND-LINE");
        }

        [TestMethod]
        public void ReadCurrentLogFromDisk_FileSwitchedRightBehindIt_ReadsTheOneItWasAskedFor ()
        {
            string logText = null;
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");

            // Queued one behind the other, so the switch is done by the time the reader gets to run again
            var reader = new LoggingThread(() => logText = Logger.ReadCurrentLogFromDisk());
            Assert.IsTrue(reader.WaitUntilBlocked(), "The read should be waiting for the line ahead of it.");
            var retarget = new LoggingThread(() => Logger.CreateAndStartWritingToLogFileIn(Path.Combine(m_tempDir, "other")));
            Assert.IsTrue(retarget.WaitUntilBlocked(), "The switch should be waiting for the read ahead of it.");

            m_stallableLogFile.Release();
            Assert.IsTrue(reader.Join() && retarget.Join(), "The read or the switch never finished.");
            Assert.IsNull(reader.Failure, $"The read threw: {reader.Failure}");
            AssertHoldsOnceEachInOrder(logText, "STUCK-LINE");
        }

        [TestMethod]
        public void Retarget_DuringAStall_FinishesTheOldFileFirst ()
        {
            string otherDir = Path.Combine(m_tempDir, "other");
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            string oldPath = Logger.LogFilePath;
            this.StallWithOneLineStuck("STUCK-LINE");
            Logger.LogInfo("OLD-FILE-LINE");

            var retarget = new LoggingThread(() => Logger.CreateAndStartWritingToLogFileIn(otherDir));
            Assert.IsTrue(retarget.WaitUntilBlocked(), "The switch should be waiting on the old file.");
            Logger.LogInfo("NEW-FILE-LINE");
            m_stallableLogFile.Release();
            Assert.IsTrue(retarget.Join(), "The switch never finished.");
            Assert.IsNull(retarget.Failure, $"The switch threw: {retarget.Failure}");

            Logger.ForceFlushToFile();
            string newLogText = ReadLiveLog();
            string oldLogText = File.ReadAllText(oldPath);
            AssertHoldsOnceEachInOrder(oldLogText, "STUCK-LINE", "OLD-FILE-LINE");
            AssertHoldsOnceEachInOrder(newLogText, "NEW-FILE-LINE");
            Assert.AreEqual(0, CountOccurrences(oldLogText, "NEW-FILE-LINE"), "A line logged after the switch went in the old file.");
            Assert.AreEqual(0, CountOccurrences(newLogText, "OLD-FILE-LINE"), "A line logged before the switch went in the new file.");
        }

        [TestMethod]
        public void Retarget_FolderCannotBeMade_ThrowsAtTheCaller ()
        {
            // A file where the folder should go
            Directory.CreateDirectory(m_tempDir);
            string blocked = Path.Combine(m_tempDir, "blocked");
            File.WriteAllText(blocked, String.Empty);

            Assert.ThrowsExactly<IOException>(() => Logger.CreateAndStartWritingToLogFileIn(blocked));
            Logger.LogInfo("GOES-NOWHERE");
            Assert.IsNull(Logger.LogFilePath, "There is no file being written to.");
        }

        // ---- Splitting ----

        [TestMethod]
        public void Split_LinesQueuedInAStall_SplitWhereTheyWouldHaveAnyway ()
        {
            const int kLineCount = 40;
            const int kSplitSize = 400;

            // Written as one batch, this is several files' worth
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.LogFileSplitSizeBytes = kSplitSize;
            this.StartStallableLogFile();
            this.StallWithOneLineStuck("STUCK-LINE");
            for (int index = 0; index < kLineCount; ++index)
            {
                Logger.LogInfo($"<{index}>");
            }

            m_stallableLogFile.Release();
            Logger.CreateAndStartWritingToLogFileIn(null);

            string[] files = Directory.GetFiles(m_tempDir);
            Assert.IsTrue(files.Length > 2, "The backlog should have been split over several files.");
            string allText = String.Empty;
            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                int lastLineStart = Math.Max(0, text.LastIndexOf("\r\n", StringComparison.Ordinal));
                Assert.IsTrue(lastLineStart < kSplitSize, $"{Path.GetFileName(file)} carried on past the line that filled it.");
                allText += text;
            }

            for (int index = 0; index < kLineCount; ++index)
            {
                Assert.AreEqual(1, CountOccurrences(allText, $"<{index}>"), $"Line {index} is not in exactly one of the files.");
            }
        }

        [TestMethod]
        public void Split_NextFileCannotBeOpened_CarriesOnInTheSameFile ()
        {
            // Room for what comes after the first line, which would otherwise be big enough to have it try again
            const int kSplitSize = 1000;

            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.LogFileSplitSizeBytes = kSplitSize;
            this.StartStallableLogFile();
            string originalPath = Logger.LogFilePath;
            Logger.LogFileOpener = _ => throw new UnauthorizedAccessException("No more files here");

            Logger.LogInfo("FILLS-THE-FILE".PadRight(kSplitSize));
            Logger.LogInfo("CARRIES-ON");
            Assert.AreEqual(originalPath, Logger.LogFilePath);
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "FILLS-THE-FILE", "No more files here", "CARRIES-ON");
        }

        // ---- File errors ----

        [TestMethod]
        [DataRow(eLogFlushMode.FlushToOS)]
        [DataRow(eLogFlushMode.FlushToDisk)]
        public void FullDisk_LogCallsDoNotThrow_AndTheLostLinesAreOwnedUpToLater (eLogFlushMode flushMode)
        {
            Logger.FlushMode = flushMode;
            this.StartStallableLogFile();
            m_stallableLogFile.WriteFailure = new IOException("There is not enough space on the disk");
            Logger.LogInfo("LOST-INFO");
            Logger.LogError("LOST-ERROR");
            Assert.AreEqual(0, new FileInfo(Logger.LogFilePath).Length, "Nothing should have been written.");

            m_stallableLogFile.WriteFailure = null;
            Logger.LogInfo("ROOM-AGAIN");
            string logText = ReadLiveLog();
            AssertHoldsOnceEachInOrder(logText, "ROOM-AGAIN", $"{kLostLinesTag} 2 lines", "There is not enough space on the disk");
            Assert.AreEqual(0, CountOccurrences(logText, "LOST-"), "Lines that failed to be written turned up after all.");
        }

        [TestMethod]
        public void FullDisk_FlushesSayTheyFailed ()
        {
            Logger.FlushMode = eLogFlushMode.Buffered;
            this.StartStallableLogFile();
            m_stallableLogFile.WriteFailure = new IOException("There is not enough space on the disk");
            Logger.LogInfo("LOST-LINE");
            Assert.IsFalse(Logger.TryFlush(eLogFlushMode.FlushToOS, Timeout.InfiniteTimeSpan), "The line never made it, so the flush did not work.");

            Logger.LogInfo("LOST-LINE");
            Assert.ThrowsExactly<IOException>(Logger.ForceFlushToFile);
        }

        [TestMethod]
        [DataRow(eLogFlushMode.FlushToOS)]
        [DataRow(eLogFlushMode.FlushToDisk)]
        public void FullDisk_LineAlreadyLost_FlushesSayTheyFailed (eLogFlushMode flushMode)
        {
            // Unlike a buffered line, this one has been and gone by the time of the flush, which has nothing left to try
            Logger.FlushMode = flushMode;
            this.StartStallableLogFile();
            m_stallableLogFile.WriteFailure = new IOException("There is not enough space on the disk");
            Logger.LogInfo("LOST-LINE");
            Assert.IsFalse(Logger.TryFlush(eLogFlushMode.FlushToOS, Timeout.InfiniteTimeSpan), "The line never made it, so the flush did not work.");
            Assert.ThrowsExactly<IOException>(Logger.ForceFlushToFile);

            m_stallableLogFile.WriteFailure = null;
            Logger.LogInfo("ROOM-AGAIN");
            Assert.IsTrue(Logger.TryFlush(flushMode, Timeout.InfiniteTimeSpan), "The file is taking lines again, and the log says what it lost.");
        }

        [TestMethod]
        public void FullDisk_AppThatLogsEveryException_NeitherHangsNorSpins ()
        {
            // The exception is first seen on the thread writing the file, so that is where the app's handler logs from
            Logger.FlushMode = eLogFlushMode.FlushToOS;
            this.StartStallableLogFile();
            m_stallableLogFile.WriteFailure = new IOException("There is not enough space on the disk");
            AppDomain.CurrentDomain.FirstChanceException += LogTheException;
            try
            {
                var logger = new LoggingThread("LOST-LINE");
                Assert.IsTrue(logger.Join(), "Logging from inside of a file error hung the logger.");
            }
            finally
            {
                AppDomain.CurrentDomain.FirstChanceException -= LogTheException;
            }

            // The line that was lost, and the one the handler logged about it. Any more would be one error setting off the next.
            m_stallableLogFile.WriteFailure = null;
            Logger.LogInfo("ROOM-AGAIN");
            AssertHoldsOnceEachInOrder(ReadLiveLog(), "ROOM-AGAIN", $"{kLostLinesTag} 2 lines");

            static void LogTheException (object sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
            {
                if (e.Exception is IOException)
                {
                    Logger.LogError("Seen", e.Exception);
                }
            }
        }

        // ---- Slow write reporting ----

        [TestMethod]
        public void SlowWriteThreshold_OffByDefault ()
        {
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            Logger.LogInfo("LINE-ONE");
            Logger.LogInfo("LINE-TWO");

            Assert.AreEqual(0, CountOccurrences(ReadLiveLog(), kSlowWriteReportTag));
        }

        [TestMethod]
        public void SlowWriteThreshold_EachSlowLineGetsExactlyOneReport ()
        {
            // Every write takes longer than a single tick
            Logger.SlowWriteThreshold = TimeSpan.FromTicks(1);
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
            Logger.LogInfo("LINE-ONE");
            Logger.LogInfo("LINE-TWO");

            Assert.AreEqual(2, CountOccurrences(ReadLiveLog(), kSlowWriteReportTag), "One report per slow line, and a report is never itself reported on.");
        }

        [TestMethod]
        public void SlowWriteThreshold_AStallGetsOneReport_WithTheLinesBehindIt ()
        {
            const int kSlowWriteThresholdMs = 50;

            Logger.FlushMode = eLogFlushMode.FlushToOS;
            Logger.WriteWaitLimit = kShortWriteWaitLimit;
            this.StartStallableLogFile();
            Logger.SlowWriteThreshold = TimeSpan.FromMilliseconds(kSlowWriteThresholdMs);
            this.StallWithOneLineStuck("STUCK-LINE");
            Logger.LogInfo("BEHIND-ONE");
            Logger.LogInfo("BEHIND-TWO");
            Logger.LogError("BEHIND-THREE");

            // Only has to be at least this long, so a slow machine can't upset it
            Thread.Sleep(kSlowWriteThresholdMs);
            m_stallableLogFile.Release();
            Assert.IsTrue(LoggerTestHelpers.WaitFor(() => ReadLiveLog().Contains(kSlowWriteReportTag)), "The stall was never reported.");

            Logger.SlowWriteThreshold = TimeSpan.Zero;
            Logger.ForceFlushToFile();
            string logText = ReadLiveLog();
            Match report = Regex.Match(logText, @"\[Logger\] Slow log write: ([\d.]+)ms, with (\d+) lines queued behind it");
            Assert.IsTrue(report.Success, $"The report isn't in the format searches look for: {logText}");
            Assert.AreEqual(1, CountOccurrences(logText, kSlowWriteReportTag), "One stall should get one report.");
            Assert.IsTrue(Double.Parse(report.Groups[1].Value, CultureInfo.InvariantCulture) >= kSlowWriteThresholdMs, "The report should say how long the write took.");
            Assert.AreEqual("3", report.Groups[2].Value, "The report should say how many lines queued up behind the write.");
        }

        // ---- Default formats ----

        [TestMethod]
        public void DefaultDateTimeFormat_TellsMorningFromAfternoon ()
        {
            var morning = new DateTime(2026, 9, 28, 2, 15, 30);
            Assert.AreNotEqual(
                morning.ToString(Logger.DateTimeFormat),
                morning.AddHours(12).ToString(Logger.DateTimeFormat),
                "2am and 2pm come out the same with the default timestamp format."
            );
        }

        [TestMethod]
        public void DefaultLogFilenameFormat_TellsMorningFromAfternoon ()
        {
            var morning = new DateTime(2026, 9, 28, 2, 15, 30);
            Assert.AreNotEqual(
                String.Format(Logger.LogFilenameFormat, morning),
                String.Format(Logger.LogFilenameFormat, morning.AddHours(12)),
                "Logs started at 2am and 2pm get the same file name with the default format."
            );
        }

        /// <summary>
        /// Starts a log file whose writes the test can hold up through <see cref="m_stallableLogFile"/>.
        /// </summary>
        private void StartStallableLogFile ()
        {
            Logger.LogFileOpener = this.OpenStallableLogFile;
            Logger.CreateAndStartWritingToLogFileIn(m_tempDir);
        }

        private FileStream OpenStallableLogFile (string path)
        {
            // Only the first is ever stalled. Anything opened after it is just another log file.
            var logFile = new StallableFileStream(path);
            m_stallableLogFile ??= logFile;
            return logFile;
        }

        /// <summary>
        /// Stalls the file with a line stuck on its way in, and leaves the logger knowing it. The limit stays at
        /// <see cref="kShortWriteWaitLimit"/>.
        /// </summary>
        private void StallWithOneLineStuck (string line)
        {
            Logger.WriteWaitLimit = kShortWriteWaitLimit;
            m_stallableLogFile.Stall();
            Logger.LogInfo(line);
            Assert.IsTrue(m_stallableLogFile.WaitForStuckWrite(LoggerTestHelpers.kWaitTimeout), "The line never got as far as the file.");
        }

        private static void AssertHoldsOnceEachInOrder (string logText, params string[] fragments)
        {
            int previousIndex = -1;
            foreach (string fragment in fragments)
            {
                Assert.AreEqual(1, CountOccurrences(logText, fragment), $"Expected exactly one '{fragment}' in the log.");
                int index = logText.IndexOf(fragment, StringComparison.Ordinal);
                Assert.IsTrue(index > previousIndex, $"'{fragment}' is out of order in the log.");
                previousIndex = index;
            }
        }

        private static string ReadLiveLog () => LoggerTestHelpers.ReadFileShared(Logger.LogFilePath);

        private static int CountOccurrences (string text, string fragment) => LoggerTestHelpers.CountOccurrences(text, fragment);

        private static List<DateTime> ReadTimestamps (string logText)
        {
            var stamps = new List<DateTime>();
            foreach (string line in logText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
            {
                // Lines look like: [Info] <timestamp> |   <message>
                int start = line.IndexOf("] ") + 2;
                int end = line.IndexOf(" |");
                stamps.Add(
                    DateTime.ParseExact(line.Substring(start, end - start), kSortableTimestampFormat, CultureInfo.InvariantCulture)
                );
            }

            return stamps;
        }
    }


    // =====================================================================================
    // LoggerCrashSafetyTests
    // Runs the crash host, which logs a known run of lines and then dies with none of the
    // normal shutdown, and counts what made it into the file. A line the OS has been handed
    // survives the process dying by any means, so with either flush mode every line has to
    // be there - right up to the last one before the process went down.
    // =====================================================================================

    [TestClass]
    public class LoggerCrashSafetyTests
    {
        private const string kCrashHostFileName = "AJut.Core.CrashHost.exe";
        private static readonly TimeSpan kCrashHostTimeout = TimeSpan.FromSeconds(60);

        private string m_tempDir;

        [TestInitialize]
        public void TestSetup ()
        {
            // The crash host is a Windows exe, so off Windows these are skipped (inconclusive) rather than failed
            if (!OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("Windows only: the crash host is a Windows exe");
            }

            m_tempDir = Path.Combine(Path.GetTempPath(), $"AJut_LoggerCrashTests_{Guid.NewGuid():N}");
        }

        [TestCleanup]
        public void TestCleanup ()
        {
            try
            {
                if (Directory.Exists(m_tempDir))
                {
                    Directory.Delete(m_tempDir, true);
                }
            }
            catch { }
        }

        [TestMethod]
        [DataRow(eCrashHostDeath.FailFast)]
        public void FlushToOS_EveryLineSurvivesTheProcessDying (eCrashHostDeath death)
        {
            this.AssertEveryLineSurvives(death, eLogFlushMode.FlushToOS);
        }

        [TestMethod]
        [DataRow(eCrashHostDeath.FailFast)]
        public void FlushToDisk_EveryLineSurvivesTheProcessDying (eCrashHostDeath death)
        {
            this.AssertEveryLineSurvives(death, eLogFlushMode.FlushToDisk);
        }

        [TestMethod]
        [DataRow(eLogFlushMode.FlushToOS)]
        [DataRow(eLogFlushMode.FlushToDisk)]
        public void StalledWrite_ProcessDying_LosesOnlyLinesLoggedSinceItBegan (eLogFlushMode flushMode)
        {
            string logText = this.AssertEveryLineSurvives(eCrashHostDeath.FailFast, flushMode, CrashHostScript.kStallArg);
            Assert.AreEqual(0, LoggerTestHelpers.CountOccurrences(logText, CrashHostScript.kStalledTag), "The file was stalled, so none of these could have been written.");
        }

        [TestMethod]
        public void Buffered_ProcessExitingNormally_KeepsItsLastLines ()
        {
            this.AssertEveryLineSurvives(eCrashHostDeath.NormalExit, eLogFlushMode.Buffered);
        }

        private string AssertEveryLineSurvives (eCrashHostDeath death, eLogFlushMode flushMode, params string[] otherArgs)
        {
            var startInfo = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, kCrashHostFileName))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add(death.ToString());
            startInfo.ArgumentList.Add(flushMode.ToString());
            startInfo.ArgumentList.Add(m_tempDir);
            foreach (string arg in otherArgs)
            {
                startInfo.ArgumentList.Add(arg);
            }

            using (Process crashHost = Process.Start(startInfo))
            {
                if (!crashHost.WaitForExit((int)kCrashHostTimeout.TotalMilliseconds))
                {
                    crashHost.Kill();
                    Assert.Fail($"The crash host never died from {death}.");
                }
            }

            string[] logFiles = Directory.GetFiles(m_tempDir);
            Assert.AreEqual(1, logFiles.Length, "Expected the crash host to leave exactly one log file.");
            string logText = LoggerTestHelpers.ReadFileShared(logFiles[0]);

            Assert.AreEqual(CrashHostScript.kBurstLineCount, LoggerTestHelpers.CountOccurrences(logText, CrashHostScript.kBurstTag), "Burst lines were lost.");
            Assert.AreEqual(1, LoggerTestHelpers.CountOccurrences(logText, CrashHostScript.kErrorTag), "The error line was lost.");
            Assert.AreEqual(CrashHostScript.kTrailingLineCount, LoggerTestHelpers.CountOccurrences(logText, CrashHostScript.kTrailingTag), "Trailing lines were lost.");
            Assert.AreEqual(1, LoggerTestHelpers.CountOccurrences(logText, CrashHostScript.kLastTag), $"The last line before the {death} was lost.");
            return logText;
        }
    }


    /// <summary>
    /// Shared bits for the logger tests: bounded waits (so a broken interleaving fails the test instead of hanging the run),
    /// and reading log files back.
    /// </summary>
    internal static class LoggerTestHelpers
    {
        public static readonly TimeSpan kWaitTimeout = TimeSpan.FromSeconds(5);

        public static bool WaitFor (Func<bool> condition)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                if (timer.Elapsed > kWaitTimeout)
                {
                    return false;
                }

                Thread.Sleep(1);
            }

            return true;
        }

        /// <summary>
        /// Reads a log file even while something still has it open for writing, the way a log viewer would.
        /// </summary>
        public static string ReadFileShared (string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        public static int CountOccurrences (string text, string fragment)
        {
            int count = 0;
            int index = text.IndexOf(fragment, StringComparison.Ordinal);
            while (index >= 0)
            {
                ++count;
                index = text.IndexOf(fragment, index + fragment.Length, StringComparison.Ordinal);
            }

            return count;
        }
    }


    /// <summary>
    /// Logs on a thread of its own, and holds on to anything the log call throws instead of letting it take down the test
    /// host.
    /// </summary>
    internal sealed class LoggingThread
    {
        private readonly Thread m_thread;
        private readonly Action m_log;

        public LoggingThread (string message, eLogVerbosity verbosity = eLogVerbosity.Normal)
            : this(() => Logger.LogInfo(message, verbosity))
        {
        }

        public LoggingThread (Action log, ApartmentState apartment = ApartmentState.MTA)
        {
            m_log = log;
            m_thread = new Thread(this.Run) { IsBackground = true };
            if (OperatingSystem.IsWindows())
            {
                m_thread.SetApartmentState(apartment);
            }

            m_thread.Start();
        }

        public Exception Failure { get; private set; }

        public bool HasFinished => !m_thread.IsAlive;

        /// <summary>
        /// True while the thread is sitting in a wait, as opposed to running or finished
        /// </summary>
        public bool IsBlocked => (m_thread.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0;

        public bool Join () => m_thread.Join(LoggerTestHelpers.kWaitTimeout);

        public void Interrupt () => m_thread.Interrupt();

        public bool WaitUntilBlocked () => LoggerTestHelpers.WaitFor(() => this.IsBlocked);

        private void Run ()
        {
            try
            {
                m_log();
            }
            catch (Exception exc)
            {
                this.Failure = exc;
            }
        }
    }


    /// <summary>
    /// The window calls for checking what a waiting UI thread lets in.
    /// </summary>
    internal static class WindowNatives
    {
        private const uint WM_NULL = 0x0000;
        private const uint SMTO_NORMAL = 0x0000;

        // The parent of a window that is never on screen and only takes messages
        private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx (
            uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param
        );

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout (IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyWindow (IntPtr window);

        public static IntPtr CreateMessageWindow ()
        {
            IntPtr window = CreateWindowEx(0, "STATIC", String.Empty, 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            return window != IntPtr.Zero ? window : throw new System.ComponentModel.Win32Exception();
        }

        /// <summary>
        /// Sends a window a message that does nothing, from another thread.
        /// </summary>
        /// <returns>True if the window's own thread handled it in time</returns>
        public static bool SendMessageAndWait (IntPtr window, int limitMs)
            => SendMessageTimeout(window, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, (uint)limitMs, out _) != IntPtr.Zero;

        public static void Destroy (IntPtr window) => DestroyWindow(window);
    }
}
