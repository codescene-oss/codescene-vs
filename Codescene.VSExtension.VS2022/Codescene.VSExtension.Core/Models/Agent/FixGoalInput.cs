// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Models.Agent
{
    public class FixGoalInput
    {
        [JsonProperty("@context")]
        public JObject Context { get; set; }

        [JsonProperty("task_id")]
        public string TaskId { get; set; }

        [JsonProperty("file")]
        public string File { get; set; }

        [JsonProperty("goal")]
        public FixGoalInputGoal Goal { get; set; }

        [JsonProperty("baseline")]
        public double Baseline { get; set; }
    }
}
