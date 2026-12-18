// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel.Composition;
using System.Linq;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Objectives;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    [Export(typeof(GoalPromptResolver))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class GoalPromptResolver
    {
        public const string INVALIDGOAL = "invalid-goal";

        private readonly IObjectivesService _objectives;
        private readonly IAiPromptSources _sources;

        [ImportingConstructor]
        public GoalPromptResolver(IObjectivesService objectives, IAiPromptSources sources)
        {
            _objectives = objectives;
            _sources = sources;
        }

        public async Task<ResolvedPromptInput> ResolveAsync(AiPromptPayload payload)
        {
            var goalId = payload.Target.GoalId;
            var path = payload.Target.Path;
            if (goalId == null || string.IsNullOrEmpty(path))
            {
                return ResolvedPromptInput.Failed(INVALIDGOAL);
            }

            var snapshot = _objectives.FindSnapshotWithGoal(goalId.Value);
            var goal = FixGoalTargetResolver.Resolve(snapshot, goalId.Value, path, out var reason);
            if (goal == null)
            {
                return ResolvedPromptInput.Failed(reason);
            }

            var why = (string)ObjectivesSnapshot.FindGoal(snapshot, goalId.Value)?["subject"]?["recommendation"]?["text"];
            var input = goal.IsFinding ? FindingInput(goal, why, payload) : await ScoreInputAsync(goal, payload);
            return ResolvedPromptInput.Of(goal.FullPath, input);
        }

        private static PromptInput FindingInput(FixGoalTarget goal, string why, AiPromptPayload payload)
        {
            var finding = goal.Finding;
            var issues = finding.Issues.Select(category => new PromptSmell { Category = category, Line = finding.Line }).ToList();
            return new PromptInput
            {
                Fn = finding.Function != null ? new PromptFunction { Name = finding.Function, StartLine = finding.Line } : null,
                Smells = PromptSmells.WithGuidance(issues, payload.SmellGuidance),
                Goal = PromptGoal.Finding(why),
            };
        }

        private async Task<PromptInput> ScoreInputAsync(FixGoalTarget goal, AiPromptPayload payload)
        {
            var review = await _sources.ReviewAsync(goal.FullPath).ConfigureAwait(false);
            return new PromptInput
            {
                Smells = PromptSmells.WithGuidance(ReviewSmells.Of(review), payload.SmellGuidance),
                Goal = PromptGoal.Score(goal.MetricId, goal.Operator, goal.Target, goal.Baseline),
            };
        }
    }
}
