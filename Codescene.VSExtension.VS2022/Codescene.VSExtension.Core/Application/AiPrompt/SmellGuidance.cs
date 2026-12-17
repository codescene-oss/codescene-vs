// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class SmellGuidance
    {
        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("guidance")]
        public string Guidance { get; set; }
    }
}
