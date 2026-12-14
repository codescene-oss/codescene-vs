// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Telemetry;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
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
        [DoNotParallelize]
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
        public async Task SendErrorTelemetryAsync_SendsTheErrorWithTheRepositoryPaths()
        {
            TelemetryErrorParams? sent = null;
            _mockClient.Setup(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()))
                .Callback<TelemetryErrorParams, CancellationToken>((error, _) => sent = error)
                .ReturnsAsync(true);
            var repositoryPaths = new Mock<ITelemetryRepositoryPaths>();
            repositoryPaths.Setup(x => x.GetWorkspaceRepositoryPathsAsync()).ReturnsAsync(new[] { "C:/fake/repo" });
            var manager = new TelemetryManager(_mockLogger.Object, _mockClient.Object, _mockMetadataProvider.Object, repositoryPaths: repositoryPaths.Object);
            var ex = new InvalidOperationException("outer", new ArgumentException("inner"));

            await manager.SendErrorTelemetryAsync(ex, "Could not review");

            Assert.IsNotNull(sent);
            Assert.AreEqual("System.InvalidOperationException", sent.Name);
            Assert.AreEqual("outer", sent.Message);
            Assert.Contains("inner", sent.Stack);
            Assert.AreEqual("Could not review", sent.Context);
            CollectionAssert.AreEqual(new[] { "C:/fake/repo" }, sent.RepositoryPaths);
        }

        [TestMethod]
        public async Task SendErrorTelemetryAsync_UpdatesTheServerContextBeforeTheError()
        {
            var calls = new List<string>();
            _mockClient.Setup(x => x.UpdateTelemetryContextAsync(It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("context"))
                .Returns(Task.CompletedTask);
            _mockClient.Setup(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("error"))
                .ReturnsAsync(true);

            await _telemetryManager.SendErrorTelemetryAsync(new Exception("boom"), "context");

            CollectionAssert.AreEqual(new[] { "context", "error" }, calls);
        }

        [TestMethod]
        [DataRow("ECONNREFUSED: Connection refused")]
        [DataRow("Failed to send telemetry")]
        public async Task SendErrorTelemetryAsync_LeavesTheFilteringToCsIde(string message)
        {
            await _telemetryManager.SendErrorTelemetryAsync(new Exception(message), "context");
            await _telemetryManager.SendErrorTelemetryAsync(new OperationCanceledException(message), "context");

            _mockClient.Verify(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [TestMethod]
        [DoNotParallelize]
        public async Task SendErrorTelemetryAsync_WhenTelemetryIsDisabled_DoesNotSend()
        {
            TelemetryUtils.TelemetryEnabledOverrideForTests = false;

            await _telemetryManager.SendErrorTelemetryAsync(new Exception("boom"), "context");

            _mockClient.Verify(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task SendErrorTelemetryAsync_WithoutAnException_DoesNotSend()
        {
            await _telemetryManager.SendErrorTelemetryAsync(null!, "context");

            _mockClient.Verify(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task SendErrorTelemetryAsync_WhenTheClientThrows_LogsDebugAndDoesNotRethrow()
        {
            _mockClient.Setup(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("cs-ide failed"));

            await _telemetryManager.SendErrorTelemetryAsync(new Exception("boom"), "context");

            _mockLogger.Verify(l => l.Debug(It.Is<string>(s => s.Contains("Unable to send error telemetry"))), Times.Once);
            _mockLogger.Verify(l => l.Error(It.IsAny<string>(), It.IsAny<Exception>()), Times.Never);
        }

        [TestMethod]
        public async Task SendErrorTelemetryAsync_ForAnErrorLoggedWhileReporting_DoesNotReportItAgain()
        {
            var reports = 0;
            _mockClient.Setup(x => x.TelemetryErrorAsync(It.IsAny<TelemetryErrorParams>(), It.IsAny<CancellationToken>()))
                .Returns(async () =>
                {
                    reports++;
                    await _telemetryManager.SendErrorTelemetryAsync(new Exception("error while reporting"), "nested");
                    return true;
                });

            await _telemetryManager.SendErrorTelemetryAsync(new Exception("boom"), "context");
            await _telemetryManager.SendErrorTelemetryAsync(new Exception("later"), "context");

            Assert.AreEqual(2, reports);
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
