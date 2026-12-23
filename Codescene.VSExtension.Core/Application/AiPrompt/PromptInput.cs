// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class PromptInput
    {
        public string FilePath { get; set; }

        public PromptFunction Fn { get; set; }

        public IReadOnlyList<PromptSmell> Smells { get; set; } = new List<PromptSmell>();

        public PromptGoal Goal { get; set; }

        public string RepoInstructions { get; set; }

        public string PersonalInstructions { get; set; }
    }
}
