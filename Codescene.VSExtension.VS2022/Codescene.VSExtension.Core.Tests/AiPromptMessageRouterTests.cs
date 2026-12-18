// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class AiPromptMessageRouterTests
    {
        private Mock<IAiPromptHost> _host = null!;
        private Mock<ISettingsProvider> _settings = null!;
        private List<(string Name, Dictionary<string, object> Data)> _events = null!;
        private Mock<ITelemetryManager> _telemetry = null!;
        private Mock<ILogger> _logger = null!;
        private FakeAiPromptSources _sources = null!;
        private AiPromptMessageRouter _router = null!;

        [TestInitialize]
        public void Setup()
        {
            _host = new Mock<IAiPromptHost>();
            _host.Setup(x => x.OpenChatAsync(It.IsAny<string>())).ReturnsAsync(true);
            _settings = new Mock<ISettingsProvider>();
            _settings.SetupGet(x => x.AiPromptSendToChat).Returns(AiPromptConstants.SendToChat.AUTO);
            _settings.SetupGet(x => x.AiPromptPersonalInstructions).Returns("Explain each step.");
            _events = new List<(string, Dictionary<string, object>)>();
            _telemetry = new Mock<ITelemetryManager>();
            _telemetry.Setup(x => x.SendTelemetryAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
                .Callback<string, Dictionary<string, object>, CancellationToken>((name, data, _) => _events.Add((name, data)))
                .Returns(Task.CompletedTask);
            _sources = new FakeAiPromptSources { Review = AiPromptFactoryTests.Review(), Root = Path.GetFullPath("/work/fake-repo"), RepoInstructions = "Follow CONTRIBUTING.md." };
            _logger = new Mock<ILogger>();
            var logger = _logger.Object;
            var factory = new AiPromptFactory(_sources, new GoalPromptResolver(new Mock<IObjectivesService>().Object, _sources), _settings.Object, logger);
            _router = new AiPromptMessageRouter(factory, _host.Object, _settings.Object, _telemetry.Object, logger);
        }

        [TestMethod]
        public async Task OtherMessages_AreNotRouted()
        {
            Assert.IsFalse(await _router.TryRouteAsync("open-settings", null!));
        }

        [TestMethod]
        public async Task OpenAiChat_OpensTheChat()
        {
            Assert.IsTrue(await RouteAsync(WebComponentConstants.MessageTypes.OPENAICHAT));

            _host.Verify(x => x.OpenChatAsync(It.Is<string>(p => p.Contains("calculateTotals"))), Times.Once);
            _host.Verify(x => x.CopyAsync(It.IsAny<string>()), Times.Never);
            _host.Verify(x => x.NotifyAsync(It.IsAny<string>()), Times.Never);
            AssertSent(Constants.Telemetry.AIPROMPTSENTTOCHAT, Sent());
        }

        [TestMethod]
        public async Task OpenAiChat_CopiesWhenNoChatIsAvailable()
        {
            _host.Setup(x => x.OpenChatAsync(It.IsAny<string>())).ReturnsAsync(false);

            await RouteAsync(WebComponentConstants.MessageTypes.OPENAICHAT);

            _host.Verify(x => x.CopyAsync(It.Is<string>(p => p.Contains("calculateTotals"))), Times.Once);
            _host.Verify(x => x.NotifyAsync(AiPromptMessageRouter.NOCHATMESSAGE), Times.Once);
            AssertSent(Constants.Telemetry.AIPROMPTCOPIED, Sent(AiPromptConstants.CopyReasons.NOCHAT));
        }

        [TestMethod]
        public async Task OpenAiChat_OnlyCopiesWhenSetToTheClipboard()
        {
            _settings.SetupGet(x => x.AiPromptSendToChat).Returns(AiPromptConstants.SendToChat.CLIPBOARD);

            await RouteAsync(WebComponentConstants.MessageTypes.OPENAICHAT);

            _host.Verify(x => x.OpenChatAsync(It.IsAny<string>()), Times.Never);
            _host.Verify(x => x.CopyAsync(It.IsAny<string>()), Times.Once);
            _host.Verify(x => x.NotifyAsync(AiPromptMessageRouter.COPIEDMESSAGE), Times.Once);
            AssertSent(Constants.Telemetry.AIPROMPTCOPIED, Sent(AiPromptConstants.CopyReasons.SETTING));
        }

        [TestMethod]
        public async Task CopyAiPrompt_OnlyCopies()
        {
            await RouteAsync(WebComponentConstants.MessageTypes.COPYAIPROMPT);

            _host.Verify(x => x.OpenChatAsync(It.IsAny<string>()), Times.Never);
            _host.Verify(x => x.CopyAsync(It.IsAny<string>()), Times.Once);
            _host.Verify(x => x.NotifyAsync(AiPromptMessageRouter.COPIEDMESSAGE), Times.Once);
            AssertSent(Constants.Telemetry.AIPROMPTCOPIED, Sent(AiPromptConstants.CopyReasons.REQUESTED));
        }

        [TestMethod]
        public async Task UnresolvableGoal_GivesNoPromptAndTellsTheUser()
        {
            var payload = JObject.Parse(@"{""target"":{""kind"":""goal"",""goalId"":1,""path"":""x.ts""}}");

            Assert.IsTrue(await _router.TryRouteAsync(WebComponentConstants.MessageTypes.COPYAIPROMPT, payload));

            _host.Verify(x => x.CopyAsync(It.IsAny<string>()), Times.Never);
            _host.Verify(x => x.NotifyAsync(AiPromptMessageRouter.FAILEDMESSAGE), Times.Once);
            AssertSent(Constants.Telemetry.AIPROMPTFAILED, new Dictionary<string, object> { { "target", "goal" }, { "reason", "goal-not-found" } });
        }

        [TestMethod]
        public async Task BlankCustomInstructions_CountAsNoneInTheTelemetry()
        {
            _sources.RepoInstructions = "  ";
            _settings.SetupGet(x => x.AiPromptPersonalInstructions).Returns(string.Empty);

            await RouteAsync(WebComponentConstants.MessageTypes.COPYAIPROMPT);

            var expected = Sent(AiPromptConstants.CopyReasons.REQUESTED);
            expected["has-repo-instructions"] = false;
            expected["has-personal-instructions"] = false;
            AssertSent(Constants.Telemetry.AIPROMPTCOPIED, expected);
        }

        [TestMethod]
        public async Task FailingHost_IsLoggedAndTheMessageStillHandled()
        {
            _host.Setup(x => x.OpenChatAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("boom"));

            Assert.IsTrue(await RouteAsync(WebComponentConstants.MessageTypes.OPENAICHAT));

            Assert.IsEmpty(_events);
        }

        [TestMethod]
        public async Task FailingTelemetry_IsLoggedAndThePromptStillCopied()
        {
            _telemetry.Setup(x => x.SendTelemetryAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("offline"));

            Assert.IsTrue(await RouteAsync(WebComponentConstants.MessageTypes.COPYAIPROMPT));

            _host.Verify(x => x.CopyAsync(It.IsAny<string>()), Times.Once);
            _logger.Verify(x => x.Warn(It.Is<string>(m => m.Contains(Constants.Telemetry.AIPROMPTCOPIED) && m.Contains("offline")), It.IsAny<bool>()), Times.Once);
        }

        private static Dictionary<string, object> Sent(string? reason = null)
        {
            var data = new Dictionary<string, object>
            {
                { "target", "function" },
                { "smell-count", 2 },
                { "has-repo-instructions", true },
                { "has-personal-instructions", true },
            };
            if (reason != null)
            {
                data["reason"] = reason;
            }

            return data;
        }

        private Task<bool> RouteAsync(string messageType)
        {
            var payload = JObject.FromObject(new AiPromptPayload { Target = AiPromptFactoryTests.FunctionTarget() });
            return _router.TryRouteAsync(messageType, payload);
        }

        private void AssertSent(string eventName, Dictionary<string, object> data)
        {
            Assert.HasCount(1, _events);
            Assert.AreEqual(eventName, _events[0].Name);
            CollectionAssert.AreEquivalent(data.ToList(), _events[0].Data.ToList());
            TelemetryCatalogTests.AssertInCatalog(_events[0].Name, _events[0].Data);
        }
    }
}
