// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class AiPromptRefactorRange
    {
        [JsonProperty("start-line")]
        public int? StartLine { get; set; }

        [JsonProperty("end-line")]
        public int? EndLine { get; set; }
    }
}
