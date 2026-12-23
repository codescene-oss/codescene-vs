// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Moq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class PromptBuilderTests
    {
        [TestMethod]
        public void FunctionPrompt_HasTheSameLayoutAsTheOtherIdes()
        {
            var text = PromptBuilder.Build(new PromptInput
            {
                FilePath = "src/orders.ts",
                Fn = new PromptFunction { Name = "calculateTotals", StartLine = 42, EndLine = 118 },
                Smells = new[] { new PromptSmell { Category = "Complex Method", Details = "cc = 14", Line = 42, Guidance = "Use EXTRACT FUNCTION.\n\nKeep it small." } },
                RepoInstructions = "Follow CONTRIBUTING.md.\n",
                PersonalInstructions = "  Explain each step.",
            });

            var lines = new[]
            {
                "Fix the CodeScene Code Health issues in #file:src/orders.ts, function `calculateTotals` (lines 42-118).",
                string.Empty,
                "Code smells:",
                "- Complex Method (line 42): cc = 14",
                "  CodeScene guidance:",
                "    Use EXTRACT FUNCTION.",
                string.Empty,
                "    Keep it small.",
                string.Empty,
                "Instructions:",
                "- Keep the behaviour unchanged and refactor in small, safe steps.",
                "- Keep the function's public signature unless a change is required to fix the issue.",
                "- Prefer extracting well-named, cohesive functions over adding comments.",
                "- When done, the CodeScene Code Health of the file should improve. If the CodeScene CodeHealth MCP server is available, use its code_health_review tool to verify.",
                "- If the CodeScene CodeHealth MCP server is available, use its explain_code_health tool for more about a code smell.",
                string.Empty,
                "Repository instructions:",
                "Follow CONTRIBUTING.md.",
                string.Empty,
                "Personal instructions:",
                "Explain each step.",
            };
            Assert.AreEqual(string.Join("\n", lines), text);
        }

        [TestMethod]
        public void TheGuidanceOfACategory_IsGivenOnceAfterAllItsSmells()
        {
            var text = PromptBuilder.Build(new PromptInput
            {
                FilePath = "a.ts",
                Smells = new[]
                {
                    new PromptSmell { Category = "Complex Method", Line = 3, Guidance = "Use EXTRACT FUNCTION." },
                    new PromptSmell { Category = "Large Method", Line = 9 },
                    new PromptSmell { Category = "Complex Method", Line = 20, Guidance = "Use EXTRACT FUNCTION." },
                },
            });

            Assert.AreEqual(1, Occurrences(text, "Use EXTRACT FUNCTION."));
            StringAssert.Contains(text, "- Complex Method (line 3)\n- Complex Method (line 20)\n  CodeScene guidance:\n    Use EXTRACT FUNCTION.\n- Large Method (line 9)");
        }

        [TestMethod]
        public void RepeatedSmells_AreListedOnceAndCustomInstructionsAreOptional()
        {
            var smell = new PromptSmell { Category = "Complex Method", Line = 3 };

            var text = PromptBuilder.Build(new PromptInput { FilePath = "a.ts", Smells = new[] { smell, smell } });

            Assert.AreEqual(1, Occurrences(text, "Complex Method"));
            Assert.DoesNotContain("Repository instructions", text);
            Assert.DoesNotContain("Personal instructions", text);
        }

        [TestMethod]
        public void NoSmells_LeavesTheSmellSectionOut()
        {
            var text = PromptBuilder.Build(new PromptInput { FilePath = "a.ts" });

            Assert.StartsWith("Fix the CodeScene Code Health issues in #file:a.ts.\n\nInstructions:", text);
        }

        [TestMethod]
        [DataRow(7, null, " (line 7)")]
        [DataRow(7, 7, " (line 7)")]
        [DataRow(null, null, "")]
        public void TheFunctionLines_AreShownWhenKnown(int? start, int? end, string expected)
        {
            var text = PromptBuilder.Build(new PromptInput { FilePath = "a.ts", Fn = new PromptFunction { Name = "f", StartLine = start, EndLine = end } });

            StringAssert.StartsWith(text, $"Fix the CodeScene Code Health issues in #file:a.ts, function `f`{expected}.");
        }

        [TestMethod]
        public void ScoreGoal_NamesTheMetricTheTargetAndTheBaseline()
        {
            var text = PromptBuilder.Build(new PromptInput { FilePath = "a.ts", Goal = PromptGoal.Score("code-health", ">=", 9, 6.1) });

            StringAssert.StartsWith(text, "Help me reach a CodeScene Goal in #file:a.ts: code-health must be >= 9 (currently 6.1).");
        }

        [TestMethod]
        public void FindingGoal_SaysWhyItMatters()
        {
            var text = PromptBuilder.Build(new PromptInput { FilePath = "a.ts", Goal = PromptGoal.Finding("It changes every week.") });

            StringAssert.StartsWith(text, "Help me fix the CodeScene Goal for #file:a.ts.\n\nWhy it matters: It changes every week.");
        }

        [TestMethod]
        public void WithGuidance_MatchesCategoriesLooselyAndKeepsExistingGuidance()
        {
            var smells = new[]
            {
                new PromptSmell { Category = "Deep, Nested Complexity" },
                new PromptSmell { Category = "Complex Method", Guidance = "Own." },
                new PromptSmell { Category = "Large Method" },
            };
            var guidance = new[]
            {
                new SmellGuidance { Category = "deep nested complexity", Guidance = "Flatten." },
                new SmellGuidance { Category = "Complex Method", Guidance = "Other." },
            };

            var result = PromptSmells.WithGuidance(smells, guidance);

            CollectionAssert.AreEqual(new[] { "Flatten.", "Own.", null }, result.Select(smell => smell.Guidance).ToArray());
            Assert.IsNull(smells[0].Guidance);
        }

        [TestMethod]
        public void LongInstructions_AreCutOffAndLogged()
        {
            var logger = new Mock<ILogger>();

            var text = PromptInstructions.Cap(new string('x', AiPromptConstants.MAXINSTRUCTIONSLENGTH + 10), "ai-prompt.md", logger.Object);

            Assert.AreEqual(AiPromptConstants.MAXINSTRUCTIONSLENGTH, text.Length);
            logger.Verify(x => x.Warn(It.Is<string>(m => m.Contains("ai-prompt.md")), It.IsAny<bool>()), Times.Once);
            Assert.AreEqual("short", PromptInstructions.Cap("short", "ai-prompt.md", logger.Object));
            logger.Verify(x => x.Warn(It.IsAny<string>(), It.IsAny<bool>()), Times.Once);
        }

        private static int Occurrences(string text, string value)
        {
            return text.Split(new[] { value }, StringSplitOptions.None).Length - 1;
        }
    }
}
