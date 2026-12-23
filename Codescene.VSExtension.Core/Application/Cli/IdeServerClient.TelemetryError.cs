// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Models.Cli.Rpc;

namespace Codescene.VSExtension.Core.Application.Cli
{
    public sealed partial class IdeServerClient
    {
        private const string TelemetryErrorMethod = "cs-ide/telemetry-error";

        public async Task<bool> TelemetryErrorAsync(TelemetryErrorParams error, CancellationToken cancellationToken = default)
        {
            try
            {
                var rpc = error == null ? null : await StartedRpcAsync().ConfigureAwait(false);
                if (rpc == null)
                {
                    return false;
                }

                using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeoutCts.CancelAfter(Constants.Timeout.TELEMETRYTIMEOUT);
                    var response = await LoggedRequestAsync(
                        TelemetryErrorMethod,
                        error,
                        () => InvokeOnAsync<TelemetryErrorResponse>(rpc, TelemetryErrorMethod, error, timeoutCts.Token),
                        quietFailures: true).ConfigureAwait(false);
                    return response?.Accepted == true;
                }
            }
            catch (Exception ex)
            {
                _logger.Debug("[cs-ide] telemetry error not sent: " + ex.Message);
                return false;
            }
        }
    }
}
