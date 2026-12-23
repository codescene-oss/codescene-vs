// Copyright (c) CodeScene. All rights reserved.

using System.Threading.Tasks;

namespace Codescene.VSExtension.Core.Interfaces.AiPrompt
{
    public interface IAiPromptHost
    {
        Task<bool> OpenChatAsync(string prompt);

        Task CopyAsync(string prompt);

        Task NotifyAsync(string message);
    }
}
