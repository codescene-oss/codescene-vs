// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Cli.Telemetry
{
    public class TelemetryEvent
    {
        [JsonProperty("event-name")]
        public string EventName { get; set; }

        [JsonProperty("user-id", NullValueHandling = NullValueHandling.Ignore)]
        public string UserId { get; set; }

        [JsonProperty("editor-type")]
        public string EditorType { get; set; }

        [JsonProperty("editor-version", NullValueHandling = NullValueHandling.Ignore)]
        public string EditorVersion { get; set; }

        [JsonProperty("extension-version", NullValueHandling = NullValueHandling.Ignore)]
        public string ExtensionVersion { get; set; }

        /// <summary>
        /// Gets or sets the JetBrains product. The contract has only JetBrains send it, so Visual Studio leaves it unset.
        /// </summary>
        [JsonProperty("ide-product", NullValueHandling = NullValueHandling.Ignore)]
        public string IdeProduct { get; set; }

        [JsonProperty("process-platform", NullValueHandling = NullValueHandling.Ignore)]
        public string ProcessPlatform { get; set; }

        [JsonProperty("process-arch", NullValueHandling = NullValueHandling.Ignore)]
        public string ProcessArch { get; set; }

        [JsonProperty("internal", NullValueHandling = NullValueHandling.Ignore)]
        public bool? Internal { get; set; }

        [JsonProperty("event-time", NullValueHandling = NullValueHandling.Ignore)]
        public string EventTime { get; set; }

        [JsonProperty("session-id", NullValueHandling = NullValueHandling.Ignore)]
        public string SessionId { get; set; }
    }
}
