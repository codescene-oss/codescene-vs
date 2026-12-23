// Copyright (c) CodeScene. All rights reserved.

using System;

namespace Codescene.VSExtension.Core.Interfaces.AiPrompt
{
    public interface IAiPromptAvailability
    {
        event EventHandler Changed;

        bool Authenticated { get; }

        bool Enabled { get; }

        void NotifySettingsChanged();
    }
}
