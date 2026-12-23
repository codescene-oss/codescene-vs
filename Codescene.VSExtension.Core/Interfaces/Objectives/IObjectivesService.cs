// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Application.Objectives;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Interfaces.Objectives
{
    public interface IObjectivesService
    {
        event EventHandler Changed;

        JObject Current { get; }

        bool Loading { get; }

        bool WorkSessionsCapable { get; }

        ObjectivesWebviewState WebviewState { get; }

        JObject FindSnapshotWithGoal(int goalId);

        Task StartAsync();

        void SetContext(ObjectivesContext context);
    }
}
