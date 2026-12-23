// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Application.Objectives;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Codescene.VSExtension.Core.Util
{
    /// <summary>
    /// The JSON the extension hands to the CWF webview: both the initial <c>window.ideContext</c> and the
    /// <c>update-renderer</c> messages. Property names are camelCase unless a model names them explicitly, and an
    /// optional value that is not there is left out: the webview types declare it optional, not nullable.
    /// </summary>
    public static class WebComponentJson
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
            NullValueHandling = NullValueHandling.Ignore,
            Formatting = Formatting.None,
        };

        public static Func<AuthSnapshot> AuthSnapshotSource { get; set; }

        public static Func<ObjectivesWebviewState> ObjectivesSource { get; set; }

        public static Func<bool> AiPromptSource { get; set; }

        public static string Serialize(object value)
        {
            var authSnapshot = AuthSnapshotSource?.Invoke();
            return Serialize(value, authSnapshot ?? AuthSnapshot.Inactive, ObjectivesSource?.Invoke(), AiPromptSource?.Invoke() == true);
        }

        public static string Serialize(object value, AuthSnapshot auth)
        {
            return Serialize(value, auth, null);
        }

        public static string Serialize(object value, AuthSnapshot auth, ObjectivesWebviewState objectives, bool aiPrompt = false)
        {
            var injections = Injections(auth, objectives, aiPrompt);
            if (injections.Count == 0)
            {
                return JsonConvert.SerializeObject(value, Settings);
            }

            var json = JObject.FromObject(value, JsonSerializer.CreateDefault(Settings));
            var payload = PayloadOf(json);
            if (payload != null)
            {
                injections.ForEach(inject => inject(payload));
            }

            return json.ToString(Formatting.None);
        }

        private static List<Action<JObject>> Injections(AuthSnapshot auth, ObjectivesWebviewState objectives, bool aiPrompt)
        {
            var injections = new List<Action<JObject>>();
            if (auth?.Active == true)
            {
                injections.Add(payload => AuthWebviewFields.Inject(payload, auth));
            }

            if (objectives?.HasContent == true)
            {
                injections.Add(payload => ObjectivesWebviewFields.Inject(payload, objectives));
            }

            if (aiPrompt)
            {
                injections.Add(AiPromptWebviewFields.Inject);
            }

            return injections;
        }

        private static JObject PayloadOf(JObject json)
        {
            if (json["view"] != null || json["ideType"] != null)
            {
                return json;
            }

            if (json["messageType"]?.Value<string>() == "update-renderer")
            {
                return json["payload"] as JObject;
            }

            return null;
        }
    }
}
