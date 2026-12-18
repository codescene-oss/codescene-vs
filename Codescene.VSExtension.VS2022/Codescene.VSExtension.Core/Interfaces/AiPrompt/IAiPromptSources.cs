// Copyright (c) CodeScene. All rights reserved.

using System.Threading.Tasks;
using Codescene.VSExtension.Core.Models;

namespace Codescene.VSExtension.Core.Interfaces.AiPrompt
{
    public interface IAiPromptSources
    {
        Task<FileReviewModel> ReviewAsync(string path);

        string RepositoryRoot(string path);

        string ReadRepoInstructions(string repositoryRoot);
    }
}
