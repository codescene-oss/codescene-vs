// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class ObjectivesMessageRouterTests
    {
        private Mock<IObjectivesService> _service = null!;
        private Mock<IIdeServerObjectivesClient> _client = null!;
        private ObjectivesMessageRouter _router = null!;

        [TestInitialize]
        public void Setup()
        {
            _service = new Mock<IObjectivesService>();
            _client = new Mock<IIdeServerObjectivesClient>();
            var logger = new Mock<ILogger>().Object;
            _service.Setup(x => x.FindSnapshotWithGoal(2)).Returns(FixGoalTargetResolverTests.Snapshot(FixGoalTargetResolverTests.ScoreGoal()));
            _service.SetupGet(x => x.WorkSessionsCapable).Returns(true);
            _client.Setup(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new JObject { ["result"] = "started" });

            var starter = new Lazy<GoalWorkSessionStarter>(() =>
                new GoalWorkSessionStarter(_client.Object, _service.Object, new Mock<IAuthService>().Object, new Mock<IAuthHost>().Object, new Mock<IObjectivesHost>().Object, logger));
            _router = new ObjectivesMessageRouter(starter, logger);
        }

        [TestMethod]
        public async Task UnknownMessage_IsNotRouted()
        {
            Assert.IsFalse(await _router.TryRouteAsync("open-settings", null!));
        }

        [TestMethod]
        public async Task FixGoal_IsNoLongerRouted()
        {
            Assert.IsFalse(await _router.TryRouteAsync("fix-goal", JObject.Parse(@"{""goalId"":2,""path"":""src/orders.js""}")));
        }

        [TestMethod]
        public async Task GoalWorkSessionStart_StartsTheSession()
        {
            Assert.IsTrue(await _router.TryRouteAsync("goal-work-session-start", JObject.Parse(@"{""goalId"":2}")));

            _client.Verify(x => x.GoalWorkSessionStartAsync("/work/fake-repo", 2, It.IsAny<CancellationToken>()));
        }

        [TestMethod]
        public async Task GoalWorkSessionStart_WithoutAGoalId_IsIgnored()
        {
            Assert.IsTrue(await _router.TryRouteAsync("goal-work-session-start", JObject.Parse(@"{""goalId"":""two""}")));

            _client.Verify(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task FailingHandler_IsLoggedAndTheMessageStillHandled()
        {
            var logger = new Mock<ILogger>();
            var starter = new Lazy<GoalWorkSessionStarter>(() => throw new InvalidOperationException("boom"));
            var router = new ObjectivesMessageRouter(starter, logger.Object);

            Assert.IsTrue(await router.TryRouteAsync("goal-work-session-start", JObject.Parse(@"{""goalId"":2}")));

            logger.Verify(x => x.Error(It.Is<string>(m => m.Contains("goal-work-session-start")), It.IsAny<Exception>()));
        }
    }
}
