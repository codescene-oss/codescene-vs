// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class AiPromptFunction
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("range")]
        public AiPromptRange Range { get; set; }
    }
}
