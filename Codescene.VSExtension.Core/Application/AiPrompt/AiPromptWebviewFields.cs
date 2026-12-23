// Copyright (c) CodeScene. All rights reserved.

using System.Linq;
using Codescene.VSExtension.Core.Consts;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public static class AiPromptWebviewFields
    {
        public static void Inject(JObject payload)
        {
            if (payload == null)
            {
                return;
            }

            if (!(payload["featureFlags"] is JArray featureFlags))
            {
                featureFlags = new JArray();
                payload["featureFlags"] = featureFlags;
            }

            if (!featureFlags.Any(flag => flag.Value<string>() == AiPromptConstants.FEATUREFLAG))
            {
                featureFlags.Add(AiPromptConstants.FEATUREFLAG);
            }
        }
    }
}
