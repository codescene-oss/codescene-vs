// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Telemetry;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Util;
using Moq;
using Newtonsoft.Json;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class TelemetryManagerTests
    {
        private Mock<ILogger> _mockLogger;
        private Mock<IIdeServerClient> _mockClient;
        private Mock<IExtensionMetadataProvider> _mockMetadataProvider;
        private TelemetryManager _telemetryManager;

        [TestInitialize]
        public void Setup()
        {
            _mockLogger = new Mock<ILogger>();
            _mockClient = new Mock<IIdeServerClient>();
            _mockMetadataProvider = new Mock<IExtensionMetadataProvider>();
            _mockMetadataProvider.Setup(x => x.GetEditorVersion()).Returns("18.1.1");
            _mockClient.Setup(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            _telemetryManager = new TelemetryManager(
                _mockLogger.Object,
                _mockClient.Object,
                _mockMetadataProvider.Object);

            TelemetryUtils.TelemetryEnabledOverrideForTests = true;
        }

        [TestMethod]
        public async Task SendTelemetryAsync_WhenEnableTelemetryIsFalse_DoesNotCallCli()
        {
            TelemetryUtils.TelemetryEnabledOverrideForTests = null;
            var settings = new Mock<ISettingsProvider>();
            settings.Setup(x => x.EnableTelemetry).Returns(false);
            var manager = new TelemetryManager(
                _mockLogger.Object,
                _mockClient.Object,
                _mockMetadataProvider.Object,
                settings.Object);

            await manager.SendTelemetryAsync("event");

            _mockClient.Verify(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        [DoNotParallelize]
        public async Task SendTelemetryAsync_WhenTelemetryIsDisabled_StillUpdatesTheServerContext()
        {
            TelemetryUtils.TelemetryEnabledOverrideForTests = false;

            await _telemetryManager.SendTelemetryAsync("event");

            _mockClient.Verify(x => x.UpdateTelemetryContextAsync(It.IsAny<CancellationToken>()), Times.Once);
            _mockClient.Verify(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task SendTelemetryAsync_UsesTheSessionIdOfTheSharedContext()
        {
            object? sent = null;
            _mockClient.Setup(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
                .Callback<object, CancellationToken>((payload, _) => sent = payload)
                .Returns(Task.CompletedTask);
            var context = new TelemetryContextProvider(_mockLogger.Object, _mockMetadataProvider.Object);
            var manager = new TelemetryManager(_mockLogger.Object, _mockClient.Object, _mockMetadataProvider.Object, telemetryContext: context);

            await manager.SendTelemetryAsync("event");

            Assert.AreEqual(context.SessionId, manager.SessionId);
            Assert.AreEqual(context.SessionId, (string?)Newtonsoft.Json.Linq.JObject.FromObject(sent!)["session-id"]);
        }

        [TestCleanup]
        public void TearDown()
        {
            TelemetryUtils.TelemetryEnabledOverrideForTests = null;
        }

#if DEBUG
        [TestMethod]
        public async Task SendTelemetry_WhenExceptionThrown_LogsDebugAndDoesNotRethrow()
        {
            var eventName = "test-event";
            _mockMetadataProvider.Setup(x => x.GetVersion()).Returns("1.0.0");
            _mockClient.Setup(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("Telemetry failed"));

            await _telemetryManager.SendTelemetryAsync(eventName);

            _mockLogger.Verify(l => l.Debug(It.Is<string>(s => s.Contains("Unable to send telemetry"))), Times.AtLeastOnce());
        }

#endif

        [TestMethod]
        public async Task SendTelemetryAsync_WithAdditionalData_DoesNotThrow()
        {
            var eventName = "test-event";
            var additionalData = new Dictionary<string, object>
            {
                { "key1", "value1" },
                { "key2", 42 },
            };

            _mockMetadataProvider.Setup(x => x.GetVersion()).Returns("1.0.0");

            await _telemetryManager.SendTelemetryAsync(eventName, additionalData);
        }

        [TestMethod]
        public async Task SendTelemetryAsync_IncludesEditorVersionInPayload()
        {
            var eventName = "test-event";
            object capturedEvent = null;
            TelemetryUtils.TelemetryEnabledOverrideForTests = true;
            _mockMetadataProvider.Setup(x => x.GetVersion()).Returns("1.0.0");
            _mockMetadataProvider.Setup(x => x.GetEditorVersion()).Returns("18.1.1");
            _mockClient.Setup(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
                .Callback<object, CancellationToken>((payload, _) => capturedEvent = payload)
                .Returns(Task.CompletedTask);

            await _telemetryManager.SendTelemetryAsync(eventName);

            Assert.IsNotNull(capturedEvent);
            var json = JsonConvert.SerializeObject(capturedEvent);
            Assert.Contains("\"editor-version\":\"18.1.1\"", json);
        }

        [TestMethod]
        public async Task SendTelemetryAsync_IncludesProcessPlatformAndArchInPayload()
        {
            object capturedEvent = null;
            TelemetryUtils.TelemetryEnabledOverrideForTests = true;
            _mockMetadataProvider.Setup(x => x.GetVersion()).Returns("1.0.0");
            _mockClient.Setup(x => x.TelemetryAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
                .Callback<object, CancellationToken>((payload, _) => capturedEvent = payload)
                .Returns(Task.CompletedTask);

            await _telemetryManager.SendTelemetryAsync("test-event");

            Assert.IsNotNull(capturedEvent);
            var json = JsonConvert.SerializeObject(capturedEvent);
            Assert.Contains("\"process-platform\":\"win32\"", json);
            Assert.Contains($"\"process-arch\":\"{TelemetryUtils.ProcessArch()}\"", json);
            Assert.DoesNotContain("\"ide-product\"", json);
        }

        [TestMethod]
        public async Task SendTelemetryAsync_GetsVersionFromMetadataProvider()
        {
            var eventName = "test-event";
            _mockMetadataProvider.Setup(x => x.GetVersion()).Returns("3.0.0");

            await _telemetryManager.SendTelemetryAsync(eventName);
        }
    }
}
