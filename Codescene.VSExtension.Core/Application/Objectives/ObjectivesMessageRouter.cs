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
        private readonly Lazy<GoalWorkSessionStarter> _starter;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public ObjectivesMessageRouter(Lazy<GoalWorkSessionStarter> starter, ILogger logger)
        {
            _starter = starter ?? throw new ArgumentNullException(nameof(starter));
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
    }
}
