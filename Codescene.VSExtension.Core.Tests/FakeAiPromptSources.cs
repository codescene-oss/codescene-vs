// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Models;

namespace Codescene.VSExtension.Core.Tests
{
    internal sealed class FakeAiPromptSources : IAiPromptSources
    {
        public FileReviewModel? Review { get; set; }

        public string? Root { get; set; }

        public string? RepoInstructions { get; set; }

        public List<string> Reviewed { get; } = new List<string>();

        public Task<FileReviewModel> ReviewAsync(string path)
        {
            Reviewed.Add(path);
            return Task.FromResult(Review!);
        }

        public string RepositoryRoot(string path)
        {
            return Root!;
        }

        public string ReadRepoInstructions(string repositoryRoot)
        {
            return RepoInstructions!;
        }
    }
}
