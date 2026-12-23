// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Models.Cli.Rpc;

namespace Codescene.VSExtension.Core.Interfaces.Telemetry
{
    public interface ITelemetryContextProvider
    {
        string SessionId { get; }

        bool IsTelemetryAllowed();

        TelemetryContextParams Current();
    }
}
