// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Exceptions;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Agent;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Interfaces.Refactoring;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Models.Agent;
using Codescene.VSExtension.Core.Models.Cli.Review;
using Moq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class GoalFixRunnerTests
    {
        private const string Body = "function orders() {}\n";
        private const string Fixed = "function orders() { return 1; }\n";

        private static readonly FixGoalTarget ScoreGoal = new FixGoalTarget
        {
            GoalId = 2,
            MetricId = "average-code-health",
            Operator = "greater-than-or-equal",
            Target = 9.0,
            Baseline = 6.0,
            RepoRoot = "C:\\repo",
            Path = "src/orders.js",
        };

        private Mock<IAgentSkillRunner> _runner = null!;
        private Mock<IRefactoringHost> _refactoringHost = null!;
        private Mock<IObjectivesHost> _host = null!;
        private Mock<IIdeServerObjectivesClient> _client = null!;
        private Mock<IProviderKeyStore> _keyStore = null!;
        private Mock<ITelemetryManager> _telemetry = null!;
        private Mock<ILogger> _logger = null!;
        private List<string> _events = null!;
        private List<Dictionary<string, object>> _eventData = null!;
        private List<(ObjectivesNoticeLevel Level, string Message)> _notices = null!;
        private FixGoalJobs _jobs = null!;
        private string _document = null!;
        private string? _choice;
        private GoalFixRunner _fixer = null!;

        private string FullPath => ScoreGoal.FullPath;

        [TestInitialize]
        public void Setup()
        {
            _runner = new Mock<IAgentSkillRunner>();
            _refactoringHost = new Mock<IRefactoringHost>();
            _host = new Mock<IObjectivesHost>();
            _client = new Mock<IIdeServerObjectivesClient>();
            _keyStore = new Mock<IProviderKeyStore>();
            var settings = new Mock<ISettingsProvider>();
            _telemetry = new Mock<ITelemetryManager>();
            _logger = new Mock<ILogger>();
            _events = new List<string>();
            _eventData = new List<Dictionary<string, object>>();
            _notices = new List<(ObjectivesNoticeLevel, string)>();
            _jobs = new FixGoalJobs();
            _document = Body;
            _choice = null;

            _keyStore.Setup(x => x.GetAll()).Returns(new Dictionary<string, string> { { "anthropic", "key" } });
            settings.SetupGet(x => x.AgentModel).Returns("anthropic/claude-sonnet-5-5");
            _telemetry.Setup(x => x.SendTelemetryAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
                .Callback<string, Dictionary<string, object>, CancellationToken>((name, data, _) =>
                {
                    _events.Add(name);
                    _eventData.Add(data);
                })
                .Returns(Task.CompletedTask);
            _refactoringHost.Setup(x => x.ReadDocumentText(It.IsAny<string>())).Returns(() => _document);
            _host.Setup(x => x.ReadSavedTextAsync(It.IsAny<string>())).ReturnsAsync(() => _document);
            _host.Setup(x => x.RunWithProgressAsync(It.IsAny<string>(), It.IsAny<Func<CancellationToken, Task<GoalFixResult>>>()))
                .Returns<string, Func<CancellationToken, Task<GoalFixResult>>>((_, work) => work(CancellationToken.None));
            _host.Setup(x => x.ReplaceAndSaveAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns<string, string, string>((_, expected, text) => Task.FromResult(Swap(expected, text)));
            _host.Setup(x => x.NotifyAsync(It.IsAny<ObjectivesNoticeLevel>(), It.IsAny<string>(), It.IsAny<string[]>()))
                .Callback<ObjectivesNoticeLevel, string, string[]>((level, message, _) => _notices.Add((level, message)))
                .Returns(() => Task.FromResult(_choice));
            ScoresAre(6.0f, 9.2f);
            AgentAnswers(new FixGoalOutput { FixResult = "target_reached", WholeFileContent = Fixed });

            _fixer = new GoalFixRunner(
                _runner.Object,
                _keyStore.Object,
                settings.Object,
                _refactoringHost.Object,
                _host.Object,
                _client.Object,
                _telemetry.Object,
                _jobs,
                _logger.Object);
        }

        [TestMethod]
        public async Task ReachedGoal_IsAppliedSavedAndOffersOpenAndUndo()
        {
            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Fixed, _document);
            CollectionAssert.AreEqual(
                new[] { "ai-fix-task-requested", "ai-fix-task-agent-invoked", "ai-fix-task-suggestion-produced", "ai-fix-task-applied" },
                _events);
            Assert.AreEqual("The Refactoring Agent changed orders.js. Goal reached: 6.0 → 9.2 (target 9.0).", _notices.Single().Message);
            _host.Verify(x => x.NotifyAsync(ObjectivesNoticeLevel.Info, It.IsAny<string>(), GoalFixRunner.OpenAction, GoalFixRunner.UndoAction));
            _client.Verify(x => x.ReviewContentAsync("C:\\repo", "src/orders.js", Fixed, It.IsAny<CancellationToken>()));
            Assert.AreEqual(0, _jobs.Jobs.Count);
        }

        [TestMethod]
        public async Task Telemetry_CarriesTheGoalSourceAndOutcome()
        {
            await _fixer.FixAsync(ScoreGoal, "objectives");

            var applied = _eventData.Last();
            Assert.AreEqual(2, applied["goal-id"]);
            Assert.AreEqual("objectives", applied["source"]);
            Assert.AreEqual("reached", applied["outcome"]);
            Assert.IsTrue(applied.ContainsKey("trace-id"));
            Assert.IsFalse(_eventData.First().ContainsKey("outcome"));
        }

        [TestMethod]
        public async Task FixGoalSkill_GetsTheGoalAndBaseline()
        {
            object? input = null;
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(AgentSkill.FixGoal, "C:\\repo", It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .Callback<AgentSkill, string, object, Action<string>, CancellationToken>((skill, dir, value, progress, token) => input = value)
                .ReturnsAsync(new FixGoalOutput { WholeFileContent = Fixed });

            await _fixer.FixAsync(ScoreGoal, "objectives");

            var goalInput = (FixGoalInput)input!;
            Assert.AreEqual("src/orders.js", goalInput.File);
            Assert.AreEqual(2, goalInput.Goal.Id);
            Assert.AreEqual("average-code-health", goalInput.Goal.MetricId);
            Assert.AreEqual(9.0, goalInput.Goal.Target);
            Assert.AreEqual(6.0, goalInput.Baseline);
            StringAssert.StartsWith(goalInput.TaskId, "fix-goal-");
        }

        [TestMethod]
        public async Task Undo_RestoresTheOriginalFile()
        {
            _choice = GoalFixRunner.UndoAction;

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Body, _document);
            Assert.AreEqual("ai-fix-task-undone", _events.Last());
        }

        [TestMethod]
        public async Task Undo_AfterTheFileChanged_LeavesItAlone()
        {
            _host.Setup(x => x.NotifyAsync(It.IsAny<ObjectivesNoticeLevel>(), It.IsAny<string>(), It.IsAny<string[]>()))
                .Callback<ObjectivesNoticeLevel, string, string[]>((level, message, _) =>
                {
                    _notices.Add((level, message));
                    _document += level == ObjectivesNoticeLevel.Info ? "// edited" : string.Empty;
                })
                .ReturnsAsync(GoalFixRunner.UndoAction);

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Fixed + "// edited", _document);
            Assert.AreEqual("orders.js changed after the goal fix was applied, so it was not undone.", _notices.Last().Message);
            CollectionAssert.DoesNotContain(_events, "ai-fix-task-undone");
        }

        [TestMethod]
        public async Task Open_OpensTheFile()
        {
            _choice = GoalFixRunner.OpenAction;

            await _fixer.FixAsync(ScoreGoal, "objectives");

            _host.Verify(x => x.OpenDocumentAsync(FullPath));
        }

        [TestMethod]
        public async Task NoImprovement_LeavesTheFileAndSaysSo()
        {
            AgentAnswers(new FixGoalOutput { FixResult = "unable_to_fix" });

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Body, _document);
            Assert.AreEqual("The Refactoring Agent found no change that improves orders.js towards the goal.", _notices.Single().Message);
            Assert.AreEqual("ai-fix-task-no-suggestion", _events.Last());
            _client.Verify(x => x.ReviewContentAsync(It.IsAny<string>(), It.IsAny<string>(), Fixed, It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task StaleSnapshotBaseline_IsReplacedByTheScoreOfTheSavedFile()
        {
            object? input = null;
            ScoresAre(8.0f, 7.0f);
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(AgentSkill.FixGoal, It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .Callback<AgentSkill, string, object, Action<string>, CancellationToken>((skill, dir, value, progress, token) => input = value)
                .ReturnsAsync(new FixGoalOutput { FixResult = "improved", WholeFileContent = Fixed });

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(8.0, ((FixGoalInput)input!).Baseline);
            Assert.AreEqual(Body, _document);
            Assert.AreEqual("ai-fix-task-no-suggestion", _events.Last());
        }

        [TestMethod]
        public async Task UnscorableSavedFile_StopsTheFixBeforeTheAgentRuns()
        {
            _client.Setup(x => x.ReviewContentAsync(It.IsAny<string>(), It.IsAny<string>(), Body, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CliReviewModel());

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Body, _document);
            Assert.AreEqual("ai-fix-task-failed", _events.Last());
            _runner.Verify(x => x.RunAsync<FixGoalOutput>(It.IsAny<AgentSkill>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task FileChangedWhileTheAgentRan_IsNotOverwritten()
        {
            AgentAnswersWhileTheUserTypes();

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Body + "// typed", _document);
            Assert.AreEqual(GoalFixRunner.FileChangedWarning, _notices.Single().Message);
            Assert.AreEqual(("ai-fix-task-failed", (object)GoalFixRunner.FileChangedReason), (_events.Last(), _eventData.Last()["reason"]));
        }

        [TestMethod]
        public async Task Cancelling_ReportsCancelledAndStaysQuiet()
        {
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(It.IsAny<AgentSkill>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OperationCanceledException());

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual("ai-fix-task-cancelled", _events.Last());
            Assert.AreEqual(0, _notices.Count);
        }

        [TestMethod]
        public async Task AgentFailure_ReportsTheReasonAndShowsAnError()
        {
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(It.IsAny<AgentSkill>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new AgentFailure(AgentFailureKind.Auth, "no token"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual("ai-fix-task-failed", _events.Last());
            Assert.AreEqual("auth", _eventData.Last()["reason"]);
            Assert.AreEqual((ObjectivesNoticeLevel.Error, "The Refactoring Agent could not fix orders.js. See the CodeScene output for details."), _notices.Single());
        }

        [TestMethod]
        public async Task UnscorableChange_FailsTheFix()
        {
            _client.Setup(x => x.ReviewContentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CliReviewModel());

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Body, _document);
            Assert.AreEqual("ai-fix-task-failed", _events.Last());
        }

        [TestMethod]
        public async Task GoalAlreadyBeingFixed_IsIgnored()
        {
            _jobs.Add(ScoreGoal.GoalId, FullPath);

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(0, _events.Count);
            Assert.IsTrue(_jobs.Has(ScoreGoal.GoalId, FullPath));
        }

        [TestMethod]
        public async Task Job_IsListedWhileTheAgentRuns()
        {
            var listed = false;
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(It.IsAny<AgentSkill>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .Callback(() => listed = _jobs.Has(ScoreGoal.GoalId, FullPath))
                .ReturnsAsync(new FixGoalOutput { WholeFileContent = Fixed });

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.IsTrue(listed);
            Assert.AreEqual(0, _jobs.Jobs.Count);
        }

        [TestMethod]
        public async Task UnsavedFileThatIsNotSaved_IsNotFixed()
        {
            _host.Setup(x => x.ReadSavedTextAsync(It.IsAny<string>())).ReturnsAsync((string)null!);

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(0, _events.Count);
            Assert.AreEqual(0, _jobs.Jobs.Count);
        }

        [TestMethod]
        public async Task MissingProviderKey_OffersToSetItInstead()
        {
            _keyStore.Setup(x => x.GetAll()).Returns(new Dictionary<string, string>());

            await _fixer.FixAsync(ScoreGoal, "objectives");

            _refactoringHost.Verify(x => x.OfferSetApiKeyAsync(It.IsAny<string>()), Times.Once);
            Assert.AreEqual(0, _events.Count);
        }

        [TestMethod]
        public async Task FindingGoal_RunsTheCodeFixOnTheWholeFileAndReviewsIt()
        {
            var goal = new FixGoalTarget
            {
                GoalId = 4,
                RepoRoot = "C:\\repo",
                Path = "src/orders.js",
                Finding = new GoalFinding { Function = "orders", Issues = new[] { "Complex Method" }, Line = 1 },
            };
            object? input = null;
            _runner.Setup(x => x.RunAsync<AgentOutput>(AgentSkill.RenderCodeFix, "C:\\repo", It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .Callback<AgentSkill, string, object, Action<string>, CancellationToken>((skill, dir, value, progress, token) => input = value)
                .ReturnsAsync(new AgentOutput
                {
                    FixResult = "fix_proposed",
                    TaskId = "t",
                    Changes = new[] { new AgentChange { File = "src/orders.js", ChangeType = "whole_file", WholeFileContent = Fixed } },
                });
            _client.Setup(x => x.ReviewContentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CliReviewModel { FileLevelCodeSmells = new List<CliCodeSmellModel>(), FunctionLevelCodeSmells = new List<CliReviewFunctionModel>() });

            await _fixer.FixAsync(goal, "objectives");

            var agentInput = (AgentInput)input!;
            Assert.AreEqual("Complex Method", agentInput.Smell);
            Assert.AreEqual(1, agentInput.Line);
            Assert.AreEqual(Fixed, _document);
            Assert.AreEqual("The Refactoring Agent changed orders.js. Resolved Complex Method in orders.", _notices.Single().Message);
        }

        [TestMethod]
        public async Task FindingGoal_WithoutAChange_LeavesTheFileAndIsNotReviewed()
        {
            var goal = new FixGoalTarget
            {
                GoalId = 4,
                RepoRoot = "C:\\repo",
                Path = "src/orders.js",
                Finding = new GoalFinding { Function = "orders", Issues = new[] { "Complex Method" }, Line = 1 },
            };
            _runner.Setup(x => x.RunAsync<AgentOutput>(AgentSkill.RenderCodeFix, It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AgentOutput
                {
                    FixResult = "fix_proposed",
                    TaskId = "t",
                    Changes = new[] { new AgentChange { File = "src/orders.js", ChangeType = "whole_file", WholeFileContent = Body } },
                });

            await _fixer.FixAsync(goal, "objectives");

            Assert.AreEqual(Body, _document);
            Assert.AreEqual("ai-fix-task-no-suggestion", _events.Last());
            _client.Verify(x => x.ReviewContentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task NoImprovement_LogsTheAgentExplanation()
        {
            AgentAnswers(new FixGoalOutput { FixResult = "unable_to_fix", Explanation = "Already as simple as it gets" });

            await _fixer.FixAsync(ScoreGoal, "objectives");

            _logger.Verify(x => x.Info("Already as simple as it gets", It.IsAny<bool>()));
        }

        [TestMethod]
        public async Task FailingOpen_IsLogged()
        {
            _choice = GoalFixRunner.OpenAction;
            _host.Setup(x => x.OpenDocumentAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("no window"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            _logger.Verify(x => x.Error("[fix-goal] Open or Undo failed", It.IsAny<Exception>()));
        }

        [TestMethod]
        public async Task FailingNotification_IsLogged()
        {
            AgentAnswersWhileTheUserTypes();
            _host.Setup(x => x.NotifyAsync(It.IsAny<ObjectivesNoticeLevel>(), It.IsAny<string>(), It.IsAny<string[]>()))
                .ThrowsAsync(new InvalidOperationException("no shell"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            _logger.Verify(x => x.Error("[fix-goal] Notification failed", It.IsAny<Exception>()));
        }

        [TestMethod]
        public async Task FailingTelemetry_DoesNotStopTheFix()
        {
            _telemetry.Setup(x => x.SendTelemetryAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("offline"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual(Fixed, _document);
            _logger.Verify(x => x.Debug(It.Is<string>(m => m.Contains("ai-fix-task-requested") && m.Contains("offline"))));
        }

        [TestMethod]
        public async Task FailingApply_ReportsTheFailureAndOffersNoUndo()
        {
            _host.Setup(x => x.ReplaceAndSaveAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new IOException("Could not save orders.js"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual("ai-fix-task-failed", _events.Last());
            CollectionAssert.DoesNotContain(_events, "ai-fix-task-applied");
            Assert.AreEqual(ObjectivesNoticeLevel.Error, _notices.Single().Level);
        }

        [TestMethod]
        public async Task FailingUndo_TellsTheUser()
        {
            _choice = GoalFixRunner.UndoAction;
            _host.SetupSequence(x => x.ReplaceAndSaveAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(true)
                .ThrowsAsync(new IOException("Could not save orders.js"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual((ObjectivesNoticeLevel.Error, "Could not open or undo the goal fix in orders.js. See the CodeScene output for details."), _notices.Last());
            CollectionAssert.DoesNotContain(_events, "ai-fix-task-undone");
        }

        [TestMethod]
        public async Task Undo_ComparesAgainstTheAppliedCode()
        {
            _choice = GoalFixRunner.UndoAction;

            await _fixer.FixAsync(ScoreGoal, "objectives");

            _host.Verify(x => x.ReplaceAndSaveAsync(FullPath, Body, Fixed));
            _host.Verify(x => x.ReplaceAndSaveAsync(FullPath, Fixed, Body));
        }

        [TestMethod]
        public async Task UnreadableFile_IsReportedAndNotFixed()
        {
            _host.Setup(x => x.ReadSavedTextAsync(It.IsAny<string>())).ThrowsAsync(new InvalidDataException("The file is not in a Unicode encoding, so it was not changed"));

            await _fixer.FixAsync(ScoreGoal, "objectives");

            Assert.AreEqual((ObjectivesNoticeLevel.Error, "Could not read orders.js: The file is not in a Unicode encoding, so it was not changed"), _notices.Single());
            Assert.AreEqual(0, _events.Count);
        }

        private void ScoresAre(float body, float proposal)
        {
            _client.Setup(x => x.ReviewContentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns<string, string, string, CancellationToken>((repo, path, content, token) =>
                    Task.FromResult(new CliReviewModel { Score = content == Body ? body : proposal }));
        }

        private bool Swap(string expected, string text)
        {
            if (_document != expected)
            {
                return false;
            }

            _document = text;
            return true;
        }

        private void AgentAnswersWhileTheUserTypes()
        {
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(It.IsAny<AgentSkill>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .Callback(() => _document = Body + "// typed")
                .ReturnsAsync(new FixGoalOutput { FixResult = "target_reached", WholeFileContent = Fixed });
        }

        private void AgentAnswers(FixGoalOutput output)
        {
            _runner.Setup(x => x.RunAsync<FixGoalOutput>(It.IsAny<AgentSkill>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(output);
        }
    }
}
