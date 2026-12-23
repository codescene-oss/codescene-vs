// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Objectives;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    [Export(typeof(GoalWorkSessionStarter))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class GoalWorkSessionStarter
    {
        public const string NetworkWarning = "Couldn't reach CodeScene to start the work session. Try again.";
        public const string SignInMessage = "Sign in to CodeScene to use work sessions.";
        public const string SignInAction = "Sign in";
        public const string ReauthorizeMessage = "Re-authorize CodeScene to use work sessions.";
        public const string ReauthorizeAction = "Re-authorize";
        public const string ScopeMissingWarning = "Your access token doesn't allow work sessions.";

        private static readonly Dictionary<string, string> StartResultWarnings = new Dictionary<string, string>
        {
            [ObjectivesConstants.StartResults.GOALINACTIVE] = "This Goal is no longer active, so a work session can't be started.",
            [ObjectivesConstants.StartResults.PARENTINACTIVE] = "This Goal's Policy is inactive, so a work session can't be started.",
            [ObjectivesConstants.StartResults.NETWORK] = NetworkWarning,
        };

        private readonly IIdeServerObjectivesClient _client;
        private readonly IObjectivesService _service;
        private readonly IAuthService _auth;
        private readonly IAuthHost _authHost;
        private readonly IObjectivesHost _host;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public GoalWorkSessionStarter(
            IIdeServerObjectivesClient client,
            IObjectivesService service,
            IAuthService auth,
            IAuthHost authHost,
            IObjectivesHost host,
            ILogger logger)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _authHost = authHost ?? throw new ArgumentNullException(nameof(authHost));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task StartAsync(int goalId)
        {
            if (!_service.WorkSessionsCapable)
            {
                _logger.Info("[goal-work-sessions] Ignoring work session start: capability not present");
                return;
            }

            var snapshot = _service.FindSnapshotWithGoal(goalId);
            if (snapshot == null)
            {
                _logger.Info($"[goal-work-sessions] Goal {goalId} not found in any snapshot");
                return;
            }

            string result;
            try
            {
                var response = await _client.GoalWorkSessionStartAsync(ObjectivesSnapshot.RepoRoot(snapshot), goalId).ConfigureAwait(false);
                result = (string)response?["result"];
            }
            catch (Exception ex)
            {
                _logger.Info($"[goal-work-sessions] Start failed: {ex.Message}");
                Warn(NetworkWarning);
                return;
            }

            NotifyStartResult(result);
        }

        private void NotifyStartResult(string result)
        {
            if (result != null && StartResultWarnings.TryGetValue(result, out var warning))
            {
                Warn(warning);
            }
            else if (result == ObjectivesConstants.StartResults.SCOPEMISSING)
            {
                NotifyScopeMissing();
            }
            else if (result == ObjectivesConstants.StartResults.SIGNEDOUT)
            {
                _ = WarnWithActionAsync(SignInMessage, SignInAction, () => AuthCommandActions.SignInAsync(_auth, _authHost));
            }
        }

        private void NotifyScopeMissing()
        {
            if (!AuthCommandActions.IsVisible(AuthCommandActions.Command.Reauthorize, _auth.Current))
            {
                Warn(ScopeMissingWarning);
                return;
            }

            _ = WarnWithActionAsync(ReauthorizeMessage, ReauthorizeAction, () => AuthCommandActions.ReauthorizeAsync(_auth, _authHost));
        }

        private void Warn(string message)
        {
            _ = WarnWithActionAsync(message, null, null);
        }

        private async Task WarnWithActionAsync(string message, string action, Func<Task> command)
        {
            try
            {
                var chosen = action == null
                    ? await _host.NotifyAsync(ObjectivesNoticeLevel.Warning, message).ConfigureAwait(false)
                    : await _host.NotifyAsync(ObjectivesNoticeLevel.Warning, message, action).ConfigureAwait(false);
                if (action != null && chosen == action)
                {
                    await command().ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                _logger.Info($"[goal-work-sessions] Notification failed: {ex.Message}");
            }
        }
    }
}
