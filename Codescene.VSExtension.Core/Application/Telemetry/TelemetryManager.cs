// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Codescene.VSExtension.Core.Util;

namespace Codescene.VSExtension.Core.Application.Telemetry
{
    [Export(typeof(ITelemetryManager))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class TelemetryManager : ITelemetryManager
    {
        private readonly ILogger _logger;
        private readonly IIdeServerClient _client;
        private readonly Lazy<IAuthService> _authService;
        private readonly IExtensionMetadataProvider _extensionMetadataProvider;
        private readonly ITelemetryContextProvider _telemetryContext;
        private readonly ITelemetryRepositoryPaths _repositoryPaths;
        private readonly TelemetryRoutingGate<QueuedEvent> _gate;
        private readonly ConcurrentDictionary<Task, byte> _inFlight = new ConcurrentDictionary<Task, byte>();
        private readonly AsyncLocal<bool> _reportingError = new AsyncLocal<bool>();
        private readonly object _sessionLock = new object();
        private bool _sessionStarted;
        private bool _sessionEnded;

        [ImportingConstructor]
        public TelemetryManager(
            ILogger logger,
            IIdeServerClient client,
            IExtensionMetadataProvider extensionMetadataProvider,
            [Import(AllowDefault = true)] ISettingsProvider settingsProvider = null,
            [Import(AllowDefault = true)] ITelemetryRepositoryPaths repositoryPaths = null,
            [Import(AllowDefault = true)] Lazy<IAuthService> authService = null,
            [Import(AllowDefault = true)] ITelemetryContextProvider telemetryContext = null)
            : this(logger, client, extensionMetadataProvider, settingsProvider, repositoryPaths, authService, null, telemetryContext)
        {
        }

        internal TelemetryManager(
            ILogger logger,
            IIdeServerClient client,
            IExtensionMetadataProvider extensionMetadataProvider,
            ISettingsProvider settingsProvider,
            ITelemetryRepositoryPaths repositoryPaths,
            Lazy<IAuthService> authService,
            TimeSpan? routingBound,
            ITelemetryContextProvider telemetryContext = null)
        {
            _logger = logger;
            _client = client;
            _authService = authService;
            _extensionMetadataProvider = extensionMetadataProvider;
            _telemetryContext = telemetryContext ?? new TelemetryContextProvider(logger, extensionMetadataProvider, settingsProvider);
            _repositoryPaths = repositoryPaths;
            _gate = new TelemetryRoutingGate<QueuedEvent>(
                item => _ = TrackAsync(item, CancellationToken.None),
                item => item.Name == Constants.Telemetry.SESSIONSTARTED,
                routingBound);
        }

        internal string SessionId => _telemetryContext.SessionId;

        /// <summary>
        /// Sends a telemetry event with the specified event name and optional additional data.
        /// </summary>
        /// <remarks>
        /// This method builds a telemetry event JSON payload that includes the device ID,
        /// extension version, and any additional data provided. It then sends the event via
        /// a CLI command, using a defined timeout. If telemetry is disabled or an error occurs,
        /// the method logs the issue and returns silently.
        /// </remarks>
        public async Task SendTelemetryAsync(string eventName, Dictionary<string, object> additionalEventData = null, CancellationToken cancellationToken = default)
        {
            _ = _client.UpdateTelemetryContextAsync(CancellationToken.None);
            if (!IsTelemetryAllowed())
            {
                return;
            }

            var start = TakeSessionStart();
            if (start != null)
            {
                await DispatchAsync(start, cancellationToken).ConfigureAwait(false);
            }

            if (eventName == Constants.Telemetry.SESSIONSTARTED)
            {
                return;
            }

            var item = new QueuedEvent(eventName, additionalEventData, DateTime.UtcNow.ToString("o"));
            await DispatchAsync(item, cancellationToken).ConfigureAwait(false);
        }

        public async Task SendErrorTelemetryAsync(Exception ex, string context, CancellationToken cancellationToken = default)
        {
            if (ex == null || !CanReportError())
            {
                return;
            }

            _reportingError.Value = true;
            try
            {
                await _client.UpdateTelemetryContextAsync(cancellationToken).ConfigureAwait(false);
                var repositoryPaths = await ResolveRepositoryPathsAsync(null).ConfigureAwait(false);
                await _client.TelemetryErrorAsync(TelemetryErrorParams.From(ex, context, repositoryPaths), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                _logger.Debug($"Unable to send error telemetry: {e.Message}");
            }
            finally
            {
                _reportingError.Value = false;
            }
        }

        public int HoldRouting() => _gate.Hold();

        public void RoutingReady(int generation) => _gate.Ready(generation);

        public async Task EndSessionAsync(TimeSpan timeout)
        {
            var shouldSendEnd = TakeSessionEnd();
            if (shouldSendEnd && IsTelemetryAllowed())
            {
                var item = new QueuedEvent(Constants.Telemetry.SESSIONENDED, null, DateTime.UtcNow.ToString("o"));
                if (!_gate.TryEnqueue(item))
                {
                    _ = TrackAsync(item, CancellationToken.None);
                }
            }

            _gate.Close();

            var pending = _inFlight.Keys.ToList();
            if (pending.Count == 0)
            {
                return;
            }

            await Task.WhenAny(Task.WhenAll(pending), Task.Delay(timeout)).ConfigureAwait(false);
        }

        private static IReadOnlyList<string> ToPathList(object value)
        {
            switch (value)
            {
                case string single:
                    return string.IsNullOrEmpty(single) ? null : new[] { single };
                case IEnumerable<string> many:
                    return many.Where(p => !string.IsNullOrEmpty(p)).ToList();
                default:
                    return null;
            }
        }

        private QueuedEvent TakeSessionStart()
        {
            lock (_sessionLock)
            {
                if (_sessionStarted || _sessionEnded)
                {
                    return null;
                }

                _sessionStarted = true;
                return new QueuedEvent(Constants.Telemetry.SESSIONSTARTED, null, DateTime.UtcNow.ToString("o"));
            }
        }

        private bool TakeSessionEnd()
        {
            lock (_sessionLock)
            {
                if (!_sessionStarted || _sessionEnded)
                {
                    return false;
                }

                _sessionEnded = true;
                return true;
            }
        }

        private void ForgetDroppedSessionStart()
        {
            lock (_sessionLock)
            {
                if (!_sessionEnded)
                {
                    _sessionStarted = false;
                }
            }
        }

        private async Task DispatchAsync(QueuedEvent item, CancellationToken cancellationToken)
        {
            if (_gate.TryEnqueue(item))
            {
                return;
            }

            await TrackAsync(item, cancellationToken).ConfigureAwait(false);
        }

        private Task TrackAsync(QueuedEvent item, CancellationToken cancellationToken)
        {
            var task = PostAsync(item, cancellationToken);
            _inFlight.TryAdd(task, 0);
            _ = task.ContinueWith(t => _inFlight.TryRemove(t, out _), TaskScheduler.Default);
            return task;
        }

        private async Task PostAsync(QueuedEvent item, CancellationToken cancellationToken)
        {
            try
            {
                if (!IsTelemetryAllowed())
                {
                    if (item.Name == Constants.Telemetry.SESSIONSTARTED)
                    {
                        ForgetDroppedSessionStart();
                    }

                    return;
                }

                var data = item.Data == null ? null : new Dictionary<string, object>(item.Data);
                var repositoryPaths = await ResolveRepositoryPathsAsync(data).ConfigureAwait(false);

                var telemetryEvent = TelemetryUtils.CreateTelemetryEvent(
                    item.Name,
                    CurrentUserId(),
                    _extensionMetadataProvider.GetVersion(),
                    _extensionMetadataProvider.GetEditorVersion());
                telemetryEvent.EventTime = item.EventTime;
                telemetryEvent.SessionId = _telemetryContext.SessionId;
                telemetryEvent.ProcessPlatform = TelemetryUtils.ProcessPlatform();
                telemetryEvent.ProcessArch = TelemetryUtils.ProcessArch();

                string eventJson = TelemetryUtils.GetTelemetryEventJson(telemetryEvent, data, repositoryPaths);
                if (string.IsNullOrEmpty(eventJson))
                {
                    return;
                }

                var eventPayload = TelemetryUtils.ParseTelemetryEventPayload(eventJson);
                using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeoutCts.CancelAfter(Constants.Timeout.TELEMETRYTIMEOUT);
                    await _client.TelemetryAsync(eventPayload, timeoutCts.Token);
                }
            }
            catch (Exception e)
            {
                _logger.Debug($"Unable to send telemetry event: {e.Message}");
            }
        }

        private async Task<IReadOnlyList<string>> ResolveRepositoryPathsAsync(Dictionary<string, object> data)
        {
            if (data != null && data.TryGetValue(Constants.Telemetry.REPOSITORYPATHS, out var explicitPaths))
            {
                data.Remove(Constants.Telemetry.REPOSITORYPATHS);
                return ToPathList(explicitPaths);
            }

            if (_repositoryPaths == null)
            {
                return null;
            }

            try
            {
                return await _repositoryPaths.GetWorkspaceRepositoryPathsAsync().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                _logger.Debug($"Unable to resolve telemetry repository paths: {e.Message}");
                return null;
            }
        }

        private string CurrentUserId()
        {
            try
            {
                var snapshot = _authService?.Value?.Current;
                return snapshot != null && snapshot.Active ? AuthStatusFields.UserId(snapshot.Status) : null;
            }
            catch (Exception e)
            {
                _logger.Debug($"Unable to resolve telemetry user id: {e.Message}");
                return null;
            }
        }

        private bool IsTelemetryAllowed() => _telemetryContext.IsTelemetryAllowed();

        private bool CanReportError() => !_reportingError.Value && IsTelemetryAllowed();

        private sealed class QueuedEvent
        {
            public QueuedEvent(string name, Dictionary<string, object> data, string eventTime)
            {
                Name = name;
                Data = data;
                EventTime = eventTime;
            }

            public string Name { get; }

            public Dictionary<string, object> Data { get; }

            public string EventTime { get; }
        }
    }
}
