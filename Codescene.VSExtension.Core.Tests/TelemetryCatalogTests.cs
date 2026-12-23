// Copyright (c) CodeScene. All rights reserved.

using System.Text.RegularExpressions;
using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Consts;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class TelemetryCatalogTests
    {
        private const string CatalogSchema = "telemetry-events.json";

        private static readonly Regex CatalogKey = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        private static readonly Lazy<ContractBundle> Bundle = new Lazy<ContractBundle>(ContractBundle.Locate);

        public static IEnumerable<object[]> SentEvents => TelemetryEventInventoryTests.SentEventNames().Select(name => new object[] { name });

        public static IEnumerable<object[]> EventsWithoutProperties => new[]
        {
            Constants.Telemetry.SESSIONSTARTED,
            Constants.Telemetry.SESSIONENDED,
            Constants.Telemetry.AUTHSIGNINSTARTED,
            Constants.Telemetry.AUTHSIGNINCOMPLETED,
            Constants.Telemetry.AUTHSIGNINCANCELLED,
            Constants.Telemetry.AUTHREAUTHORIZESTARTED,
            Constants.Telemetry.AUTHSIGNOUT,
            Constants.Telemetry.AUTHPATSET,
            Constants.Telemetry.AUTHPATREMOVED,
            Constants.Telemetry.OPENSETTINGS,
        }.Select(name => new object[] { name });

        public static void AssertInCatalog(string eventName, IDictionary<string, object>? data)
        {
            var properties = JObject.FromObject(data ?? new Dictionary<string, object>());
            properties.Remove(Constants.Telemetry.REPOSITORYPATHS);
            Bundle.Value.Validate(CatalogSchema, eventName, properties);
        }

        [TestMethod]
        [DynamicData(nameof(SentEvents))]
        public void SentEvent_IsACatalogKey(string eventName)
        {
            StringAssert.Matches(eventName, CatalogKey);
            CollectionAssert.Contains(Bundle.Value.DefinitionNames(CatalogSchema).ToArray(), eventName);
        }

        [TestMethod]
        [DynamicData(nameof(EventsWithoutProperties))]
        public void EventSentWithoutProperties_HasNoRequiredCatalogProperties(string eventName)
        {
            AssertInCatalog(eventName, null);
        }

        [TestMethod]
        public void AuthFailures_SendTheirCatalogProperties()
        {
            var signIn = AuthTelemetryEvents.SignInFailed("auth/timeout");
            var reauthorize = AuthTelemetryEvents.ReauthorizeFailed(null);

            AssertInCatalog(signIn.Key, signIn.Value);
            AssertInCatalog(reauthorize.Key, reauthorize.Value);
        }

        [TestMethod]
        public void PropertyOutsideTheCatalog_FailsValidation()
        {
            var failure = Assert.Throws<AssertFailedException>(() =>
                AssertInCatalog(Constants.Telemetry.AUTHSIGNOUT, new Dictionary<string, object> { { "fake-extra-property", 1 } }));

            StringAssert.Contains(failure.Message, Constants.Telemetry.AUTHSIGNOUT);
        }
    }
}
