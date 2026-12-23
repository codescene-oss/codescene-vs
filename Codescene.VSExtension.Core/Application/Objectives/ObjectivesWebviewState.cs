// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public sealed class ObjectivesWebviewState
    {
        public ObjectivesWebviewState(JObject snapshot, bool workSessions, bool loading)
        {
            Snapshot = snapshot;
            WorkSessions = workSessions;
            Loading = loading;
        }

        public static ObjectivesWebviewState Empty { get; } = new ObjectivesWebviewState(null, false, false);

        public JObject Snapshot { get; }

        public bool WorkSessions { get; }

        public bool Loading { get; }

        public bool HasContent => Snapshot != null || Loading;
    }
}
