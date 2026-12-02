// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Models.Cli.Review;

namespace Codescene.VSExtension.Core.Application.Cli
{
    [Export(typeof(ICliExecutor))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public partial class CliExecutor : ICliExecutor
    {
        private readonly ILogger _logger;
        private readonly IIdeServerClient _client;
        private readonly ICacheStorageService _cacheStorage;
        private readonly ISettingsProvider _settingsProvider;

        [ImportingConstructor]
        public CliExecutor(
            ILogger logger,
            IIdeServerClient client,
            ICacheStorageService cacheStorage,
            ISettingsProvider settingsProvider)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _cacheStorage = cacheStorage ?? throw new ArgumentNullException(nameof(cacheStorage));
            _settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
        }

        public Task<string> GetDeviceIdAsync(CancellationToken cancellationToken = default)
        {
            return TryReadServerValueAsync(
                async token => await _client.DeviceIdAsync(token),
                "Could not get device ID",
                cancellationToken);
        }

        public Task<string> GetFileVersionAsync(CancellationToken cancellationToken = default)
        {
            return TryReadServerValueAsync(
                async token =>
                {
                    var metadata = await _client.StartAsync(token);
                    return metadata?.Sha;
                },
                "Could not get CLI version",
                cancellationToken);
        }

        private async Task<string> TryReadServerValueAsync(
            Func<CancellationToken, Task<string>> read,
            string errorMessage,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return (await read(cancellationToken))?.Trim() ?? string.Empty;
            }
            catch (Exception e)
            {
                _logger.Error(errorMessage, e);
                return string.Empty;
            }
        }
    }
}
