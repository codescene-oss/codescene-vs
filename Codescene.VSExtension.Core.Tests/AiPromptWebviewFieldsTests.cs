// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Models.WebComponent.Payload;
using Codescene.VSExtension.Core.Util;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class AiPromptWebviewFieldsTests
    {
        [TestMethod]
        public void Inject_AddsTheFlagOnce()
        {
            var payload = new JObject { ["featureFlags"] = new JArray("ide-auth") };

            AiPromptWebviewFields.Inject(payload);
            AiPromptWebviewFields.Inject(payload);

            CollectionAssert.AreEqual(new[] { "ide-auth", AiPromptConstants.FEATUREFLAG }, ((JArray)payload["featureFlags"]).Values<string>().ToArray());
        }

        [TestMethod]
        public void Inject_CreatesTheFlagList()
        {
            var payload = new JObject();

            AiPromptWebviewFields.Inject(payload);

            CollectionAssert.AreEqual(new[] { AiPromptConstants.FEATUREFLAG }, ((JArray)payload["featureFlags"]).Values<string>().ToArray());
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Serialize_SendsTheFlagOnlyWhileAuthenticated(bool authenticated)
        {
            var payload = WebComponentPayload<object>.Create(WebComponentConstants.ViewTypes.DOCS, new object());

            var sent = JObject.Parse(WebComponentJson.Serialize(payload, AuthSnapshot.Inactive, null, authenticated));

            Assert.AreEqual(authenticated, ((JArray)sent["featureFlags"]).Values<string>().Contains(AiPromptConstants.FEATUREFLAG));
        }

        [TestMethod]
        public void Serialize_ReadsTheFlagFromTheSource()
        {
            var previous = WebComponentJson.AiPromptSource;
            try
            {
                WebComponentJson.AiPromptSource = () => true;
                var message = new { messageType = WebComponentConstants.MessageTypes.UPDATERENDERER, payload = WebComponentPayload<object>.Create(WebComponentConstants.ViewTypes.HOME, new object()) };

                var sent = JObject.Parse(WebComponentJson.Serialize(message));

                CollectionAssert.Contains(((JArray)sent.SelectToken("payload.featureFlags")).Values<string>().ToArray(), AiPromptConstants.FEATUREFLAG);
            }
            finally
            {
                WebComponentJson.AiPromptSource = previous;
            }
        }
    }
}
