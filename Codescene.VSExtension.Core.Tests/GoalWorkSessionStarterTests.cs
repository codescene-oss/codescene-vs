// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class GoalWorkSessionStarterTests
    {
        private Mock<IIdeServerObjectivesClient> _client = null!;
        private Mock<IObjectivesService> _service = null!;
        private Mock<IAuthService> _auth = null!;
        private Mock<IObjectivesHost> _host = null!;
        private List<string> _warnings = null!;
        private string? _choice;
        private GoalWorkSessionStarter _starter = null!;

        [TestInitialize]
        public void Setup()
        {
            _client = new Mock<IIdeServerObjectivesClient>();
            _service = new Mock<IObjectivesService>();
            _auth = new Mock<IAuthService>();
            _host = new Mock<IObjectivesHost>();
            _warnings = new List<string>();
            _choice = null;
            _service.SetupGet(x => x.WorkSessionsCapable).Returns(true);
            _service.Setup(x => x.FindSnapshotWithGoal(2)).Returns(FixGoalTargetResolverTests.Snapshot(FixGoalTargetResolverTests.ScoreGoal()));
            _auth.SetupGet(x => x.Current).Returns(SignedIn(false));
            _host.Setup(x => x.NotifyAsync(ObjectivesNoticeLevel.Warning, It.IsAny<string>(), It.IsAny<string[]>()))
                .Callback<ObjectivesNoticeLevel, string, string[]>((_, message, __) => _warnings.Add(message))
                .Returns(() => Task.FromResult(_choice));
            _starter = new GoalWorkSessionStarter(_client.Object, _service.Object, _auth.Object, new Mock<IAuthHost>().Object, _host.Object, new Mock<ILogger>().Object);
        }

        [TestMethod]
        public async Task Start_WithoutTheCapability_SendsNothing()
        {
            _service.SetupGet(x => x.WorkSessionsCapable).Returns(false);

            await _starter.StartAsync(2);

            _client.Verify(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task Start_ForAnUnknownGoal_SendsNothing()
        {
            await _starter.StartAsync(3);

            _client.Verify(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task Start_SendsTheRepoOfTheSnapshotAndStaysQuietWhenStarted()
        {
            Respond(ObjectivesConstants.StartResults.STARTED);

            await _starter.StartAsync(2);

            _client.Verify(x => x.GoalWorkSessionStartAsync("/work/fake-repo", 2, It.IsAny<CancellationToken>()));
            Assert.AreEqual(0, _warnings.Count);
        }

        [TestMethod]
        [DataRow("goal-inactive", "This Goal is no longer active, so a work session can't be started.")]
        [DataRow("parent-inactive", "This Goal's Policy is inactive, so a work session can't be started.")]
        [DataRow("network", "Couldn't reach CodeScene to start the work session. Try again.")]
        [DataRow("scope-missing", "Your access token doesn't allow work sessions.")]
        [DataRow("signed-out", "Sign in to CodeScene to use work sessions.")]
        public async Task Start_WarnsAboutTheResult(string result, string warning)
        {
            Respond(result);

            await _starter.StartAsync(2);

            CollectionAssert.AreEqual(new[] { warning }, _warnings);
        }

        [TestMethod]
        public async Task Start_WhenUnavailable_StaysQuiet()
        {
            Respond(ObjectivesConstants.StartResults.UNAVAILABLE);

            await _starter.StartAsync(2);

            Assert.AreEqual(0, _warnings.Count);
        }

        [TestMethod]
        public async Task Start_WithAMissingScopeThatReauthorizingFixes_OffersReauthorize()
        {
            _auth.SetupGet(x => x.Current).Returns(SignedIn(true));
            _choice = GoalWorkSessionStarter.ReauthorizeAction;
            Respond(ObjectivesConstants.StartResults.SCOPEMISSING);

            await _starter.StartAsync(2);

            CollectionAssert.AreEqual(new[] { GoalWorkSessionStarter.ReauthorizeMessage }, _warnings);
            _auth.Verify(x => x.ReauthorizeAsync(), Times.Once);
        }

        [TestMethod]
        public async Task Start_WhenSignedOutAndSignInIsChosen_SignsIn()
        {
            _auth.SetupGet(x => x.Current).Returns(AuthSnapshot.Inactive.WithActive(true).WithStatus(new JObject { ["state"] = "signed-out" }));
            _choice = GoalWorkSessionStarter.SignInAction;
            Respond(ObjectivesConstants.StartResults.SIGNEDOUT);

            await _starter.StartAsync(2);

            _auth.Verify(x => x.SignInAsync(), Times.Once);
        }

        [TestMethod]
        public async Task Start_WhenTheRequestFails_WarnsAboutTheNetwork()
        {
            _client.Setup(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("down"));

            await _starter.StartAsync(2);

            CollectionAssert.AreEqual(new[] { GoalWorkSessionStarter.NetworkWarning }, _warnings);
        }

        private static AuthSnapshot SignedIn(bool reauthorizeNeeded)
        {
            return AuthSnapshot.Inactive.WithActive(true).WithStatus(new JObject { ["state"] = "signed-in", ["reauthorize-needed"] = reauthorizeNeeded });
        }

        private void Respond(string result)
        {
            _client.Setup(x => x.GoalWorkSessionStartAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new JObject { ["result"] = result });
        }
    }
}
