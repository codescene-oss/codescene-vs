// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Models.Cli.Rpc
{
    public class TelemetryErrorParams
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("message", NullValueHandling = NullValueHandling.Ignore)]
        public string Message { get; set; }

        [JsonProperty("stack", NullValueHandling = NullValueHandling.Ignore)]
        public string Stack { get; set; }

        [JsonProperty("context", NullValueHandling = NullValueHandling.Ignore)]
        public string Context { get; set; }

        [JsonProperty("repository-paths", NullValueHandling = NullValueHandling.Ignore)]
        public string[] RepositoryPaths { get; set; }

        public static TelemetryErrorParams From(Exception ex, string context, IEnumerable<string> repositoryPaths)
        {
            var paths = repositoryPaths?.Where(path => !string.IsNullOrEmpty(path)).ToArray();
            return new TelemetryErrorParams
            {
                Name = ex.GetType().FullName,
                Message = NullIfEmpty(ex.Message),
                Stack = ex.ToString(),
                Context = NullIfEmpty(context),
                RepositoryPaths = paths != null && paths.Length > 0 ? paths : null,
            };
        }

        private static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;
    }
}
