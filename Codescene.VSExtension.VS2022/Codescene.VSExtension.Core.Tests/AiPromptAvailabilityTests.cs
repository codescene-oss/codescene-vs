// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class AiPromptAvailabilityTests
    {
        [TestMethod]
        public void AuthToken_Authenticated()
        {
            var availability = new AiPromptAvailability(Settings("my-token").Object, AuthService(active: false).Object);

            Assert.IsTrue(availability.Authenticated);
        }

        [TestMethod]
        public void SignedIn_Authenticated()
        {
            var availability = new AiPromptAvailability(Settings(string.Empty).Object, AuthService(true, AuthConstants.States.SIGNEDIN).Object);

            Assert.IsTrue(availability.Authenticated);
        }

        [TestMethod]
        public void BrowserSignInOff_OnlyTheAuthTokenCounts()
        {
            var availability = new AiPromptAvailability(Settings(string.Empty).Object, AuthService(false, AuthConstants.States.SIGNEDIN).Object);

            Assert.IsFalse(availability.Authenticated);
        }

        [TestMethod]
        public void SignedOutWithoutToken_NotAuthenticated()
        {
            var availability = new AiPromptAvailability(Settings(string.Empty).Object, AuthService(true, AuthConstants.States.SIGNEDOUT).Object);

            Assert.IsFalse(availability.Authenticated);
        }

        [TestMethod]
        public void SigningIn_NotAuthenticated()
        {
            var availability = new AiPromptAvailability(Settings(string.Empty).Object, AuthService(true, AuthConstants.States.SIGNINGIN).Object);

            Assert.IsFalse(availability.Authenticated);
        }

        [TestMethod]
        public void WhitespaceAuthToken_NotAuthenticated()
        {
            var availability = new AiPromptAvailability(Settings("   ").Object, AuthService(active: false).Object);

            Assert.IsFalse(availability.Authenticated);
        }

        [TestMethod]
        public void SnapshotChanged_RaisesChangedOnlyWhenAuthenticationChanges()
        {
            var auth = AuthService(true, AuthConstants.States.SIGNEDOUT);
            var availability = new AiPromptAvailability(Settings(string.Empty).Object, auth.Object);
            var changed = 0;
            availability.Changed += (sender, args) => changed++;

            Publish(auth, AuthConstants.States.SIGNEDIN);
            Assert.AreEqual(1, changed);

            Publish(auth, AuthConstants.States.SIGNEDIN);
            Assert.AreEqual(1, changed);

            Publish(auth, AuthConstants.States.SIGNEDOUT);
            Assert.AreEqual(2, changed);
        }

        [TestMethod]
        public void NotifySettingsChanged_RaisesChangedWhenTheAuthTokenIsSet()
        {
            var settings = Settings(string.Empty);
            var availability = new AiPromptAvailability(settings.Object, AuthService(active: false).Object);
            var changed = 0;
            availability.Changed += (sender, args) => changed++;

            availability.NotifySettingsChanged();
            Assert.AreEqual(0, changed);

            settings.SetupGet(x => x.AuthToken).Returns("new-token");
            availability.NotifySettingsChanged();

            Assert.AreEqual(1, changed);
            Assert.IsTrue(availability.Authenticated);
        }

        [TestMethod]
        public void SettingOnAndAuthenticated_Enabled()
        {
            var availability = new AiPromptAvailability(Settings("my-token").Object, AuthService(active: false).Object);

            Assert.IsTrue(availability.Enabled);
        }

        [TestMethod]
        public void SettingOff_NotEnabledEvenWhenAuthenticated()
        {
            var availability = new AiPromptAvailability(Settings("my-token", aiPromptEnabled: false).Object, AuthService(true, AuthConstants.States.SIGNEDIN).Object);

            Assert.IsTrue(availability.Authenticated);
            Assert.IsFalse(availability.Enabled);
        }

        [TestMethod]
        public void SettingOnButNotAuthenticated_NotEnabled()
        {
            var availability = new AiPromptAvailability(Settings(string.Empty).Object, AuthService(true, AuthConstants.States.SIGNEDOUT).Object);

            Assert.IsFalse(availability.Enabled);
        }

        [TestMethod]
        public void NotifySettingsChanged_RaisesChangedWhenTheSettingIsToggled()
        {
            var settings = Settings("my-token");
            var availability = new AiPromptAvailability(settings.Object, AuthService(active: false).Object);
            var changed = 0;
            availability.Changed += (sender, args) => changed++;

            settings.SetupGet(x => x.AiPromptEnabled).Returns(false);
            availability.NotifySettingsChanged();
            Assert.AreEqual(1, changed);
            Assert.IsFalse(availability.Enabled);

            availability.NotifySettingsChanged();
            Assert.AreEqual(1, changed);

            settings.SetupGet(x => x.AiPromptEnabled).Returns(true);
            availability.NotifySettingsChanged();
            Assert.AreEqual(2, changed);
            Assert.IsTrue(availability.Enabled);
        }

        [TestMethod]
        public void SnapshotChanged_DoesNotRaiseChangedWhenTheSettingIsOff()
        {
            var auth = AuthService(true, AuthConstants.States.SIGNEDOUT);
            var availability = new AiPromptAvailability(Settings(string.Empty, aiPromptEnabled: false).Object, auth.Object);
            var changed = 0;
            availability.Changed += (sender, args) => changed++;

            Publish(auth, AuthConstants.States.SIGNEDIN);

            Assert.AreEqual(0, changed);
        }

        private static void Publish(Mock<IAuthService> auth, string state)
        {
            var snapshot = Snapshot(true, state);
            auth.SetupGet(x => x.Current).Returns(snapshot);
            auth.Raise(x => x.SnapshotChanged += null, auth.Object, snapshot);
        }

        private static Mock<ISettingsProvider> Settings(string authToken, bool aiPromptEnabled = true)
        {
            var mock = new Mock<ISettingsProvider>();
            mock.SetupGet(x => x.AuthToken).Returns(authToken);
            mock.SetupGet(x => x.AiPromptEnabled).Returns(aiPromptEnabled);
            return mock;
        }

        private static Mock<IAuthService> AuthService(bool active, string state = null)
        {
            var mock = new Mock<IAuthService>();
            mock.SetupGet(x => x.Current).Returns(Snapshot(active, state));
            return mock;
        }

        private static AuthSnapshot Snapshot(bool active, string state)
        {
            var status = active && state != null ? new JObject { ["state"] = state } : null;
            return new AuthSnapshot(
                active,
                status,
                null,
                null,
                null,
                null,
                null,
                null,
                new JArray(),
                AuthConstants.Surfaces.MONITOR,
                AuthConstants.Steps.SUMMARY,
                AuthConstants.Contexts.MANUAL,
                false,
                false);
        }
    }
}
