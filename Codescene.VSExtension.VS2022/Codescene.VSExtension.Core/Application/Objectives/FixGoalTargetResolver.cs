// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public static class FixGoalTargetResolver
    {
        public const string GOALNOTFOUND = "goal-not-found";
        public const string FILENOTINGOAL = "file-not-in-goal";
        public const string NOTVIOLATED = "not-violated";
        public const string NOFINDING = "no-finding";
        public const string NOSCORES = "no-scores";

        private static readonly Regex LineSuffix = new Regex(@":\d+$", RegexOptions.Compiled);

        public static FixGoalTarget Resolve(JObject snapshot, int goalId, string path, out string reason)
        {
            reason = null;
            var objective = ObjectivesSnapshot.FindGoal(snapshot, goalId);
            if (objective == null)
            {
                reason = GOALNOTFOUND;
                return null;
            }

            var file = (objective["local"]?["files"] as JArray)?.OfType<JObject>().FirstOrDefault(f => (string)f["path"] == path);
            if (file == null)
            {
                reason = FILENOTINGOAL;
                return null;
            }

            if ((string)file["result"] != "violated")
            {
                reason = NOTVIOLATED;
                return null;
            }

            var repoRoot = ObjectivesSnapshot.RepoRoot(snapshot);
            if ((string)objective["subject"]?["type"] == "recommendation")
            {
                return FindingTarget(objective, file, repoRoot, goalId, path, out reason);
            }

            if (!IsNumber(file["value"]) || !IsNumber(file["comparison-value"]))
            {
                reason = NOSCORES;
                return null;
            }

            return new FixGoalTarget
            {
                GoalId = goalId,
                MetricId = (string)objective["metric-id"],
                Operator = (string)objective["threshold"]?["operator"],
                Target = (double)file["comparison-value"],
                Baseline = (double)file["value"],
                RepoRoot = repoRoot,
                Path = path,
            };
        }

        private static FixGoalTarget FindingTarget(JObject objective, JObject file, string repoRoot, int goalId, string path, out string reason)
        {
            reason = null;
            var finding = FindingOf(objective["subject"]?["recommendation"] as JObject, file["line"]);
            if (finding == null)
            {
                reason = NOFINDING;
                return null;
            }

            return new FixGoalTarget
            {
                GoalId = goalId,
                RepoRoot = repoRoot,
                Path = path,
                Finding = finding,
            };
        }

        private static GoalFinding FindingOf(JObject recommendation, JToken line)
        {
            var issues = IssuesOf(recommendation);
            if (issues.Count == 0 || !IsNumber(line))
            {
                return null;
            }

            return new GoalFinding { Function = FunctionOf(recommendation), Issues = issues, Line = (int)line };
        }

        private static List<string> IssuesOf(JObject recommendation)
        {
            var issues = recommendation?["evidence"]?["code-health-issues"] as JArray;
            return issues?.Select(issue => (string)issue).ToList() ?? new List<string>();
        }

        private static string FunctionOf(JObject recommendation)
        {
            if ((string)recommendation["scope"] != "function")
            {
                return null;
            }

            return LineSuffix.Replace((string)recommendation["target"] ?? string.Empty, string.Empty);
        }

        private static bool IsNumber(JToken token)
        {
            return token != null && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float);
        }
    }
}
