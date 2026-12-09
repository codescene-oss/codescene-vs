// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Telemetry;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Util;
using Moq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class TelemetryContextProviderTests
    {
        private Mock<IExtensionMetadataProvider> _metadata = null!;
        private Mock<ISettingsProvider> _settings = null!;

        [TestInitialize]
        public void Setup()
        {
            _metadata = new Mock<IExtensionMetadataProvider>();
            _metadata.Setup(x => x.GetEditorVersion()).Returns("18.1.1");
            _metadata.Setup(x => x.GetVersion()).Returns("1.2.3");
            _settings = new Mock<ISettingsProvider>();
            _settings.Setup(x => x.EnableTelemetry).Returns(true);
        }

        [TestCleanup]
        public void TearDown()
        {
            TelemetryUtils.TelemetryEnabledOverrideForTests = null;
        }

        [TestMethod]
        public void Current_DescribesTheExtensionAndItsSession()
        {
            TelemetryUtils.TelemetryEnabledOverrideForTests = true;
            var provider = CreateProvider();

            using (new EnvironmentVariableScope("X_CODESCENE_INTERNAL", null))
            {
                var context = provider.Current();

                Assert.AreEqual("vs", context.EditorType);
                Assert.AreEqual("18.1.1", context.EditorVersion);
                Assert.AreEqual("1.2.3", context.ExtensionVersion);
                Assert.AreEqual(provider.SessionId, context.SessionId);
                Assert.IsTrue(Guid.TryParse(context.SessionId, out _));
                Assert.IsNull(context.Internal);
                Assert.IsTrue(context.TelemetryEnabled);
            }
        }

        [TestMethod]
        public void Current_WhenInternal_MarksTheContextInternal()
        {
            using (new EnvironmentVariableScope("X_CODESCENE_INTERNAL", "1"))
            {
                Assert.IsTrue(CreateProvider().Current().Internal);
            }
        }

        [TestMethod]
        public void Current_WithoutVersions_SendsEmptyStrings()
        {
            _metadata.Setup(x => x.GetEditorVersion()).Returns((string)null!);
            _metadata.Setup(x => x.GetVersion()).Returns((string)null!);

            var context = CreateProvider().Current();

            Assert.AreEqual(string.Empty, context.EditorVersion);
            Assert.AreEqual(string.Empty, context.ExtensionVersion);
        }

        [TestMethod]
        public void IsTelemetryAllowed_WhenTheSettingIsOff_IsFalse()
        {
            _settings.Setup(x => x.EnableTelemetry).Returns(false);

            Assert.IsFalse(CreateProvider().IsTelemetryAllowed());
        }

        [TestMethod]
        public void IsTelemetryAllowed_WhenTheSettingIsOn_FollowsTheVisualStudioOptIn()
        {
            var provider = CreateProvider();

            Assert.AreEqual(TelemetryUtils.IsTelemetryEnabled(null, "18.1.1"), provider.IsTelemetryAllowed());
        }

        [TestMethod]
        public void IsTelemetryAllowed_WithoutSettings_FollowsTheVisualStudioOptIn()
        {
            var provider = new TelemetryContextProvider(new Mock<ILogger>().Object, _metadata.Object);

            Assert.AreEqual(TelemetryUtils.IsTelemetryEnabled(null, "18.1.1"), provider.IsTelemetryAllowed());
        }

        [TestMethod]
        public void SessionId_IsStableForTheProvider()
        {
            var provider = CreateProvider();

            Assert.AreEqual(provider.SessionId, provider.SessionId);
            Assert.AreNotEqual(provider.SessionId, CreateProvider().SessionId);
        }

        private TelemetryContextProvider CreateProvider()
        {
            return new TelemetryContextProvider(new Mock<ILogger>().Object, _metadata.Object, _settings.Object);
        }
    }
}
