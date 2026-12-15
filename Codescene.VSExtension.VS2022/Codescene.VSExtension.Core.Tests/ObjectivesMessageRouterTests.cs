// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Agent;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Interfaces.Refactoring;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class ObjectivesMessageRouterTests
    {
        private Mock<IObjectivesService> _service = null!;
        private Mock<IAgentAvailability> _availability = null!;
        private Mock<IIdeServerObjectivesClient> _client = null!;
        private Mock<IObjectivesHost> _host = null!;
        private FixGoalJobs _jobs = null!;
        private ObjectivesMessageRouter _router = null!;

        [TestInitialize]
        public void Setup()
        {
            _service = new Mock<IObjectivesService>();
            _availability = new Mock<IAgentAvailability>();
            _client = new Mock<IIdeServerObjectivesClient>();
            _host = new Mock<IObjectivesHost>();
            _jobs = new FixGoalJobs();
            var logger = new Mock<ILogger>().Object;
            _service.Setup(x => x.FindSnapshotWithGoal(2)).Returns(FixGoalTargetResolverTests.Snapshot(FixGoalTargetResolverTests.ScoreGoal()));
            _service.SetupGet(x => x.WorkSessionsCapable).Returns(true);
            _availability.SetupGet(x => x.Usable).Returns(true);
            _client.Setup(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new JObject { ["result"] = "started" });
            _host.Setup(x => x.ReadSavedTextAsync(It.IsAny<string>())).ReturnsAsync((string)null!);

            var auth = new Mock<IAuthService>();
            var starter = new Lazy<GoalWorkSessionStarter>(() =>
                new GoalWorkSessionStarter(_client.Object, _service.Object, auth.Object, new Mock<IAuthHost>().Object, _host.Object, logger));
            var fixer = new Lazy<GoalFixRunner>(() => new GoalFixRunner(
                new Mock<IAgentSkillRunner>().Object,
                new Mock<IProviderKeyStore>().Object,
                new Mock<ISettingsProvider>().Object,
                new Mock<IRefactoringHost>().Object,
                _host.Object,
                _client.Object,
                new Mock<ITelemetryManager>().Object,
                _jobs,
                logger));
            _router = new ObjectivesMessageRouter(_service.Object, _availability.Object, starter, fixer, logger);
        }

        [TestMethod]
        public async Task UnknownMessage_IsNotRouted()
        {
            Assert.IsFalse(await _router.TryRouteAsync("open-settings", null!));
        }

        [TestMethod]
        public async Task GoalWorkSessionStart_StartsTheSession()
        {
            Assert.IsTrue(await _router.TryRouteAsync("goal-work-session-start", JObject.Parse(@"{""goalId"":2}")));

            _client.Verify(x => x.GoalWorkSessionStartAsync("/work/fake-repo", 2, It.IsAny<CancellationToken>()));
        }

        [TestMethod]
        public async Task FixGoal_ForAViolatedFile_StartsTheFix()
        {
            Assert.IsTrue(await _router.TryRouteAsync("fix-goal", JObject.Parse(@"{""goalId"":2,""path"":""src/orders.js""}")));

            _host.Verify(x => x.ReadSavedTextAsync(It.Is<string>(p => p.EndsWith("orders.js"))));
        }

        [TestMethod]
        public async Task FixGoal_WithoutTheAgent_IsIgnored()
        {
            _availability.SetupGet(x => x.Usable).Returns(false);

            Assert.IsTrue(await _router.TryRouteAsync("fix-goal", JObject.Parse(@"{""goalId"":2,""path"":""src/orders.js""}")));

            _host.Verify(x => x.ReadSavedTextAsync(It.IsAny<string>()), Times.Never);
        }

        [TestMethod]
        public async Task GoalWorkSessionStart_WithoutAGoalId_IsIgnored()
        {
            Assert.IsTrue(await _router.TryRouteAsync("goal-work-session-start", JObject.Parse(@"{""goalId"":""two""}")));

            _client.Verify(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task FixGoal_WithoutAPath_IsIgnored()
        {
            Assert.IsTrue(await _router.TryRouteAsync("fix-goal", JObject.Parse(@"{""goalId"":2}")));

            _host.Verify(x => x.ReadSavedTextAsync(It.IsAny<string>()), Times.Never);
        }

        [TestMethod]
        public async Task FailingHandler_IsLoggedAndTheMessageStillHandled()
        {
            var logger = new Mock<ILogger>();
            var starter = new Lazy<GoalWorkSessionStarter>(() => throw new InvalidOperationException("boom"));
            var fixer = new Lazy<GoalFixRunner>(() => throw new InvalidOperationException("boom"));
            var router = new ObjectivesMessageRouter(_service.Object, _availability.Object, starter, fixer, logger.Object);

            Assert.IsTrue(await router.TryRouteAsync("goal-work-session-start", JObject.Parse(@"{""goalId"":2}")));

            logger.Verify(x => x.Error(It.Is<string>(m => m.Contains("goal-work-session-start")), It.IsAny<Exception>()));
        }

        [TestMethod]
        public async Task FixGoal_ForAFileOutsideTheGoal_IsIgnored()
        {
            Assert.IsTrue(await _router.TryRouteAsync("fix-goal", JObject.Parse(@"{""goalId"":2,""path"":""src/other.js""}")));

            _host.Verify(x => x.ReadSavedTextAsync(It.IsAny<string>()), Times.Never);
        }
    }
}
