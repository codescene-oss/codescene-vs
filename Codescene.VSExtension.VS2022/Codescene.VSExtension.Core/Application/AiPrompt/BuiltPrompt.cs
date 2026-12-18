// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class BuiltPrompt
    {
        private BuiltPrompt(string target, string text, string failure)
        {
            Target = target;
            Text = text;
            Failure = failure;
        }

        public string Target { get; }

        public string Text { get; }

        public string Failure { get; }

        public int SmellCount { get; private set; }

        public bool HasRepoInstructions { get; private set; }

        public bool HasPersonalInstructions { get; private set; }

        public static BuiltPrompt Of(string target, PromptInput input)
        {
            return new BuiltPrompt(target, PromptBuilder.Build(input), null)
            {
                SmellCount = PromptSmells.Dedupe(input.Smells).Count,
                HasRepoInstructions = PromptBuilder.HasText(input.RepoInstructions),
                HasPersonalInstructions = PromptBuilder.HasText(input.PersonalInstructions),
            };
        }

        public static BuiltPrompt Failed(string target, string reason)
        {
            return new BuiltPrompt(target, null, reason);
        }

        public Dictionary<string, object> Telemetry()
        {
            return new Dictionary<string, object>
            {
                { "target", Target },
                { "smell-count", SmellCount },
                { "has-repo-instructions", HasRepoInstructions },
                { "has-personal-instructions", HasPersonalInstructions },
            };
        }
    }
}
