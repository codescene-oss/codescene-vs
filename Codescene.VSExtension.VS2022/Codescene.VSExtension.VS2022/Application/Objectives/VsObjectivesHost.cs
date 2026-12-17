// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Interfaces.Objectives;

namespace Codescene.VSExtension.VS2022.Application.Objectives
{
    [Export(typeof(IObjectivesHost))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    internal sealed class VsObjectivesHost : IObjectivesHost
    {
        public Task<string> NotifyAsync(ObjectivesNoticeLevel level, string message, params string[] actions)
        {
            return InfoBarNotice.ShowAsync(level, message, actions);
        }
    }
}
