// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel.Composition;
using System.Threading.Tasks;
using System.Windows;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Util;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;

namespace Codescene.VSExtension.VS2022.Application.AiPrompt
{
    [Export(typeof(IAiPromptHost))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal sealed class VsAiPromptHost : IAiPromptHost
    {
        private readonly CopilotChat _chat;

        [ImportingConstructor]
        public VsAiPromptHost(CopilotChat chat)
        {
            _chat = chat;
        }

        public Task<bool> OpenChatAsync(string prompt)
        {
            return _chat.OpenWithPromptAsync(prompt);
        }

        public async Task CopyAsync(string prompt)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            Clipboard.SetText(TextUtils.NormalizeLineEndings(prompt));
        }

        public async Task NotifyAsync(string message)
        {
            await VS.StatusBar.ShowMessageAsync(message);
        }
    }
}
