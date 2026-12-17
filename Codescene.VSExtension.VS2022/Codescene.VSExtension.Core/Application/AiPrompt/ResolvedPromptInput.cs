// Copyright (c) CodeScene. All rights reserved.

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class ResolvedPromptInput
    {
        private ResolvedPromptInput(string path, PromptInput input, string failure)
        {
            Path = path;
            Input = input;
            Failure = failure;
        }

        public string Path { get; }

        public PromptInput Input { get; }

        public string Failure { get; }

        public static ResolvedPromptInput Of(string path, PromptInput input)
        {
            return new ResolvedPromptInput(path, input, null);
        }

        public static ResolvedPromptInput Failed(string reason)
        {
            return new ResolvedPromptInput(null, null, reason);
        }
    }
}
