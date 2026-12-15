// Copyright (c) CodeScene. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Codescene.VSExtension.Core.Consts;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class TelemetryEventInventoryTests
    {
        private static readonly string[] ExpectedEvents =
        {
            "session-started", "session-ended",
            "auth-sign-in-started", "auth-sign-in-completed", "auth-sign-in-cancelled", "auth-sign-in-failed",
            "auth-reauthorize-started", "auth-reauthorize-failed", "auth-sign-out", "auth-pat-set", "auth-pat-removed",
            "docs-open-interactive-panel",
            "code-health-monitor-open-settings", "code-health-monitor-open-link", "code-health-monitor-visibility",
            "ai-refactor-requested", "ai-refactor-agent-invoked", "ai-refactor-suggestion-produced", "ai-refactor-no-suggestion",
            "ai-refactor-presented", "ai-refactor-diff-shown", "ai-refactor-copied", "ai-refactor-applied",
            "ai-refactor-discarded", "ai-refactor-failed", "ai-refactor-cancelled",
            "ai-fix-task-requested", "ai-fix-task-agent-invoked", "ai-fix-task-suggestion-produced", "ai-fix-task-no-suggestion",
            "ai-fix-task-applied", "ai-fix-task-failed", "ai-fix-task-cancelled", "ai-fix-task-undone",
        };

        private static readonly string[] FixTaskOnlyStages = { "undone" };

        private static readonly string[] RefactorOnlyStages = { "presented", "diff-shown", "copied", "discarded" };

        private static readonly string[] NonEventFields = { "SOURCEIDE", "REPOSITORYPATHS", "AIREFACTOR", "AIFIXTASK" };

        [TestMethod]
        public void TelemetryConstants_ListExactlyTheEventsTheExtensionCanSend()
        {
            var actual = SentEventNames();

            Assert.HasCount(34, actual);
            CollectionAssert.AreEquivalent(ExpectedEvents, actual);
        }

        [TestMethod]
        public void ProductionCode_NamesTelemetryEventsOnlyThroughTheConstants()
        {
            var root = SolutionDirectory();
            var literal = new Regex(@"SendTelemetry(?:Async)?\(\s*\$?""");
            var offenders = new[] { "Codescene.VSExtension.Core", "Codescene.VSExtension.VS2022" }
                .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories))
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                .Where(path => literal.IsMatch(File.ReadAllText(path)))
                .Select(Path.GetFileName)
                .ToArray();

            CollectionAssert.AreEquivalent(new[] { "RefactoringOrchestrator.cs" }, offenders);
        }

        internal static string[] SentEventNames()
        {
            var fields = typeof(Constants.Telemetry).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).ToList();
            var stageNames = fields.Where(f => f.Name.StartsWith("AISTAGE", StringComparison.Ordinal))
                .Select(f => f.GetRawConstantValue()).OfType<string>().ToList();
            var stages = stageNames.Where(stage => !FixTaskOnlyStages.Contains(stage))
                .Select(stage => $"{Constants.Telemetry.AIREFACTOR}-{stage}")
                .Concat(stageNames.Where(stage => !RefactorOnlyStages.Contains(stage))
                    .Select(stage => $"{Constants.Telemetry.AIFIXTASK}-{stage}"));
            var events = fields.Where(f => !f.Name.StartsWith("AISTAGE", StringComparison.Ordinal) && !NonEventFields.Contains(f.Name))
                .Select(f => f.GetRawConstantValue()).OfType<string>();
            return events.Concat(stages).ToArray();
        }

        private static string SolutionDirectory()
        {
            var dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir, "Codescene.VSExtension.sln")))
                {
                    return dir;
                }

                dir = Directory.GetParent(dir)?.FullName;
            }

            throw new InvalidOperationException("Could not find solution directory");
        }
    }
}
