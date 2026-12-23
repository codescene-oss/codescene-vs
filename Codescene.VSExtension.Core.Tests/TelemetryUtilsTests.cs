// Copyright (c) CodeScene. All rights reserved.

using System.Runtime.InteropServices;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Util;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class TelemetryUtilsTests
    {
        [TestMethod]
        public void ParseTelemetryEventPayload_KeepsTheEventTimeStringAsBuilt()
        {
            var telemetryEvent = TelemetryUtils.CreateTelemetryEvent("test-event", "device-123", "1.0.0");
            telemetryEvent.EventTime = "2026-01-15T10:30:00.0000000Z";

            var payload = TelemetryUtils.ParseTelemetryEventPayload(TelemetryUtils.GetTelemetryEventJson(telemetryEvent, null, null));

            Assert.AreEqual(JTokenType.String, payload["event-time"]?.Type);
            Assert.AreEqual("2026-01-15T10:30:00.0000000Z", (string)payload["event-time"]);
        }

        [TestMethod]
        public void GetTelemetryEventJson_ReturnsValidJsonWithExpectedFields()
        {
            var json = TelemetryUtils.GetTelemetryEventJson("test-event", "device-123", "1.0.0", "18.1.1");
            var obj = JObject.Parse(json);

            Assert.AreEqual("test-event", obj["event-name"]?.ToString());
            Assert.AreEqual("device-123", obj["user-id"]?.ToString());
            Assert.AreEqual("vs", obj["editor-type"]?.ToString());
            Assert.AreEqual("18.1.1", obj["editor-version"]?.ToString());
            Assert.AreEqual("1.0.0", obj["extension-version"]?.ToString());
        }

        [TestMethod]
        public void GetTelemetryEventJson_WithAdditionalData_MergesProperties()
        {
            var additionalData = new Dictionary<string, object>
            {
                { "custom-key", "custom-value" },
                { "count", 42 },
            };

            var json = TelemetryUtils.GetTelemetryEventJson("test-event", "device-123", "1.0.0", "18.1.1", additionalData);
            var obj = JObject.Parse(json);

            Assert.AreEqual("custom-value", obj["custom-key"]?.ToString());
            Assert.AreEqual(42, obj["count"]?.Value<int>());
            Assert.AreEqual("test-event", obj["event-name"]?.ToString());
            Assert.AreEqual("18.1.1", obj["editor-version"]?.ToString());
        }

        [TestMethod]
        [DataRow(Architecture.X64, "x64")]
        [DataRow(Architecture.X86, "ia32")]
        [DataRow(Architecture.Arm64, "arm64")]
        [DataRow(Architecture.Arm, "arm")]
        public void ProcessArch_UsesTheNodeArchitectureNames(Architecture architecture, string expected)
        {
            Assert.AreEqual(expected, TelemetryUtils.ProcessArch(architecture));
        }

        [TestMethod]
        public void ProcessArch_FallsBackToTheLowerCaseEnumName_ForOtherArchitectures()
        {
            Assert.AreEqual("42", TelemetryUtils.ProcessArch((Architecture)42));
        }

        [TestMethod]
        public void GetTelemetryEventJson_OmitsProcessPlatformArchAndIdeProduct_WhenUnset()
        {
            var obj = JObject.Parse(TelemetryUtils.GetTelemetryEventJson("test-event", "device-123", "1.0.0"));

            Assert.IsNull(obj["process-platform"]);
            Assert.IsNull(obj["process-arch"]);
            Assert.IsNull(obj["ide-product"]);
        }

        [TestMethod]
        public void GetTelemetryEventJson_OmitsEditorVersion_WhenNull()
        {
            var json = TelemetryUtils.GetTelemetryEventJson("test-event", "device-123", "1.0.0");
            var obj = JObject.Parse(json);

            Assert.IsNull(obj["editor-version"]);
        }

        [TestMethod]
        [DataRow("18.1.1", "18.0")]
        [DataRow("17.12.4", "17.0")]
        [DataRow("18", "18.0")]
        [DataRow("17.0.0", "17.0")]
        public void GetVsCommonRegistryVersionFolder_FromEditorVersion_ReturnsMajorZero(string editorVersion, string expectedFolder)
        {
            Assert.AreEqual(expectedFolder, TelemetryUtils.GetVsCommonRegistryVersionFolder(editorVersion));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("  ")]
        [DataRow("invalid")]
        public void GetVsCommonRegistryVersionFolder_InvalidInput_ReturnsNull(string editorVersion)
        {
            Assert.IsNull(TelemetryUtils.GetVsCommonRegistryVersionFolder(editorVersion));
        }

        [TestMethod]
        [DataRow(null, null)]
        [DataRow("", null)]
        [DataRow("   ", null)]
        [DataRow("1", true)]
        [DataRow("true", true)]
        [DataRow("0", true)]
        public void InternalFlag_IsTrueOnlyForANonBlankValue(string? environmentValue, bool? expected)
        {
            Assert.AreEqual(expected, TelemetryUtils.InternalFlag(environmentValue));
        }

        [TestMethod]
        [DoNotParallelize]
        public void GetTelemetryEventJson_WhenXCodesceneInternalIsSet_SendsInternalTrue()
        {
            using (new EnvironmentVariableScope("X_CODESCENE_INTERNAL", "1"))
            {
                var obj = JObject.Parse(TelemetryUtils.GetTelemetryEventJson("test-event", null, "1.0.0"));

                Assert.AreEqual(JTokenType.Boolean, obj["internal"]?.Type);
                var internalValue = obj["internal"];
                Assert.IsTrue(internalValue.Value<bool>());
            }
        }

        [TestMethod]
        [DoNotParallelize]
        public void GetTelemetryEventJson_WhenXCodesceneInternalIsBlank_OmitsInternal()
        {
            using (new EnvironmentVariableScope("X_CODESCENE_INTERNAL", "   "))
            {
                var obj = JObject.Parse(TelemetryUtils.GetTelemetryEventJson("test-event", null, "1.0.0"));

                Assert.IsNull(obj["internal"]);
            }
        }

        [TestMethod]
        [DataRow(Constants.Telemetry.OPENSETTINGS, "code-health-monitor-open-settings")]
        [DataRow(Constants.Telemetry.OPENLINK, "code-health-monitor-open-link")]
        public void CodeHealthMonitorEvents_AreNamedInTheCodeHealthMonitorArea(string eventName, string expected)
        {
            var obj = JObject.Parse(TelemetryUtils.GetTelemetryEventJson(eventName, null, "1.0.0"));

            Assert.AreEqual(expected, (string?)obj["event-name"]);
        }
    }
}
