// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Codescene.VSExtension.Core.Interfaces.Objectives
{
    public enum ObjectivesNoticeLevel
    {
        Info,
        Warning,
        Error,
    }

    public interface IObjectivesHost
    {
        Task<string> NotifyAsync(ObjectivesNoticeLevel level, string message, params string[] actions);

        Task<T> RunWithProgressAsync<T>(string title, Func<CancellationToken, Task<T>> work);

        Task<string> ReadSavedTextAsync(string path);

        Task<bool> ReplaceAndSaveAsync(string path, string expected, string text);

        Task OpenDocumentAsync(string path);
    }
}
