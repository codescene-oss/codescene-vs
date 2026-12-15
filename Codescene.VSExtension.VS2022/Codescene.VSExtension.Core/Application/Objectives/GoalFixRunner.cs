// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Application.Agent;
using Codescene.VSExtension.Core.Application.Refactoring;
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
using Codescene.VSExtension.Core.Models.Cli;
using Codescene.VSExtension.Core.Models.Cli.Refactor;
using Codescene.VSExtension.Core.Util;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    [Export(typeof(GoalFixRunner))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class GoalFixRunner
    {
        public const string OpenAction = "Open";
        public const string UndoAction = "Undo";
        public const string FileChangedWarning = "The file changed after the CodeScene Refactoring Agent read it. Run the goal fix again on the current file.";
        public const string FileChangedReason = "file-changed";

        private const string AgentVocabulary = "https://codescene.io/schemas/code-health-fix#";

        private readonly IAgentSkillRunner _runner;
        private readonly IProviderKeyStore _keyStore;
        private readonly ISettingsProvider _settings;
        private readonly IRefactoringHost _refactoringHost;
        private readonly IObjectivesHost _host;
        private readonly IIdeServerObjectivesClient _client;
        private readonly ITelemetryManager _telemetry;
        private readonly FixGoalJobs _jobs;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public GoalFixRunner(
            IAgentSkillRunner runner,
            IProviderKeyStore keyStore,
            ISettingsProvider settings,
            IRefactoringHost refactoringHost,
            IObjectivesHost host,
            IIdeServerObjectivesClient client,
            ITelemetryManager telemetry,
            FixGoalJobs jobs,
            ILogger logger)
        {
            _runner = Guard.NotNull(runner, nameof(runner));
            _keyStore = Guard.NotNull(keyStore, nameof(keyStore));
            _settings = Guard.NotNull(settings, nameof(settings));
            _refactoringHost = Guard.NotNull(refactoringHost, nameof(refactoringHost));
            _host = Guard.NotNull(host, nameof(host));
            _client = Guard.NotNull(client, nameof(client));
            _telemetry = Guard.NotNull(telemetry, nameof(telemetry));
            _jobs = Guard.NotNull(jobs, nameof(jobs));
            _logger = Guard.NotNull(logger, nameof(logger));
        }

        public async Task FixAsync(FixGoalTarget goal, string source)
        {
            var fileName = goal.FullPath;
            if (!_jobs.Add(goal.GoalId, fileName))
            {
                _logger.Info($"[fix-goal] Ignoring goal {goal.GoalId} {goal.Path}: it is already being fixed");
                return;
            }

            try
            {
                var body = await ReadBodyAsync(goal, fileName).ConfigureAwait(false);
                if (body == null || await OfferedProviderKeyAsync().ConfigureAwait(false))
                {
                    return;
                }

                var request = new GoalFixRequest(goal, fileName, source);
                SendStage(request, Constants.Telemetry.AISTAGEREQUESTED);
                await RunAsync(request, body).ConfigureAwait(false);
            }
            finally
            {
                _jobs.Remove(goal.GoalId, fileName);
            }
        }

        internal static FnToRefactorModel WholeFile(string fileName, string body, GoalFinding finding)
        {
            var lines = body.Split('\n');
            var lastLine = lines.Length;
            return new FnToRefactorModel
            {
                Name = Path.GetFileName(fileName),
                Body = body,
                FileType = Path.GetExtension(fileName).TrimStart('.'),
                Range = new CliRangeModel
                {
                    StartLine = 1,
                    StartColumn = 1,
                    EndLine = lastLine,
                    EndColumn = lines[lastLine - 1].TrimEnd('\r').Length + 1,
                },
                RefactoringTargets = finding == null
                    ? new RefactoringTargetModel[0]
                    : new[] { new RefactoringTargetModel { Category = finding.Issues[0], Line = finding.Line } },
            };
        }

        internal static FixGoalInput FixGoalInputFor(FixGoalTarget goal, string taskId)
        {
            return new FixGoalInput
            {
                Context = new JObject { ["@vocab"] = AgentVocabulary },
                TaskId = taskId,
                File = goal.Path,
                Goal = new FixGoalInputGoal
                {
                    Id = goal.GoalId,
                    MetricId = goal.MetricId,
                    Operator = goal.Operator,
                    Target = goal.Target,
                },
                Baseline = goal.Baseline,
            };
        }

        private static string ErrorMessage(string name, Exception ex)
        {
            var reason = RefactoringFailureReason.For(ex) == RefactoringFailureReason.TIMEOUT
                ? " " + ex.Message
                : " See the CodeScene output for details.";
            return $"The Refactoring Agent could not fix {name}.{reason}";
        }

        private async Task<string> ReadBodyAsync(FixGoalTarget goal, string fileName)
        {
            try
            {
                return await _host.ReadSavedTextAsync(fileName).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error($"[fix-goal] Reading {goal.Path} failed", ex);
                _ = NotifyAsync(ObjectivesNoticeLevel.Error, $"Could not read {Path.GetFileName(fileName)}: {ex.Message}");
                return null;
            }
        }

        private async Task<bool> OfferedProviderKeyAsync()
        {
            var storedProviders = _keyStore.GetAll().Keys.ToList();
            var model = AgentModelResolver.Resolve(_settings, storedProviders);
            var missingProvider = ProviderKeyCheck.FindMissing(model, storedProviders, Environment.GetEnvironmentVariable);
            if (missingProvider == null)
            {
                return false;
            }

            await _refactoringHost.OfferSetApiKeyAsync(ProviderKeyCheck.MissingMessage(missingProvider, model)).ConfigureAwait(false);
            return true;
        }

        private async Task RunAsync(GoalFixRequest request, string body)
        {
            var name = Path.GetFileName(request.FileName);
            var result = await AwaitResultAsync(request, name, body).ConfigureAwait(false);
            if (result == null)
            {
                return;
            }

            request.Outcome = result.Outcome;
            var noSuggestion = result.Outcome == ObjectivesConstants.Outcomes.UNABLE || result.Code == body;
            SendStage(request, noSuggestion ? Constants.Telemetry.AISTAGENOSUGGESTION : Constants.Telemetry.AISTAGESUGGESTIONPRODUCED);
            if (noSuggestion)
            {
                _ = NotifyAsync(ObjectivesNoticeLevel.Info, $"The Refactoring Agent found no change that improves {name} towards the goal.");
                return;
            }

            if (!await ApplyAsync(request, name, body, result.Code).ConfigureAwait(false))
            {
                return;
            }

            SendStage(request, Constants.Telemetry.AISTAGEAPPLIED);
            _ = OfferOpenAndUndoAsync(request, name, body, result.Code, result.Details);
        }

        private async Task<bool> ApplyAsync(GoalFixRequest request, string name, string body, string code)
        {
            try
            {
                if (await _host.ReplaceAndSaveAsync(request.FileName, body, code).ConfigureAwait(false))
                {
                    return true;
                }

                _ = NotifyAsync(ObjectivesNoticeLevel.Warning, FileChangedWarning);
                SendStage(request, Constants.Telemetry.AISTAGEFAILED, FileChangedReason);
            }
            catch (Exception ex)
            {
                _logger.Error($"[fix-goal] Applying goal {request.Goal.GoalId} to {request.Goal.Path} failed", ex);
                SendStage(request, Constants.Telemetry.AISTAGEFAILED, RefactoringFailureReason.For(ex));
                _ = NotifyAsync(ObjectivesNoticeLevel.Error, ErrorMessage(name, ex));
            }

            return false;
        }

        private async Task<GoalFixResult> AwaitResultAsync(GoalFixRequest request, string name, string body)
        {
            SendStage(request, Constants.Telemetry.AISTAGEAGENTINVOKED);
            try
            {
                return await _host.RunWithProgressAsync(
                    $"Refactoring Agent: fixing {name}",
                    ct => ProduceAsync(request, body, ct)).ConfigureAwait(false);
            }
            catch (Exception ex) when (RefactoringFailureReason.IsCancellation(ex))
            {
                SendStage(request, Constants.Telemetry.AISTAGECANCELLED);
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error($"[fix-goal] Goal {request.Goal.GoalId} {request.Goal.Path} failed", ex);
                SendStage(request, Constants.Telemetry.AISTAGEFAILED, RefactoringFailureReason.For(ex));
                _ = NotifyAsync(ObjectivesNoticeLevel.Error, ErrorMessage(name, ex));
                return null;
            }
        }

        private Task<GoalFixResult> ProduceAsync(GoalFixRequest request, string body, CancellationToken cancellationToken)
        {
            return request.Goal.IsFinding
                ? FixFindingAsync(request, body, cancellationToken)
                : FixScoreAsync(request, body, cancellationToken);
        }

        private async Task<GoalFixResult> FixFindingAsync(GoalFixRequest request, string body, CancellationToken cancellationToken)
        {
            var goal = request.Goal;
            var fn = WholeFile(request.FileName, body, goal.Finding);
            var input = AgentInputBuilder.ForRefactoring(request.TaskId, request.FileName, fn);
            var output = await _runner.RunAsync<AgentOutput>(AgentSkill.RenderCodeFix, goal.RepoRoot, input, null, cancellationToken).ConfigureAwait(false);
            var response = AgentOutputMapper.Map(output, body, fn, request.FileName, _logger);
            if (response.Code == body)
            {
                return GoalFixResult.ForFinding(body, goal.Finding, ObjectivesConstants.Outcomes.UNABLE);
            }

            var review = await _client.ReviewContentAsync(goal.RepoRoot, goal.Path, response.Code, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Could not review the proposed change with CodeScene");
            return GoalFixResult.ForFinding(response.Code, goal.Finding, GoalFixResult.FindingOutcome(review, goal.Finding));
        }

        private async Task<GoalFixResult> FixScoreAsync(GoalFixRequest request, string body, CancellationToken cancellationToken)
        {
            var goal = await WithCurrentBaselineAsync(request.Goal, body, cancellationToken).ConfigureAwait(false);
            _logger.Info($"Agent fix-goal started for task {request.TaskId}");
            var output = await _runner.RunAsync<FixGoalOutput>(AgentSkill.FixGoal, goal.RepoRoot, FixGoalInputFor(goal, request.TaskId), null, cancellationToken).ConfigureAwait(false)
                ?? throw new AgentFailure(AgentFailureKind.Generic, "The Refactoring Agent produced no output");
            _logger.Info($"Agent fix-goal completed for task {request.TaskId}: {output.FixResult}");

            var code = GoalFixResult.FixGoalCode(output, body);
            double? reached = null;
            if (code != body)
            {
                var review = await _client.ReviewContentAsync(goal.RepoRoot, goal.Path, code, cancellationToken).ConfigureAwait(false);
                reached = GoalFixResult.ScoreOf(review) ?? throw new InvalidOperationException("Could not score the proposed change with CodeScene");
            }

            var result = GoalFixResult.ForScore(output, goal, code, reached);
            if (result.Outcome == ObjectivesConstants.Outcomes.UNABLE && !string.IsNullOrEmpty(output.Explanation))
            {
                _logger.Info(output.Explanation);
            }

            return result;
        }

        private async Task<FixGoalTarget> WithCurrentBaselineAsync(FixGoalTarget goal, string body, CancellationToken cancellationToken)
        {
            var review = await _client.ReviewContentAsync(goal.RepoRoot, goal.Path, body, cancellationToken).ConfigureAwait(false);
            var score = GoalFixResult.ScoreOf(review) ?? throw new InvalidOperationException("Could not score the current file with CodeScene");
            return goal.WithBaseline(score);
        }

        private async Task OfferOpenAndUndoAsync(GoalFixRequest request, string name, string body, string applied, string details)
        {
            try
            {
                var choice = await _host.NotifyAsync(ObjectivesNoticeLevel.Info, $"The Refactoring Agent changed {name}. {details}.", OpenAction, UndoAction).ConfigureAwait(false);
                if (choice == OpenAction)
                {
                    await _host.OpenDocumentAsync(request.FileName).ConfigureAwait(false);
                    return;
                }

                if (choice != UndoAction)
                {
                    return;
                }

                if (!await _host.ReplaceAndSaveAsync(request.FileName, applied, body).ConfigureAwait(false))
                {
                    _ = NotifyAsync(ObjectivesNoticeLevel.Warning, $"{name} changed after the goal fix was applied, so it was not undone.");
                    return;
                }

                SendStage(request, Constants.Telemetry.AISTAGEUNDONE);
            }
            catch (Exception ex)
            {
                _logger.Error("[fix-goal] Open or Undo failed", ex);
                _ = NotifyAsync(ObjectivesNoticeLevel.Error, $"Could not open or undo the goal fix in {name}. See the CodeScene output for details.");
            }
        }

        private async Task NotifyAsync(ObjectivesNoticeLevel level, string message)
        {
            try
            {
                await _host.NotifyAsync(level, message).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error("[fix-goal] Notification failed", ex);
            }
        }

        private void SendStage(GoalFixRequest request, string stage, string reason = null)
        {
            var data = new Dictionary<string, object>
            {
                { "trace-id", request.TraceId },
                { "goal-id", request.Goal.GoalId },
            };

            if (!string.IsNullOrEmpty(request.Source))
            {
                data["source"] = request.Source;
            }

            if (request.Outcome != null)
            {
                data["outcome"] = request.Outcome;
            }

            if (reason != null)
            {
                data["reason"] = reason;
            }

            if (!string.IsNullOrEmpty(request.Goal.RepoRoot))
            {
                data[Constants.Telemetry.REPOSITORYPATHS] = new[] { request.Goal.RepoRoot };
            }

            var eventName = $"{Constants.Telemetry.AIFIXTASK}-{stage}";
            _ = SendTelemetryAsync(eventName, data);
        }

        private async Task SendTelemetryAsync(string eventName, Dictionary<string, object> data)
        {
            try
            {
                await _telemetry.SendTelemetryAsync(eventName, data).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Debug($"[fix-goal] Telemetry {eventName} failed: {ex.Message}");
            }
        }

        private sealed class GoalFixRequest
        {
            public GoalFixRequest(FixGoalTarget goal, string fileName, string source)
            {
                Goal = goal;
                FileName = fileName;
                Source = source;
                var id = Guid.NewGuid().ToString();
                TraceId = id;
                TaskId = "fix-goal-" + id;
            }

            public FixGoalTarget Goal { get; }

            public string FileName { get; }

            public string Source { get; }

            public string TraceId { get; }

            public string TaskId { get; }

            public string Outcome { get; set; }
        }
    }
}
