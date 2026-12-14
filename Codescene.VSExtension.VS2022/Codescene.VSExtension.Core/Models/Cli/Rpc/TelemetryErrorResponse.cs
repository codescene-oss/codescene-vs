// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Cli.Rpc
{
    public class TelemetryErrorResponse
    {
        [JsonProperty("accepted")]
        public bool Accepted { get; set; }
    }
}
