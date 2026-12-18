// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Extension;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    [Export(typeof(IAiPromptAvailability))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class AiPromptAvailability : IAiPromptAvailability
    {
        private readonly ISettingsProvider _settingsProvider;
        private readonly IAuthService _authService;

        private bool _previous;

        [ImportingConstructor]
        public AiPromptAvailability(ISettingsProvider settingsProvider, IAuthService authService)
        {
            _settingsProvider = settingsProvider;
            _authService = authService;

            _previous = Enabled;

            _authService.SnapshotChanged += OnAuthSnapshotChanged;
        }

        public event EventHandler Changed;

        public bool Authenticated
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_settingsProvider.AuthToken))
                {
                    return true;
                }

                var snapshot = _authService.Current;
                return snapshot.Active && AuthStatusFields.State(snapshot.Status) == AuthConstants.States.SIGNEDIN;
            }
        }

        public bool Enabled => _settingsProvider.AiPromptEnabled && Authenticated;

        public void NotifySettingsChanged()
        {
            RaiseChangedIfNeeded();
        }

        private void OnAuthSnapshotChanged(object sender, AuthSnapshot snapshot)
        {
            RaiseChangedIfNeeded();
        }

        private void RaiseChangedIfNeeded()
        {
            var current = Enabled;
            if (current == _previous)
            {
                return;
            }

            _previous = current;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
