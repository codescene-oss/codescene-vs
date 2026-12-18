// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Cli.Delta
{
    public class FunctionFindingModel
    {
        [JsonProperty("change-details")]
        public ChangeDetailModel[] ChangeDetails { get; set; }

        [JsonProperty("function")]
        public FunctionInfoModel Function { get; set; }
    }
}
