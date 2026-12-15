// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Models.Agent;
using Codescene.VSExtension.Core.Models.Cli.Review;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class GoalFixResultTests
    {
        private static readonly FixGoalTarget Goal = new FixGoalTarget
        {
            GoalId = 2,
            Operator = "greater-than-or-equal",
            Target = 9.0,
            Baseline = 6.0,
            RepoRoot = "C:\\repo",
            Path = "src/orders.js",
        };

        [TestMethod]
        [DataRow(9.0, "greater-than-or-equal", 9.0, true)]
        [DataRow(9.0, "greater-than", 9.0, false)]
        [DataRow(9.1, "greater-than", 9.0, true)]
        [DataRow(9.0, "less-than", 10.0, false)]
        public void MeetsTarget_FollowsTheOperator(double score, string op, double target, bool expected)
        {
            Assert.AreEqual(expected, GoalFixResult.MeetsTarget(score, op, target));
        }

        [TestMethod]
        [DataRow(9.0, "9.0")]
        [DataRow(6.4, "6.4")]
        [DataRow(6.45, "6.45")]
        [DataRow(6.456, "6.46")]
        [DataRow(10.0, "10.0")]
        public void FormatScore_KeepsAtLeastOneDecimal(double score, string expected)
        {
            Assert.AreEqual(expected, GoalFixResult.FormatScore(score));
        }

        [TestMethod]
        public void FixGoalCode_WithoutContent_KeepsTheOriginal()
        {
            Assert.AreEqual("a\r\nb", GoalFixResult.FixGoalCode(new FixGoalOutput { WholeFileContent = "  " }, "a\r\nb"));
        }

        [TestMethod]
        public void FixGoalCode_FollowsTheLineEndingsOfTheOriginal()
        {
            Assert.AreEqual("x\r\ny", GoalFixResult.FixGoalCode(new FixGoalOutput { WholeFileContent = "x\ny" }, "a\r\nb"));
            Assert.AreEqual("x\ny", GoalFixResult.FixGoalCode(new FixGoalOutput { WholeFileContent = "x\r\ny" }, "a\nb"));
        }

        [TestMethod]
        public void ForScore_ReachingTheTarget_IsReached()
        {
            var result = GoalFixResult.ForScore(new FixGoalOutput(), Goal, "code", 9.2);

            Assert.AreEqual(ObjectivesConstants.Outcomes.REACHED, result.Outcome);
            Assert.AreEqual("Goal reached: 6.0 → 9.2 (target 9.0)", result.Details);
        }

        [TestMethod]
        public void ForScore_AboveTheBaseline_IsImproved()
        {
            var result = GoalFixResult.ForScore(new FixGoalOutput(), Goal, "code", 7.5);

            Assert.AreEqual(ObjectivesConstants.Outcomes.IMPROVED, result.Outcome);
            Assert.AreEqual("Improved: 6.0 → 7.5 (target 9.0)", result.Details);
        }

        [TestMethod]
        public void ForScore_WithoutAScore_IsUnableWithTheExplanation()
        {
            var result = GoalFixResult.ForScore(new FixGoalOutput { Explanation = "Too complex" }, Goal, "code", null);

            Assert.AreEqual(ObjectivesConstants.Outcomes.UNABLE, result.Outcome);
            Assert.AreEqual("Too complex", result.Details);
        }

        [TestMethod]
        public void ForScore_AtTheBaseline_IsUnable()
        {
            Assert.AreEqual(ObjectivesConstants.Outcomes.UNABLE, GoalFixResult.ForScore(new FixGoalOutput(), Goal, "code", 6.0).Outcome);
        }

        [TestMethod]
        public void FindingOutcome_WithNoIssueLeft_IsReached()
        {
            var finding = new GoalFinding { Function = "orders", Issues = new[] { "Complex Method", "Bumpy Road Ahead" }, Line = 12 };

            Assert.AreEqual(ObjectivesConstants.Outcomes.REACHED, GoalFixResult.FindingOutcome(Review(("other:3", "Complex Method")), finding));
        }

        [TestMethod]
        public void FindingOutcome_WithTheFirstIssueGone_IsImproved()
        {
            var finding = new GoalFinding { Function = "orders", Issues = new[] { "Complex Method", "Bumpy Road Ahead" }, Line = 12 };

            Assert.AreEqual(ObjectivesConstants.Outcomes.IMPROVED, GoalFixResult.FindingOutcome(Review(("orders:12", "Bumpy Road Ahead")), finding));
        }

        [TestMethod]
        public void FindingOutcome_WithTheFirstIssueLeft_IsUnable()
        {
            var finding = new GoalFinding { Function = "orders", Issues = new[] { "Complex Method" }, Line = 12 };

            Assert.AreEqual(ObjectivesConstants.Outcomes.UNABLE, GoalFixResult.FindingOutcome(Review(("orders:12", "Complex Method")), finding));
        }

        [TestMethod]
        public void FindingOutcome_ForAFile_CountsTheFileLevelSmells()
        {
            var finding = new GoalFinding { Issues = new[] { "Low Cohesion" }, Line = 1 };
            var review = new CliReviewModel { FileLevelCodeSmells = new List<CliCodeSmellModel> { new CliCodeSmellModel { Category = "Low Cohesion" } } };

            Assert.AreEqual(ObjectivesConstants.Outcomes.UNABLE, GoalFixResult.FindingOutcome(review, finding));
        }

        [TestMethod]
        [DataRow("reached", "Resolved Complex Method, Bumpy Road Ahead in orders")]
        [DataRow("improved", "Resolved Complex Method in orders")]
        [DataRow("unable", "Complex Method in orders remains")]
        public void ForFinding_DescribesTheOutcome(string outcome, string details)
        {
            var finding = new GoalFinding { Function = "orders", Issues = new[] { "Complex Method", "Bumpy Road Ahead" }, Line = 12 };

            Assert.AreEqual(details, GoalFixResult.ForFinding("code", finding, outcome).Details);
        }

        [TestMethod]
        [DataRow(9.2f, "greater-than-or-equal", 9.2, true)]
        [DataRow(9.1f, "greater-than", 9.1, false)]
        [DataRow(9.11f, "greater-than", 9.1, true)]
        public void ScoreOf_ComparesTheReviewScoreAtItsPrintedPrecision(float score, string op, double target, bool meets)
        {
            var reached = GoalFixResult.ScoreOf(new CliReviewModel { Score = score });

            Assert.AreEqual(meets, GoalFixResult.MeetsTarget(reached!.Value, op, target));
        }

        [TestMethod]
        public void ScoreOf_WithoutAScore_IsNull()
        {
            Assert.IsNull(GoalFixResult.ScoreOf(new CliReviewModel()));
            Assert.IsNull(GoalFixResult.ScoreOf(null!));
        }

        [TestMethod]
        public void FixGoalOutput_ReadsTheAgentFile()
        {
            var json = new JObject
            {
                ["schema_version"] = "1",
                ["task_id"] = "fix-goal-1",
                ["fix_result"] = "target_reached",
                ["confidence"] = "high",
                ["explanation"] = "Split the method",
                ["estimated_score"] = 9.4,
                ["whole_file_content"] = "x",
                ["generated_at"] = "2026-12-15T10:00:00Z",
            };

            var output = JsonConvert.DeserializeObject<FixGoalOutput>(json.ToString(), new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });

            Assert.AreEqual("1", output?.SchemaVersion);
            Assert.AreEqual("fix-goal-1", output?.TaskId);
            Assert.AreEqual("target_reached", output?.FixResult);
            Assert.AreEqual("high", output?.Confidence);
            Assert.AreEqual("Split the method", output?.Explanation);
            Assert.AreEqual(9.4, output?.EstimatedScore);
            Assert.AreEqual("x", output?.WholeFileContent);
            Assert.AreEqual("2026-12-15T10:00:00Z", output?.GeneratedAt);
        }

        private static CliReviewModel Review(params (string Function, string Smell)[] smells)
        {
            return new CliReviewModel
            {
                FileLevelCodeSmells = new List<CliCodeSmellModel>(),
                FunctionLevelCodeSmells = smells.Select(smell => new CliReviewFunctionModel
                {
                    Function = smell.Function,
                    CodeSmells = new[] { new CliCodeSmellModel { Category = smell.Smell } },
                }).ToList(),
            };
        }
    }
}
