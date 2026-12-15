// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Models.Cli.Review;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Interfaces.Cli
{
    public interface IIdeServerObjectivesClient
    {
        event EventHandler<ServerStartEvent> ServerStarted;

        event EventHandler<JObject> ObjectivesChanged;

        Task<ServerMetadata> StartAsync(CancellationToken cancellationToken = default);

        Task<JObject> ObjectivesAsync(string repoPath, bool? refresh = null, CancellationToken cancellationToken = default);

        Task<JObject> GoalWorkSessionStartAsync(string repoPath, int goalId, CancellationToken cancellationToken = default);

        Task<CliReviewModel> ReviewContentAsync(string repoPath, string relativePath, string content, CancellationToken cancellationToken = default);
    }
}
