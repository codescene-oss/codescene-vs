// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Models.Cli;
using Codescene.VSExtension.Core.Models.Cli.Review;
using Codescene.VSExtension.Core.Models.Cli.Telemetry;
using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class CliModelSerializationTests
    {
        [TestMethod]
        public void CliCodeHealthRulesErrorModel_Deserialize_WithAllFields()
        {
            var json = @"{ ""description"": ""Invalid rule configuration"", ""remedy"": ""Check the rule syntax"" }";

            var result = DeserializeJson<CliCodeHealthRulesErrorModel>(json);

            Assert.AreEqual("Invalid rule configuration", result.Description);
            Assert.AreEqual("Check the rule syntax", result.Remedy);
        }

        [TestMethod]
        public void CliCodeHealthRulesErrorModel_Serialize_UsesCorrectPropertyNames()
        {
            var model = new CliCodeHealthRulesErrorModel { Description = "Error", Remedy = "Fix it" };

            var json = JsonConvert.SerializeObject(model);

            AssertJsonContainsProperties(json, "description", "remedy");
        }

        [TestMethod]
        public void TelemetryEvent_Serialize_UsesKebabCasePropertyNames()
        {
            var telemetryEvent = new TelemetryEvent
            {
                EventName = "test",
                UserId = "user",
                EditorType = "editor",
                EditorVersion = "18.1.1",
                ExtensionVersion = "1.0",
                Internal = true,
            };

            var json = JsonConvert.SerializeObject(telemetryEvent);

            AssertJsonContainsProperties(json, "event-name", "user-id", "editor-type", "editor-version", "extension-version", "internal");
        }

        [TestMethod]
        public void TelemetryEvent_Serialize_OmitsOptionalNullValuesButKeepsTheRequiredKeys()
        {
            var telemetryEvent = new TelemetryEvent { EventName = "test" };

            var json = JsonConvert.SerializeObject(telemetryEvent);

            Assert.Contains("\"event-name\"", json);
            Assert.Contains("\"editor-type\"", json);
            Assert.DoesNotContain("\"user-id\"", json);
            Assert.DoesNotContain("\"editor-version\"", json);
            Assert.DoesNotContain("\"extension-version\"", json);
            Assert.DoesNotContain("\"internal\"", json);
        }

        [TestMethod]
        public void TelemetryEvent_Deserialize_WithAllFields()
        {
            var json = @"{
                ""event-name"": ""refactor"",
                ""user-id"": ""abc123"",
                ""editor-type"": ""vs2022"",
                ""editor-version"": ""18.1.1"",
                ""extension-version"": ""3.0.0"",
                ""internal"": true
            }";

            var result = DeserializeJson<TelemetryEvent>(json);

            Assert.AreEqual("refactor", result.EventName);
            Assert.AreEqual("abc123", result.UserId);
            Assert.AreEqual("vs2022", result.EditorType);
            Assert.AreEqual("18.1.1", result.EditorVersion);
            Assert.AreEqual("3.0.0", result.ExtensionVersion);
            Assert.IsTrue(result.Internal);
        }

        private static T DeserializeJson<T>(string json)
        {
            var result = JsonConvert.DeserializeObject<T>(json);
            Assert.IsNotNull(result, $"Deserialization of {typeof(T).Name} returned null");
            return result;
        }

        private static void AssertJsonContainsProperties(string json, params string[] properties)
        {
            foreach (var prop in properties)
            {
                Assert.Contains($"\"{prop}\"", json, $"JSON should contain property '{prop}'");
            }
        }
    }
}
