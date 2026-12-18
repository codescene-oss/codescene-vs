// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using System.Windows.Input;
using Codescene.VSExtension.Core.Interfaces;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace Codescene.VSExtension.VS2022.Application.AiPrompt
{
    [Export(typeof(CopilotChat))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal sealed class CopilotChat
    {
        public const string OpenChatCommand = "View.GitHub.Copilot.Chat";
        public const string NewThreadCommand = "GitHub.Copilot.Chat.NewThread";

        private static readonly TimeSpan PromptBoxTimeout = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

        private readonly ILogger _logger;

        [ImportingConstructor]
        public CopilotChat(ILogger logger)
        {
            _logger = logger;
        }

        public async Task<bool> OpenWithPromptAsync(string prompt)
        {
            try
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                if (!await VS.Commands.ExecuteAsync(OpenChatCommand))
                {
                    _logger.Info("[ai-prompt] GitHub Copilot Chat is not available.");
                    return false;
                }

                var promptBox = await WaitForPromptBoxAsync();
                if (promptBox == null)
                {
                    _logger.Warn($"[ai-prompt] Opened GitHub Copilot Chat but found no prompt box to type into. {ChatPromptBoxFinder.Describe()}");
                    return false;
                }

                return TypeIntoEmpty(promptBox, prompt);
            }
            catch (Exception ex)
            {
                _logger.Warn($"[ai-prompt] Could not open GitHub Copilot Chat: {ex.Message}");
                return false;
            }
        }

        private static bool TypeInto(IWpfTextView promptBox, string prompt)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var snapshot = promptBox.TextBuffer.Insert(0, prompt);
            if (snapshot == null)
            {
                return false;
            }

            promptBox.Caret.MoveTo(new SnapshotPoint(snapshot, snapshot.Length));
            promptBox.Caret.EnsureVisible();
            return true;
        }

        private bool TypeIntoEmpty(IWpfTextView promptBox, string prompt)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Keyboard.Focus(promptBox.VisualElement);
            if (promptBox.TextBuffer.CurrentSnapshot.Length == 0)
            {
                return TypeInto(promptBox, prompt);
            }

            _logger.Info("[ai-prompt] GitHub Copilot Chat already has text in its input, so the prompt was copied to the clipboard instead.");
            return false;
        }

        private async Task<bool> StartNewThreadAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            if (await VS.Commands.ExecuteAsync(NewThreadCommand))
            {
                _logger.Debug("[ai-prompt] Started a new GitHub Copilot Chat session.");
                return true;
            }

            _logger.Info("[ai-prompt] GitHub Copilot Chat shows its session list but could not start a new session.");
            return false;
        }

        private async Task<IWpfTextView> WaitForPromptBoxAsync()
        {
            var deadline = DateTime.UtcNow + PromptBoxTimeout;
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var promptBox = await PollForPromptBoxAsync(deadline, ChatPromptBoxFinder.SessionListVisible);
            if (promptBox != null)
            {
                return promptBox;
            }

            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var startedNewThread = ChatPromptBoxFinder.SessionListVisible() && await StartNewThreadAsync();
            return startedNewThread ? await PollForPromptBoxAsync(deadline, () => false) : null;
        }

        private async Task<IWpfTextView> PollForPromptBoxAsync(DateTime deadline, Func<bool> stopWhen)
        {
            while (DateTime.UtcNow < deadline)
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                var promptBox = ChatPromptBoxFinder.Find();
                if (promptBox != null || stopWhen())
                {
                    return promptBox;
                }

                await Task.Delay(PollInterval);
            }

            return null;
        }
    }
}
