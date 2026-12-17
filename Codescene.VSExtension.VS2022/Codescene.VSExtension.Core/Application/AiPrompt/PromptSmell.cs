// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class PromptSmell
    {
        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("details")]
        public string Details { get; set; }

        [JsonProperty("line")]
        public int? Line { get; set; }

        [JsonProperty("guidance")]
        public string Guidance { get; set; }

        public PromptSmell WithGuidance(string guidance)
        {
            var copy = (PromptSmell)MemberwiseClone();
            copy.Guidance = guidance;
            return copy;
        }
    }
}
