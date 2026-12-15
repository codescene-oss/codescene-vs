// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Agent
{
    public class FixGoalOutput
    {
        [JsonProperty("schema_version")]
        public string SchemaVersion { get; set; }

        [JsonProperty("task_id")]
        public string TaskId { get; set; }

        [JsonProperty("fix_result")]
        public string FixResult { get; set; }

        [JsonProperty("confidence")]
        public string Confidence { get; set; }

        [JsonProperty("explanation")]
        public string Explanation { get; set; }

        [JsonProperty("estimated_score")]
        public double? EstimatedScore { get; set; }

        [JsonProperty("whole_file_content")]
        public string WholeFileContent { get; set; }

        [JsonProperty("generated_at")]
        public string GeneratedAt { get; set; }
    }
}
