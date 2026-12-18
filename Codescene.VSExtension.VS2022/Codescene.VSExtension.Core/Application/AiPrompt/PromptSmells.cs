// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public static class PromptSmells
    {
        private static readonly Regex NonAlphanumeric = new Regex("[^a-z0-9]", RegexOptions.Compiled);

        public static List<PromptSmell> Dedupe(IEnumerable<PromptSmell> smells)
        {
            var seen = new HashSet<string>();
            return (smells ?? Enumerable.Empty<PromptSmell>())
                .Where(smell => seen.Add($"{smell.Category}|{smell.Line?.ToString() ?? string.Empty}|{smell.Details ?? string.Empty}"))
                .ToList();
        }

        public static List<List<PromptSmell>> ByCategory(IEnumerable<PromptSmell> smells)
        {
            var groups = new List<List<PromptSmell>>();
            var byCategory = new Dictionary<string, List<PromptSmell>>();
            foreach (var smell in smells)
            {
                var key = smell.Category ?? string.Empty;
                if (!byCategory.TryGetValue(key, out var group))
                {
                    group = new List<PromptSmell>();
                    byCategory[key] = group;
                    groups.Add(group);
                }

                group.Add(smell);
            }

            return groups;
        }

        public static List<PromptSmell> WithGuidance(IReadOnlyList<PromptSmell> smells, IEnumerable<SmellGuidance> guidance)
        {
            var list = guidance?.Where(g => g?.Category != null).ToList();
            if (list == null || list.Count == 0)
            {
                return smells.ToList();
            }

            var byCategory = new Dictionary<string, string>();
            foreach (var g in list)
            {
                byCategory[Normalize(g.Category)] = g.Guidance;
            }

            return smells.Select(smell => smell.Guidance != null ? smell : smell.WithGuidance(GuidanceFor(byCategory, smell.Category))).ToList();
        }

        private static string GuidanceFor(Dictionary<string, string> byCategory, string category)
        {
            return byCategory.TryGetValue(Normalize(category), out var guidance) ? guidance : null;
        }

        private static string Normalize(string category)
        {
            return NonAlphanumeric.Replace((category ?? string.Empty).ToLowerInvariant(), string.Empty);
        }
    }
}
