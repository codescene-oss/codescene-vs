// Copyright (c) CodeScene. All rights reserved.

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
    }
}
