// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Interfaces.Refactoring;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TaskStatusCenter;
using Microsoft.VisualStudio.Text;

namespace Codescene.VSExtension.VS2022.Application.Objectives
{
    [Export(typeof(IObjectivesHost))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal sealed class VsObjectivesHost : IObjectivesHost
    {
        private readonly IRefactoringHost _refactoringHost;

        [ImportingConstructor]
        public VsObjectivesHost(IRefactoringHost refactoringHost)
        {
            _refactoringHost = refactoringHost ?? throw new ArgumentNullException(nameof(refactoringHost));
        }

        public Task<string> NotifyAsync(ObjectivesNoticeLevel level, string message, params string[] actions)
        {
            return InfoBarNotice.ShowAsync(level, message, actions);
        }

        public async Task<T> RunWithProgressAsync<T>(string title, Func<CancellationToken, Task<T>> work)
        {
            var taskStatusCenter = await VS.Services.GetTaskStatusCenterAsync();
            var options = default(TaskHandlerOptions);
            options.Title = title;
            options.ActionsAfterCompletion = CompletionActions.None;
            var data = default(TaskProgressData);
            data.CanBeCanceled = true;
            data.ProgressText = title;

            var handler = taskStatusCenter.PreRegister(options, data);
            var task = Task.Run(() => work(handler.UserCancellation));
            handler.RegisterTask(task);
            return await task;
        }

        public async Task<bool> EnsureSavedAsync(string path)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var document = await OpenTextDocumentAsync(path);
            if (document?.IsDirty != true)
            {
                return true;
            }

            if (!await _refactoringHost.ConfirmSaveAsync(Path.GetFileName(path)))
            {
                return false;
            }

            await _refactoringHost.SaveAsync(path);
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            return !document.IsDirty;
        }

        public async Task<bool> ReplaceAndSaveAsync(string path, string expected, string text)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var document = await OpenTextDocumentAsync(path);
            if (document == null)
            {
                return ReplaceOnDisk(path, expected, text);
            }

            if (!ReplaceInBuffer(document.TextBuffer, expected, text))
            {
                return false;
            }

            await _refactoringHost.SaveAsync(path);
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            if (document.IsDirty)
            {
                throw new IOException($"Could not save {Path.GetFileName(path)}");
            }

            return true;
        }

        public async Task OpenDocumentAsync(string path)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            await VS.Documents.OpenAsync(path);
        }

        private static async Task<ITextDocument> OpenTextDocumentAsync(string path)
        {
            var docView = await VS.Documents.IsOpenAsync(path) ? await VS.Documents.GetDocumentViewAsync(path) : null;
            return docView?.Document;
        }

        private static bool ReplaceInBuffer(ITextBuffer buffer, string expected, string text)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (buffer.CurrentSnapshot.GetText() != expected)
            {
                return false;
            }

            using (var edit = buffer.CreateEdit())
            {
                if (!edit.Replace(new Span(0, edit.Snapshot.Length), text))
                {
                    throw new InvalidOperationException("The editor rejected the goal fix");
                }

                edit.Apply();
                if (edit.Canceled)
                {
                    throw new InvalidOperationException("The editor cancelled the goal fix");
                }
            }

            return true;
        }

        private static bool ReplaceOnDisk(string path, string expected, string text)
        {
            if (File.ReadAllText(path) != expected)
            {
                return false;
            }

            File.WriteAllText(path, text, EncodingOf(path));
            return true;
        }

        private static Encoding EncodingOf(string path)
        {
            using (var reader = new StreamReader(path, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true))
            {
                reader.Peek();
                return reader.CurrentEncoding;
            }
        }
    }
}
