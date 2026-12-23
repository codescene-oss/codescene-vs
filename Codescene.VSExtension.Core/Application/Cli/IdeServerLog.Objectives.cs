// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Util;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Cli
{
    internal static partial class IdeServerLog
    {
        private static string SummarizeObjectivesRequest(object argument)
        {
            if (!(argument is JObject parameters))
            {
                return string.Empty;
            }

            return LogFields.Format(
                LogFields.Field("repo", (string)parameters["repo-path"] ?? "(null)"),
                LogFields.Field("refresh", parameters["refresh"] != null && (bool)parameters["refresh"]));
        }

        private static string SummarizeGoalWorkSessionStartRequest(object argument)
        {
            if (!(argument is JObject parameters))
            {
                return string.Empty;
            }

            return LogFields.Format(
                LogFields.Field("repo", (string)parameters["repo-path"] ?? "(null)"),
                LogFields.Field("goalId", (int?)parameters["goal-id"]));
        }

        private static string SummarizeReviewRequest(object argument)
        {
            if (!(argument is JObject parameters))
            {
                return string.Empty;
            }

            return LogFields.Format(
                LogFields.Field("path", (string)parameters["path"]),
                LogFields.Field("hasContent", parameters["file-content"] != null));
        }

        private static string SummarizeObjectivesResponse(object result)
        {
            if (!(result is JObject snapshot))
            {
                return string.Empty;
            }

            return LogFields.Format(
                LogFields.Field("repo", (string)snapshot["repo-root"]),
                LogFields.Field("state", (string)snapshot["state"]),
                LogFields.Field("count", (snapshot["objectives"] as JArray)?.Count ?? 0));
        }

        private static string SummarizeGoalWorkSessionStartResponse(object result)
        {
            return result is JObject response
                ? LogFields.Format(LogFields.Field("result", (string)response["result"]))
                : string.Empty;
        }
    }
}
