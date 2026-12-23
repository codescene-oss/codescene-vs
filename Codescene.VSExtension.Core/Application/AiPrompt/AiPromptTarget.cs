// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class AiPromptTarget
    {
        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("fileName")]
        public string FileName { get; set; }

        [JsonProperty("fn")]
        public AiPromptFunction Fn { get; set; }

        [JsonProperty("fnToRefactor")]
        public AiPromptFunctionToRefactor FnToRefactor { get; set; }

        [JsonProperty("goalId")]
        public int? GoalId { get; set; }

        [JsonProperty("path")]
        public string Path { get; set; }
    }
}
