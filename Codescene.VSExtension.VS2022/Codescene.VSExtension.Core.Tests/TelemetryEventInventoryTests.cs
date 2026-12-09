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
        };

        private static readonly string[] NonEventFields = { "SOURCEIDE", "REPOSITORYPATHS", "AIREFACTOR" };

        [TestMethod]
        public void TelemetryConstants_ListExactlyTheEventsTheExtensionCanSend()
        {
            var actual = SentEventNames();

            Assert.HasCount(26, actual);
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
            var stages = fields.Where(f => f.Name.StartsWith("AISTAGE", StringComparison.Ordinal))
                .Select(f => $"{Constants.Telemetry.AIREFACTOR}-{f.GetRawConstantValue()}");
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
