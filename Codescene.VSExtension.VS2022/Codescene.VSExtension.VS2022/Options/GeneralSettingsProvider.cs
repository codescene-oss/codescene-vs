// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel.Composition;
using Codescene.VSExtension.Core.Interfaces.Extension;

namespace Codescene.VSExtension.VS2022.Options
{
    [Export(typeof(ISettingsProvider))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class GeneralSettingsProvider : ISettingsProvider
    {
        public bool ShowDebugLogs => General.Instance.ShowDebugLogs;

        public string AuthToken => General.Instance.AuthToken;

        public int ServerWorkerThreads => General.Instance.ServerWorkerThreads;

        public bool EnableAutomaticAnalysis => General.Instance.EnableAutomaticAnalysis;

        public bool EnableTelemetry => General.Instance.EnableTelemetry;

        public bool AiPromptEnabled => General.Instance.AiPromptEnabled;

        public string AiPromptPersonalInstructions => General.Instance.AiPromptPersonalInstructions;

        public string AiPromptSendToChat => General.Instance.AiPromptSendToChat;
    }
}
