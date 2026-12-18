// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class AiPromptFunctionToRefactor
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("range")]
        public AiPromptRefactorRange Range { get; set; }
    }
}
