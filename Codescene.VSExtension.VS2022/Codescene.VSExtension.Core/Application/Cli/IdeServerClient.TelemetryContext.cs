// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using StreamJsonRpc;

namespace Codescene.VSExtension.Core.Application.Cli
{
    public sealed partial class IdeServerClient
    {
        private const string TelemetryContextMethod = "cs-ide/telemetry-context";

        private readonly SemaphoreSlim _telemetryContextSend = new SemaphoreSlim(1, 1);

        private string _sentTelemetryContext;

        public async Task UpdateTelemetryContextAsync(CancellationToken cancellationToken = default)
        {
            if (_telemetryContext == null)
            {
                return;
            }

            var rpc = await StartedRpcAsync().ConfigureAwait(false);
            if (rpc != null)
            {
                await SendTelemetryContextAsync(rpc, true, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task<JsonRpc> StartedRpcAsync()
        {
            Task<ServerMetadata> start;
            lock (_gate)
            {
                start = _startTask;
            }

            if (start == null)
            {
                return null;
            }

            try
            {
                await start.ConfigureAwait(false);
            }
            catch (Exception)
            {
                return null;
            }

            lock (_gate)
            {
                return _rpc;
            }
        }

        private async Task SendTelemetryContextAsync(JsonRpc rpc, bool onlyIfChanged, CancellationToken cancellationToken)
        {
            if (_telemetryContext == null)
            {
                return;
            }

            try
            {
                await _telemetryContextSend.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await SendLatestTelemetryContextAsync(rpc, onlyIfChanged, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _telemetryContextSend.Release();
            }
        }

        private async Task SendLatestTelemetryContextAsync(JsonRpc rpc, bool onlyIfChanged, CancellationToken cancellationToken)
        {
            string sent = null;
            try
            {
                var context = _telemetryContext.Current();
                sent = JsonConvert.SerializeObject(context);
                if (!TakeTelemetryContext(sent, onlyIfChanged))
                {
                    return;
                }

                using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeoutCts.CancelAfter(Constants.Timeout.TELEMETRYTIMEOUT);
                    await LoggedRequestAsync(
                        TelemetryContextMethod,
                        context,
                        () => InvokeOnAsync<JObject>(rpc, TelemetryContextMethod, context, timeoutCts.Token)).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                ForgetTelemetryContext(sent);
                _logger.Debug("[cs-ide] telemetry context not sent: " + ex.Message);
            }
        }

        private bool TakeTelemetryContext(string context, bool onlyIfChanged)
        {
            lock (_gate)
            {
                if (onlyIfChanged && context == _sentTelemetryContext)
                {
                    return false;
                }

                _sentTelemetryContext = context;
                return true;
            }
        }

        private void ForgetTelemetryContext(string context)
        {
            lock (_gate)
            {
                if (context != null && context == _sentTelemetryContext)
                {
                    _sentTelemetryContext = null;
                }
            }
        }
    }
}
