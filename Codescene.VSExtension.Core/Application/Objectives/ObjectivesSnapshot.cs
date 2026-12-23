// Copyright (c) CodeScene. All rights reserved.

using System.Linq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public static class ObjectivesSnapshot
    {
        public static string RepoRoot(JObject snapshot)
        {
            return (string)snapshot?["repo-root"];
        }

        public static bool ContainsGoal(JObject snapshot, int goalId)
        {
            return FindGoal(snapshot, goalId) != null;
        }

        public static JObject FindGoal(JObject snapshot, int goalId)
        {
            if (!(snapshot?["objectives"] is JArray objectives))
            {
                return null;
            }

            return objectives.OfType<JObject>().FirstOrDefault(objective =>
                (string)objective["kind"] == "goal"
                && objective["id"]?.Type == JTokenType.Integer
                && (int)objective["id"] == goalId);
        }
    }
}
