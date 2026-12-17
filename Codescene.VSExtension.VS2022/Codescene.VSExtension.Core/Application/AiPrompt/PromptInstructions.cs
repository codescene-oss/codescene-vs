// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public static class PromptInstructions
    {
        public static string Cap(string text, string source, ILogger logger)
        {
            if (text == null || text.Length <= AiPromptConstants.MAXINSTRUCTIONSLENGTH)
            {
                return text;
            }

            logger?.Warn($"[ai-prompt] {source} is longer than {AiPromptConstants.MAXINSTRUCTIONSLENGTH} characters and was cut off.");
            return text.Substring(0, AiPromptConstants.MAXINSTRUCTIONSLENGTH);
        }
    }
}
