// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class FixGoalTargetResolverTests
    {
        [TestMethod]
        public void ScoreGoal_WithAViolatedFile_ResolvesTheScores()
        {
            var target = FixGoalTargetResolver.Resolve(Snapshot(ScoreGoal()), 2, "src/orders.js", out var reason);

            Assert.IsNull(reason);
            Assert.AreEqual(2, target.GoalId);
            Assert.AreEqual("average-code-health", target.MetricId);
            Assert.AreEqual("greater-than-or-equal", target.Operator);
            Assert.AreEqual(9.0, target.Target);
            Assert.AreEqual(6.0, target.Baseline);
            Assert.AreEqual("/work/fake-repo", target.RepoRoot);
            Assert.AreEqual("src/orders.js", target.Path);
            Assert.IsFalse(target.IsFinding);
        }

        [TestMethod]
        public void RecommendationGoal_ResolvesTheFindingWithoutTheLineSuffix()
        {
            var goal = ScoreGoal();
            goal["subject"] = new JObject
            {
                ["type"] = "recommendation",
                ["recommendation"] = new JObject
                {
                    ["scope"] = "function",
                    ["target"] = "orders:12",
                    ["evidence"] = new JObject { ["code-health-issues"] = new JArray("Complex Method", "Bumpy Road Ahead") },
                },
            };

            var target = FixGoalTargetResolver.Resolve(Snapshot(goal), 2, "src/orders.js", out _);

            Assert.IsTrue(target.IsFinding);
            Assert.AreEqual("orders", target.Finding.Function);
            CollectionAssert.AreEqual(new[] { "Complex Method", "Bumpy Road Ahead" }, target.Finding.Issues.ToArray());
            Assert.AreEqual(12, target.Finding.Line);
        }

        [TestMethod]
        public void RecommendationGoal_ForAFile_HasNoFunction()
        {
            var goal = ScoreGoal();
            goal["subject"] = new JObject
            {
                ["type"] = "recommendation",
                ["recommendation"] = new JObject
                {
                    ["scope"] = "file",
                    ["target"] = "src/orders.js",
                    ["evidence"] = new JObject { ["code-health-issues"] = new JArray("Low Cohesion") },
                },
            };

            var target = FixGoalTargetResolver.Resolve(Snapshot(goal), 2, "src/orders.js", out _);

            Assert.IsNull(target.Finding.Function);
        }

        [TestMethod]
        public void RecommendationGoal_WithoutIssues_HasNoFinding()
        {
            var goal = ScoreGoal();
            goal["subject"] = new JObject { ["type"] = "recommendation", ["recommendation"] = new JObject { ["scope"] = "function", ["target"] = "orders" } };

            Assert.IsNull(FixGoalTargetResolver.Resolve(Snapshot(goal), 2, "src/orders.js", out var reason));
            Assert.AreEqual(FixGoalTargetResolver.NOFINDING, reason);
        }

        [TestMethod]
        public void UnknownGoal_IsNotFound()
        {
            Assert.IsNull(FixGoalTargetResolver.Resolve(Snapshot(ScoreGoal()), 3, "src/orders.js", out var reason));
            Assert.AreEqual(FixGoalTargetResolver.GOALNOTFOUND, reason);
            Assert.IsNull(FixGoalTargetResolver.Resolve(null, 2, "src/orders.js", out reason));
            Assert.AreEqual(FixGoalTargetResolver.GOALNOTFOUND, reason);
        }

        [TestMethod]
        public void FileOutsideTheGoal_IsRejected()
        {
            Assert.IsNull(FixGoalTargetResolver.Resolve(Snapshot(ScoreGoal()), 2, "src/other.js", out var reason));
            Assert.AreEqual(FixGoalTargetResolver.FILENOTINGOAL, reason);
        }

        [TestMethod]
        public void PassingFile_IsRejected()
        {
            var goal = ScoreGoal();
            goal["local"]["files"][0]["result"] = "passed";

            Assert.IsNull(FixGoalTargetResolver.Resolve(Snapshot(goal), 2, "src/orders.js", out var reason));
            Assert.AreEqual(FixGoalTargetResolver.NOTVIOLATED, reason);
        }

        [TestMethod]
        public void FileWithoutScores_IsRejected()
        {
            var goal = ScoreGoal();
            ((JObject)goal["local"]["files"][0]).Remove("comparison-value");

            Assert.IsNull(FixGoalTargetResolver.Resolve(Snapshot(goal), 2, "src/orders.js", out var reason));
            Assert.AreEqual(FixGoalTargetResolver.NOSCORES, reason);
        }

        internal static JObject ScoreGoal()
        {
            return new JObject
            {
                ["kind"] = "goal",
                ["id"] = 2,
                ["metric-id"] = "average-code-health",
                ["threshold"] = new JObject { ["operator"] = "greater-than-or-equal", ["value"] = 9.0 },
                ["subject"] = new JObject { ["type"] = "files", ["files"] = new JArray(new JObject { ["path"] = "src/orders.js" }) },
                ["local"] = new JObject
                {
                    ["result"] = "violated",
                    ["files"] = new JArray(new JObject
                    {
                        ["path"] = "src/orders.js",
                        ["result"] = "violated",
                        ["value"] = 6.0,
                        ["comparison-value"] = 9.0,
                        ["line"] = 12,
                    }),
                },
            };
        }

        internal static JObject Snapshot(JObject goal)
        {
            return new JObject
            {
                ["repo-root"] = "/work/fake-repo",
                ["state"] = "ok",
                ["objectives"] = new JArray(goal),
            };
        }
    }
}
