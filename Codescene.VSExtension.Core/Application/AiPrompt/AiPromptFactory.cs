// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Extension;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    [Export(typeof(AiPromptFactory))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class AiPromptFactory
    {
        public const string NOTARGET = "no-target";
        public const string NOFILE = "no-file";
        public const string PERSONALINSTRUCTIONSSOURCE = "AI Prompt: Personal Instructions";

        private readonly IAiPromptSources _sources;
        private readonly GoalPromptResolver _goals;
        private readonly ISettingsProvider _settings;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public AiPromptFactory(IAiPromptSources sources, GoalPromptResolver goals, ISettingsProvider settings, ILogger logger)
        {
            _sources = sources ?? throw new ArgumentNullException(nameof(sources));
            _goals = goals ?? throw new ArgumentNullException(nameof(goals));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<BuiltPrompt> BuildAsync(AiPromptPayload payload)
        {
            var kind = payload?.Target?.Kind;
            var resolved = await ResolveAsync(payload).ConfigureAwait(false);
            if (resolved.Failure != null)
            {
                _logger.Info($"[ai-prompt] Cannot build a prompt for {kind ?? "an unknown target"}: {resolved.Failure}");
                return BuiltPrompt.Failed(kind, resolved.Failure);
            }

            var root = _sources.RepositoryRoot(resolved.Path);
            var input = resolved.Input;
            input.FilePath = RelativePath(resolved.Path, root);
            input.RepoInstructions = RepoInstructions(root);
            input.PersonalInstructions = PromptInstructions.Cap(_settings.AiPromptPersonalInstructions, PERSONALINSTRUCTIONSSOURCE, _logger);
            return BuiltPrompt.Of(kind, input);
        }

        private static string RelativePath(string path, string root)
        {
            if (string.IsNullOrEmpty(root))
            {
                return path;
            }

            var prefix = root.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(path);
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            return full.Substring(prefix.Length).Replace('\\', '/');
        }

        private static PromptFunction FunctionOf(AiPromptTarget target)
        {
            var name = target.Fn?.Name ?? target.FnToRefactor?.Name;
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if (target.Fn?.Range != null)
            {
                return new PromptFunction { Name = name, StartLine = target.Fn.Range.StartLine, EndLine = target.Fn.Range.EndLine };
            }

            var range = target.FnToRefactor?.Range;
            return new PromptFunction { Name = name, StartLine = range?.StartLine, EndLine = range?.EndLine };
        }

        private static List<PromptSmell> MatchingCategories(List<PromptSmell> smells, List<PromptSmell> categories)
        {
            var wanted = new HashSet<string>(categories.Select(smell => smell.Category));
            var matching = smells.Where(smell => wanted.Contains(smell.Category)).ToList();
            return matching.Count > 0 ? matching : smells;
        }

        private Task<ResolvedPromptInput> ResolveAsync(AiPromptPayload payload)
        {
            var target = payload?.Target;
            if (target?.Kind == AiPromptConstants.TargetKinds.GOAL)
            {
                return _goals.ResolveAsync(payload);
            }

            if (target?.Kind != AiPromptConstants.TargetKinds.FILE && target?.Kind != AiPromptConstants.TargetKinds.FUNCTION)
            {
                return Task.FromResult(ResolvedPromptInput.Failed(NOTARGET));
            }

            if (string.IsNullOrEmpty(target.FileName))
            {
                return Task.FromResult(ResolvedPromptInput.Failed(NOFILE));
            }

            return FileOrFunctionAsync(payload);
        }

        private async Task<ResolvedPromptInput> FileOrFunctionAsync(AiPromptPayload payload)
        {
            var target = payload.Target;
            var fn = target.Kind == AiPromptConstants.TargetKinds.FUNCTION ? FunctionOf(target) : null;
            var smells = await SmellsForAsync(payload, target.FileName, fn).ConfigureAwait(false);
            return ResolvedPromptInput.Of(target.FileName, new PromptInput { Fn = fn, Smells = smells });
        }

        private async Task<IReadOnlyList<PromptSmell>> SmellsForAsync(AiPromptPayload payload, string path, PromptFunction fn)
        {
            var given = payload.Smells ?? new List<PromptSmell>();
            if (given.Any(smell => !string.IsNullOrEmpty(smell.Details)))
            {
                return given;
            }

            var review = await _sources.ReviewAsync(path).ConfigureAwait(false);
            var fromReview = MatchingCategories(ReviewSmells.Of(review, fn), given);
            if (fromReview.Count == 0)
            {
                return given;
            }

            var guidance = given.Where(smell => !string.IsNullOrEmpty(smell.Guidance))
                .Select(smell => new SmellGuidance { Category = smell.Category, Guidance = smell.Guidance });
            return PromptSmells.WithGuidance(fromReview, guidance);
        }

        private string RepoInstructions(string root)
        {
            if (string.IsNullOrEmpty(root))
            {
                return null;
            }

            var text = _sources.ReadRepoInstructions(root);
            var source = Path.Combine(new[] { root }.Concat(AiPromptConstants.RepoInstructionsPath).ToArray());
            return PromptInstructions.Cap(text, source, _logger);
        }
    }
}
