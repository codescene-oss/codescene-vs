// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Application.Cache.Review;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Git;
using Codescene.VSExtension.Core.Models;
using Codescene.VSExtension.Core.Models.Cache.Review;
using Codescene.VSExtension.Core.Util;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    [Export(typeof(IAiPromptSources))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class AiPromptSources : IAiPromptSources
    {
        private readonly IOpenDocumentContentProvider _documents;
        private readonly ICodeReviewer _reviewer;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public AiPromptSources(IOpenDocumentContentProvider documents, ICodeReviewer reviewer, ILogger logger)
        {
            _documents = documents;
            _reviewer = reviewer;
            _logger = logger;
        }

        public async Task<FileReviewModel> ReviewAsync(string path)
        {
            try
            {
                var content = await _documents.GetContentForReviewAsync(path).ConfigureAwait(false) ?? File.ReadAllText(path);
                var cached = new ReviewCacheService().Get(new ReviewCacheQuery(content, path));
                if (cached != null)
                {
                    return cached;
                }

                var (review, _) = await _reviewer.ReviewWithDeltaAsync(path, content).ConfigureAwait(false);
                return review;
            }
            catch (Exception ex)
            {
                _logger.Warn($"[ai-prompt] No review for {Path.GetFileName(path)}: {ex.Message}");
                return null;
            }
        }

        public string RepositoryRoot(string path)
        {
            var directory = Path.GetDirectoryName(path);
            return string.IsNullOrEmpty(directory) ? null : GitPathDiscovery.TryGetWorkingDirectory(directory);
        }

        public string ReadRepoInstructions(string repositoryRoot)
        {
            var file = Path.Combine(new[] { repositoryRoot }.Concat(AiPromptConstants.RepoInstructionsPath).ToArray());
            try
            {
                return File.Exists(file) ? File.ReadAllText(file) : null;
            }
            catch (Exception ex)
            {
                _logger.Warn($"[ai-prompt] Could not read {file}: {ex.Message}");
                return null;
            }
        }
    }
}
