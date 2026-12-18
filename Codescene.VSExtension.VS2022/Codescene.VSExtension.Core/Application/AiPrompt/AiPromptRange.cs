// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class AiPromptRange
    {
        [JsonProperty("startLine")]
        public int? StartLine { get; set; }

        [JsonProperty("endLine")]
        public int? EndLine { get; set; }
    }
}
