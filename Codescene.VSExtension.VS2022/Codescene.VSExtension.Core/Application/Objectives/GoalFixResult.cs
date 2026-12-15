// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Models.Agent;
using Codescene.VSExtension.Core.Models.Cli.Review;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public sealed class GoalFixResult
    {
        private static readonly Regex LineSuffix = new Regex(@":\d+$", RegexOptions.Compiled);

        public GoalFixResult(string code, string outcome, string details)
        {
            Code = code;
            Outcome = outcome;
            Details = details;
        }

        public string Code { get; }

        public string Outcome { get; }

        public string Details { get; }

        public static bool MeetsTarget(double score, string op, double target)
        {
            if (op == "greater-than-or-equal")
            {
                return score >= target;
            }

            if (op == "greater-than")
            {
                return score > target;
            }

            return false;
        }

        public static double? ScoreOf(CliReviewModel review)
        {
            var score = review?.Score;
            return score.HasValue ? (double?)(double)(decimal)score.Value : null;
        }

        public static string FormatScore(double score)
        {
            var rounded = Math.Round(score * 100, MidpointRounding.AwayFromZero) / 100;
            var twoDecimals = rounded.ToString("F2", CultureInfo.InvariantCulture);
            return twoDecimals.EndsWith("0", StringComparison.Ordinal)
                ? rounded.ToString("F1", CultureInfo.InvariantCulture)
                : twoDecimals;
        }

        public static string FixGoalCode(FixGoalOutput output, string originalBody)
        {
            var content = output?.WholeFileContent;
            if (string.IsNullOrWhiteSpace(content))
            {
                return originalBody;
            }

            var normalized = content.Replace("\r\n", "\n");
            return originalBody.Contains("\r\n") ? normalized.Replace("\n", "\r\n") : normalized;
        }

        public static string ScoreOutcome(FixGoalTarget goal, double? reached)
        {
            if (!reached.HasValue)
            {
                return ObjectivesConstants.Outcomes.UNABLE;
            }

            if (MeetsTarget(reached.Value, goal.Operator, goal.Target))
            {
                return ObjectivesConstants.Outcomes.REACHED;
            }

            return reached.Value > goal.Baseline ? ObjectivesConstants.Outcomes.IMPROVED : ObjectivesConstants.Outcomes.UNABLE;
        }

        public static GoalFixResult ForScore(FixGoalOutput output, FixGoalTarget goal, string code, double? reached)
        {
            var outcome = ScoreOutcome(goal, reached);
            var baseline = FormatScore(goal.Baseline);
            var score = FormatScore(reached ?? goal.Baseline);
            var target = FormatScore(goal.Target);
            switch (outcome)
            {
                case ObjectivesConstants.Outcomes.REACHED:
                    return new GoalFixResult(code, outcome, $"Goal reached: {baseline} → {score} (target {target})");
                case ObjectivesConstants.Outcomes.IMPROVED:
                    return new GoalFixResult(code, outcome, $"Improved: {baseline} → {score} (target {target})");
                default:
                    return new GoalFixResult(code, outcome, output?.Explanation ?? string.Empty);
            }
        }

        public static string FindingOutcome(CliReviewModel review, GoalFinding finding)
        {
            var present = SmellsAt(review, finding);
            var remaining = finding.Issues.Where(present.Contains).ToList();
            if (remaining.Count == 0)
            {
                return ObjectivesConstants.Outcomes.REACHED;
            }

            return remaining.Contains(finding.Issues[0]) ? ObjectivesConstants.Outcomes.UNABLE : ObjectivesConstants.Outcomes.IMPROVED;
        }

        public static GoalFixResult ForFinding(string code, GoalFinding finding, string outcome)
        {
            return new GoalFixResult(code, outcome, FindingDetails(finding, outcome));
        }

        private static HashSet<string> SmellsAt(CliReviewModel review, GoalFinding finding)
        {
            var functions = (review?.FunctionLevelCodeSmells ?? new List<CliReviewFunctionModel>())
                .Where(fn => finding.Function == null || LineSuffix.Replace(fn.Function ?? string.Empty, string.Empty) == finding.Function);
            var fileSmells = finding.Function == null
                ? (IEnumerable<CliCodeSmellModel>)(review?.FileLevelCodeSmells ?? new List<CliCodeSmellModel>())
                : Enumerable.Empty<CliCodeSmellModel>();
            return new HashSet<string>(fileSmells
                .Concat(functions.SelectMany(fn => fn.CodeSmells ?? new CliCodeSmellModel[0]))
                .Select(smell => smell.Category));
        }

        private static string FindingDetails(GoalFinding finding, string outcome)
        {
            var where = finding.Function != null ? $" in {finding.Function}" : string.Empty;
            switch (outcome)
            {
                case ObjectivesConstants.Outcomes.REACHED:
                    return $"Resolved {string.Join(", ", finding.Issues)}{where}";
                case ObjectivesConstants.Outcomes.IMPROVED:
                    return $"Resolved {finding.Issues[0]}{where}";
                default:
                    return $"{finding.Issues[0]}{where} remains";
            }
        }
    }
}
