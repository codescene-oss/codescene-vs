// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Codescene.VSExtension.Core.Models;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public static class ReviewSmells
    {
        public static List<PromptSmell> Of(FileReviewModel review, PromptFunction fn = null)
        {
            if (review == null)
            {
                return new List<PromptSmell>();
            }

            var fileSmells = fn != null ? Enumerable.Empty<CodeSmellModel>() : review.FileLevel ?? Enumerable.Empty<CodeSmellModel>();
            var fnSmells = (review.FunctionLevel ?? Enumerable.Empty<CodeSmellModel>()).Where(smell => fn == null || InFunction(smell, fn));
            return fnSmells.Concat(fileSmells).Select(ToPromptSmell).ToList();
        }

        private static bool InFunction(CodeSmellModel smell, PromptFunction fn)
        {
            return smell.FunctionName == fn.Name && (fn.StartLine == null || smell.FunctionRange?.StartLine == fn.StartLine);
        }

        private static PromptSmell ToPromptSmell(CodeSmellModel smell)
        {
            return new PromptSmell
            {
                Category = smell.Category,
                Details = smell.Details,
                Line = smell.Range?.StartLine,
            };
        }
    }
}
