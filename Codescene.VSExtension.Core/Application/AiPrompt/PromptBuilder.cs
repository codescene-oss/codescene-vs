// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public static class PromptBuilder
    {
        private static readonly string[] BaseInstructions =
        {
            "Keep the behaviour unchanged and refactor in small, safe steps.",
            "Keep the function's public signature unless a change is required to fix the issue.",
            "Prefer extracting well-named, cohesive functions over adding comments.",
            "When done, the CodeScene Code Health of the file should improve. If the CodeScene CodeHealth MCP server is available, use its code_health_review tool to verify.",
            "If the CodeScene CodeHealth MCP server is available, use its explain_code_health tool for more about a code smell.",
        };

        public static bool HasText(string text)
        {
            return !string.IsNullOrWhiteSpace(text);
        }

        public static string Build(PromptInput input)
        {
            var lines = new List<string> { Headline(input) };
            if (input.Goal?.IsFinding == true && !string.IsNullOrEmpty(input.Goal.Why))
            {
                lines.Add(string.Empty);
                lines.Add($"Why it matters: {input.Goal.Why}");
            }

            lines.AddRange(Section("Code smells", PromptSmells.ByCategory(PromptSmells.Dedupe(input.Smells)).SelectMany(CategoryLines).ToList()));
            lines.AddRange(Section("Instructions", BaseInstructions.Select(line => $"- {line}").ToList()));
            lines.AddRange(OptionalSection("Repository instructions", input.RepoInstructions));
            lines.AddRange(OptionalSection("Personal instructions", input.PersonalInstructions));
            return string.Join("\n", lines);
        }

        private static string Headline(PromptInput input)
        {
            var file = $"#file:{input.FilePath}";
            var where = input.Fn != null ? $"{file}, function `{input.Fn.Name}`{LineRange(input.Fn)}" : file;
            var goal = input.Goal;
            if (goal == null)
            {
                return $"Fix the CodeScene Code Health issues in {where}.";
            }

            if (goal.IsFinding)
            {
                return $"Help me fix the CodeScene Goal for {where}.";
            }

            return $"Help me reach a CodeScene Goal in {where}: {goal.MetricId} must be {goal.Operator} {Number(goal.Target)} (currently {Number(goal.Baseline)}).";
        }

        private static string LineRange(PromptFunction fn)
        {
            if (fn.StartLine == null)
            {
                return string.Empty;
            }

            if (fn.EndLine == null || fn.EndLine == fn.StartLine)
            {
                return $" (line {fn.StartLine})";
            }

            return $" (lines {fn.StartLine}-{fn.EndLine})";
        }

        private static string Number(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static IEnumerable<string> CategoryLines(List<PromptSmell> smells)
        {
            var lines = smells.Select(SmellLine).ToList();
            var guidance = smells.Select(smell => smell.Guidance).FirstOrDefault(g => !string.IsNullOrEmpty(g));
            if (guidance != null)
            {
                lines.Add("  CodeScene guidance:");
                lines.Add(Indent(guidance));
            }

            return lines;
        }

        private static string SmellLine(PromptSmell smell)
        {
            var at = smell.Line != null ? $" (line {smell.Line})" : string.Empty;
            var details = !string.IsNullOrEmpty(smell.Details) ? $": {smell.Details}" : string.Empty;
            return $"- {smell.Category}{at}{details}";
        }

        private static string Indent(string text)
        {
            return string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Select(line => line.Trim().Length > 0 ? $"    {line}" : string.Empty));
        }

        private static IEnumerable<string> Section(string title, IReadOnlyList<string> lines)
        {
            return lines.Count == 0 ? Enumerable.Empty<string>() : new[] { string.Empty, $"{title}:" }.Concat(lines);
        }

        private static IEnumerable<string> OptionalSection(string title, string text)
        {
            return HasText(text) ? Section(title, new[] { text.Trim() }) : Enumerable.Empty<string>();
        }
    }
}
