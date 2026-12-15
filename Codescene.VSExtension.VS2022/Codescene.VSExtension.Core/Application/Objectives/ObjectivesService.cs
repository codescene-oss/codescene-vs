// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    [Export(typeof(IObjectivesService))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class ObjectivesService : IObjectivesService, IDisposable
    {
        private readonly IIdeServerObjectivesClient _client;
        private readonly ILogger _logger;
        private readonly object _gate = new object();
        private readonly Dictionary<string, JObject> _snapshots = new Dictionary<string, JObject>();
        private readonly Dictionary<string, int> _pending = new Dictionary<string, int>();
        private ObjectivesContext _context = ObjectivesContext.None;
        private ServerMetadata _metadata;
        private bool _capable;
        private bool _workSessionsCapable;
        private bool _hasSettled;
        private bool _reportedLoading;
        private int _epoch;
        private bool _started;

        [ImportingConstructor]
        public ObjectivesService(IIdeServerObjectivesClient client, ILogger logger)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public event EventHandler Changed;

        public JObject Current
        {
            get
            {
                lock (_gate)
                {
                    return CurrentLocked();
                }
            }
        }

        public bool Loading
        {
            get
            {
                lock (_gate)
                {
                    return LoadingLocked();
                }
            }
        }

        public bool WorkSessionsCapable
        {
            get
            {
                lock (_gate)
                {
                    return _workSessionsCapable;
                }
            }
        }

        public ObjectivesWebviewState WebviewState
        {
            get
            {
                lock (_gate)
                {
                    return new ObjectivesWebviewState(CurrentLocked(), _workSessionsCapable, LoadingLocked());
                }
            }
        }

        public JObject FindSnapshotWithGoal(int goalId)
        {
            lock (_gate)
            {
                var current = CurrentLocked();
                if (current != null && ObjectivesSnapshot.ContainsGoal(current, goalId))
                {
                    return current;
                }

                return _snapshots.Values.FirstOrDefault(snapshot => ObjectivesSnapshot.ContainsGoal(snapshot, goalId));
            }
        }

        public async Task StartAsync()
        {
            lock (_gate)
            {
                if (_started)
                {
                    return;
                }

                _started = true;
            }

            _client.ServerStarted += OnServerStarted;
            _client.ObjectivesChanged += OnObjectivesChanged;
            HandleServerStart(await _client.StartAsync().ConfigureAwait(false));
        }

        public void SetContext(ObjectivesContext context)
        {
            context = context ?? ObjectivesContext.None;
            bool changed;
            bool reload;
            lock (_gate)
            {
                var before = CurrentLocked();
                reload = NeedsLoad(context);
                if (_context.SignedIn && !context.SignedIn)
                {
                    DropSessionLocked();
                }

                _context = context;
                _hasSettled = _hasSettled || context.Settled;
                changed = !JToken.DeepEquals(before, CurrentLocked());
            }

            if (reload)
            {
                _ = LoadAsync();
            }

            Notify(changed);
        }

        public void Dispose()
        {
            _client.ServerStarted -= OnServerStarted;
            _client.ObjectivesChanged -= OnObjectivesChanged;
        }

        private static string PendingKey(int epoch, string repoPath)
        {
            return epoch + "|" + ObjectivesPaths.Key(repoPath);
        }

        private static string RepoRoot(JObject snapshot)
        {
            return (string)snapshot?["repo-root"];
        }

        private void OnServerStarted(object sender, ServerStartEvent e)
        {
            HandleServerStart(e?.Metadata);
        }

        private void OnObjectivesChanged(object sender, JObject snapshot)
        {
            Store(snapshot, null);
        }

        private void HandleServerStart(ServerMetadata metadata)
        {
            if (metadata == null)
            {
                return;
            }

            bool changed;
            lock (_gate)
            {
                if (ReferenceEquals(metadata, _metadata))
                {
                    return;
                }

                _metadata = metadata;
                var before = CurrentLocked();
                var capabilities = metadata.Capabilities ?? new List<string>();
                _capable = capabilities.Contains(ObjectivesConstants.Capabilities.OBJECTIVES);
                _workSessionsCapable = capabilities.Contains(ObjectivesConstants.Capabilities.GOALWORKSESSIONS);
                _epoch++;
                _hasSettled = _context.Settled;
                _snapshots.Clear();
                changed = !JToken.DeepEquals(before, CurrentLocked());
            }

            _ = LoadAsync();
            Notify(changed);
        }

        private void Store(JObject snapshot, int? epoch)
        {
            var repoRoot = RepoRoot(snapshot);
            if (string.IsNullOrEmpty(repoRoot))
            {
                return;
            }

            bool changed;
            lock (_gate)
            {
                if (!AcceptsLocked(epoch))
                {
                    return;
                }

                var before = CurrentLocked();
                _snapshots[ObjectivesPaths.Key(repoRoot)] = snapshot;
                changed = !JToken.DeepEquals(before, CurrentLocked());
            }

            Notify(changed);
        }

        private async Task LoadAsync()
        {
            string repoPath;
            int epoch;
            string key;
            lock (_gate)
            {
                repoPath = ServableRepo(_context.Settled);
                if (repoPath == null)
                {
                    return;
                }

                epoch = _epoch;
                key = PendingKey(epoch, repoPath);
                TrackPendingLocked(key, 1);
            }

            Notify(false);
            try
            {
                var snapshot = await _client.ObjectivesAsync(repoPath).ConfigureAwait(false);
                var objectives = snapshot?["objectives"] as JArray;
                _logger.Info($"[objectives] requested snapshot repo={RepoRoot(snapshot)} state={(string)snapshot?["state"]} count={objectives?.Count ?? 0}");
                Store(snapshot, epoch);
            }
            catch (Exception ex)
            {
                _logger.Warn($"[objectives] request failed: {ex.Message}");
            }
            finally
            {
                lock (_gate)
                {
                    TrackPendingLocked(key, -1);
                }

                Notify(false);
            }
        }

        private void Notify(bool changed)
        {
            bool loadingChanged;
            lock (_gate)
            {
                var loading = LoadingLocked();
                loadingChanged = loading != _reportedLoading;
                _reportedLoading = loading;
            }

            if (changed || loadingChanged)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        private void TrackPendingLocked(string key, int delta)
        {
            _pending.TryGetValue(key, out var count);
            count += delta;
            if (count > 0)
            {
                _pending[key] = count;
            }
            else
            {
                _pending.Remove(key);
            }
        }

        private JObject CurrentLocked()
        {
            var repoPath = ServableRepo(_hasSettled);
            return repoPath != null && _snapshots.TryGetValue(ObjectivesPaths.Key(repoPath), out var snapshot) ? snapshot : null;
        }

        private bool LoadingLocked()
        {
            var repoPath = ServableRepo(_hasSettled);
            return repoPath != null && _pending.ContainsKey(PendingKey(_epoch, repoPath));
        }

        private string ServableRepo(bool settled)
        {
            return _context.Active && _capable && settled ? _context.RepoPath : null;
        }

        private bool AcceptsLocked(int? epoch)
        {
            return _context.SignedIn && (!epoch.HasValue || epoch.Value == _epoch);
        }

        private void DropSessionLocked()
        {
            _epoch++;
            _hasSettled = false;
            _snapshots.Clear();
        }

        private bool NeedsLoad(ObjectivesContext next)
        {
            if (!next.Settled || string.IsNullOrEmpty(next.RepoPath))
            {
                return false;
            }

            return !_context.Settled
                || string.IsNullOrEmpty(_context.RepoPath)
                || ObjectivesPaths.Key(_context.RepoPath) != ObjectivesPaths.Key(next.RepoPath);
        }
    }
}
