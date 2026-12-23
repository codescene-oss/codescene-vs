// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Cli.Rpc
{
    public class TelemetryContextParams
    {
        [JsonProperty("editor-type")]
        public string EditorType { get; set; }

        [JsonProperty("editor-version")]
        public string EditorVersion { get; set; }

        [JsonProperty("extension-version")]
        public string ExtensionVersion { get; set; }

        [JsonProperty("session-id")]
        public string SessionId { get; set; }

        [JsonProperty("internal", NullValueHandling = NullValueHandling.Ignore)]
        public bool? Internal { get; set; }

        [JsonProperty("telemetry-enabled")]
        public bool TelemetryEnabled { get; set; }
    }
}
