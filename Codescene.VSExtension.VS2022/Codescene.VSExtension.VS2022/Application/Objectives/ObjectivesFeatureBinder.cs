// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Util;
using Codescene.VSExtension.VS2022.ToolWindows.WebComponent;

namespace Codescene.VSExtension.VS2022.Application.Objectives
{
    [Export]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal class ObjectivesFeatureBinder
    {
        private readonly IObjectivesService _service;
        private readonly IAuthService _auth;
        private readonly IAsyncTaskScheduler _scheduler;
        private readonly ILogger _logger;
        private readonly object _contextGate = new object();

        [ImportingConstructor]
        public ObjectivesFeatureBinder(
            IObjectivesService service,
            IAuthService auth,
            FixGoalJobs fixGoalJobs,
            IAsyncTaskScheduler scheduler,
            ILogger logger)
        {
            _service = service;
            _auth = auth;
            _scheduler = scheduler;
            _logger = logger;

            WebComponentJson.ObjectivesSource = () => _service.WebviewState;

            _service.Changed += OnChanged;
            fixGoalJobs.Changed += OnChanged;
            _auth.SnapshotChanged += OnAuthSnapshotChanged;
            ApplyAuthContext();

            _scheduler.Schedule(async ct =>
            {
                try
                {
                    await _service.StartAsync();
                }
                catch (Exception ex)
                {
                    _logger.Warn($"[objectives] start failed: {ex.Message}");
                }
            });
        }

        private void OnAuthSnapshotChanged(object sender, AuthSnapshot snapshot)
        {
            ApplyAuthContext();
        }

        private void ApplyAuthContext()
        {
            lock (_contextGate)
            {
                _service.SetContext(ObjectivesContext.From(_auth.Current));
            }
        }

        private void OnChanged(object sender, EventArgs e)
        {
            if (!CodeSceneToolWindow.IsControlCreated)
            {
                return;
            }

            _scheduler.Schedule(ct => CodeSceneToolWindow.UpdateViewAsync());
        }
    }
}
