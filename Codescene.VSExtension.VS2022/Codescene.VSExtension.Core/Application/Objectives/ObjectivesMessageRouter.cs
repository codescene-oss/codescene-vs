// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    [Export(typeof(IObjectivesMessageRouter))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class ObjectivesMessageRouter : IObjectivesMessageRouter
    {
        private readonly IObjectivesService _service;
        private readonly IAgentAvailability _availability;
        private readonly Lazy<GoalWorkSessionStarter> _starter;
        private readonly Lazy<GoalFixRunner> _fixRunner;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public ObjectivesMessageRouter(
            IObjectivesService service,
            IAgentAvailability availability,
            Lazy<GoalWorkSessionStarter> starter,
            Lazy<GoalFixRunner> fixRunner,
            ILogger logger)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _availability = availability ?? throw new ArgumentNullException(nameof(availability));
            _starter = starter ?? throw new ArgumentNullException(nameof(starter));
            _fixRunner = fixRunner ?? throw new ArgumentNullException(nameof(fixRunner));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<bool> TryRouteAsync(string messageType, JToken payload)
        {
            try
            {
                switch (messageType)
                {
                    case ObjectivesConstants.MessageTypes.GOALWORKSESSIONSTART:
                        await StartWorkSessionAsync(payload).ConfigureAwait(false);
                        return true;
                    case ObjectivesConstants.MessageTypes.FIXGOAL:
                        await FixGoalAsync(payload).ConfigureAwait(false);
                        return true;
                    default:
                        return false;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"[objectives] {messageType} failed", ex);
                return true;
            }
        }

        private static int? GoalId(JToken payload)
        {
            var token = payload?["goalId"];
            return token != null && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float) ? (int?)(int)token : null;
        }

        private Task StartWorkSessionAsync(JToken payload)
        {
            var goalId = GoalId(payload);
            if (goalId == null)
            {
                _logger.Warn("[goal-work-sessions] Ignoring work session start: no goalId");
                return Task.CompletedTask;
            }

            return _starter.Value.StartAsync(goalId.Value);
        }

        private Task FixGoalAsync(JToken payload)
        {
            var goalId = GoalId(payload);
            var path = (string)payload?["path"];
            if (goalId == null || string.IsNullOrEmpty(path))
            {
                _logger.Warn("[fix-goal] Ignoring fix-goal: no goalId or path");
                return Task.CompletedTask;
            }

            if (!_availability.Usable)
            {
                _logger.Info($"[fix-goal] Ignoring goal {goalId}: the Refactoring Agent is not enabled");
                return Task.CompletedTask;
            }

            var target = FixGoalTargetResolver.Resolve(_service.FindSnapshotWithGoal(goalId.Value), goalId.Value, path, out var reason);
            if (target == null)
            {
                _logger.Info($"[fix-goal] Ignoring goal {goalId} {path}: {reason}");
                return Task.CompletedTask;
            }

            return _fixRunner.Value.FixAsync(target, ObjectivesConstants.FIXGOALSOURCE);
        }
    }
}
