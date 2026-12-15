// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Agent
{
    public class FixGoalInputGoal
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("metric-id")]
        public string MetricId { get; set; }

        [JsonProperty("operator")]
        public string Operator { get; set; }

        [JsonProperty("target")]
        public double Target { get; set; }
    }
}
