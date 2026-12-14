// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using Codescene.VSExtension.Core.Application.Cli;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Moq;
using Nerdbank.Streams;
using Newtonsoft.Json.Linq;
using StreamJsonRpc;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class IdeServerClientTelemetryContextTests
    {
        private const string ContextMethod = "cs-ide/telemetry-context";
        private const string ErrorMethod = "cs-ide/telemetry-error";

        private string _tempFilePath = null!;
        private Mock<ICliSettingsProvider> _settings = null!;
        private Mock<ITelemetryContextProvider> _context = null!;
        private RecordingProcessFactory _factory = null!;
        private Mock<ILogger> _logger = null!;
        private bool _telemetryEnabled;

        [TestInitialize]
        public void Setup()
        {
            _tempFilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".exe");
            File.WriteAllText(_tempFilePath, "dummy-cli");
            _settings = new Mock<ICliSettingsProvider>();
            _settings.Setup(x => x.CliFileFullPath).Returns(_tempFilePath);
            _settings.Setup(x => x.RequiredDevToolVersion).Returns("fixture-sha");
            _settings.Setup(x => x.RequiredCliBinarySha256).Returns(Sha256(_tempFilePath));
            _telemetryEnabled = true;
            _context = new Mock<ITelemetryContextProvider>();
            _context.Setup(x => x.Current()).Returns(() => new TelemetryContextParams
            {
                EditorType = "vs",
                EditorVersion = "18.1.1",
                ExtensionVersion = "1.0.0",
                SessionId = "fake-session",
                TelemetryEnabled = _telemetryEnabled,
            });
            _factory = new RecordingProcessFactory();
            _logger = new Mock<ILogger>();
        }

        [TestCleanup]
        public void Cleanup()
        {
            _factory.Dispose();
            if (File.Exists(_tempFilePath))
            {
                File.Delete(_tempFilePath);
            }
        }

        [TestMethod]
        public async Task FirstReviewFiles_IsPrecededByTheTelemetryContext()
        {
            using var client = CreateClient(_context.Object);

            client.ReviewFiles("C:/repo", new[] { new ReviewFile { RelPath = "a.cs" } });
            await WaitUntilAsync(() => _factory.Methods().Contains("cs-ide/reviewFiles"));

            var methods = _factory.Methods();
            Assert.AreEqual(ContextMethod, methods[0]);
            Assert.IsLessThan(methods.IndexOf("cs-ide/reviewFiles"), methods.IndexOf(ContextMethod));
            var sent = _factory.Contexts().Single();
            Assert.AreEqual("fake-session", (string?)sent["session-id"]);
            Assert.IsTrue((bool?)sent["telemetry-enabled"]);
        }

        [TestMethod]
        public async Task Restart_SendsTheContextToTheRestartedServer()
        {
            using var client = CreateClient(_context.Object);

            await client.StartAsync();
            await client.RestartAsync();

            Assert.AreEqual(2, _factory.StartCount);
            CollectionAssert.AreEqual(new[] { 1, 1 }, _factory.Servers.Select(server => server.ContextCount).ToArray());
        }

        [TestMethod]
        public async Task Update_BeforeTheServerStarted_StartsNothing()
        {
            using var client = CreateClient(_context.Object);

            await client.UpdateTelemetryContextAsync();

            Assert.AreEqual(0, _factory.StartCount);
        }

        [TestMethod]
        public async Task ImportedClient_Update_BeforeTheServerStarted_StartsNothing()
        {
            using var client = new IdeServerClient(_settings.Object, new Mock<ILogger>().Object, null, _context.Object);

            await client.UpdateTelemetryContextAsync();

            Assert.IsNull(client.Metadata);
        }

        [TestMethod]
        public async Task Update_WithAnUnchangedContext_DoesNotResend()
        {
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            await client.UpdateTelemetryContextAsync();

            Assert.HasCount(1, _factory.Contexts());
        }

        [TestMethod]
        public async Task Update_WithACancelledToken_SendsNothing()
        {
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            _telemetryEnabled = false;
            await client.UpdateTelemetryContextAsync(new CancellationToken(true));

            Assert.HasCount(1, _factory.Contexts());
        }

        [TestMethod]
        public async Task OverlappingUpdates_LeaveTheLatestConsentWithTheServer()
        {
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            _telemetryEnabled = false;
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.UpdateTelemetryContextAsync()));

            var contexts = _factory.Contexts();
            Assert.HasCount(2, contexts);
            Assert.IsFalse((bool?)contexts[1]["telemetry-enabled"]);
        }

        [TestMethod]
        public async Task Update_WhenConsentChanges_ResendsTheContext()
        {
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            _telemetryEnabled = false;
            await client.UpdateTelemetryContextAsync();

            var contexts = _factory.Contexts();
            Assert.HasCount(2, contexts);
            Assert.IsFalse((bool?)contexts[1]["telemetry-enabled"]);
        }

        [TestMethod]
        public async Task RejectedContext_DoesNotFailTheStart_AndTheNextUpdateRetries()
        {
            _factory.RejectFirstContext = true;
            using var client = CreateClient(_context.Object);

            var metadata = await client.StartAsync();
            await client.UpdateTelemetryContextAsync();

            Assert.AreEqual("fixture-sha", metadata.Sha);
            Assert.HasCount(2, _factory.Contexts());
        }

        [TestMethod]
        public async Task FailingProvider_DoesNotFailTheStart_AndSendsNoContext()
        {
            _context.Setup(x => x.Current()).Throws(new InvalidOperationException("no editor version"));
            using var client = CreateClient(_context.Object);

            var metadata = await client.StartAsync();

            Assert.AreEqual("fixture-sha", metadata.Sha);
            Assert.IsEmpty(_factory.Contexts());
        }

        [TestMethod]
        public async Task WithoutAProvider_SendsNoContext()
        {
            using var client = CreateClient(null);

            await client.StartAsync();
            await client.UpdateTelemetryContextAsync();

            Assert.IsEmpty(_factory.Contexts());
        }

        [TestMethod]
        public async Task Update_DuringAStartThatFails_ReturnsWithoutSending()
        {
            _settings.Setup(x => x.RequiredDevToolVersion).Returns("other-sha");
            using var client = CreateClient(_context.Object);

            var start = client.StartAsync();
            var update = client.UpdateTelemetryContextAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() => start);
            await update;
            Assert.IsEmpty(_factory.Contexts());
        }

        [TestMethod]
        public async Task TelemetryError_BeforeTheServerStarted_StartsNothingAndIsNotAccepted()
        {
            using var client = CreateClient(_context.Object);

            var accepted = await client.TelemetryErrorAsync(new TelemetryErrorParams { Name = "System.Exception" });

            Assert.IsFalse(accepted);
            Assert.AreEqual(0, _factory.StartCount);
        }

        [TestMethod]
        public async Task TelemetryError_ToTheStartedServer_FollowsTheContextAndReturnsAccepted()
        {
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            var accepted = await client.TelemetryErrorAsync(new TelemetryErrorParams { Name = "System.Exception", Context = "fake-context" });

            Assert.IsTrue(accepted);
            var methods = _factory.Methods();
            Assert.IsLessThan(methods.IndexOf(ErrorMethod), methods.IndexOf(ContextMethod));
            var sent = _factory.Errors().Single();
            Assert.AreEqual("System.Exception", (string?)sent["name"]);
            Assert.AreEqual("fake-context", (string?)sent["context"]);
        }

        [TestMethod]
        public async Task TelemetryError_WhenTheServerFails_LogsOnlyAtDebugAndIsNotAccepted()
        {
            _factory.RejectErrors = true;
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            var accepted = await client.TelemetryErrorAsync(new TelemetryErrorParams { Name = "System.Exception" });

            Assert.IsFalse(accepted);
            Assert.HasCount(1, _factory.Errors());
            _logger.Verify(x => x.Error(It.IsAny<string>(), It.IsAny<Exception>()), Times.Never);
            _logger.Verify(x => x.Warn(It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
            _logger.Verify(x => x.Debug(It.Is<string>(message => message.Contains(ErrorMethod))), Times.AtLeastOnce());
        }

        [TestMethod]
        public async Task TelemetryError_WithoutAnError_SendsNothing()
        {
            using var client = CreateClient(_context.Object);
            await client.StartAsync();

            Assert.IsFalse(await client.TelemetryErrorAsync(null!));
            Assert.IsEmpty(_factory.Errors());
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                {
                    throw new TimeoutException("Timed out waiting for the server.");
                }

                await Task.Delay(10);
            }
        }

        private static string Sha256(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
        }

        private IdeServerClient CreateClient(ITelemetryContextProvider? context)
        {
            var userSettings = new Mock<ISettingsProvider>();
            userSettings.Setup(x => x.ServerWorkerThreads).Returns(0);
            return new IdeServerClient(_settings.Object, _logger.Object, _factory, userSettings.Object, TimeSpan.FromSeconds(5), context);
        }

        private sealed class RecordingProcessFactory : IIdeServerProcessFactory, IDisposable
        {
            private readonly ConcurrentQueue<(string Method, JObject Params)> _received = new ConcurrentQueue<(string Method, JObject Params)>();
            private readonly List<(JsonRpc Rpc, Stream Stream)> _connections = new List<(JsonRpc Rpc, Stream Stream)>();

            public bool RejectFirstContext { get; set; }

            public bool RejectErrors { get; set; }

            public int StartCount => Servers.Count;

            public List<RecordingServer> Servers { get; } = new List<RecordingServer>();

            public IIdeServerProcess Start(string fileName, string arguments)
            {
                var (clientStream, serverStream) = FullDuplexStream.CreatePair();
                var serverRpc = new JsonRpc(new HeaderDelimitedMessageHandler(serverStream, serverStream));
                var server = new RecordingServer(this);
                serverRpc.AddLocalRpcTarget(server);
                serverRpc.StartListening();
                Servers.Add(server);
                _connections.Add((serverRpc, serverStream));
                _ = Task.Run(async () =>
                {
                    await Task.Yield();
                    await serverRpc.NotifyWithParameterObjectAsync("cs-ide/start", new { sha = "fixture-sha", version = "fixture-version" });
                });
                return new FakeIdeServerProcess(clientStream, clientStream);
            }

            public List<string> Methods() => _received.Select(item => item.Method).ToList();

            public List<JObject> Contexts() => _received.Where(item => item.Method == ContextMethod).Select(item => item.Params).ToList();

            public List<JObject> Errors() => _received.Where(item => item.Method == ErrorMethod).Select(item => item.Params).ToList();

            public void Record(string method, JObject parameters) => _received.Enqueue((method, parameters));

            public void Dispose()
            {
                foreach (var (rpc, stream) in _connections)
                {
                    rpc.Dispose();
                    stream.Dispose();
                }
            }
        }

        private sealed class RecordingServer
        {
            private readonly RecordingProcessFactory _factory;

            public RecordingServer(RecordingProcessFactory factory)
            {
                _factory = factory;
            }

            public int ContextCount { get; private set; }

            [JsonRpcMethod(ContextMethod, UseSingleObjectParameterDeserialization = true)]
            public object OnTelemetryContext(JObject parameters)
            {
                _factory.Record(ContextMethod, parameters);
                ContextCount++;
                if (_factory.RejectFirstContext)
                {
                    _factory.RejectFirstContext = false;
                    throw new InvalidOperationException("rejected");
                }

                return new { accepted = true };
            }

            [JsonRpcMethod(ErrorMethod, UseSingleObjectParameterDeserialization = true)]
            public object OnTelemetryError(JObject parameters)
            {
                _factory.Record(ErrorMethod, parameters);
                if (_factory.RejectErrors)
                {
                    throw new InvalidOperationException("rejected");
                }

                return new { accepted = true };
            }

            [JsonRpcMethod("cs-ide/reviewFiles", UseSingleObjectParameterDeserialization = true)]
            public void OnReviewFiles(JObject parameters)
            {
                _factory.Record("cs-ide/reviewFiles", parameters);
            }
        }
    }
}
