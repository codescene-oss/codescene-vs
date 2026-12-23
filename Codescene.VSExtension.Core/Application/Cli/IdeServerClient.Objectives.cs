// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Models.Cli.Review;
using Codescene.VSExtension.Core.Util;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Cli
{
    public sealed partial class IdeServerClient
    {
        public event EventHandler<JObject> ObjectivesChanged;

        public Task<JObject> ObjectivesAsync(string repoPath, bool? refresh = null, CancellationToken cancellationToken = default)
        {
            var parameters = new JObject
            {
                ["repo-path"] = repoPath,
            };
            if (refresh.HasValue)
            {
                parameters["refresh"] = refresh.Value;
            }

            return SendRequestAsync<JObject>("cs-ide/objectives", parameters, cancellationToken);
        }

        public Task<JObject> GoalWorkSessionStartAsync(string repoPath, int goalId, CancellationToken cancellationToken = default)
        {
            var parameters = new JObject
            {
                ["repo-path"] = repoPath,
                ["goal-id"] = goalId,
            };
            return SendRequestAsync<JObject>("cs-ide/goalWorkSessionStart", parameters, cancellationToken);
        }

        public Task<CliReviewModel> ReviewContentAsync(string repoPath, string relativePath, string content, CancellationToken cancellationToken = default)
        {
            var parameters = new JObject
            {
                ["path"] = relativePath,
                ["file-content"] = content,
                ["repo-path"] = repoPath,
            };
            return SendRequestAsync<CliReviewModel>("cs-ide/review", parameters, cancellationToken);
        }

        private void HandleObjectivesChanged(JObject notification)
        {
            if (notification == null)
            {
                return;
            }

            var normalized = (JObject)RpcJsonNormalizer.ToKebabCase(notification);
            _logger.Info("[cs-ide] received objectivesChanged " + LogFields.Format(
                LogFields.Field("repo", (string)normalized["repo-root"]),
                LogFields.Field("state", (string)normalized["state"]),
                LogFields.Field("count", (normalized["objectives"] as JArray)?.Count ?? 0)));
            ObjectivesChanged?.Invoke(this, normalized);
        }
    }
}
