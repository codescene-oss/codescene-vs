// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Util;
using Codescene.VSExtension.VS2022.Options;
using Codescene.VSExtension.VS2022.ToolWindows.WebComponent;

namespace Codescene.VSExtension.VS2022.Handlers
{
    [Export(typeof(AiPromptAvailabilityBinder))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal class AiPromptAvailabilityBinder
    {
        private readonly IAiPromptAvailability _availability;
        private readonly ILogger _logger;
        private readonly IAsyncTaskScheduler _scheduler;

        [ImportingConstructor]
        public AiPromptAvailabilityBinder(IAiPromptAvailability availability, ILogger logger, IAsyncTaskScheduler scheduler)
        {
            _availability = availability;
            _logger = logger;
            _scheduler = scheduler;

            WebComponentJson.AiPromptSource = () => _availability.Authenticated;
            General.AuthTokenChanged += OnAuthTokenChanged;
            _availability.Changed += OnAvailabilityChanged;
        }

        public void Unsubscribe()
        {
            General.AuthTokenChanged -= OnAuthTokenChanged;
            _availability.Changed -= OnAvailabilityChanged;
            WebComponentJson.AiPromptSource = null;
        }

        private void OnAuthTokenChanged(object sender, EventArgs e)
        {
            _availability.NotifySettingsChanged();
        }

        private void OnAvailabilityChanged(object sender, EventArgs e)
        {
            _logger.Debug("AI prompt availability changed, refreshing views");
            _scheduler.Schedule(ct => RefreshViewsAsync());
        }

        private async Task RefreshViewsAsync()
        {
            try
            {
                await CodeSceneToolWindow.UpdateViewAsync();

                if (CodeSmellDocumentationWindow.IsCreated())
                {
                    await CodeSmellDocumentationWindow.RefreshViewAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.Error("Failed to refresh views after AI prompt availability change", ex);
            }
        }
    }
}
