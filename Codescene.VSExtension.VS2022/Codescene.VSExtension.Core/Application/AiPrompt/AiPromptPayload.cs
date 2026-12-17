// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class AiPromptPayload
    {
        [JsonProperty("target")]
        public AiPromptTarget Target { get; set; }

        [JsonProperty("smells")]
        public List<PromptSmell> Smells { get; set; }

        [JsonProperty("smellGuidance")]
        public List<SmellGuidance> SmellGuidance { get; set; }
    }
}
