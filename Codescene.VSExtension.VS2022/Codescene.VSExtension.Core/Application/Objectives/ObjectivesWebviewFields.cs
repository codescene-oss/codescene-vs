// Copyright (c) CodeScene. All rights reserved.

using System.Linq;
using Codescene.VSExtension.Core.Consts;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public static class ObjectivesWebviewFields
    {
        public static void Inject(JObject payload, ObjectivesWebviewState state)
        {
            if (!Applies(payload, state))
            {
                return;
            }

            AddFlag(payload, ObjectivesConstants.FeatureFlags.OBJECTIVES);
            AddFlag(payload, ObjectivesConstants.FeatureFlags.GOALFIX);
            if (state.WorkSessions)
            {
                AddFlag(payload, ObjectivesConstants.FeatureFlags.GOALWORKSESSIONS);
            }

            if (state.Snapshot != null)
            {
                payload["objectives"] = state.Snapshot.DeepClone();
            }

            if (state.Loading)
            {
                payload["objectivesLoading"] = true;
            }
        }

        private static bool Applies(JObject payload, ObjectivesWebviewState state)
        {
            if (payload == null || state?.HasContent != true)
            {
                return false;
            }

            return payload["view"]?.Value<string>() == WebComponentConstants.ViewTypes.HOME;
        }

        private static void AddFlag(JObject payload, string flag)
        {
            if (!(payload["featureFlags"] is JArray featureFlags))
            {
                featureFlags = new JArray();
                payload["featureFlags"] = featureFlags;
            }

            if (!featureFlags.Any(existing => existing.Value<string>() == flag))
            {
                featureFlags.Add(flag);
            }
        }
    }
}
