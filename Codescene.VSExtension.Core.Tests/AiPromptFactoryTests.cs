// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Models;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class AiPromptFactoryTests
    {
        private static readonly string RepoRoot = Path.GetFullPath("/work/fake-repo");
        private static readonly string FileName = Path.Combine(RepoRoot, "src", "orders.js");

        private FakeAiPromptSources _sources = null!;
        private Mock<IObjectivesService> _objectives = null!;
        private Mock<ISettingsProvider> _settings = null!;
        private AiPromptFactory _factory = null!;

        [TestInitialize]
        public void Setup()
        {
            _sources = new FakeAiPromptSources { Review = Review(), Root = RepoRoot, RepoInstructions = "Follow CONTRIBUTING.md." };
            _objectives = new Mock<IObjectivesService>();
            _settings = new Mock<ISettingsProvider>();
            _settings.SetupGet(x => x.AiPromptPersonalInstructions).Returns("Explain each step.");
            var logger = new Mock<ILogger>().Object;
            _factory = new AiPromptFactory(_sources, new GoalPromptResolver(_objectives.Object, _sources), _settings.Object, logger);
        }

        [TestMethod]
        public async Task FunctionPrompt_NamesTheFileFunctionSmellsGuidanceAndCustomInstructions()
        {
            var built = await BuildAsync(FunctionTarget(), new PromptSmell { Category = "Complex Method", Details = "cc = 14", Line = 42, Guidance = "Use EXTRACT FUNCTION." });

            StringAssert.Contains(built.Text, "#file:src/orders.js, function `calculateTotals` (lines 42-118)");
            StringAssert.Contains(built.Text, "- Complex Method (line 42): cc = 14");
            StringAssert.Contains(built.Text, "    Use EXTRACT FUNCTION.");
            StringAssert.Contains(built.Text, "Repository instructions:\nFollow CONTRIBUTING.md.\n\nPersonal instructions:\nExplain each step.");
            Assert.IsEmpty(_sources.Reviewed);
        }

        [TestMethod]
        public async Task SmellsWithoutDetails_AreFilledInFromTheReviewOfThatFunction()
        {
            var built = await BuildAsync(FunctionTarget(), new PromptSmell { Category = "Complex Method", Guidance = "Use EXTRACT FUNCTION." });

            StringAssert.Contains(built.Text, "Complex Method (line 42): cc = 14");
            StringAssert.Contains(built.Text, "Use EXTRACT FUNCTION.");
            Assert.DoesNotContain("Bumpy Road Ahead", built.Text);
            Assert.DoesNotContain("Large Method", built.Text);
            Assert.DoesNotContain("Low Cohesion", built.Text);
            CollectionAssert.AreEqual(new[] { FileName }, _sources.Reviewed);
        }

        [TestMethod]
        public async Task FunctionPromptWithoutSmells_TakesAllSmellsOfThatFunction()
        {
            var built = await BuildAsync(FunctionTarget());

            StringAssert.Contains(built.Text, "Complex Method (line 42)");
            StringAssert.Contains(built.Text, "Bumpy Road Ahead (line 50)");
            Assert.DoesNotContain("Large Method", built.Text);
            Assert.DoesNotContain("Low Cohesion", built.Text);
            Assert.AreEqual(2, built.SmellCount);
        }

        [TestMethod]
        public async Task FunctionToRefactorRange_IsUsedWithoutAFunctionRange()
        {
            var target = new AiPromptTarget
            {
                Kind = AiPromptConstants.TargetKinds.FUNCTION,
                FileName = FileName,
                FnToRefactor = new AiPromptFunctionToRefactor { Name = "parseOrder", Range = new AiPromptRefactorRange { StartLine = 130, EndLine = 140 } },
            };

            var built = await BuildAsync(target);

            StringAssert.Contains(built.Text, "function `parseOrder` (lines 130-140)");
            StringAssert.Contains(built.Text, "- Large Method (line 130): 120 lines");
        }

        [TestMethod]
        public async Task FilePromptWithoutSmells_TakesTheWholeReview()
        {
            var built = await BuildAsync(new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.FILE, FileName = FileName });

            StringAssert.Contains(built.Text, "#file:src/orders.js.");
            StringAssert.Contains(built.Text, "Low Cohesion (line 1): 4 groups");
            StringAssert.Contains(built.Text, "Large Method");
            Assert.DoesNotContain("function `", built.Text);
        }

        [TestMethod]
        public async Task FileOutsideTheRepository_KeepsItsFullPath()
        {
            _sources.Root = null;

            var built = await BuildAsync(new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.FILE, FileName = FileName });

            StringAssert.Contains(built.Text, $"#file:{FileName}.");
            Assert.IsFalse(built.HasRepoInstructions);
        }

        [TestMethod]
        public async Task FileOutsideTheRepositoryRoot_KeepsItsFullPath()
        {
            _sources.Root = Path.GetFullPath("/work/other-repo");

            var built = await BuildAsync(new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.FILE, FileName = FileName });

            StringAssert.Contains(built.Text, $"#file:{FileName}.");
        }

        [TestMethod]
        public async Task FunctionTargetWithoutAName_IsAFilePrompt()
        {
            var built = await BuildAsync(new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.FUNCTION, FileName = FileName });

            StringAssert.Contains(built.Text, "#file:src/orders.js.");
            StringAssert.Contains(built.Text, "Low Cohesion (line 1): 4 groups");
            Assert.DoesNotContain("function `", built.Text);
        }

        [TestMethod]
        public async Task SmellsWithoutDetails_AreKeptWhenThereIsNoReview()
        {
            _sources.Review = null;

            var built = await BuildAsync(FunctionTarget(), new PromptSmell { Category = "Complex Method", Line = 42 });

            StringAssert.Contains(built.Text, "Complex Method (line 42)");
            Assert.AreEqual(1, built.SmellCount);
        }

        [TestMethod]
        public async Task FindingGoal_NamesTheIssuesWithGuidanceAndWhyItMatters()
        {
            var goal = FixGoalTargetResolverTests.ScoreGoal();
            goal["subject"] = new JObject
            {
                ["type"] = "recommendation",
                ["recommendation"] = new JObject
                {
                    ["scope"] = "function",
                    ["target"] = "calculateTotals:42",
                    ["text"] = "This hotspot changes every week.",
                    ["evidence"] = new JObject { ["code-health-issues"] = new JArray("Deep, Nested Complexity") },
                },
            };
            _objectives.Setup(x => x.FindSnapshotWithGoal(2)).Returns(FixGoalTargetResolverTests.Snapshot(goal));

            var built = await BuildGoalAsync();

            StringAssert.Contains(built.Text, "Help me fix the CodeScene Goal for #file:src/orders.js, function `calculateTotals` (line 12).");
            StringAssert.Contains(built.Text, "Why it matters: This hotspot changes every week.");
            StringAssert.Contains(built.Text, "- Deep, Nested Complexity (line 12)");
            StringAssert.Contains(built.Text, "Flatten the nesting.");
            Assert.AreEqual(AiPromptConstants.TargetKinds.GOAL, built.Target);
        }

        [TestMethod]
        public async Task ScoreGoal_NamesTheTargetAndTheCurrentSmellsOfTheFile()
        {
            _objectives.Setup(x => x.FindSnapshotWithGoal(2)).Returns(FixGoalTargetResolverTests.Snapshot(FixGoalTargetResolverTests.ScoreGoal()));

            var built = await BuildGoalAsync();

            StringAssert.Contains(built.Text, "average-code-health must be greater-than-or-equal 9 (currently 6)");
            StringAssert.Contains(built.Text, "- Complex Method (line 42): cc = 14");
            StringAssert.Contains(built.Text, "Use EXTRACT FUNCTION.");
            StringAssert.Contains(built.Text, "- Low Cohesion (line 1): 4 groups");
            StringAssert.Contains(built.Text, "Split the module.");
            CollectionAssert.AreEqual(new[] { FileName }, _sources.Reviewed);
        }

        [TestMethod]
        public async Task UnresolvableGoal_FailsWithTheReason()
        {
            var built = await BuildGoalAsync();

            Assert.IsNull(built.Text);
            Assert.AreEqual(FixGoalTargetResolver.GOALNOTFOUND, built.Failure);
            Assert.AreEqual(AiPromptConstants.TargetKinds.GOAL, built.Target);
        }

        [TestMethod]
        public async Task GoalWithoutAPath_Fails()
        {
            var built = await _factory.BuildAsync(new AiPromptPayload { Target = new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.GOAL, GoalId = 2 } });

            Assert.AreEqual(GoalPromptResolver.INVALIDGOAL, built.Failure);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("unknown")]
        public async Task UnknownTarget_Fails(string kind)
        {
            var built = await _factory.BuildAsync(new AiPromptPayload { Target = new AiPromptTarget { Kind = kind, FileName = FileName } });

            Assert.AreEqual(AiPromptFactory.NOTARGET, built.Failure);
        }

        [TestMethod]
        public async Task FileTargetWithoutAFileName_Fails()
        {
            var built = await _factory.BuildAsync(new AiPromptPayload { Target = new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.FILE } });

            Assert.AreEqual(AiPromptFactory.NOFILE, built.Failure);
        }

        [TestMethod]
        public async Task LongCustomInstructions_AreCutOff()
        {
            _sources.RepoInstructions = new string('r', AiPromptConstants.MAXINSTRUCTIONSLENGTH + 1);
            _settings.SetupGet(x => x.AiPromptPersonalInstructions).Returns(new string('p', AiPromptConstants.MAXINSTRUCTIONSLENGTH + 1));

            var built = await BuildAsync(FunctionTarget());

            StringAssert.Contains(built.Text, new string('r', AiPromptConstants.MAXINSTRUCTIONSLENGTH) + "\n");
            Assert.DoesNotContain(new string('r', AiPromptConstants.MAXINSTRUCTIONSLENGTH + 1), built.Text);
            Assert.DoesNotContain(new string('p', AiPromptConstants.MAXINSTRUCTIONSLENGTH + 1), built.Text);
        }

        [TestMethod]
        public async Task BlankCustomInstructions_CountAsNone()
        {
            _sources.RepoInstructions = "  ";
            _settings.SetupGet(x => x.AiPromptPersonalInstructions).Returns(string.Empty);

            var built = await BuildAsync(FunctionTarget());

            Assert.IsFalse(built.HasRepoInstructions);
            Assert.IsFalse(built.HasPersonalInstructions);
            Assert.DoesNotContain("Repository instructions", built.Text);
        }

        internal static AiPromptTarget FunctionTarget()
        {
            return new AiPromptTarget
            {
                Kind = AiPromptConstants.TargetKinds.FUNCTION,
                FileName = FileName,
                Fn = new AiPromptFunction { Name = "calculateTotals", Range = new AiPromptRange { StartLine = 42, EndLine = 118 } },
            };
        }

        internal static FileReviewModel Review()
        {
            return new FileReviewModel
            {
                FileLevel = new List<CodeSmellModel> { Smell("Low Cohesion", "4 groups", 1) },
                FunctionLevel = new List<CodeSmellModel>
                {
                    Smell("Complex Method", "cc = 14", 42, "calculateTotals", 42),
                    Smell("Bumpy Road Ahead", "3 bumps", 50, "calculateTotals", 42),
                    Smell("Large Method", "120 lines", 130, "parseOrder", 130),
                },
            };
        }

        private static CodeSmellModel Smell(string category, string details, int line, string? function = null, int functionLine = 0)
        {
            return new CodeSmellModel
            {
                Category = category,
                Details = details,
                Range = new CodeRangeModel(line, line, 1, 1),
                FunctionName = function,
                FunctionRange = function != null ? new CodeRangeModel(functionLine, functionLine + 10, 1, 1) : null,
            };
        }

        private Task<BuiltPrompt> BuildAsync(AiPromptTarget target, params PromptSmell[] smells)
        {
            return _factory.BuildAsync(new AiPromptPayload { Target = target, Smells = smells.Length > 0 ? smells.ToList() : null });
        }

        private Task<BuiltPrompt> BuildGoalAsync()
        {
            var guidance = new List<SmellGuidance>
            {
                new SmellGuidance { Category = "Complex Method", Guidance = "Use EXTRACT FUNCTION." },
                new SmellGuidance { Category = "Deep, Nested Complexity", Guidance = "Flatten the nesting." },
                new SmellGuidance { Category = "Low Cohesion", Guidance = "Split the module." },
            };
            return _factory.BuildAsync(new AiPromptPayload
            {
                Target = new AiPromptTarget { Kind = AiPromptConstants.TargetKinds.GOAL, GoalId = 2, Path = "src/orders.js" },
                SmellGuidance = guidance,
            });
        }
    }
}
